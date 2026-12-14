namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[AllocationTest&lt;TPolicy&gt;(args)]</c> through the fixture's AllocationPolicyTests.cs: the policy changes the
/// settings before the measurement and decides whether the bytes pass, and a failure names the policy, its args and
/// the properties set on the attribute.
/// </summary>
public class AllocationPolicySpecs
{
    /// <summary>The fixture's tests in AllocationPolicyTests.cs. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Allocates_within_its_limit_from_the_file",
        "Allocates_over_its_limit_from_the_file",
        "Has_no_limit_in_the_file",
        "Allocates_in_the_runs_its_policy_doubled",
        "Sees_a_gen2_collection_on_every_try",
    ];

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged("--filter", string.Join('|', Explicit.Select(name => "Name=" + name))));

    private static readonly string Build = Fixture.Configuration == "Debug"
        ? "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer disabled, so the body ran without optimization"
        : "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer enabled";

    [Fact]
    public void A_measurement_that_the_policy_accepts_passes()
    {
        var result = Run.Value.Results["Allocates_within_its_limit_from_the_file"];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void A_policy_that_reads_its_limit_from_a_file_fails_with_that_limit_and_the_runs_the_attribute_set()
    {
        var result = Run.Value.Results["Allocates_over_its_limit_from_the_file"];

        // The attribute sets Runs = 4 and MeasureAfterGen0 = true, and FileLimitPolicy leaves them.
        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest<FileLimitPolicy>(\"format-order\", Runs = 4, MeasureAfterGen0 = true)]",
            "actual    1024 bytes",
            "expected  at most 512 bytes, the limit of \"format-order\" in allocation-limits.json",
            "detail    512 more than the limit",
            "runs: 1024, 1024, 1024, 1024 bytes",
            "after a gen0 collection: 1024 bytes",
            "tries: 5, 0 discarded because a gen2 collection ran, at most 5 a run",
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
    public void A_policy_changes_the_runs_that_the_attribute_set()
    {
        var result = Run.Value.Results["Allocates_in_the_runs_its_policy_doubled"];

        // The attribute sets WarmUp = 3 and Runs = 2, and DoubledRunsPolicy.Configure measures 4 runs.
        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest<DoubledRunsPolicy>(WarmUp = 3, Runs = 2)]",
            "actual    1024 bytes",
            "expected  0 bytes",
            "detail    1024 more than expected",
            "runs: 1024, 1024, 1024, 1024 bytes",
            "tries: 4, 0 discarded because a gen2 collection ran, at most 5 a run",
            "warm-up: 3 calls",
            "Operations: 1 call a run",
            Build);
    }

    [Fact]
    public void A_run_that_sees_a_gen2_collection_on_every_try_fails_with_no_count_and_the_policy_is_not_asked()
    {
        var result = Run.Value.Results["Sees_a_gen2_collection_on_every_try"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest<FileLimitPolicy>(\"parse-order\")]",
            "actual    no count",
            "expected  a count for FileLimitPolicy to check",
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
