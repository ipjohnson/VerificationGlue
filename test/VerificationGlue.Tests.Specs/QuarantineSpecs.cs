namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The quarantine list of part 5 of docs/design/empty-and-flaky-tests.md, run on the fixture: a test on the list runs,
/// and when it fails it is published as skipped with its reason, so the run passes.
/// </summary>
public class QuarantineSpecs
{
    internal static readonly string[] Explicit =
    [
        "Fails_each_row(row: \"first\")",
        "Fails_each_row(row: \"second\")",
    ];

    private const string FailsEachAttemptTest = "Fixture.AttemptTests.Fails_each_attempt(VerificationGlue.Tests.TestContext)";
    private const string FailsOnceTest = "Fixture.AttemptTests.Fails_once_then_passes(Fixture.OrderService,VerificationGlue.Tests.TestContext)";
    private const string PassesEachRepeatTest = "Fixture.AttemptTests.Passes_each_repeat(VerificationGlue.Tests.TestContext)";
    private const string RowMethod = "Fixture.QuarantineTests.Fails_each_row(System.String)";
    private const string FirstRowTest = RowMethod + "#row(System.String:\"first\")";
    private const string SecondRowTest = RowMethod + "#row(System.String:\"second\")";

    private const string List = """
        # Fails on purpose, so the specs can watch it.
        # ipjohnson/VerificationGlue#362
        Fixture.AttemptTests.Fails_each_attempt
        Fixture.AttemptTests.Passes_each_*

        Fixture.AttemptTests.Fails_once_then_passes(Fixture.OrderService,VerificationGlue.Tests.TestContext)
        """;

    [Fact]
    public void A_quarantined_test_that_fails_is_skipped_with_its_reason_and_the_run_exits_with_0()
    {
        using var list = new TemporaryList(List);

        var run = TrxReport.RunLogged("--filter-uid", FailsEachAttemptTest, PassesEachRepeatTest, "--vg-quarantine", list.Path);

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        var failed = run.Results["Fails_each_attempt"];
        Assert.Equal("NotExecuted", failed.Outcome);
        Assert.Equal(
            "Quarantined by quarantine.txt line 3: Fails on purpose, so the specs can watch it. ipjohnson/VerificationGlue#362. " +
            "It failed: InvalidOperationException: Attempt 2 failed.",
            failed.Message);
        Assert.StartsWith("Failed on each of 2 attempts.", failed.Output);
        Assert.Equal("Passed", run.Results["Passes_each_repeat"].Outcome);
        Assert.Equal(2, run.Log.Count(line => line.StartsWith("Fails_each_attempt attempt", StringComparison.Ordinal)));
        Assert.Contains("AttemptTests.Fails_each_attempt failed and is quarantined by quarantine.txt line 3, so it does not fail the run.", run.Result.Output);
    }

    [Fact]
    public void A_quarantined_test_that_fails_keeps_its_failure_file()
    {
        using var list = new TemporaryList(List);
        var directory = Directory.CreateTempSubdirectory("vg-quarantine-");
        try
        {
            var result = Fixture.Run("--filter-uid", FailsEachAttemptTest, "--vg-quarantine", list.Path, "--results-directory", directory.FullName);

            Assert.True(result.ExitCode == 0, result.Output);
            Assert.Single(Directory.GetFiles(Path.Combine(directory.FullName, "failures"), "*.json"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Fail_on_flaky_does_not_fail_a_quarantined_test()
    {
        using var list = new TemporaryList(List);

        var run = TrxReport.RunLogged("--filter-uid", FailsOnceTest, "--vg-fail-on-flaky", "--vg-quarantine", list.Path);

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        var result = run.Results["Fails_once_then_passes"];
        Assert.Equal("Passed", result.Outcome);
        Assert.StartsWith("Passed on attempt 2 of 3.", result.Output);
    }

    [Fact]
    public void The_id_of_a_row_quarantines_that_row_and_the_method_name_quarantines_each_row()
    {
        using var byRow = new TemporaryList(FirstRowTest);
        using var byMethod = new TemporaryList("Fixture.QuarantineTests.Fails_each_?ow");

        var row = TrxReport.RunLogged("--filter-uid", FirstRowTest, SecondRowTest, "--vg-quarantine", byRow.Path);
        var method = TrxReport.RunLogged("--filter-uid", FirstRowTest, SecondRowTest, "--vg-quarantine", byMethod.Path);

        Assert.True(row.Result.ExitCode == 2, row.Result.Output);
        Assert.Equal("NotExecuted", row.Results[Explicit[0]].Outcome);
        Assert.StartsWith("Quarantined by quarantine.txt line 1. It failed: VerifyException: ", row.Results[Explicit[0]].Message);
        Assert.Equal("Failed", row.Results[Explicit[1]].Outcome);
        Assert.True(method.Result.ExitCode == 0, method.Result.Output);
        Assert.All(Explicit, name => Assert.Equal("NotExecuted", method.Results[name].Outcome));
    }

    [Fact]
    public void A_run_for_a_coding_agent_prints_a_quarantined_line_and_counts_it_in_the_summary()
    {
        using var list = new TemporaryList(List);

        var result = Fixture.Run(
            new Dictionary<string, string> { ["VERIFICATIONGLUE_AGENT"] = "1" },
            "--filter-uid", FailsEachAttemptTest, PassesEachRepeatTest, "--vg-quarantine", list.Path);
        var output = result.Output.Replace("\r\n", "\n");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("QUARANTINED Fails_each_attempt  failed and is on the quarantine list\n", output);
        Assert.Contains("SUMMARY 2 tests: 0 failed, 0 flaky, 1 passed, 0 skipped, 1 quarantined\n", output);
        Assert.DoesNotContain("FAILED", output);
    }

    [Fact]
    public void A_quarantine_list_that_does_not_exist_fails_the_run_with_exit_code_5_before_any_test_runs()
    {
        var missing = Path.Combine(Path.GetTempPath(), "vg-missing-" + Guid.NewGuid().ToString("N") + ".txt");

        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", PassesEachRepeatTest, "--vg-quarantine", missing);

        Assert.True(result.ExitCode == 5, result.Output);
        Assert.Contains($"--vg-quarantine names {missing}, and no file is there.", result.Output);
        Assert.Empty(log);
    }

    [Fact]
    public void A_quarantined_test_that_passed_its_last_20_runs_is_named_at_the_end_of_the_run()
    {
        using var list = new TemporaryList(List);
        var directory = Directory.CreateTempSubdirectory("vg-quarantine-");
        try
        {
            var file = HistorySpecs.FileIn(directory.FullName);
            File.WriteAllText(file, HistorySpecs.History(19, (PassesEachRepeatTest, new string('.', 19)), (FailsEachAttemptTest, new string('.', 19))));

            var result = Fixture.Run("--filter-uid", FailsEachAttemptTest, PassesEachRepeatTest, "--vg-quarantine", list.Path, "--vg-history", directory.FullName);

            Assert.True(result.ExitCode == 0, result.Output);
            Assert.Contains("AttemptTests.Passes_each_repeat passed in each of its last 20 runs and is quarantined by quarantine.txt line 4. Take it off the list.", result.Output);
            Assert.DoesNotContain("Fails_each_attempt passed in each", result.Output);
            Assert.Contains("AttemptTests.Fails_each_attempt failed and is quarantined by quarantine.txt line 3", result.Output);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>A quarantine list called <c>quarantine.txt</c> in a new temporary directory.</summary>
    private sealed class TemporaryList : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("vg-quarantine-list-");

        public TemporaryList(string text)
        {
            Path = System.IO.Path.Combine(_directory.FullName, "quarantine.txt");
            File.WriteAllText(Path, text);
        }

        public string Path { get; }

        public void Dispose() => _directory.Delete(recursive: true);
    }
}
