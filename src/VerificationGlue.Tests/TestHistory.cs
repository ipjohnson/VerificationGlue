using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// The history file of part 5 of docs/design/empty-and-flaky-tests.md: the last 100 runs of one test assembly and
/// target framework, and one character for each test in each run.
/// </summary>
internal sealed class TestHistory
{
    public const int Format = 1;

    /// <summary>The number of runs a file keeps.</summary>
    public const int RunLimit = 100;

    public const char Passed = '.';
    public const char Flaky = 'f';
    public const char Failed = 'F';
    public const char Skipped = 's';
    public const char NotRun = '-';

    public TestHistory(string assembly, string framework)
    {
        Assembly = assembly;
        Framework = framework;
    }

    public string Assembly { get; private set; }

    public string Framework { get; private set; }

    /// <summary>The runs, oldest first.</summary>
    public List<HistoryRun> Runs { get; } = [];

    /// <summary>The tests by ID. Each one's <see cref="HistoryTest.Results"/> has a character for each run.</summary>
    public SortedDictionary<string, HistoryTest> Tests { get; } = new(StringComparer.Ordinal);

    /// <summary>The history in <paramref name="json"/>. Throws <see cref="FormatException"/> when it is not a history file of this format.</summary>
    public static TestHistory Parse(ReadOnlySpan<byte> json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json.ToArray());
        }
        catch (JsonException failure)
        {
            throw new FormatException(failure.Message, failure);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("The file does not hold a JSON object.");
            }

            if (!root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.Number || format.GetInt32() != Format)
            {
                throw new FormatException($"The file does not have \"format\": {Format}.");
            }

            var history = new TestHistory(String(root, "assembly") ?? "", String(root, "framework") ?? "");
            foreach (var run in Array(root, "runs"))
            {
                if (run.ValueKind != JsonValueKind.Object || String(run, "start") is not { } start ||
                    !DateTimeOffset.TryParse(start, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var started))
                {
                    throw new FormatException($"Run {history.Runs.Count + 1} has no \"start\" time.");
                }

                var processes = run.TryGetProperty("processes", out var count) && count.ValueKind == JsonValueKind.Number ? count.GetInt32() : 1;
                history.Runs.Add(new HistoryRun(started, String(run, "commit"), String(run, "selected") == "filter", processes));
            }

            if (!root.TryGetProperty("tests", out var tests) || tests.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("The file has no \"tests\" object.");
            }

            foreach (var test in tests.EnumerateObject())
            {
                if (test.Value.ValueKind != JsonValueKind.Object || String(test.Value, "results") is not { } results || results.Length != history.Runs.Count ||
                    results.Any(character => character is not (Passed or Flaky or Failed or Skipped or NotRun)))
                {
                    throw new FormatException($"The results of {test.Name} do not have one of . f F s - for each of the {history.Runs.Count} runs.");
                }

                history.Tests[test.Name] = new HistoryTest(results, Number(test.Value, "checks"), Number(test.Value, "ms"));
            }

            return history;
        }
    }

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static long Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : 0;

    private static JsonElement.ArrayEnumerator Array(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : throw new FormatException($"The file has no \"{name}\" array.");

    /// <summary>
    /// Adds <paramref name="run"/> with <paramref name="results"/>, drops the oldest run when the file holds more
    /// than <see cref="RunLimit"/>, and drops each test that ran in none of the runs left.
    /// </summary>
    public void Add(HistoryRun run, IReadOnlyDictionary<string, HistoryResult> results, string assembly, string framework)
    {
        Assembly = assembly;
        Framework = framework;
        var before = Runs.Count;
        Runs.Add(run);
        foreach (var (uid, test) in Tests)
        {
            test.Results += results.TryGetValue(uid, out var result) ? result.Character : NotRun;
        }

        foreach (var (uid, result) in results)
        {
            if (!Tests.TryGetValue(uid, out var test))
            {
                test = new HistoryTest(new string(NotRun, before) + result.Character, 0, 0);
                Tests[uid] = test;
            }

            test.Checks = result.Checks;
            test.Milliseconds = result.Milliseconds;
        }

        var drop = Runs.Count - RunLimit;
        if (drop > 0)
        {
            Runs.RemoveRange(0, drop);
            foreach (var test in Tests.Values)
            {
                test.Results = test.Results[drop..];
            }
        }

        foreach (var uid in Tests.Where(entry => entry.Value.Results.All(character => character == NotRun)).Select(entry => entry.Key).ToArray())
        {
            Tests.Remove(uid);
        }
    }

    /// <summary>
    /// Changes the latest run with the <paramref name="results"/> of a later process of the MTP Retry extension: a
    /// test that failed in the run and now passed becomes flaky, a test that did not run gets its result, and the run
    /// counts one more process. With no run yet, adds the run.
    /// </summary>
    public void Update(HistoryRun run, IReadOnlyDictionary<string, HistoryResult> results, string assembly, string framework)
    {
        if (Runs.Count == 0)
        {
            Add(run, results, assembly, framework);
            return;
        }

        Runs[^1] = Runs[^1] with { Processes = Runs[^1].Processes + 1 };
        foreach (var (uid, result) in results)
        {
            if (!Tests.TryGetValue(uid, out var test))
            {
                test = new HistoryTest(new string(NotRun, Runs.Count - 1) + result.Character, 0, 0);
                Tests[uid] = test;
            }
            else
            {
                var last = test.Results[^1];
                var now = last == NotRun ? result.Character
                    : last == Failed && result.Character is Passed or Flaky ? Flaky
                    : last;
                test.Results = test.Results[..^1] + now;
            }

            test.Checks = result.Checks;
            test.Milliseconds = result.Milliseconds;
        }
    }

    /// <summary>The file's text: one line for each run and for each test.</summary>
    public string Write()
    {
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(Format).Append(",\n");
        text.Append("  \"assembly\": ").Append(Quote(Assembly)).Append(",\n");
        text.Append("  \"framework\": ").Append(Quote(Framework)).Append(",\n");
        text.Append("  \"runs\": [");
        for (var index = 0; index < Runs.Count; index++)
        {
            var run = Runs[index];
            text.Append(index == 0 ? "\n" : ",\n");
            text.Append("    { \"start\": ").Append(Quote(run.Start.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)));
            if (run.Commit is { } commit)
            {
                text.Append(", \"commit\": ").Append(Quote(commit));
            }

            text.Append(", \"selected\": ").Append(run.Filtered ? "\"filter\"" : "\"all\"");
            if (run.Processes > 1)
            {
                text.Append(", \"processes\": ").Append(run.Processes.ToString(CultureInfo.InvariantCulture));
            }

            text.Append(" }");
        }

        text.Append(Runs.Count == 0 ? "],\n" : "\n  ],\n");
        text.Append("  \"tests\": {");
        var first = true;
        foreach (var (uid, test) in Tests)
        {
            text.Append(first ? "\n" : ",\n");
            first = false;
            text.Append("    ").Append(Quote(uid)).Append(": { \"results\": ").Append(Quote(test.Results))
                .Append(", \"checks\": ").Append(test.Checks.ToString(CultureInfo.InvariantCulture))
                .Append(", \"ms\": ").Append(test.Milliseconds.ToString(CultureInfo.InvariantCulture)).Append(" }");
        }

        text.Append(Tests.Count == 0 ? "}\n}\n" : "\n  }\n}\n");
        return text.ToString();
    }

    private static string Quote(string value) => "\"" + JsonEncodedText.Encode(value, JavaScriptEncoder.UnsafeRelaxedJsonEscaping) + "\"";
}

/// <summary>A run of a history file. <see cref="Filtered"/> is true when a filter chose its tests.</summary>
internal sealed record HistoryRun(DateTimeOffset Start, string? Commit, bool Filtered, int Processes);

/// <summary>A test of a history file: a character for each run, and the checks and duration of the latest run that ran it.</summary>
internal sealed class HistoryTest(string results, long checks, long milliseconds)
{
    public string Results { get; set; } = results;

    public long Checks { get; set; } = checks;

    public long Milliseconds { get; set; } = milliseconds;
}

/// <summary>The result of a test in this run, as a history file records it.</summary>
internal readonly record struct HistoryResult(char Character, long Checks, long Milliseconds);

/// <summary>
/// The history of this run under <c>--vg-history</c>. It reads the file when the session starts, for the flaky rate
/// of a test, records the result of each test, and adds the run to the file when the session closes.
/// </summary>
internal sealed class RunHistory
{
    /// <summary>How long <see cref="Save"/> waits for another run to release the lock.</summary>
    public static readonly TimeSpan LockWait = TimeSpan.FromSeconds(10);

    /// <summary>The variables that a CI sets to the commit of a run, in the order they are read.</summary>
    public static readonly string[] CommitVariables = ["GITHUB_SHA", "BUILD_SOURCEVERSION", "CI_COMMIT_SHA"];

    private readonly Dictionary<string, HistoryResult> _results = new(StringComparer.Ordinal);
    private TestHistory? _before;

    /// <param name="directory">The full path of the directory that <c>--vg-history</c> names.</param>
    /// <param name="commit">The commit of this run, or null.</param>
    public RunHistory(string directory, string? commit)
    {
        Assembly = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name ?? "tests";
        Framework = ShortFramework(AppContext.TargetFrameworkName);
        Path = System.IO.Path.Combine(directory, Assembly + "." + Framework + ".json");
        Commit = commit;
    }

    public string Assembly { get; }

    public string Framework { get; }

    /// <summary>The path of the history file.</summary>
    public string Path { get; }

    public string? Commit { get; }

    /// <summary>The history after <see cref="Save"/> added this run, or null before it or when it could not read the file.</summary>
    public TestHistory? After { get; private set; }

    /// <summary>The commit of the run from the first of <see cref="CommitVariables"/> that is set, or null.</summary>
    public static string? ReadCommit(Func<string, string?> variables) =>
        CommitVariables.Select(variables).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    /// <summary>A target framework such as <c>.NETCoreApp,Version=v10.0</c> as <c>net10.0</c>.</summary>
    public static string ShortFramework(string? name)
    {
        const string Marker = "Version=v";
        var at = name is null ? -1 : name.LastIndexOf(Marker, StringComparison.Ordinal);
        return "net" + (at >= 0 ? name![(at + Marker.Length)..] : Environment.Version.Major + "." + Environment.Version.Minor);
    }

    /// <summary>Reads the file as it was before this run, for <see cref="FlakyRate"/>. A file that is missing or does not parse gives no rate.</summary>
    public void Load()
    {
        try
        {
            _before = File.Exists(Path) ? TestHistory.Parse(File.ReadAllBytes(Path)) : null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or FormatException)
        {
            _before = null;
        }
    }

    /// <summary>The character of <paramref name="outcome"/>, the result of a test, with its checks and duration.</summary>
    public static HistoryResult ResultOf(TestOutcome outcome, bool flaky) => new(
        flaky ? TestHistory.Flaky
        : outcome.SkipReason is not null ? TestHistory.Skipped
        : outcome.Failures.Count > 0 ? TestHistory.Failed
        : TestHistory.Passed,
        outcome.Checks,
        (long)outcome.Duration.TotalMilliseconds);

    /// <summary>Records the result of the test with the ID <paramref name="uid"/> in this run.</summary>
    public void Record(string uid, HistoryResult result)
    {
        lock (_results)
        {
            _results[uid] = result;
        }
    }

    /// <summary>
    /// How often the test with the ID <paramref name="uid"/>, flaky in this run, was flaky in the runs of the file
    /// and this one, such as <c>flaky in 3 of 40 runs</c>. Null when the file holds no history of the test. A
    /// process of the Retry extension above 1 leaves out the latest run of the file, which is this run.
    /// </summary>
    public string? FlakyRate(string uid, int process)
    {
        if (_before?.Tests.TryGetValue(uid, out var test) != true)
        {
            return null;
        }

        var earlier = process > 1 && _before.Runs.Count > 0 ? test!.Results[..^1] : test!.Results;
        if (earlier.Length > TestHistory.RunLimit - 1)
        {
            earlier = earlier[^(TestHistory.RunLimit - 1)..];
        }

        var runs = earlier.Count(character => character != TestHistory.NotRun) + 1;
        var flaky = earlier.Count(character => character == TestHistory.Flaky) + 1;
        return $"flaky in {flaky} of {runs} {(runs == 1 ? "run" : "runs")}";
    }

    /// <summary>
    /// Adds this run to the file, or changes its latest run when <paramref name="process"/> is above 1. It takes a
    /// lock on <c>&lt;file&gt;.lock</c>, reads the file, and replaces it through a temporary file. Returns a warning
    /// when it cannot take the lock, read the file or write it, and leaves the file as it is.
    /// </summary>
    public async Task<string?> Save(DateTimeOffset start, bool filtered, int process)
    {
        Dictionary<string, HistoryResult> results;
        lock (_results)
        {
            results = new(_results, StringComparer.Ordinal);
        }

        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            using var held = await LockAsync(Path + ".lock", LockWait);
            if (held is null)
            {
                return $"The test history was not written to {Path}: another run held {Path}.lock for {LockWait.TotalSeconds:0} seconds.";
            }

            TestHistory history;
            try
            {
                history = File.Exists(Path) ? TestHistory.Parse(File.ReadAllBytes(Path)) : new TestHistory(Assembly, Framework);
            }
            catch (FormatException failure)
            {
                return $"The test history was not written to {Path}, because the file does not parse: {failure.Message} Delete the file to start a new history.";
            }

            var run = new HistoryRun(start, Commit, filtered, 1);
            if (process > 1)
            {
                history.Update(run, results, Assembly, Framework);
            }
            else
            {
                history.Add(run, results, Assembly, Framework);
            }

            var temporary = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllTextAsync(temporary, history.Write(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporary, Path, overwrite: true);
            After = history;
            return null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return $"The test history was not written to {Path}: {failure.Message}";
        }
    }

    /// <summary>Opens <paramref name="path"/> with no sharing, trying again until <paramref name="wait"/> passed. Null when another process holds it.</summary>
    private static async Task<FileStream?> LockAsync(string path, TimeSpan wait)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (watch.Elapsed < wait)
            {
                await Task.Delay(100, CancellationToken.None);
            }
            catch (IOException)
            {
                return null;
            }
        }
    }
}
