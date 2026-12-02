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
        Assert.Equal("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitSetupTests.Times_out_in_its_setup.", result.Message);
    }

    [Fact]
    public void An_async_test_past_its_limit_fails_with_the_limit_its_token_is_cancelled_and_the_next_test_runs()
    {
        var run = TimeLimits.Value;

        Assert.True(run.Result.ExitCode == 2, run.Result.Output);
        var result = run.Results["Is_cancelled_at_its_limit"];
        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitTests.Is_cancelled_at_its_limit.", result.Message);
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
        Assert.StartsWith("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitTests.Blocks_past_its_limit.", result.Message);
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
        var positions = new[]
        {
            "The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitCleanupTests.Fails_at_its_limit_and_cleans_up.",
            "InvalidOperationException: The test instance failed to dispose.",
            "InvalidOperationException: The middleware failed on leaving.",
            "InvalidOperationException: The listener failed on disposing.",
            "InvalidOperationException: The container failed to dispose.",
            "VerifyException: 1 check failed",
            "total == 3",
        }.Select(text => result.Message.IndexOf(text, StringComparison.Ordinal)).ToArray();

        Assert.True(positions[0] == 0, result.Message);
        Assert.True(positions.All(position => position >= 0), result.Message);
        Assert.Equal(positions.Order().ToArray(), positions);
        Assert.Contains("5 more failures after it:", result.Message);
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
        Assert.StartsWith("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.TimeLimitHangingCleanupTests.Hangs_in_its_cleanup.", result.Message);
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
            run.Results["Uses_the_class_limit"].Message);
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
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_HANG"] = "1" },
            "--filter-uid", CancelledTest, "--timeout", "2s");

        Assert.True(result.ExitCode == 3, result.Output);
        Assert.Equal(
            [
                "Class scope created: Fixture.CancelledSetupTests",
                "Test scope created: " + CancelledTest,
                "container built: Fixture.CancelledSetupTests",
                "child container waits",
                "Test scope disposing: " + CancelledTest,
                "Class scope disposing: Fixture.CancelledSetupTests",
                "container disposed: Fixture.CancelledSetupTests",
            ],
            log);
    }

    [Fact]
    public void Invocation_cleanup_and_check_failures_are_all_kept_in_order()
    {
        var result = Results.Value["Keeps_every_failure"];

        Assert.Equal("Failed", result.Outcome);
        var positions = new[]
        {
            "The test threw after a failed check.",
            "InvalidOperationException: The test instance failed to dispose.",
            "InvalidOperationException: The middleware failed on leaving.",
            "InvalidOperationException: The container failed to dispose.",
            "VerifyException: 1 check failed",
            "total == 3",
        }.Select(text => result.Message.IndexOf(text, StringComparison.Ordinal)).ToArray();

        Assert.True(positions[0] == 0, result.Message);
        Assert.True(positions.All(position => position >= 0), result.Message);
        Assert.Equal(positions.Order().ToArray(), positions);
        Assert.Contains("4 more failures after it:", result.Message);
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
        Assert.StartsWith("The async setup failed.", trx.Message);
        Assert.Contains("middleware leave", trx.Output);
    }

    [Fact]
    public void Cancellation_during_async_setup_disposes_the_instance()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_HANG"] = "1" },
            "--filter-uid", SetupTest, "--timeout", "2s");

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
