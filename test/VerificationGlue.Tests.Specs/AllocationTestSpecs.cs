using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[AllocationTest]</c> through the fixture's AllocationTests.cs: the runner measures only the test method's body
/// through the flow of its execution context, retries a run that saw a gen2 collection, and fails with the bytes and
/// what it saw while it measured them.
/// </summary>
public class AllocationTestSpecs
{
    /// <summary>The fixture's tests in AllocationTests.cs. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Sync_body_allocates_an_array",
        "Task_body_allocates_an_array",
        "ValueTask_body_allocates_an_array",
        "Sync_body_fails_with_the_bytes",
        "Task_body_fails_with_the_bytes",
        "ValueTask_body_fails_with_the_bytes",
        "Empty_sync_body",
        "Empty_task_body",
        "Empty_async_body",
        "Empty_body_with_a_row(quantity: 1)",
        "Empty_body_with_a_row(quantity: 2)",
        "Fails_a_gen2_collection_on_every_try",
        "Measures_the_same_bytes_through_gen0_collections",
        "Measures_its_body_on_the_thread_pool_under_a_time_limit",
        "Stops_measuring_at_its_time_limit",
        "Empty_body_of_a_class_that_allocates_around_it",
        "Rents_and_returns_under_noise",
        "Rents_and_returns_across_an_await",
    ];

    private static readonly string Filter = string.Join('|', Explicit.Select(name => "Name=" + name.Split('(')[0]).Distinct());

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged("--filter", Filter));

    private static readonly string Build = Fixture.Configuration == "Debug"
        ? "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer disabled, so the body ran without optimization"
        : "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer enabled";

    [Theory]
    [InlineData("Sync_body_allocates_an_array")]
    [InlineData("Task_body_allocates_an_array")]
    [InlineData("ValueTask_body_allocates_an_array")]
    public void A_body_that_allocates_exactly_the_bytes_passes(string test)
    {
        var result = Run.Value.Results[test];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Theory]
    [InlineData("Empty_sync_body")]
    [InlineData("Empty_task_body")]
    [InlineData("Empty_async_body")]
    [InlineData("Empty_body_with_a_row(quantity: 1)")]
    [InlineData("Empty_body_with_a_row(quantity: 2)")]
    public void An_empty_body_measures_0_bytes(string test)
    {
        var result = Run.Value.Results[test];

        // The fixture's Empty_async_body expects the state machine class that a Debug build allocates, and 0 bytes in Release.
        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void The_class_its_setup_its_parameters_and_its_disposal_are_not_measured()
    {
        var result = Run.Value.Results["Empty_body_of_a_class_that_allocates_around_it"];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void The_measurement_counts_as_a_check()
    {
        var result = Run.Value.Results["Empty_sync_body"];

        Assert.DoesNotContain("Ran no check.", result.Output);
    }

    [Fact]
    public void A_sync_body_fails_with_the_expected_and_measured_bytes_and_what_the_runner_saw()
    {
        var result = Run.Value.Results["Sync_body_fails_with_the_bytes"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0)]",
            "actual    1024 bytes",
            "expected  0 bytes",
            "detail    1024 more than expected",
            "runs: 1024, 1024, 1024 bytes",
            "tries: 3, 0 discarded because a gen2 collection ran, at most 5 a run",
            "collections during the tries: gen0 ",
            "warm-up: 1 call",
            Build);
        Assert.Matches(new Regex(@"collections during the tries: gen0 \d+, gen1 \d+, gen2 0"), result.Message);
    }

    [Fact]
    public void A_Task_body_fails_with_its_warm_up()
    {
        var result = Run.Value.Results["Task_body_fails_with_the_bytes"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0)]",
            "actual    1024 bytes",
            "expected  0 bytes",
            "detail    1024 more than expected",
            "runs: 1024, 1024, 1024 bytes",
            "warm-up: 3 calls",
            Build);
    }

    [Fact]
    public void A_ValueTask_body_that_allocates_less_fails_with_the_difference()
    {
        var result = Run.Value.Results["ValueTask_body_fails_with_the_bytes"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(2000)]",
            "actual    1024 bytes",
            "expected  2000 bytes",
            "detail    976 less than expected",
            "runs: 1024, 1024, 1024 bytes",
            "warm-up: 1 call",
            Build);
    }

    [Fact]
    public void A_run_that_sees_a_gen2_collection_on_every_try_fails_with_that_reason_and_no_count()
    {
        var result = Run.Value.Results["Fails_a_gen2_collection_on_every_try"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0)]",
            "actual    no count",
            "expected  0 bytes",
            "detail    each of the 5 tries of run 1 saw a gen2 collection, so the runner gives no count",
            "runs: none",
            "tries: 5, 5 discarded because a gen2 collection ran, at most 5 a run",
            "gen2 5",
            "warm-up: 1 call",
            Build);
    }

    [Fact]
    public void A_body_that_causes_gen0_collections_measures_the_same_bytes_as_without_them()
    {
        var run = Run.Value;
        var result = run.Results["Measures_the_same_bytes_through_gen0_collections"];
        var line = Assert.Single(run.Log, line => line.StartsWith("collections Measures_the_same_bytes_through_gen0_collections ", StringComparison.Ordinal));
        var gen0 = int.Parse(Regex.Match(line, @"gen0=(\d+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

        // The body allocates 8192 arrays that measure 8216 bytes each without a collection, 64 MiB in all.
        Assert.True(result.Outcome == "Passed", result.Message);
        Assert.True(gen0 >= 3, line);
    }

    [Fact]
    public void A_body_that_rents_from_the_shared_pool_measures_exactly_in_20_of_20_runs_under_gen2_and_background_collections()
    {
        var run = Run.Value;
        var result = run.Results["Rents_and_returns_under_noise"];
        var before = run.Log.Where(line => line.StartsWith("noise before the body ", StringComparison.Ordinal)).ToArray();
        var background = run.Log.Where(line => line.StartsWith("noise background=", StringComparison.Ordinal)).ToArray();

        Assert.True(result.Outcome == "Passed", result.Message);
        Assert.Equal(20, before.Length);
        Assert.All(before, line => Assert.DoesNotContain("gen2=0", line, StringComparison.Ordinal));
        Assert.Equal(20, background.Length);
        Assert.Contains("noise background=True", background);
    }

    [Fact]
    public void A_body_that_rents_and_returns_across_an_await_measures_exactly_in_20_of_20_runs()
    {
        var result = Run.Value.Results["Rents_and_returns_across_an_await"];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void A_body_under_a_time_limit_is_measured_on_the_thread_pool()
    {
        var result = Run.Value.Results["Measures_its_body_on_the_thread_pool_under_a_time_limit"];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void The_measurement_stops_at_the_time_limit()
    {
        var run = Run.Value;
        var result = run.Results["Stops_measuring_at_its_time_limit"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The test ran past its time limit of 300 ms, set by [TimeLimit] on Fixture.AllocationTests.Stops_measuring_at_its_time_limit.", result.Thrown);
        Assert.InRange(run.Log.Count(line => line == "allocation call"), 1, 10);
        Assert.True(result.Duration < TimeSpan.FromSeconds(2), result.Duration.ToString());
    }

    private static void AssertLinesInOrder(string message, params string[] parts)
    {
        var positions = parts.Select(part => message.IndexOf(part, StringComparison.Ordinal)).ToArray();
        Assert.True(positions.All(position => position >= 0), message);
        Assert.True(positions.SequenceEqual(positions.Order()), message);
    }
}
