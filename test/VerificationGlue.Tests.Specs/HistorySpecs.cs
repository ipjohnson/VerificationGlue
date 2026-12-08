using System.Globalization;
using System.Text;
using System.Text.Json;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The history file of part 5 of docs/design/empty-and-flaky-tests.md, run on the fixture: <c>--vg-history</c> adds
/// each run to <c>&lt;directory&gt;/VerificationGlue.Tests.Fixture.&lt;framework&gt;.json</c>.
/// </summary>
public class HistorySpecs
{
    private const string FailsEachAttemptTest = "Fixture.AttemptTests.Fails_each_attempt(VerificationGlue.Tests.TestContext)";
    private const string FailsOnceTest = "Fixture.AttemptTests.Fails_once_then_passes(Fixture.OrderService,VerificationGlue.Tests.TestContext)";
    private const string PassesEachRepeatTest = "Fixture.AttemptTests.Passes_each_repeat(VerificationGlue.Tests.TestContext)";
    private const string RetriedTest = "Fixture.RetryTests.Passes_on_the_second_attempt(Fixture.Database)";

    private static readonly Dictionary<string, string> Commit = new() { ["GITHUB_SHA"] = "0718862" };

    [Fact]
    public void Two_runs_add_a_character_for_each_test_and_the_second_gives_the_flaky_rate()
    {
        using var directory = new TemporaryDirectory();

        var first = Fixture.Run(Commit, "--filter-uid", FailsOnceTest, PassesEachRepeatTest, FailsEachAttemptTest, "--vg-history", directory.Path);
        var second = Fixture.Run(
            new Dictionary<string, string>(Commit) { ["VERIFICATIONGLUE_AGENT"] = "1" },
            "--filter-uid", FailsOnceTest, PassesEachRepeatTest, FailsEachAttemptTest, "--vg-history", directory.Path);

        Assert.True(first.ExitCode == 2, first.Output);
        Assert.True(second.ExitCode == 2, second.Output);
        Assert.Contains("FLAKY   Fails_once_then_passes  passed on attempt 2 of 3, flaky in 2 of 2 runs\n", second.Output.Replace("\r\n", "\n"));
        var text = File.ReadAllText(FileIn(directory.Path));
        using var history = JsonDocument.Parse(text);
        var root = history.RootElement;
        Assert.Equal(1, root.GetProperty("format").GetInt32());
        Assert.Equal("VerificationGlue.Tests.Fixture", root.GetProperty("assembly").GetString());
        Assert.Equal(Fixture.TargetFramework, root.GetProperty("framework").GetString());
        Assert.All(root.GetProperty("runs").EnumerateArray(), run =>
        {
            Assert.Equal("0718862", run.GetProperty("commit").GetString());
            Assert.Equal("filter", run.GetProperty("selected").GetString());
            Assert.False(run.TryGetProperty("processes", out _));
        });
        Assert.Equal(2, root.GetProperty("runs").GetArrayLength());
        Assert.Equal(
            [(FailsEachAttemptTest, "FF"), (FailsOnceTest, "ff"), (PassesEachRepeatTest, "..")],
            root.GetProperty("tests").EnumerateObject().Select(test => (test.Name, test.Value.GetProperty("results").GetString())));
        Assert.Equal(1, root.GetProperty("tests").GetProperty(FailsOnceTest).GetProperty("checks").GetInt32());
        Assert.Equal(0, root.GetProperty("tests").GetProperty(PassesEachRepeatTest).GetProperty("checks").GetInt32());
        Assert.Contains($"\n    \"{FailsOnceTest}\": {{ \"results\": \"ff\", \"checks\": 1, \"ms\": ", text);
    }

    [Fact]
    public void A_test_that_a_filtered_run_left_out_gets_a_dash_and_a_run_without_a_commit_has_none()
    {
        using var directory = new TemporaryDirectory();
        var noCommit = new Dictionary<string, string> { ["GITHUB_SHA"] = "", ["BUILD_SOURCEVERSION"] = "", ["CI_COMMIT_SHA"] = "" };

        var first = Fixture.Run(noCommit, "--filter-uid", PassesEachRepeatTest, FailsEachAttemptTest, "--vg-history", directory.Path);
        var second = Fixture.Run(noCommit, "--filter-uid", PassesEachRepeatTest, "--vg-history", directory.Path);

        Assert.True(first.ExitCode == 2, first.Output);
        Assert.True(second.ExitCode == 0, second.Output);
        using var history = JsonDocument.Parse(File.ReadAllText(FileIn(directory.Path)));
        Assert.All(history.RootElement.GetProperty("runs").EnumerateArray(), run => Assert.False(run.TryGetProperty("commit", out _)));
        Assert.Equal("F-", Results(history, FailsEachAttemptTest));
        Assert.Equal("..", Results(history, PassesEachRepeatTest));
    }

    [Fact]
    public void A_later_process_of_the_retry_extension_turns_the_failure_of_its_run_into_flaky()
    {
        using var directory = new TemporaryDirectory();

        var (result, _) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_RETRY"] = "1" },
            "--filter-uid", RetriedTest, "--retry-failed-tests", "2", "--vg-history", directory.Path);

        Assert.True(result.ExitCode == 0, result.Output);
        using var history = JsonDocument.Parse(File.ReadAllText(FileIn(directory.Path)));
        var run = Assert.Single(history.RootElement.GetProperty("runs").EnumerateArray());
        Assert.Equal(2, run.GetProperty("processes").GetInt32());
        Assert.Equal("f", Results(history, RetriedTest));
    }

    [Fact]
    public void The_101st_run_drops_the_oldest_run_and_each_test_that_ran_only_in_it()
    {
        using var directory = new TemporaryDirectory();
        var file = FileIn(directory.Path);
        File.WriteAllText(file, History(100, (PassesEachRepeatTest, "F" + new string('.', 99)), ("Fixture.Gone.Ran_only_in_the_first_run()", "s" + new string('-', 99))));

        var result = Fixture.Run("--filter-uid", PassesEachRepeatTest, "--vg-history", directory.Path);

        Assert.True(result.ExitCode == 0, result.Output);
        using var history = JsonDocument.Parse(File.ReadAllText(file));
        var runs = history.RootElement.GetProperty("runs").EnumerateArray().ToArray();
        Assert.Equal(100, runs.Length);
        Assert.Equal(Start(1), runs[0].GetProperty("start").GetString());
        Assert.Equal(new string('.', 100), Results(history, PassesEachRepeatTest));
        Assert.Equal([PassesEachRepeatTest], history.RootElement.GetProperty("tests").EnumerateObject().Select(test => test.Name));
    }

    [Fact]
    public void A_file_that_does_not_parse_gets_a_warning_and_stays_as_it_is()
    {
        using var directory = new TemporaryDirectory();
        var file = FileIn(directory.Path);
        File.WriteAllText(file, "{ not json");

        var result = Fixture.Run("--filter-uid", PassesEachRepeatTest, "--vg-history", directory.Path);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains($"The test history was not written to {file}, because the file does not parse: ", result.Output);
        Assert.Equal("{ not json", File.ReadAllText(file));
    }

    [Fact]
    public void A_held_lock_gets_a_warning_after_10_seconds_and_the_file_is_not_written()
    {
        using var directory = new TemporaryDirectory();
        var file = FileIn(directory.Path);

        ProcessResult result;
        using (new FileStream(file + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            result = Fixture.Run("--filter-uid", PassesEachRepeatTest, "--vg-history", directory.Path);
        }

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains($"The test history was not written to {file}: another run held {file}.lock for 10 seconds.", result.Output);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void Discovery_writes_no_history()
    {
        using var directory = new TemporaryDirectory();

        var result = Fixture.Run("--list-tests", "--vg-history", directory.Path);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.False(File.Exists(FileIn(directory.Path)));
    }

    /// <summary>The history file of the fixture in <paramref name="directory"/>.</summary>
    internal static string FileIn(string directory) =>
        Path.Combine(directory, "VerificationGlue.Tests.Fixture." + Fixture.TargetFramework + ".json");

    /// <summary>A history file of the fixture with <paramref name="runs"/> runs, a minute apart, and <paramref name="tests"/>.</summary>
    internal static string History(int runs, params (string Uid, string Results)[] tests)
    {
        var text = new StringBuilder();
        text.Append("{\n  \"format\": 1,\n  \"assembly\": \"VerificationGlue.Tests.Fixture\",\n  \"framework\": \"").Append(Fixture.TargetFramework).Append("\",\n  \"runs\": [\n");
        text.AppendJoin(",\n", Enumerable.Range(0, runs).Select(index => "    { \"start\": \"" + Start(index) + "\", \"selected\": \"all\" }"));
        text.Append("\n  ],\n  \"tests\": {\n");
        text.AppendJoin(",\n", tests.Select(test => "    " + JsonSerializer.Serialize(test.Uid) + ": { \"results\": \"" + test.Results + "\", \"checks\": 0, \"ms\": 1 }"));
        return text.Append("\n  }\n}\n").ToString();
    }

    private static string Start(int index) =>
        new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(index).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    private static string? Results(JsonDocument history, string uid) =>
        history.RootElement.GetProperty("tests").GetProperty(uid).GetProperty("results").GetString();

    private sealed class TemporaryDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("vg-history-");

        public string Path => _directory.FullName;

        public void Dispose() => _directory.Delete(recursive: true);
    }
}
