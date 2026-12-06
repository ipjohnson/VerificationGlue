using System.Text.Json;
using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The JSON file, <c>--show-failure</c> and the output for a coding agent, from "Where the record goes" in
/// docs/design/failure-record.md. The JSON records of a few tests are compared with
/// Snapshots/Records/&lt;test&gt;.json. Run with <c>VERIFICATIONGLUE_ACCEPT_RECORDS=1</c> to write the fresh
/// records into those files.
/// </summary>
public class FailureFileSpecs
{
    private const string AcceptVariable = "VERIFICATIONGLUE_ACCEPT_RECORDS";

    /// <summary>The display names of the explicit tests in FailureFileTests.cs, which RunnerSpecs counts.</summary>
    internal static readonly string[] Explicit = ["Passes_the_file_limits", "Passes_the_file_byte_limit", "Passes_and_clears_its_record"];

    private static readonly string[] Snapshots =
    [
        "RecordTests.A_check_fails",
        "RecordTests.Fails_each_attempt",
        "RecordStateTests.TrackFully_shows_what_changed",
    ];

    private static readonly Lazy<FileRun> Records = new(
        () =>
        {
            string[] names = [.. Snapshots, "RecordTests.Six_checks_fail", "RecordTests.A_mock_received_many_calls", "FailureFileTests.Passes_the_file_limits", "AttemptTests.Fails_once_then_passes"];
            var run = FileRun.Start(new Dictionary<string, string>(), "--vg-filter", string.Join("|", names.Select(name => "name:Fixture." + name)));
            AppDomain.CurrentDomain.ProcessExit += (_, _) => run.Dispose();
            return run;
        },
        LazyThreadSafetyMode.ExecutionAndPublication);

    [Fact]
    public void Each_JSON_record_matches_its_committed_text()
    {
        var stale = new List<string>();
        foreach (var name in Snapshots)
        {
            var method = name.Substring(name.IndexOf('.') + 1);
            var file = Path.Combine(Fixture.RepositoryRoot, "test", "VerificationGlue.Tests.Specs", "Snapshots", "Records", method + ".json");
            var fresh = Records.Value.Text(method).Replace("\r\n", "\n") + "\n";
            var committed = File.Exists(file) ? File.ReadAllText(file).Replace("\r\n", "\n") : null;
            if (fresh == committed)
            {
                continue;
            }

            if (Environment.GetEnvironmentVariable(AcceptVariable) == "1")
            {
                File.WriteAllText(file, fresh);
                continue;
            }

            stale.Add($"{name} gives:\n{fresh}\nThe committed text is:\n{committed ?? "(no file)"}");
        }

        Assert.True(stale.Count == 0, $"Rerun with {AcceptVariable}=1 to update the committed records.\n\n" + string.Join("\n\n", stale));
    }

    [Fact]
    public void The_file_holds_a_record_for_each_failed_attempt()
    {
        var records = Records.Value.Records("Fails_each_attempt");

        Assert.Equal(2, records.Count);
        Assert.Equal([1, 2], records.Select(record => record.GetProperty("test").GetProperty("attempt").GetInt32()));
        Assert.True(records[0].GetProperty("test").GetProperty("superseded").GetBoolean());
        Assert.False(records[1].GetProperty("test").TryGetProperty("superseded", out _));
        Assert.All(records, record => Assert.Equal("count.Should().Be(2)", record.GetProperty("checks")[0].GetProperty("text").GetString()));
    }

    [Fact]
    public void A_test_that_fails_and_then_passes_keeps_the_record_of_its_failed_attempt()
    {
        var records = Records.Value.Records("Fails_once_then_passes");

        var record = Assert.Single(records);
        Assert.Equal(1, record.GetProperty("test").GetProperty("attempt").GetInt32());
        Assert.True(record.GetProperty("test").GetProperty("superseded").GetBoolean());
    }

    [Fact]
    public void The_file_keeps_what_the_console_cut()
    {
        var checks = Records.Value.Records("Six_checks_fail")[0].GetProperty("checks");
        Assert.Equal(6, checks.GetArrayLength());

        var calls = Records.Value.Records("A_mock_received_many_calls")[0].GetProperty("mocks")[0].GetProperty("members")[0];
        Assert.Equal(6, calls.GetProperty("calls").GetInt32());
        Assert.Equal(6, calls.GetProperty("received").GetArrayLength());
        Assert.Equal("{}", Records.Value.Records("A_mock_received_many_calls")[0].GetProperty("cut").GetRawText());
    }

    [Fact]
    public void Each_section_of_the_file_says_how_much_its_limits_cut()
    {
        var record = Records.Value.Records("Passes_the_file_limits")[0];

        Assert.Equal("""{"tracked":7,"mocks":148,"values":true}""", Compact(record.GetProperty("cut")));

        var tracked = record.GetProperty("tracked");
        Assert.Equal(51, tracked.GetArrayLength());
        Assert.Equal("""{"$cut":7}""", Compact(tracked[50]));
        Assert.EndsWith("xxx... 1,000 more characters", tracked[0].GetProperty("value").GetString());
        Assert.Equal(4_000 + "... 1,000 more characters".Length, tracked[0].GetProperty("value").GetString()!.Length);
        var numbers = tracked[1].GetProperty("value");
        Assert.Equal(101, numbers.GetArrayLength());
        Assert.Equal("""{"$cut":50}""", Compact(numbers[100]));

        var received = record.GetProperty("mocks")[0].GetProperty("members")[0].GetProperty("received");
        Assert.Equal([1, 150], new[] { received[0], received[2] }.Select(call => call.GetProperty("call").GetInt32()));
        Assert.Equal("""{"$cut":148}""", Compact(received[1]));
    }

    [Fact]
    public void A_record_past_the_byte_limit_drops_sections_from_the_end_and_names_them()
    {
        using var run = FileRun.Start(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.FailureFileTests.Passes_the_file_byte_limit");
        var record = run.Records("Passes_the_file_byte_limit")[0];

        Assert.True(System.Text.Encoding.UTF8.GetByteCount(run.Text("Passes_the_file_byte_limit")) < 1_048_576);
        Assert.Equal("""{"mocks":"dropped","params":"dropped","tracked":"dropped"}""", Compact(record.GetProperty("cut")));
        Assert.False(record.TryGetProperty("tracked", out _));
        Assert.False(record.TryGetProperty("params", out _));
        Assert.Equal("rates.Should().BeNull()", record.GetProperty("checks")[0].GetProperty("text").GetString());

        var uid = record.GetProperty("test").GetProperty("uid").GetString()!;
        var shown = Fixture.Run("--show-failure", uid, "--results-directory", run.Directory);
        Assert.Contains("\n  cut       tracked, params, mocks\n", shown.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public void Each_section_of_the_console_record_says_how_much_its_limits_cut()
    {
        var run = TrxReport.RunLogged("--vg-filter", "name:Fixture.FailureFileTests.Passes_the_file_limits");
        var record = run.Results["Passes_the_file_limits"].Message;

        Assert.Contains("  tracked   text (line 24) = \"xxxx", record);
        Assert.Contains("x... 4,800 more characters\"\n", record);
        Assert.Contains("            ... 52 more tracked objects\n", record);
        Assert.Contains("              ... 148 more calls\n", record);
        Assert.Contains("  hint      print the full record: dotnet run --project test/VerificationGlue.Tests.Fixture -- --show-failure ", record);
    }

    [Fact]
    public void Show_failure_prints_the_whole_record_and_runs_no_test()
    {
        var uid = "Fixture.RecordTests.A_mock_received_many_calls(FixtureLedger.Ledger,FixtureLedger.IRates)";
        var shown = Fixture.Run("--show-failure", uid, "--results-directory", Records.Value.Directory);
        var output = shown.Output.Replace("\r\n", "\n");

        Assert.True(shown.ExitCode == 0, shown.Output);
        Assert.Contains("FAILED  A_mock_received_many_calls\n", output);
        Assert.Contains("  mocks     rates  IRates.RateOf  6 calls\n" + string.Concat(Enumerable.Range(1, 6).Select(call => $"              {call}  currency = \"EUR\"  returned 0\n")), output);
        Assert.DoesNotContain("--show-failure", output);
        Assert.DoesNotContain("Test run summary", output);
    }

    [Fact]
    public void Show_failure_prints_each_failed_attempt()
    {
        var uid = Records.Value.Records("Fails_each_attempt")[0].GetProperty("test").GetProperty("uid").GetString()!;
        var shown = Fixture.Run("--show-failure", uid, "--results-directory", Records.Value.Directory);

        var output = shown.Output.Replace("\r\n", "\n");

        Assert.True(shown.ExitCode == 0, shown.Output);
        Assert.Contains("RETRIED Fails_each_attempt  attempt 1 of 2\n", output);
        Assert.Contains("FAILED  Fails_each_attempt  attempt 2 of 2\n", output);
    }

    [Fact]
    public void Show_failure_of_a_test_with_no_record_says_so()
    {
        var shown = Fixture.Run("--show-failure", "Fixture.PassingTests.Passes()", "--results-directory", Records.Value.Directory);

        Assert.Equal(1, shown.ExitCode);
        Assert.Contains("No failure record of Fixture.PassingTests.Passes() is at ", shown.Output);
    }

    [Fact]
    public void A_test_that_passes_deletes_the_record_of_an_earlier_run()
    {
        var directory = Directory.CreateTempSubdirectory("vg-failures-");
        try
        {
            var stale = Path.Combine(directory.FullName, "failures", FolderName("Fixture.FailureFileTests.Passes_and_clears_its_record()") + ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(stale)!);
            File.WriteAllText(stale, "[]");

            var run = Fixture.Run("--vg-filter", "name:Fixture.FailureFileTests.Passes_and_clears_its_record", "--results-directory", directory.FullName);

            Assert.True(run.ExitCode == 0, run.Output);
            Assert.False(File.Exists(stale));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_test_in_its_own_process_gets_the_record_its_child_wrote()
    {
        using var run = FileRun.Start(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.OwnProcessTests.Fails_on_its_first_attempt|name:Fixture.OwnProcessTests.Fails_a_check_in_its_own_process");

        var retried = Assert.Single(run.Records("Fails_on_its_first_attempt"));
        Assert.True(retried.GetProperty("test").GetProperty("superseded").GetBoolean());
        Assert.Equal("context.Attempt.Should().Be(2)", retried.GetProperty("checks")[0].GetProperty("text").GetString());

        var failed = Assert.Single(run.Records("Fails_a_check_in_its_own_process"));
        Assert.Equal("total.Should().Be(3)", failed.GetProperty("checks")[0].GetProperty("text").GetString());
    }

    [Fact]
    public void A_run_for_a_coding_agent_prints_the_failures_a_flaky_line_and_a_summary()
    {
        using var run = FileRun.Start(
            new Dictionary<string, string> { ["VERIFICATIONGLUE_AGENT"] = "1" },
            "--vg-filter",
            "name:Fixture.RecordTests.A_check_fails|name:Fixture.AttemptTests.Fails_once_then_passes|name:Fixture.PassingTests.Passes");
        var output = run.Result.Output.Replace("\r\n", "\n");

        Assert.Equal(2, run.Result.ExitCode);
        Assert.Contains("FAILED  A_check_fails\n", output);
        Assert.Contains("FLAKY   Fails_once_then_passes  passed on attempt 2 of 3\n", output);
        Assert.Contains("SUMMARY 3 tests: 1 failed, 1 flaky, 1 passed, 0 skipped\n", output);
        Assert.Single(Regex.Matches(output, "FAILED  "));
        Assert.DoesNotContain("RETRIED", output);
        Assert.DoesNotContain("console of attempt", output);
        Assert.DoesNotContain("at VerificationGlue.", output);
        Assert.Single(run.Records("Fails_once_then_passes"));
    }

    [Fact]
    public void An_agent_variable_turns_on_the_output_for_a_coding_agent_and_VERIFICATIONGLUE_AGENT_overrides_it()
    {
        string[] arguments = ["--vg-filter", "name:Fixture.AttemptTests.Fails_once_then_passes"];

        var detected = Fixture.Run(new Dictionary<string, string> { ["VERIFICATIONGLUE_AGENT"] = "", ["CLAUDECODE"] = "1" }, arguments);
        var overridden = Fixture.Run(new Dictionary<string, string> { ["VERIFICATIONGLUE_AGENT"] = "0", ["CLAUDECODE"] = "1" }, arguments);

        Assert.Contains("FLAKY   Fails_once_then_passes  passed on attempt 2 of 3", detected.Output);
        Assert.DoesNotContain("RETRIED", detected.Output);
        Assert.DoesNotContain("FLAKY", overridden.Output);
        Assert.Contains("RETRIED Fails_once_then_passes  attempt 1 of 3", overridden.Output);
    }

    private static string Compact(JsonElement element) => JsonSerializer.Serialize(element);

    /// <summary>The folder name rule of <c>TestFiles.FolderName</c> for a short test ID.</summary>
    private static string FolderName(string uid) => Regex.Replace(uid, "[^A-Za-z0-9._-]", "_");

    /// <summary>A fixture run in a results directory of its own, and the JSON records it wrote, by test name.</summary>
    private sealed class FileRun : IDisposable
    {
        private readonly Dictionary<string, (string Text, List<JsonElement> Records)> _files = new(StringComparer.Ordinal);

        private FileRun(string directory, ProcessResult result)
        {
            Directory = directory;
            Result = result;
            var failures = Path.Combine(directory, "failures");
            foreach (var file in System.IO.Directory.Exists(failures) ? System.IO.Directory.GetFiles(failures, "*.json") : [])
            {
                var text = File.ReadAllText(file);
                var records = JsonDocument.Parse(text).RootElement.EnumerateArray().ToList();
                _files[records[0].GetProperty("test").GetProperty("name").GetString()!] = (text.TrimEnd('\n', '\r'), records);
            }
        }

        public string Directory { get; }

        public ProcessResult Result { get; }

        public static FileRun Start(IReadOnlyDictionary<string, string> environment, params string[] arguments)
        {
            var directory = System.IO.Directory.CreateTempSubdirectory("vg-failures-").FullName;
            return new FileRun(directory, Fixture.Run(environment, [.. arguments, "--results-directory", directory]));
        }

        public List<JsonElement> Records(string name) =>
            _files.TryGetValue(name, out var file) ? file.Records : throw new InvalidOperationException($"No JSON record of {name}. The run gave:\n{Result.Output}");

        public string Text(string name) =>
            _files.TryGetValue(name, out var file) ? file.Text : throw new InvalidOperationException($"No JSON record of {name}. The run gave:\n{Result.Output}");

        public void Dispose() => System.IO.Directory.Delete(Directory, recursive: true);
    }
}
