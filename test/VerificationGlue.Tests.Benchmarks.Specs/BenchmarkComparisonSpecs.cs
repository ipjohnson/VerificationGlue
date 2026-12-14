namespace VerificationGlue.Tests.Benchmarks.Specs;

/// <summary>
/// The statistical test of <c>BeFasterThan</c>, <c>BeSlowerThan</c> and <c>NotBeSlowerThan</c> and the formats of a
/// benchmark failure, on fixed samples, so the answers do not depend on the machine. The samples are those of
/// <c>EquivalenceTests</c> in spikes/benchmarks, whose answers docs/design/benchmarks.md records.
/// </summary>
public class BenchmarkComparisonSpecs
{
    private static readonly Perfolizer.Metrology.Threshold TenPercent = BenchmarkComparison.ParseThreshold("10%");

    [VerifyTest]
    [Row(10)]
    [Row(15)]
    public void A_subject_a_third_faster_with_enough_iterations_is_faster(int iterations)
    {
        var fast = Sample(iterations, 100);
        var slow = Sample(iterations, 150);

        Assert.Equal(Verdict.Faster, BenchmarkComparison.Compare(fast, slow, TenPercent));
        Assert.Equal(Verdict.Slower, BenchmarkComparison.Compare(slow, fast, TenPercent));
    }

    [VerifyTest]
    public void Two_samples_a_nanosecond_apart_are_not_significantly_different()
    {
        var subject = Enumerable.Range(0, 15).Select(i => 100.0 + (i % 5)).ToArray();
        var other = Enumerable.Range(0, 15).Select(i => 101.0 + (i % 5)).ToArray();

        Assert.Equal(Verdict.Same, BenchmarkComparison.Compare(subject, other, TenPercent));
        Assert.Equal(Verdict.Same, BenchmarkComparison.Compare(other, subject, TenPercent));
    }

    [VerifyTest]
    public void A_difference_below_the_threshold_is_not_significant()
    {
        var subject = Sample(15, 100);
        var other = Sample(15, 150);

        Assert.Equal(Verdict.Same, BenchmarkComparison.Compare(subject, other, BenchmarkComparison.ParseThreshold("60%")));
        Assert.Equal(Verdict.Faster, BenchmarkComparison.Compare(subject, other, TenPercent));
    }

    [VerifyTest]
    public void The_same_sample_is_not_significantly_different_from_itself()
    {
        var sample = Sample(15, 100);

        Assert.Equal(Verdict.Same, BenchmarkComparison.Compare(sample, sample, TenPercent));
    }

    [VerifyTest]
    public void Fewer_than_10_iterations_on_either_side_decide_nothing_even_when_the_shift_is_large()
    {
        // With 3 iterations, SimpleEquivalenceTest alone answers Lesser from the shift, as the spike found.
        Assert.Equal(Verdict.TooFewIterations, BenchmarkComparison.Compare(Sample(3, 100), Sample(3, 2_000), TenPercent));
        Assert.Equal(Verdict.TooFewIterations, BenchmarkComparison.Compare(Sample(9, 100), Sample(15, 150), TenPercent));
        Assert.Equal(Verdict.TooFewIterations, BenchmarkComparison.Compare(Sample(15, 100), Sample(9, 150), TenPercent));
    }

    [VerifyTest]
    public void A_threshold_takes_a_percentage_or_a_time_and_rejects_anything_else()
    {
        Assert.Equal(Verdict.Faster, BenchmarkComparison.Compare(Sample(15, 100), Sample(15, 150), BenchmarkComparison.ParseThreshold("20ns")));

        var failure = Assert.Throws<ArgumentException>(() => BenchmarkComparison.ParseThreshold("the new parser is the point"));
        Assert.StartsWith("\"the new parser is the point\" is not a threshold. Write a percentage such as \"10%\" or a time such as \"5ns\".", failure.Message);
    }

    [VerifyTest]
    [Row(137.65, 2.08, "137.7 ns ± 2.1 ns")]
    [Row(11.086, 23.126, "11.09 ns ± 23.13 ns")]
    [Row(0.5, 0.01, "0.500 ns ± 0.010 ns")]
    [Row(4_120.0, 35.0, "4.120 μs ± 0.035 μs")]
    [Row(219_930_000.0, 1_500_000.0, "219.9 ms ± 1.5 ms")]
    [Row(2_500_000_000.0, 10_000_000.0, "2.500 s ± 0.010 s")]
    public void A_mean_and_its_error_are_in_the_unit_of_the_mean(double mean, double error, string text)
    {
        Assert.Equal(text, BenchmarkFormat.MeanAndError(mean, error));
    }

    [VerifyTest]
    public void Collections_have_up_to_four_decimals_and_bytes_a_unit()
    {
        Assert.Equal("0", BenchmarkFormat.Collections(0));
        Assert.Equal("0.0219", BenchmarkFormat.Collections(0.021_93));
        Assert.Equal("184 bytes", BenchmarkFormat.Bytes(184));
        Assert.Equal("1 byte", BenchmarkFormat.Bytes(1));
        Assert.Equal("4,120 bytes", BenchmarkFormat.Bytes(4_120));
    }

    [VerifyTest]
    public void The_actual_text_says_what_the_test_found_with_both_means_and_errors()
    {
        var subject = new BenchmarkDotNet.Mathematics.Statistics(Sample(15, 100));
        var other = new BenchmarkDotNet.Mathematics.Statistics(Sample(15, 150));

        var same = BenchmarkComparison.Describe(Verdict.Same, "parseLegacy", subject, other);
        Assert.Matches(@"^not significantly different from parseLegacy: 107\.0 ns ± \d+\.\d ns against 157\.0 ns ± \d+\.\d ns$", same.Actual);
        Assert.Null(same.Explanation);
        Assert.StartsWith("slower than parseLegacy: 107.0 ns", BenchmarkComparison.Describe(Verdict.Slower, "parseLegacy", subject, other).Actual);
        Assert.StartsWith("faster than parseLegacy: 107.0 ns", BenchmarkComparison.Describe(Verdict.Faster, "parseLegacy", subject, other).Actual);
        Assert.StartsWith("no answer from the statistical test against parseLegacy: 107.0 ns", BenchmarkComparison.Describe(Verdict.Unknown, "parseLegacy", subject, other).Actual);
    }

    [VerifyTest]
    public void Too_few_iterations_say_how_many_the_test_needs_and_which_job_gives_them()
    {
        var subject = new BenchmarkDotNet.Mathematics.Statistics(Sample(3, 100));
        var other = new BenchmarkDotNet.Mathematics.Statistics(Sample(4, 150));

        var (actual, explanation) = BenchmarkComparison.Describe(Verdict.TooFewIterations, "parseLegacy", subject, other);

        Assert.Equal("3 iterations against 4 of parseLegacy: too few to decide", actual);
        Assert.Equal(
            "The statistical test needs 10 iterations of each side to decide at 1E-05. Run with BenchmarkJob.Test, the default, or BenchmarkJob.Default.",
            explanation);
    }

    /// <summary><paramref name="count"/> iterations from <paramref name="start"/> nanoseconds, one nanosecond apart.</summary>
    private static double[] Sample(int count, double start) => Enumerable.Range(0, count).Select(i => start + i).ToArray();
}
