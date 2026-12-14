using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[AllocationTest(n)]</c> with <c>Mode</c>, <c>Tolerance</c>, <c>Runs</c> and <c>MeasureAfterGen0</c> through the
/// fixture's AllocationModeTests.cs: each mode compares the fewest bytes of the runs with the attribute's bytes, and a
/// failure names the properties in its check line and the mode or tolerance in its expected line.
/// </summary>
public class AllocationModeSpecs
{
    /// <summary>The fixture's tests in AllocationModeTests.cs. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Allocates_below_its_ceiling",
        "Allocates_at_its_ceiling",
        "Allocates_over_its_ceiling",
        "Allocates_above_its_floor",
        "Allocates_at_its_floor",
        "Allocates_under_its_floor",
        "Allocates_inside_its_tolerance",
        "Allocates_at_the_low_edge_of_its_tolerance",
        "Allocates_at_the_high_edge_of_its_tolerance",
        "Allocates_over_its_tolerance",
        "Allocates_under_its_tolerance",
        "Awaits_a_delay_within_its_tolerance",
        "Awaits_a_delay_outside_its_tolerance",
        "Combines_a_tolerance_with_a_ceiling",
        "Refuses_a_negative_tolerance",
        "Allocates_at_its_ceiling_per_operation",
        "Allocates_over_its_ceiling_per_operation",
        "Measures_5_runs",
        "Keeps_its_cache_through_a_gen0_collection",
        "Rebuilds_its_cache_after_a_gen0_collection",
        "Allocates_in_each_run_before_a_gen0_collection",
    ];

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged("--filter", string.Join('|', Explicit.Select(name => "Name=" + name))));

    private static readonly string Build = Fixture.Configuration == "Debug"
        ? "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer disabled, so the body ran without optimization"
        : "build: VerificationGlue.Tests.Fixture was built with the JIT optimizer enabled";

    [Theory]
    [InlineData("Allocates_below_its_ceiling")]
    [InlineData("Allocates_at_its_ceiling")]
    public void AtMost_passes_below_and_at_its_bytes(string test)
    {
        var result = Run.Value.Results[test];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void AtMost_fails_over_its_bytes_with_the_mode_in_its_check_and_expected_lines()
    {
        var result = Run.Value.Results["Allocates_over_its_ceiling"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(1000, Mode = AllocationMode.AtMost)]",
            "actual    1024 bytes",
            "expected  at most 1000 bytes",
            "detail    24 more than the ceiling",
            "runs: 1024, 1024, 1024 bytes",
            Build);
    }

    [Theory]
    [InlineData("Allocates_above_its_floor")]
    [InlineData("Allocates_at_its_floor")]
    public void AtLeast_passes_above_and_at_its_bytes(string test)
    {
        var result = Run.Value.Results[test];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void AtLeast_fails_under_its_bytes_with_the_mode_in_its_check_and_expected_lines()
    {
        var result = Run.Value.Results["Allocates_under_its_floor"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(2000, Mode = AllocationMode.AtLeast)]",
            "actual    1024 bytes",
            "expected  at least 2000 bytes",
            "detail    976 less than the floor",
            "runs: 1024, 1024, 1024 bytes",
            Build);
    }

    [Theory]
    [InlineData("Allocates_inside_its_tolerance")]
    [InlineData("Allocates_at_the_low_edge_of_its_tolerance")]
    [InlineData("Allocates_at_the_high_edge_of_its_tolerance")]
    [InlineData("Awaits_a_delay_within_its_tolerance")]
    public void Tolerance_passes_inside_and_at_both_edges(string test)
    {
        var result = Run.Value.Results[test];

        // The body allocates 1024 bytes: 1000 within 100, 1124 within 100 and 924 within 100. A Task.Delay measures
        // from 264 to 360 bytes, inside 300 within 150.
        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void Tolerance_fails_over_its_range_with_how_far_outside()
    {
        var result = Run.Value.Results["Allocates_over_its_tolerance"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(900, Tolerance = 100)]",
            "actual    1024 bytes",
            "expected  900 bytes within 100",
            "detail    24 more than the tolerance allows",
            Build);
    }

    [Fact]
    public void Tolerance_fails_under_its_range_with_how_far_outside()
    {
        var result = Run.Value.Results["Allocates_under_its_tolerance"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(1200, Tolerance = 100)]",
            "actual    1024 bytes",
            "expected  1200 bytes within 100",
            "detail    76 less than the tolerance allows",
            Build);
    }

    [Fact]
    public void Tolerance_fails_an_async_body_that_awaits_a_delay_outside_it()
    {
        var result = Run.Value.Results["Awaits_a_delay_outside_its_tolerance"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0, Tolerance = 16)]",
            "expected  0 bytes within 16",
            "detail    ",
            "runs: ",
            Build);
        Assert.Matches(new Regex(@"detail    \d+ more than the tolerance allows"), result.Message);
    }

    [Fact]
    public void Tolerance_with_AtMost_fails_before_the_body_runs_because_they_do_not_combine()
    {
        var result = Run.Value.Results["Combines_a_tolerance_with_a_ceiling"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("Tolerance does not combine with Mode = AllocationMode.AtMost. Tolerance widens an AllocationMode.Exact count only.", result.Thrown, StringComparison.Ordinal);
    }

    [Fact]
    public void A_negative_tolerance_is_refused()
    {
        var result = Run.Value.Results["Refuses_a_negative_tolerance"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("Tolerance is the bytes that the count may differ from Bytes by, 0 or more. (Parameter 'Tolerance')", result.Thrown, StringComparison.Ordinal);
    }

    [Fact]
    public void AtMost_with_1000_operations_compares_the_bytes_per_operation()
    {
        var results = Run.Value.Results;
        var over = results["Allocates_over_its_ceiling_per_operation"];

        // The body allocates a byte[8192], 8216 bytes, once in 1000 calls, and 8.216 rounds to 8.
        Assert.True(results["Allocates_at_its_ceiling_per_operation"].Outcome == "Passed", results["Allocates_at_its_ceiling_per_operation"].Message);
        Assert.Equal("Failed", over.Outcome);
        AssertLinesInOrder(
            over.Message,
            "check     [AllocationTest(7, Mode = AllocationMode.AtMost, Operations = 1000)]",
            "actual    8 bytes",
            "expected  at most 7 bytes",
            "detail    1 more than the ceiling",
            "runs: 8, 8, 8 bytes",
            "Operations: 1000 calls a run, so each run is its bytes divided by 1000 and rounded to even",
            Build);
    }

    [Fact]
    public void Runs_5_measures_five_runs()
    {
        var result = Run.Value.Results["Measures_5_runs"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0, Runs = 5)]",
            "actual    1024 bytes",
            "expected  0 bytes",
            "detail    1024 more than expected",
            "runs: 1024, 1024, 1024, 1024, 1024 bytes",
            "tries: 5, 0 discarded because a gen2 collection ran, at most 5 a run",
            Build);
    }

    [Fact]
    public void MeasureAfterGen0_passes_a_cache_that_a_strong_reference_keeps()
    {
        var result = Run.Value.Results["Keeps_its_cache_through_a_gen0_collection"];

        Assert.True(result.Outcome == "Passed", result.Message);
    }

    [Fact]
    public void MeasureAfterGen0_fails_a_cache_that_the_gen0_collection_drops_and_says_which_run_failed()
    {
        var result = Run.Value.Results["Rebuilds_its_cache_after_a_gen0_collection"];

        // The body keeps its array in a WeakReference, so the warm runs allocate nothing and the run after
        // GC.Collect(0) allocates the array again.
        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0, MeasureAfterGen0 = true)]",
            "actual    1024 bytes",
            "expected  0 bytes",
            "detail    the run after a gen0 collection: 1024 more than expected",
            "runs: 0, 0, 0 bytes",
            "after a gen0 collection: 1024 bytes",
            "tries: 4, 0 discarded because a gen2 collection ran, at most 5 a run",
            Build);
    }

    [Fact]
    public void MeasureAfterGen0_says_when_the_fewest_of_the_runs_failed()
    {
        var result = Run.Value.Results["Allocates_in_each_run_before_a_gen0_collection"];

        Assert.Equal("Failed", result.Outcome);
        AssertLinesInOrder(
            result.Message,
            "check     [AllocationTest(0, MeasureAfterGen0 = true)]",
            "actual    1024 bytes",
            "expected  0 bytes",
            "detail    the fewest of the runs: 1024 more than expected",
            "runs: 1024, 1024, 1024 bytes",
            "after a gen0 collection: 1024 bytes",
            Build);
    }

    private static void AssertLinesInOrder(string message, params string[] parts)
    {
        var positions = parts.Select(part => message.IndexOf(part, StringComparison.Ordinal)).ToArray();
        Assert.True(positions.All(position => position >= 0), message);
        Assert.True(positions.SequenceEqual(positions.Order()), message);
    }
}
