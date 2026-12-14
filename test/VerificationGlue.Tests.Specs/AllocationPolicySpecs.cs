namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[AllocationTest&lt;TPolicy&gt;(args)]</c> through the fixture's AllocationPolicyTests.cs: the policy changes the
/// settings before the measurement and decides whether the bytes pass, and a failure names the policy and its args.
/// </summary>
public class AllocationPolicySpecs
{
    /// <summary>The fixture's tests in AllocationPolicyTests.cs. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Allocates_within_its_ceiling",
        "Allocates_over_its_ceiling",
        "Awaits_a_delay_within_its_tolerance",
        "Awaits_a_delay_outside_its_tolerance",
        "Allocates_within_its_limit_from_the_file",
        "Allocates_over_its_limit_from_the_file",
        "Has_no_limit_in_the_file",
        "Keeps_its_cache_through_a_gen0_collection",
        "Rebuilds_its_cache_after_a_gen0_collection",
        "Sees_a_gen2_collection_on_every_try",
    ];

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged("--filter", string.Join('|', Explicit.Select(name => "Name=" + name))));

    private static readonly string Build = Fixture.Configuration == "Debug"
        ? "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer disabled, so the body ran without optimization"
        : "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer enabled";

    [Theory]
    [InlineData("Allocates_within_its_ceiling")]
    [InlineData("Awaits_a_delay_within_its_tolerance")]
    [InlineData("Allocates_within_its_limit_from_the_file")]
    [InlineData("Keeps_its_cache_through_a_gen0_collection")]
    public void A_measurement_that_the_policy_accepts_passes(string test)
    {
        var result = Run.Value.Results[test];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void A_ceiling_policy_fails_with_its_ceiling_and_the_runs_and_warm_up_it_measured_with()
    {
        var result = Run.Value.Results["Allocates_over_its_ceiling"];

        // The attribute sets WarmUp = 3, and CeilingPolicy.Configure sets Runs = 5.
        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest<CeilingPolicy>(\"1000\")]",
            "actual    1024 bytes",
            "expected  at most 1000 bytes",
            "detail    24 more than the ceiling",
            "runs: 1024, 1024, 1024, 1024, 1024 bytes",
            "tries: 5, 0 discarded because a gen2 collection ran, at most 5 a run",
            "warm-up: 3 calls",
            "Operations: 1 call a run",
            Build);
    }

    [Fact]
    public void A_tolerance_policy_fails_an_async_body_that_awaits_a_delay_outside_its_tolerance()
    {
        var result = Run.Value.Results["Awaits_a_delay_outside_its_tolerance"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest<TolerancePolicy>(\"0\", \"16\")]",
            "expected  0 bytes within 16",
            "detail    3 of 3 runs are more than 16 bytes from 0",
            "runs: ",
            Build);
    }

    [Fact]
    public void A_policy_that_reads_its_limit_from_a_file_fails_with_that_limit()
    {
        var result = Run.Value.Results["Allocates_over_its_limit_from_the_file"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest<FileLimitPolicy>(\"format-order\")]",
            "actual    1024 bytes",
            "expected  at most 512 bytes, the limit of \"format-order\" in allocation-limits.json",
            "detail    512 more than the limit",
            "runs: 1024, 1024, 1024 bytes",
            Build);
    }

    [Fact]
    public void An_exception_from_Configure_fails_the_test_before_the_body_runs()
    {
        var result = Run.Value.Results["Has_no_limit_in_the_file"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("allocation-limits.json has no limit for \"missing-order\".", result.Thrown, StringComparison.Ordinal);
    }

    [Fact]
    public void A_policy_that_measures_after_a_gen0_collection_fails_a_body_that_rebuilds_its_cache()
    {
        var result = Run.Value.Results["Rebuilds_its_cache_after_a_gen0_collection"];

        // The body keeps its array in a WeakReference, so the warm runs allocate nothing and the run after
        // GC.Collect(0) allocates the array again.
        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest<AfterGen0Policy>]",
            "actual    1024 bytes",
            "expected  at most 0 bytes after a gen0 collection",
            "detail    the run after a gen0 collection allocated 1024 more than the fewest bytes",
            "runs: 0, 0, 0 bytes",
            "after a gen0 collection: 1024 bytes",
            "tries: 4, 0 discarded because a gen2 collection ran, at most 5 a run",
            Build);
    }

    [Fact]
    public void A_failure_names_the_policy_type_and_its_args()
    {
        var results = Run.Value.Results;

        Assert.Contains("check     [AllocationTest<TolerancePolicy>(\"0\", \"16\")]", results["Awaits_a_delay_outside_its_tolerance"].Message, StringComparison.Ordinal);
        Assert.Contains("check     [AllocationTest<FileLimitPolicy>(\"format-order\")]", results["Allocates_over_its_limit_from_the_file"].Message, StringComparison.Ordinal);
        Assert.Contains("check     [AllocationTest<AfterGen0Policy>]", results["Rebuilds_its_cache_after_a_gen0_collection"].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_that_sees_a_gen2_collection_on_every_try_fails_with_no_count_and_the_policy_is_not_asked()
    {
        var result = Run.Value.Results["Sees_a_gen2_collection_on_every_try"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest<CeilingPolicy>(\"0\")]",
            "actual    no count",
            "expected  a count for CeilingPolicy to check",
            "detail    each of the 5 tries of run 1 saw a gen2 collection, so the runner gives no count",
            "runs: none",
            "tries: 5, 5 discarded because a gen2 collection ran, at most 5 a run",
            Build);
    }

    private static void AssertLinesInOrder(string message, params string[] parts)
    {
        var positions = parts.Select(part => message.IndexOf(part, StringComparison.Ordinal)).ToArray();
        Assert.True(positions.All(position => position >= 0), message);
        Assert.True(positions.SequenceEqual(positions.Order()), message);
    }
}
