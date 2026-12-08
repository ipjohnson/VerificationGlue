using System.Text.Json;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Part 5 of docs/design/empty-and-flaky-tests.md, run on the fixture: a test that fails and then passes is reported
/// as flaky, by a <c>[Retry]</c> attempt in its process or by a later process of the MTP Retry extension, and
/// <c>--vg-fail-on-flaky</c> fails it. LifecycleSpecs pins the TRX output of a flaky test without the option.
/// </summary>
public class FlakySpecs
{
    private const string FailsOnceTest = "Fixture.AttemptTests.Fails_once_then_passes(Fixture.OrderService,VerificationGlue.Tests.TestContext)";
    private const string PassesEachRepeatTest = "Fixture.AttemptTests.Passes_each_repeat(VerificationGlue.Tests.TestContext)";
    private const string RetriedTest = "Fixture.RetryTests.Passes_on_the_second_attempt(Fixture.Database)";
    private const string FailOnFlakyMessage = " --vg-fail-on-flaky fails a test that passed only after a failed attempt.";

    private static readonly Dictionary<string, string> FailsInProcessOne = new() { ["VG_FIXTURE_RETRY"] = "1" };

    [Fact]
    public void Fail_on_flaky_fails_a_test_that_passed_on_a_retry_attempt_with_the_record_of_the_failed_attempt()
    {
        var run = TrxReport.RunLogged("--vg-max-parallel", "1", "--filter-uid", FailsOnceTest, PassesEachRepeatTest, "--vg-fail-on-flaky");

        Assert.True(run.Result.ExitCode == 2, run.Result.Output);
        var result = run.Results["Fails_once_then_passes"];
        Assert.Equal("Failed", result.Outcome);
        Assert.StartsWith(
            "Passed on attempt 2 of 3." + FailOnFlakyMessage + "\n\nRETRIED Fails_once_then_passes  attempt 1 of 3\n  check     attempts.Should().BeGreaterThan(1)\n",
            result.Message.Replace("\r\n", "\n"));
        Assert.Contains("at Fixture.AttemptTests.Fails_once_then_passes(", result.StackTrace);
        Assert.StartsWith("Passed on attempt 2 of 3.\n\nAttempt 1 failed:\n", result.Output);
        Assert.Equal("Passed", run.Results["Passes_each_repeat"].Outcome);
        Assert.Equal(1, run.Counters["failed"]);
        Assert.Contains("Passed on attempt 2 of 3." + FailOnFlakyMessage, run.Result.Output);
        Assert.Contains("--->  VerificationGlue.VerifyException: check     attempts.Should().BeGreaterThan(1)", run.Result.Output);
    }

    [Fact]
    public void The_failure_file_of_a_test_that_fail_on_flaky_failed_holds_only_its_failed_attempt()
    {
        var directory = Directory.CreateTempSubdirectory("vg-flaky-");
        try
        {
            var result = Fixture.Run("--filter-uid", FailsOnceTest, "--vg-fail-on-flaky", "--results-directory", directory.FullName);

            Assert.True(result.ExitCode == 2, result.Output);
            var file = Assert.Single(Directory.GetFiles(Path.Combine(directory.FullName, "failures"), "*.json"));
            using var records = JsonDocument.Parse(File.ReadAllText(file));
            var record = Assert.Single(records.RootElement.EnumerateArray());
            Assert.Equal(1, record.GetProperty("test").GetProperty("attempt").GetInt32());
            Assert.True(record.GetProperty("test").GetProperty("superseded").GetBoolean());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_test_that_passes_in_a_later_process_of_the_retry_extension_starts_its_output_with_that_process()
    {
        var run = TrxReport.RunLogged(FailsInProcessOne, "--filter-uid", RetriedTest, "--retry-failed-tests", "2");

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        var result = run.Results["Passes_on_the_second_attempt"];
        Assert.Equal("Passed", result.Outcome);
        Assert.StartsWith("Passed when --retry-failed-tests ran it again, in process 2.\n", result.Output);
        Assert.Contains("Passes_on_the_second_attempt (failed -> passed)", run.Result.Output);
    }

    [Fact]
    public void Fail_on_flaky_fails_a_test_that_passed_in_a_later_process_of_the_retry_extension()
    {
        var (result, log) = Fixture.RunLogged(FailsInProcessOne, "--filter-uid", RetriedTest, "--retry-failed-tests", "1", "--vg-fail-on-flaky");

        Assert.True(result.ExitCode == 2, result.Output);
        Assert.Contains("Passed when --retry-failed-tests ran it again, in process 2." + FailOnFlakyMessage, result.Output);
        Assert.Contains("Retry summary: Failed! after 2/2 attempts", result.Output);
        Assert.Equal(2, log.Count(line => line.StartsWith("retry attempt", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_run_for_a_coding_agent_prints_a_flaky_line_for_a_later_process_of_the_retry_extension()
    {
        var (result, _) = Fixture.RunLogged(
            new Dictionary<string, string>(FailsInProcessOne) { ["VERIFICATIONGLUE_AGENT"] = "1" },
            "--filter-uid", RetriedTest, "--retry-failed-tests", "2");
        var output = result.Output.Replace("\r\n", "\n");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("FLAKY   Passes_on_the_second_attempt  passed when --retry-failed-tests ran it again, in process 2\n", output);
        Assert.Contains("SUMMARY 1 test: 0 failed, 1 flaky, 0 passed, 0 skipped\n", output);
    }

    [Fact]
    public void A_run_for_a_coding_agent_counts_a_test_that_fail_on_flaky_failed_as_failed()
    {
        var result = Fixture.Run(
            new Dictionary<string, string> { ["VERIFICATIONGLUE_AGENT"] = "1" },
            "--filter-uid", FailsOnceTest, "--vg-fail-on-flaky");
        var output = result.Output.Replace("\r\n", "\n");

        Assert.True(result.ExitCode == 2, result.Output);
        Assert.DoesNotContain("FLAKY", output);
        Assert.Contains("Passed on attempt 2 of 3." + FailOnFlakyMessage + "\n", output);
        Assert.Contains("SUMMARY 1 test: 1 failed, 0 flaky, 0 passed, 0 skipped\n", output);
    }

    /// <summary>
    /// ipjohnson/VerificationGlue#362. The SDK of global.json counts the superseded attempt as a failed test and
    /// exits with 0, and drops the runner's warning. With <c>--vg-fail-on-flaky</c> the test fails under <c>dotnet test</c> too.
    /// </summary>
    [Fact]
    public void Dotnet_test_counts_a_superseded_attempt_as_failed_and_exits_with_the_code_of_the_test_app()
    {
        var directory = Directory.CreateTempSubdirectory("vg-flaky-");
        try
        {
            string[] arguments = ["test", "--project", Fixture.ProjectPath, "-c", Fixture.Configuration, "--no-build", "--results-directory", directory.FullName, "--filter-uid", FailsOnceTest];

            var flaky = Fixture.Dotnet(Fixture.RepositoryRoot, arguments);
            var failed = Fixture.Dotnet(Fixture.RepositoryRoot, [.. arguments, "--vg-fail-on-flaky"]);

            Assert.True(flaky.ExitCode == 0, flaky.Output);
            Assert.Contains("Test run summary: Failed!", flaky.Output);
            Assert.True(failed.ExitCode != 0, failed.Output);
            Assert.Contains("Passed on attempt 2 of 3." + FailOnFlakyMessage, failed.Output);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
