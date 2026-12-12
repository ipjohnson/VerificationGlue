namespace VerificationGlue.Tests.Specs;

/// <summary>The Phase 2 lifecycle acceptance cases from docs/design/tests.md.</summary>
public class LifecycleSpecs
{
    private const string CancelledTest = "Fixture.CancelledSetupTests.Is_cancelled_while_its_container_is_created(Fixture.OrderService)";
    private const string SetupTest = "Fixture.AsyncSetupTests.Runs_after_its_async_setup(Fixture.OrderService)";
    private const string FailedSetupTest = "Fixture.FailingSetupTests.Fails_in_its_async_setup(Fixture.OrderService)";
    private const string RetriedTest ="Fixture.RetryTests.Passes_on_the_second_attempt(Fixture.Database)";

    private static readonly Lazy<Dictionary<string, TrxResult>> Results = new(TrxReport.Run);

    private const string CleanupTest = "Fixture.TimeLimitCleanupTests.Fails_at_its_limit_and_cleans_up(Fixture.OrderService,System.Threading.CancellationToken)";
    private const string HangingCleanupTest = "Fixture.TimeLimitHangingCleanupTests.Hangs_in_its_cleanup(Fixture.OrderService,System.Threading.CancellationToken)";

    /// <summary>The explicit tests of the fixture with a time limit, run one at a time in one process.</summary>
    private static readonly Lazy<TrxRun> TimeLimits = new(() => TrxReport.RunLogged(
        "--vg-max-parallel", "1",
        "--filter-uid",
        "Fixture.TimeLimitTests.Is_cancelled_at_its_limit(VerificationGlue.Tests.TestContext,System.Threading.CancellationToken)",
        "Fixture.TimeLimitTests.Blocks_past_its_limit()",
        "Fixture.TimeLimitTests.Never_stops()",
        "Fixture.TimeLimitTests.Finishes_within_its_limit()",
        "Fixture.TimeLimitTests.Runs_after_the_others_time_out()",
        "Fixture.TimeLimitClassTests.Uses_the_class_limit(System.Threading.CancellationToken)",
        "Fixture.TimeLimitClassTests.Turns_off_the_class_limit(VerificationGlue.Tests.TestContext)",
        CleanupTest,
        HangingCleanupTest,
        SetupTimeoutTest));

    private const string SetupTimeoutTest = "Fixture.TimeLimitSetupTests.Times_out_in_its_setup(Fixture.OrderService)";

    [Fact]
    public void A_timeout_during_setup_ends_setup_and_disposes_what_setup_created()
    {
        var run = TimeLimits.Value;

        LifecycleLog.AssertInOrder(
            run.Log,
            "Class scope created: Fixture.TimeLimitSetupTests",
            "Test scope created: " + SetupTimeoutTest,
            "container build waits",
            "Test scope disposing: " + SetupTimeoutTest,
            "Class scope disposing: Fixture.TimeLimitSetupTests");
        Assert.DoesNotContain("Times_out_in_its_setup ran", run.Log);
        var result = run.Results["Times_out_in_its_setup"];
        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitSetupTests.Times_out_in_its_setup.", result.Thrown);
    }

    [Fact]
    public void An_async_test_past_its_limit_fails_with_the_limit_its_token_is_cancelled_and_the_next_test_runs()
    {
        var run = TimeLimits.Value;

        Assert.True(run.Result.ExitCode == 2, run.Result.Output);
        var result = run.Results["Is_cancelled_at_its_limit"];
        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitTests.Is_cancelled_at_its_limit.", result.Thrown);
        Assert.True(result.Duration < TimeSpan.FromSeconds(2), result.Duration.ToString());
        LifecycleLog.AssertInOrder(run.Log, "limit 300 ms, same token True", "token cancelled");
        Assert.Contains("next test ran", run.Log);
        Assert.Equal("Passed", run.Results["Runs_after_the_others_time_out"].Outcome);
        Assert.Equal("Passed", run.Results["Finishes_within_its_limit"].Outcome);
        Assert.Contains("finished within its limit", run.Log);
    }

    [Fact]
    public void A_timed_out_test_is_counted_as_a_timeout_in_the_trx_file()
    {
        var run = TimeLimits.Value;

        Assert.Equal(10, run.Counters["total"]);
        Assert.Equal(7, run.Counters["timeout"]);
        Assert.Equal(3, run.Counters["executed"]);
        Assert.Equal(0, run.Counters["failed"]);
    }

    [Fact]
    public void A_blocking_test_past_its_limit_is_left_running_and_its_later_failure_goes_to_the_output()
    {
        var run = TimeLimits.Value;

        var result = run.Results["Blocks_past_its_limit"];
        Assert.Equal("Failed", result.Outcome);
        Assert.StartsWith("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitTests.Blocks_past_its_limit.", result.Thrown);
        Assert.Contains("Its code did not stop within 2 s of the limit, so it is still running.", result.Message);
        Assert.Contains("blocked test woke", run.Log);
        Assert.Contains(
            "Fixture.TimeLimitTests.Blocks_past_its_limit() failed after its result was published, in code that ran past its time limit.",
            run.Result.Output);
        Assert.Contains("The blocked test threw after its result was published.", run.Result.Output);
        Assert.Contains("Its code did not stop within 2 s of the limit", run.Results["Never_stops"].Message);
        var stillRunning = run.Result.Output.Replace("\r\n", "\n");
        Assert.Contains("The code of these tests ran past their time limit and is still running. It ends with the process:\n", stillRunning);
        Assert.Contains("\n  Fixture.TimeLimitTests.Never_stops()\n", stillRunning);
        Assert.DoesNotContain("\n  Fixture.TimeLimitTests.Blocks_past_its_limit()\n", stillRunning);
    }

    [Fact]
    public void Each_cleanup_step_runs_after_a_timeout_and_every_failure_follows_the_timeout()
    {
        var run = TimeLimits.Value;

        LifecycleLog.AssertInOrder(
            run.Log,
            "Test scope created: " + CleanupTest,
            "container built: " + CleanupTest,
            "middleware entered",
            "cleanup test waits",
            "test class disposed",
            "middleware saw TestTimeLimitException",
            "middleware left",
            "Test scope disposing: " + CleanupTest,
            "container disposed: " + CleanupTest);

        var result = run.Results["Fails_at_its_limit_and_cleans_up"];
        Assert.Equal("Failed", result.Outcome);
        // The record puts the failed check first, then each other failure in the order it happened.
        var positions = new[]
        {
            "  check     CheckEquivalent(total is not equivalent to 3)",
            "  error     VerificationGlue.Tests.TestTimeLimitException: The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitCleanupTests.Fails_at_its_limit_and_cleans_up.",
            "InvalidOperationException: The test instance failed to dispose.",
            "InvalidOperationException: The middleware failed on leaving.",
            "InvalidOperationException: The listener failed on disposing.",
            "InvalidOperationException: The container failed to dispose.",
        }.Select(text => result.Message.IndexOf(text, StringComparison.Ordinal)).ToArray();

        Assert.StartsWith("FAILED  Fails_at_its_limit_and_cleans_up\n", result.Message);
        Assert.True(positions.All(position => position >= 0), result.Message);
        Assert.Equal(positions.Order().ToArray(), positions);
        Assert.DoesNotContain("TaskCanceledException", result.Message);
    }

    [Fact]
    public void A_cleanup_step_that_hangs_after_a_timeout_is_left_running_and_the_next_step_runs()
    {
        var run = TimeLimits.Value;

        LifecycleLog.AssertInOrder(
            run.Log,
            "test class disposal hangs",
            "Test scope disposing: " + HangingCleanupTest,
            "container disposed: " + HangingCleanupTest,
            "Class scope disposing: Fixture.TimeLimitHangingCleanupTests");
        var result = run.Results["Hangs_in_its_cleanup"];
        Assert.Equal("Failed", result.Outcome);
        Assert.StartsWith("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitHangingCleanupTests.Hangs_in_its_cleanup.", result.Thrown);
        Assert.Contains(
            "TestCleanupTimeoutException: Disposing the test class instance did not finish within 2000 ms after the test's time limit, so it is still running. The runner went on with the next cleanup step.",
            result.Message);
        Assert.Contains("\n  " + HangingCleanupTest + "\n", run.Result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public void The_narrowest_time_limit_applies_and_the_message_names_where_it_is()
    {
        var run = TimeLimits.Value;

        Assert.Equal(
            "The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitClassTests.",
            run.Results["Uses_the_class_limit"].Thrown);
        Assert.Equal("Passed", run.Results["Turns_off_the_class_limit"].Outcome);
        Assert.Contains("no limit True", run.Log);
    }

    [Fact]
    public void Container_owned_and_runner_owned_instances_are_disposed_exactly_once()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>());

        Assert.True(result.ExitCode == 2, result.Output);
        Assert.Single(log, "runner-owned instance disposed");
        Assert.Single(log, "container-owned instance disposed");
        LifecycleLog.AssertInOrder(
            log,
            "runner-owned instance disposed",
            "container disposed: Fixture.RunnerOwnedTests.Constructor_gets_the_mock_and_the_service(Fixture.IClock)");
        LifecycleLog.AssertInOrder(
            log,
            "container-owned instance disposed",
            "container disposed: Fixture.ContainerOwnedTests.Is_created_by_the_container()");
    }

    [Fact]
    public void Cancellation_during_setup_disposes_what_setup_acquired()
    {
        var (result, log) = Fixture.RunLoggedAndCancel(
            new Dictionary<string, string> { ["VG_FIXTURE_HANG"] = "1", ["VG_FIXTURE_FIXTURES"] = "1" },
            "child container waits",
            "--filter-uid", CancelledTest);

        Assert.True(result.ExitCode == 3, result.Output);
        Assert.Equal(
            [
                "assembly server started",
                "Class scope created: Fixture.CancelledSetupTests",
                "Test scope created: " + CancelledTest,
                "container built: Fixture.CancelledSetupTests",
                "child container waits",
                "Test scope disposing: " + CancelledTest,
                "Class scope disposing: Fixture.CancelledSetupTests",
                "container disposed: Fixture.CancelledSetupTests",
                "assembly server disposed",
            ],
            log);
    }

    [Fact]
    public void Invocation_cleanup_and_check_failures_are_all_kept_in_order()
    {
        var result = Results.Value["Keeps_every_failure"];

        Assert.Equal("Failed", result.Outcome);
        // The record puts the failed check first, then each other failure in the order it happened.
        var positions = new[]
        {
            "  check     CheckEquivalent(total is not equivalent to 3)",
            "The test threw after a failed check.",
            "InvalidOperationException: The test instance failed to dispose.",
            "InvalidOperationException: The middleware failed on leaving.",
            "InvalidOperationException: The container failed to dispose.",
        }.Select(text => result.Message.IndexOf(text, StringComparison.Ordinal)).ToArray();

        Assert.StartsWith("FAILED  Keeps_every_failure\n", result.Message);
        Assert.True(positions.All(position => position >= 0), result.Message);
        Assert.Equal(positions.Order().ToArray(), positions);
    }

    [Fact]
    public void A_class_scope_that_fails_to_dispose_is_reported_as_its_own_node()
    {
        var results = Results.Value;

        Assert.Equal("Passed", results["Passes_before_its_class_container_fails_to_dispose"].Outcome);
        var scope = results[RunnerSpecs.ScopeNode];
        Assert.Equal("Failed", scope.Outcome);
        Assert.Contains("The container failed to dispose.", scope.Message);
    }

    [Fact]
    public void An_attribute_that_throws_fails_only_the_tests_it_belongs_to()
    {
        var results = Results.Value;

        Assert.All(["Broken_class_first", "Broken_class_second"], name =>
        {
            Assert.Equal("Failed", results[name].Outcome);
            Assert.Contains("The class scope Fixture.BrokenClassTests could not be created: The class attribute constructor failed.", results[name].Message);
        });
        Assert.Contains("The attribute constructor failed.", results["Has_an_attribute_that_throws"].Message);
        Assert.All(RunnerSpecs.Passing, name => Assert.Equal("Passed", results[name].Outcome));
    }

    [Fact]
    public void Async_setup_runs_after_the_class_is_created_and_before_the_test()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", SetupTest);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal(
            [
                "container built: " + SetupTest,
                "async setup class created",
                "async setup ran",
                "Runs_after_its_async_setup ran",
                "async setup class disposed",
                "container disposed: " + SetupTest,
            ],
            log);
        Assert.Equal("Passed", Results.Value["Runs_after_its_async_setup"].Outcome);
    }

    [Fact]
    public void A_failed_async_setup_fails_the_test_and_every_cleanup_step_runs()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", FailedSetupTest);

        Assert.True(result.ExitCode == 2, result.Output);
        Assert.DoesNotContain("Fails_in_its_async_setup ran", log);
        Assert.Equal(
            [
                "Class scope created: Fixture.FailingSetupTests",
                "Test scope created: " + FailedSetupTest,
                "container built: " + FailedSetupTest,
                "failed setup instance disposed",
                "Test scope disposing: " + FailedSetupTest,
                "container disposed: " + FailedSetupTest,
                "Class scope disposing: Fixture.FailingSetupTests",
            ],
            log);

        var trx = Results.Value["Fails_in_its_async_setup"];
        Assert.Equal("Failed", trx.Outcome);
        Assert.StartsWith("The async setup failed.", trx.Thrown);
        Assert.Contains("middleware leave", trx.Output);
    }

    [Fact]
    public void Cancellation_during_async_setup_disposes_the_instance()
    {
        var (result, log) = Fixture.RunLoggedAndCancel(
            new Dictionary<string, string> { ["VG_FIXTURE_HANG"] = "1" },
            "async setup waits on its token",
            "--filter-uid", SetupTest);

        Assert.True(result.ExitCode == 3, result.Output);
        Assert.DoesNotContain("Runs_after_its_async_setup ran", log);
        Assert.Equal(
            [
                "container built: " + SetupTest,
                "async setup class created",
                "async setup waits on its token",
                "async setup class disposed",
                "container disposed: " + SetupTest,
            ],
            log);
    }

    [Fact]
    public void Each_retry_attempt_gets_fresh_state_and_its_own_cleanup()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_RETRY"] = "1" },
            "--filter-uid", RetriedTest, "--retry-failed-tests", "2");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("Passed! after 2/3 attempts", result.Output);
        Assert.Equal(
            [
                "container built: " + RetriedTest,
                "database 1 created",
                "retry attempt 1: runs in this process 1, database 1",
                "database 1 disposed",
                "container disposed: " + RetriedTest,
                "container built: " + RetriedTest,
                "database 1 created",
                "retry attempt 2: runs in this process 1, database 1",
                "database 1 disposed",
                "container disposed: " + RetriedTest,
            ],
            log);
    }

    private const string FailsOnceTest = "Fixture.AttemptTests.Fails_once_then_passes(Fixture.OrderService,VerificationGlue.Tests.TestContext)";
    private const string FailsEachAttemptTest = "Fixture.AttemptTests.Fails_each_attempt(VerificationGlue.Tests.TestContext)";

    /// <summary>The explicit tests of the fixture with [Retry] or [Repeat], run one at a time in one process.</summary>
    private static readonly Lazy<TrxRun> Attempts = new(() => TrxReport.RunLogged(
        "--vg-max-parallel", "1",
        "--filter-uid",
        FailsOnceTest,
        FailsEachAttemptTest,
        "Fixture.AttemptTests.Fails_fluent_checks_on_each_attempt(VerificationGlue.Tests.TestContext)",
        "Fixture.AttemptTests.Skips_after_a_failed_attempt(VerificationGlue.Tests.TestContext)",
        "Fixture.AttemptTests.Passes_each_repeat(VerificationGlue.Tests.TestContext)",
        "Fixture.AttemptTests.Fails_on_the_second_repeat(VerificationGlue.Tests.TestContext)",
        "Fixture.AttemptTests.Times_out_once_then_passes(VerificationGlue.Tests.TestContext,System.Threading.CancellationToken)",
        "Fixture.AttemptTests.Blocks_past_its_limit_once(VerificationGlue.Tests.TestContext)",
        "Fixture.ClassAttemptTests.Uses_the_class_setting(VerificationGlue.Tests.TestContext)",
        "Fixture.ClassAttemptTests.Repeats_in_place_of_the_class_setting(VerificationGlue.Tests.TestContext)",
        "Fixture.ClassAttemptTests.Turns_off_the_class_setting(VerificationGlue.Tests.TestContext)"));

    [Fact]
    public void A_test_that_fails_once_and_then_passes_is_reported_as_passed_with_its_attempts_in_the_output()
    {
        var run = Attempts.Value;

        var result = run.Results["Fails_once_then_passes"];
        Assert.Equal("Passed", result.Outcome);
        Assert.StartsWith(
            "Passed on attempt 2 of 3.\n\nAttempt 1 failed:\nVerifyException: check     attempts.Should().BeGreaterThan(1)\n",
            result.Output);
        Assert.Contains("actual    attempts = 1\n", result.Output);
        LifecycleLog.AssertInOrder(
            result.Output.Split('\n'),
            "Output of attempt 1:",
            "building the Test container",
            "console of attempt 1",
            "",
            "Output of attempt 2:",
            "building the Test container",
            "console of attempt 2");
        Assert.Contains("Fails_once_then_passes failed -> passed (2 attempts)", run.Result.Output);
    }

    [Fact]
    public void Each_attempt_builds_and_disposes_its_own_scope_and_container_and_the_class_scope_is_disposed_once()
    {
        var run = Attempts.Value;

        LifecycleLog.AssertInOrder(
            run.Log,
            "Class scope created: Fixture.AttemptTests",
            "Test scope created: " + FailsOnceTest,
            "container built: " + FailsOnceTest,
            "Fails_once_then_passes attempt 1 of 3",
            "Test scope disposing: " + FailsOnceTest,
            "container disposed: " + FailsOnceTest,
            "Test scope created: " + FailsOnceTest,
            "container built: " + FailsOnceTest,
            "Fails_once_then_passes attempt 2 of 3",
            "Test scope disposing: " + FailsOnceTest,
            "container disposed: " + FailsOnceTest,
            "Class scope disposing: Fixture.AttemptTests");
        Assert.Equal(2, run.Log.Count(line => line == "container built: " + FailsOnceTest));
        Assert.Equal(2, run.Log.Count(line => line == "container disposed: " + FailsOnceTest));
        Assert.Single(run.Log, line => line == "Class scope created: Fixture.AttemptTests");
        Assert.Single(run.Log, line => line == "Class scope disposing: Fixture.AttemptTests");
    }

    [Fact]
    public void The_trx_file_has_one_result_per_test_and_counts_only_the_last_attempt()
    {
        var run = Attempts.Value;

        Assert.True(run.Result.ExitCode == 2, run.Result.Output);
        Assert.Equal(11, run.Results.Count);
        Assert.Equal(11, run.Counters["total"]);
        Assert.Equal(5, run.Counters["passed"]);
        Assert.Equal(5, run.Counters["failed"]);
        Assert.Equal(1, run.Counters["timeout"]);
    }

    [Fact]
    public void A_test_that_fails_each_attempt_reports_the_last_failure_and_lists_the_earlier_ones()
    {
        var run = Attempts.Value;

        var result = run.Results["Fails_each_attempt"];
        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("Attempt 2 failed.", result.Thrown);
        Assert.StartsWith("FAILED  Fails_each_attempt  attempt 2 of 2\n", result.Message);
        Assert.StartsWith("Failed on each of 2 attempts.\n\nAttempt 1 failed:\nInvalidOperationException: Attempt 1 failed.\n", result.Output);
        Assert.Equal(["Fails_each_attempt attempt 1 of 2", "Fails_each_attempt attempt 2 of 2"], run.Log.Where(line => line.StartsWith("Fails_each_attempt", StringComparison.Ordinal)));
    }

    [Fact]
    public void Each_attempt_records_its_own_fluent_check_failures()
    {
        var result = Attempts.Value.Results["Fails_fluent_checks_on_each_attempt"];

        Assert.Equal("Failed", result.Outcome);
        Assert.StartsWith("FAILED  Fails_fluent_checks_on_each_attempt  attempt 2 of 2\n", result.Message);
        Assert.Contains("  actual    attempt = 2\n", result.Message);
        Assert.DoesNotContain("attempt = 1", result.Message);
        Assert.DoesNotContain("only on attempt 1", result.Message);
        Assert.StartsWith(
            "Failed on each of 2 attempts.\n\nAttempt 1 failed:\nVerifyException: 2 checks failed\n\n" +
            "check     attempt.Should().Be(0)\n",
            result.Output);
        Assert.Contains("actual    attempt = 1\n", result.Output);
        Assert.Contains("check     \"first\".Should().Be(\"only on attempt 1\")\n", result.Output);
    }

    [Fact]
    public void A_skip_after_a_failed_attempt_ends_the_attempts_and_the_test_fails()
    {
        var result = Attempts.Value.Results["Skips_after_a_failed_attempt"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The first attempt failed.", result.Thrown);
        Assert.StartsWith("FAILED  Skips_after_a_failed_attempt  attempt 1 of 3\n", result.Message);
        Assert.StartsWith("Failed on attempt 1 of 3. Attempt 2 skipped, so no other attempt started.\n", result.Output);
    }

    [Fact]
    public void Repeat_runs_each_attempt_and_stops_at_the_first_failure()
    {
        var run = Attempts.Value;

        Assert.Equal("Passed", run.Results["Passes_each_repeat"].Outcome);
        Assert.StartsWith("Passed each of 3 attempts.\n", run.Results["Passes_each_repeat"].Output);
        Assert.Equal(["repeat 1 of 3", "repeat 2 of 3", "repeat 3 of 3"], run.Log.Where(line => line.StartsWith("repeat ", StringComparison.Ordinal)));

        var failed = run.Results["Fails_on_the_second_repeat"];
        Assert.Equal("Failed", failed.Outcome);
        Assert.StartsWith("Failed on attempt 2 of 5. Attempt 1 passed.\n", failed.Output);
        Assert.Equal(
            ["Fails_on_the_second_repeat attempt 1", "Fails_on_the_second_repeat attempt 2"],
            run.Log.Where(line => line.StartsWith("Fails_on_the_second_repeat", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_timed_out_attempt_is_retried_unless_its_code_is_still_running()
    {
        var run = Attempts.Value;

        var retried = run.Results["Times_out_once_then_passes"];
        Assert.Equal("Passed", retried.Outcome);
        Assert.StartsWith(
            "Passed on attempt 2 of 2.\n\nAttempt 1 failed:\nTestTimeLimitException: The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.AttemptTests.Times_out_once_then_passes.\n",
            retried.Output);
        Assert.Contains("timed out once then passed", run.Log);

        var blocked = run.Results["Blocks_past_its_limit_once"];
        Assert.Equal("Failed", blocked.Outcome);
        Assert.StartsWith("Failed on attempt 1 of 3. No other attempt started, because its code is still running.\n", blocked.Output);
        Assert.Single(run.Log, line => line.StartsWith("Blocks_past_its_limit_once attempt", StringComparison.Ordinal));
    }

    [Fact]
    public void A_retry_on_a_class_applies_to_each_test_and_a_method_setting_replaces_it()
    {
        var run = Attempts.Value;

        Assert.Equal("Passed", run.Results["Uses_the_class_setting"].Outcome);
        Assert.StartsWith("Passed on attempt 2 of 2.\n", run.Results["Uses_the_class_setting"].Output);
        LifecycleLog.AssertInOrder(run.Log, "class setting attempt 1 of 2", "class setting attempt 2 of 2");

        Assert.Equal("Passed", run.Results["Repeats_in_place_of_the_class_setting"].Outcome);
        LifecycleLog.AssertInOrder(run.Log, "method setting attempt 1 of 2", "method setting attempt 2 of 2");

        var turnedOff = run.Results["Turns_off_the_class_setting"];
        Assert.Equal("Failed", turnedOff.Outcome);
        Assert.Equal("", turnedOff.Output);
        Assert.Single(run.Log, line => line.StartsWith("no attempts", StringComparison.Ordinal));
        Assert.Contains("no attempts 1 of 1", run.Log);
    }

    [Fact]
    public void A_test_that_passes_on_an_in_process_attempt_is_not_run_again_by_the_retry_extension()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string>(),
            "--filter-uid", FailsOnceTest, FailsEachAttemptTest, "--retry-failed-tests", "1");

        Assert.True(result.ExitCode == 2, result.Output);
        Assert.Contains("Retry summary: Failed! after 2/2 attempts", result.Output);
        Assert.Equal(
            ["Fails_once_then_passes attempt 1 of 3", "Fails_once_then_passes attempt 2 of 3"],
            log.Where(line => line.StartsWith("Fails_once_then_passes", StringComparison.Ordinal)));
        Assert.Equal(
            [
                "Fails_each_attempt attempt 1 of 2",
                "Fails_each_attempt attempt 2 of 2",
                "Fails_each_attempt attempt 1 of 2",
                "Fails_each_attempt attempt 2 of 2",
            ],
            log.Where(line => line.StartsWith("Fails_each_attempt", StringComparison.Ordinal)));
    }
}

internal static class LifecycleLog
{
    /// <summary>Asserts that each of <paramref name="lines"/> is in <paramref name="log"/>, in this order.</summary>
    public static void AssertInOrder(string[] log, params string[] lines)
    {
        var previous = -1;
        foreach (var line in lines)
        {
            var index = Array.IndexOf(log, line, previous + 1);
            Assert.True(index > previous, $"The log has no line '{line}' after line {previous}:\n" + string.Join('\n', log));
            previous = index;
        }
    }
}
