using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ColdBuild;

/// <summary>
/// The figures of one <c>--compare</c> run: for each mode it ran, the runs of each measure of each suite, the size of
/// its output and the output of its failing test, with the machine of each mode. <see cref="ToJson"/> writes the result
/// file that docs/comparison/results stores, and <see cref="FromJson"/> reads it back.
/// </summary>
public sealed class ComparisonReport(
    SuiteSize size,
    IReadOnlyDictionary<Measure, int> runs,
    IReadOnlyList<MeasureRun> measured,
    IReadOnlyList<SuiteRecord> suites,
    IReadOnlyList<OutputSize> sizes,
    IReadOnlyList<StoppedStep> stopped,
    string? runtimeIdentifier,
    IReadOnlyDictionary<CompareMode, ComparisonMachine> machines,
    string commit,
    DateOnly date)
{
    public const int SchemaVersion = 1;

    public const int ChecksPerTest = 10;

    /// <summary>Why a run ran: the weekly schedule, a release, or a person.</summary>
    public static IReadOnlyList<string> Reasons { get; } = ["schedule", "release", "manual"];

    public SuiteSize Size => size;

    public IReadOnlyDictionary<Measure, int> Runs => runs;

    public IReadOnlyList<MeasureRun> Measured => measured;

    public IReadOnlyList<SuiteRecord> Suites => suites;

    public IReadOnlyList<OutputSize> Sizes => sizes;

    public IReadOnlyList<StoppedStep> StoppedSteps => stopped;

    /// <summary>The runtime the Native AOT half built and published for, and null when it did not run.</summary>
    public string? RuntimeIdentifier => runtimeIdentifier;

    public IReadOnlyDictionary<CompareMode, ComparisonMachine> Machines => machines;

    public string Commit => commit;

    public DateOnly Date => date;

    public IReadOnlyList<FailureOutput> Failures { get; init; } = [];

    /// <summary>One of <see cref="Reasons"/>.</summary>
    public string Reason { get; init; } = "manual";

    /// <summary>The runner label of comparison.json when the run ran on GitHub Actions, and null elsewhere.</summary>
    public string? Runner { get; init; }

    /// <summary>The SDK of comparison.json when the run pinned it, and null when that SDK was not on the machine.</summary>
    public string? PinnedSdk { get; init; }

    /// <summary>The name of the result file in docs/comparison/results: the date and the first 7 characters of the commit.</summary>
    public string FileName => $"{date:yyyy-MM-dd}-{commit[..Math.Min(7, commit.Length)]}.json";

    public static string SuiteName(string suite) => suite switch
    {
        "Plain" => "Plain library",
        "XunitV3" => "xunit v3",
        _ => suite,
    };

    public static string ModeName(CompareMode mode) => mode == CompareMode.Jit ? "the JIT" : "Native AOT";

    public static string ModeKey(CompareMode mode) => mode == CompareMode.Jit ? "jit" : "aot";

    public static CompareMode ParseMode(string key) => key switch
    {
        "jit" => CompareMode.Jit,
        "aot" => CompareMode.Aot,
        _ => throw new InvalidDataException($"{key} is not a mode of the comparison."),
    };

    /// <summary>
    /// The measures of the table of a mode, in the order of the run. Publish is timed under Native AOT only. The cold
    /// build of the empty bodies has a table of its own.
    /// </summary>
    public static IReadOnlyList<Measure> MeasuresOf(CompareMode mode) =>
        Enum.GetValues<Measure>().Where(measure => measure != Measure.EmptyColdBuild && (mode == CompareMode.Aot || measure != Measure.Publish)).ToArray();

    public static string MeasureName(Measure measure) => measure switch
    {
        Measure.Restore => "Restore",
        Measure.ColdBuild => "Cold build",
        Measure.EditBuild => "Build after an edit to one test",
        Measure.Publish => "Publish",
        Measure.Discovery => "Discovery",
        Measure.Run => "Run of the whole suite",
        Measure.OneTest => "Run of one test by ID",
        _ => "Cold build with empty bodies",
    };

    /// <summary>What each measure times in a mode, for the table under the figures.</summary>
    public static string MeasureCommand(Measure measure, CompareMode mode)
    {
        var runtime = mode == CompareMode.Aot ? " -r <runtime>" : "";
        var executable = mode == CompareMode.Aot ? "The published binary" : "The test executable";
        return measure switch
        {
            Measure.Restore => $"`dotnet restore{runtime} --disable-build-servers` of each assembly with no `obj` folder and the packages already on the machine, summed",
            Measure.ColdBuild => $"`dotnet build -c Release{runtime} --no-restore --no-incremental --disable-build-servers` of each assembly, summed",
            Measure.EditBuild => $"`dotnet build -c Release{runtime} --no-restore` of the first assembly with build servers on, after the `\"x\"` of check 3 in a different test changes",
            Measure.Publish => $"`dotnet publish -c Release{runtime} --no-build --disable-build-servers` of each assembly after the cold build, with its native code and publish folder deleted, summed. A publish over {ComparisonRun.PublishLimit.TotalMinutes:F0} minutes stops and is not repeated",
            Measure.Discovery => $"{executable} with the arguments of the suite's `ListTests.txt`, for each assembly, summed",
            Measure.Run => $"{executable} with no arguments, for each assembly in turn, summed",
            Measure.OneTest => $"{executable} with the arguments of the suite's `OneTest.txt` for the middle test of the first assembly",
            _ => "`dotnet build -c Release --no-restore --no-incremental --disable-build-servers` of each assembly of the same tests with empty bodies, summed",
        };
    }

    /// <summary>The modes of the run, in the order of <see cref="CompareMode"/>.</summary>
    public IReadOnlyList<CompareMode> Modes => suites.Select(suite => suite.Mode).Distinct().Order().ToArray();

    /// <summary>The record of a suite in a mode, or null when the mode did not run.</summary>
    public SuiteRecord? Record(string suite, CompareMode mode) =>
        suites.FirstOrDefault(record => record.Suite == suite && record.Mode == mode);

    /// <summary>The output of the failing test of a suite in a mode, or null when it has none.</summary>
    public FailureOutput? Failure(string suite, CompareMode mode) =>
        Failures.FirstOrDefault(failure => failure.Suite == suite && failure.Mode == mode);

    /// <summary>The median of the summed seconds of each run, or null when the suite has no runs of the measure.</summary>
    public double? Median(string suite, CompareMode mode, Measure measure)
    {
        var totals = measured.Where(run => run.Suite == suite && run.Mode == mode && run.Measure == measure).Select(run => run.TotalSeconds).Order().ToArray();
        if (totals.Length == 0)
        {
            return null;
        }

        var middle = totals.Length / 2;
        return totals.Length % 2 == 1 ? totals[middle] : (totals[middle - 1] + totals[middle]) / 2;
    }

    /// <summary>Whether a step of the measure stopped at its time limit.</summary>
    public bool Stopped(string suite, CompareMode mode, Measure measure) =>
        stopped.Contains(new StoppedStep(suite, mode, measure));

    /// <summary>The summed bytes of the output of the suite's assemblies, or null when it has no output in the mode.</summary>
    public long? OutputBytes(string suite, CompareMode mode) =>
        sizes.FirstOrDefault(output => output.Suite == suite && output.Mode == mode)?.TotalBytes;

    /// <summary>The median cold build of the suite over that of the plain library in the same mode, rounded to two decimals.</summary>
    public double? ColdBuildRatioToPlain(string suite, CompareMode mode) => RatioToPlain(suite, mode, Measure.ColdBuild);

    /// <summary>The median of <paramref name="measure"/> of the suite over that of the plain library in the same mode, rounded to two decimals.</summary>
    public double? RatioToPlain(string suite, CompareMode mode, Measure measure) =>
        Median(suite, mode, measure) is { } seconds && Median("Plain", mode, measure) is { } plain and > 0
            ? Math.Round(seconds / plain, 2, MidpointRounding.AwayFromZero)
            : null;

    /// <summary>
    /// Fresh clone to first result: the medians of the restore, the cold build, the publish under Native AOT and the
    /// run of the whole suite, summed. Null when one of them has no figure.
    /// </summary>
    public double? FreshClone(string suite, CompareMode mode)
    {
        Measure[] steps = mode == CompareMode.Aot
            ? [Measure.Restore, Measure.ColdBuild, Measure.Publish, Measure.Run]
            : [Measure.Restore, Measure.ColdBuild, Measure.Run];
        var medians = steps.Select(measure => Median(suite, mode, measure)).ToArray();
        return medians.All(median => median is not null) ? medians.Sum() : null;
    }

    /// <summary>
    /// Joins the halves of one comparison, such as the <c>jit</c> and <c>aot</c> jobs of comparison.yml, into one
    /// report. The halves must have the same commit and size, and no mode twice.
    /// </summary>
    public static ComparisonReport Join(IReadOnlyList<ComparisonReport> reports)
    {
        var first = reports.Count > 0 ? reports[0] : throw new ArgumentException("--join needs a result file.");
        if (reports.Any(report => report.Commit != first.Commit || report.Size != first.Size))
        {
            throw new InvalidDataException($"The results to join come from different commits or sizes: {string.Join(", ", reports.Select(report => $"{report.Commit} with {report.Size.Tests} tests"))}.");
        }

        var modes = reports.SelectMany(report => report.Modes).ToArray();
        if (modes.Length != modes.Distinct().Count())
        {
            throw new InvalidDataException($"The results to join have a mode twice: {string.Join(", ", modes.Select(ModeKey))}.");
        }

        return new ComparisonReport(
            first.Size,
            first.Runs,
            [.. reports.SelectMany(report => report.Measured)],
            [.. reports.SelectMany(report => report.Suites)],
            [.. reports.SelectMany(report => report.Sizes)],
            [.. reports.SelectMany(report => report.StoppedSteps)],
            reports.Select(report => report.RuntimeIdentifier).FirstOrDefault(runtime => runtime is not null),
            reports.SelectMany(report => report.Machines).ToDictionary(),
            first.Commit,
            reports.Min(report => report.Date))
        {
            Failures = [.. reports.SelectMany(report => report.Failures)],
            Reason = first.Reason,
            Runner = reports.Select(report => report.Runner).FirstOrDefault(runner => runner is not null),
            PinnedSdk = reports.Select(report => report.PinnedSdk).FirstOrDefault(sdk => sdk is not null),
        };
    }

    public string ToJson() => JsonSerializer.Serialize(
        new
        {
            SchemaVersion,
            Date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Commit = commit,
            Reason,
            Runner,
            PinnedSdk,
            Modes = Modes.Select(ModeKey),
            RuntimeIdentifier = runtimeIdentifier,
            Settings = new
            {
                size.Tests,
                size.Assemblies,
                size.Classes,
                ChecksPerTest,
                Runs = Enum.GetValues<Measure>().ToDictionary(measure => measure.ToString(), measure => runs[measure]),
                PublishLimitMinutes = ComparisonRun.PublishLimit.TotalMinutes,
            },
            Machines = machines.OrderBy(machine => machine.Key).ToDictionary(machine => ModeKey(machine.Key), machine => machine.Value),
            Suites = suites
                .OrderBy(suite => SuiteTemplate.Names.Contains(suite.Suite) ? SuiteTemplate.Names.ToList().IndexOf(suite.Suite) : int.MaxValue)
                .ThenBy(suite => suite.Mode)
                .GroupBy(suite => suite.Suite)
                .Select(group => new
                {
                    Suite = group.Key,
                    Name = SuiteName(group.Key),
                    group.First().FolderCommit,
                    group.First().ListTests,
                    group.First().OneTest,
                    Modes = group.Select(suite => new
                    {
                        Mode = ModeKey(suite.Mode),
                        suite.NoNativeAot,
                        suite.Packages,
                        ColdBuildRatioToPlain = ColdBuildRatioToPlain(suite.Suite, suite.Mode),
                        FreshCloneSeconds = FreshClone(suite.Suite, suite.Mode),
                        OutputBytes = sizes.FirstOrDefault(output => output.Suite == suite.Suite && output.Mode == suite.Mode) is { } output
                            ? new { output.Bytes, output.TotalBytes }
                            : null,
                        Failure = Failure(suite.Suite, suite.Mode) is { } failure ? new { failure.Line, failure.Check, failure.Output } : null,
                        Measures = Enum.GetValues<Measure>()
                            .Where(measure => Median(suite.Suite, suite.Mode, measure) is not null || Stopped(suite.Suite, suite.Mode, measure))
                            .Select(measure => new
                            {
                                Measure = measure.ToString(),
                                MedianSeconds = Median(suite.Suite, suite.Mode, measure),
                                Stopped = Stopped(suite.Suite, suite.Mode, measure),
                                Runs = measured
                                    .Where(run => run.Suite == suite.Suite && run.Mode == suite.Mode && run.Measure == measure)
                                    .Select(run => new { run.Run, run.Seconds, run.TotalSeconds }),
                            }),
                    }),
                }),
        },
        new JsonSerializerOptions { WriteIndented = true }) + "\n";

    /// <summary>Reads a result file that <see cref="ToJson"/> wrote. The medians and ratios in it are worked out again from the runs.</summary>
    public static ComparisonReport FromJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.GetProperty("SchemaVersion").GetInt32() != SchemaVersion)
        {
            throw new InvalidDataException($"The result file has schema version {root.GetProperty("SchemaVersion").GetInt32()}, and this harness reads {SchemaVersion}.");
        }

        var settings = root.GetProperty("Settings");
        var runs = settings.GetProperty("Runs").EnumerateObject().ToDictionary(run => Enum.Parse<Measure>(run.Name), run => run.Value.GetInt32());
        var machines = root.GetProperty("Machines").EnumerateObject().ToDictionary(
            machine => ParseMode(machine.Name),
            machine => new ComparisonMachine(
                machine.Value.GetProperty("Os").GetString()!,
                machine.Value.GetProperty("Architecture").GetString()!,
                machine.Value.GetProperty("Cpu").GetString(),
                machine.Value.GetProperty("LogicalProcessors").GetInt32(),
                machine.Value.GetProperty("MemoryBytes").GetInt64(),
                machine.Value.GetProperty("Sdk").GetString()!)
            {
                Image = machine.Value.GetProperty("Image").GetString(),
            });

        var measured = new List<MeasureRun>();
        var records = new List<SuiteRecord>();
        var sizes = new List<OutputSize>();
        var stopped = new List<StoppedStep>();
        var failures = new List<FailureOutput>();
        foreach (var suite in root.GetProperty("Suites").EnumerateArray())
        {
            var name = suite.GetProperty("Suite").GetString()!;
            foreach (var entry in suite.GetProperty("Modes").EnumerateArray())
            {
                var mode = ParseMode(entry.GetProperty("Mode").GetString()!);
                records.Add(new SuiteRecord(
                    name,
                    mode,
                    entry.GetProperty("Packages").EnumerateObject().ToDictionary(package => package.Name, package => package.Value.GetString()!),
                    suite.GetProperty("FolderCommit").GetString(),
                    Strings(suite.GetProperty("ListTests")),
                    Strings(suite.GetProperty("OneTest")))
                {
                    NoNativeAot = entry.GetProperty("NoNativeAot").GetString(),
                });
                if (entry.GetProperty("OutputBytes") is { ValueKind: JsonValueKind.Object } bytes)
                {
                    sizes.Add(new(name, mode, bytes.GetProperty("Bytes").EnumerateArray().Select(value => value.GetInt64()).ToArray()));
                }

                if (entry.GetProperty("Failure") is { ValueKind: JsonValueKind.Object } failure)
                {
                    failures.Add(new(name, mode, failure.GetProperty("Line").GetInt32(), failure.GetProperty("Check").GetString()!, failure.GetProperty("Output").GetString()!));
                }

                foreach (var measure in entry.GetProperty("Measures").EnumerateArray())
                {
                    var kind = Enum.Parse<Measure>(measure.GetProperty("Measure").GetString()!);
                    if (measure.GetProperty("Stopped").GetBoolean())
                    {
                        stopped.Add(new(name, mode, kind));
                    }

                    measured.AddRange(measure.GetProperty("Runs").EnumerateArray().Select(run => new MeasureRun(
                        name,
                        mode,
                        kind,
                        run.GetProperty("Run").GetInt32(),
                        run.GetProperty("Seconds").EnumerateArray().Select(value => value.GetDouble()).ToArray())));
                }
            }
        }

        return new ComparisonReport(
            new SuiteSize(settings.GetProperty("Tests").GetInt32(), settings.GetProperty("Assemblies").GetInt32()),
            runs,
            measured,
            records,
            sizes,
            stopped,
            root.GetProperty("RuntimeIdentifier").GetString(),
            machines,
            root.GetProperty("Commit").GetString()!,
            DateOnly.ParseExact(root.GetProperty("Date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture))
        {
            Failures = failures,
            Reason = root.GetProperty("Reason").GetString()!,
            Runner = root.GetProperty("Runner").GetString(),
            PinnedSdk = root.GetProperty("PinnedSdk").GetString(),
        };

        static string[] Strings(JsonElement array) => array.EnumerateArray().Select(value => value.GetString()!).ToArray();
    }
}
