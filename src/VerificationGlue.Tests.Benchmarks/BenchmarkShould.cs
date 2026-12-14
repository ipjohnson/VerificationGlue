using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using Perfolizer.Horology;
using Perfolizer.Mathematics.Common;
using Perfolizer.Mathematics.SignificanceTesting;
using Perfolizer.Mathematics.SignificanceTesting.MannWhitney;
using Perfolizer.Metrology;
using Pragmastat;
using VerificationGlue.Fluent;

namespace VerificationGlue.Tests.Benchmarks;

/// <summary>
/// The checks that compare one benchmark case with another, which <c>Should()</c> on a <see cref="BenchmarkResult"/>
/// or a <see cref="BenchmarkCaseResult"/> returns. A speed check runs BenchmarkDotNet's statistical test, the one
/// its <c>StatisticalTestColumn</c> runs, and does not compare means.
/// </summary>
/// <remarks>
/// Each check takes <c>because</c> without <c>becauseArgs</c>, so that it can take the source text of the other
/// result, as <c>OnlyContain</c> takes the text of its predicate. A failure gives a <c>detail</c> line for each
/// side with its mean and error, Gen0, iterations and report.
/// </remarks>
// RS0026 flags each check because it has two overloads with optional parameters. One takes a BenchmarkResult and
// the other a BenchmarkCaseResult, which never both apply, and the optional parameters are the same.
#pragma warning disable RS0026
public readonly struct BenchmarkShould
{
    internal BenchmarkShould(BenchmarkCaseResult subject, ShouldSite site)
    {
        Subject = subject;
        Site = site;
    }

    /// <summary>The case the checks look at.</summary>
    public BenchmarkCaseResult Subject { get; }

    internal ShouldSite Site { get; }

    /// <summary>
    /// Checks that BenchmarkDotNet's statistical test finds the subject faster than <paramref name="other"/> by more
    /// than <paramref name="threshold"/>. The test is Mann-Whitney at a significance level of 1E-05, with at least 10
    /// iterations on each side. A difference the test cannot tell from noise fails.
    /// </summary>
    /// <param name="other">The result the subject must beat. It must have one case.</param>
    /// <param name="because">Why the check must pass, shown in the failure as written.</param>
    /// <param name="threshold">How much faster the subject must be, such as <c>10%</c>, or a time such as <c>5ns</c>.</param>
    /// <param name="otherText">The source text of <paramref name="other"/>. The compiler fills it in.</param>
    /// <exception cref="InvalidOperationException"><paramref name="other"/> has more than one case.</exception>
    /// <exception cref="ArgumentException"><paramref name="threshold"/> is not a threshold.</exception>
    public ShouldResult<BenchmarkShould> BeFasterThan(BenchmarkResult other, string because = "", string threshold = BenchmarkComparison.DefaultThreshold, [CallerArgumentExpression(nameof(other))] string? otherText = null) =>
        BeFasterThan(Single(other, nameof(BeFasterThan)), because, threshold, otherText);

    /// <inheritdoc cref="BeFasterThan(BenchmarkResult, string, string, string)"/>
    public ShouldResult<BenchmarkShould> BeFasterThan(BenchmarkCaseResult other, string because = "", string threshold = BenchmarkComparison.DefaultThreshold, [CallerArgumentExpression(nameof(other))] string? otherText = null)
    {
        Compare(other, otherText, nameof(BeFasterThan), "faster than", threshold, because, passes: verdict => verdict == Verdict.Faster);
        return new(this);
    }

    /// <summary>
    /// Checks that BenchmarkDotNet's statistical test finds the subject slower than <paramref name="other"/> by more
    /// than <paramref name="threshold"/>, with the test and the iteration rule of <see cref="BeFasterThan(BenchmarkResult, string, string, string)"/>.
    /// </summary>
    /// <param name="other">The result the subject must be slower than. It must have one case.</param>
    /// <param name="because">Why the check must pass, shown in the failure as written.</param>
    /// <param name="threshold">How much slower the subject must be, such as <c>10%</c>, or a time such as <c>5ns</c>.</param>
    /// <param name="otherText">The source text of <paramref name="other"/>. The compiler fills it in.</param>
    /// <exception cref="InvalidOperationException"><paramref name="other"/> has more than one case.</exception>
    /// <exception cref="ArgumentException"><paramref name="threshold"/> is not a threshold.</exception>
    public ShouldResult<BenchmarkShould> BeSlowerThan(BenchmarkResult other, string because = "", string threshold = BenchmarkComparison.DefaultThreshold, [CallerArgumentExpression(nameof(other))] string? otherText = null) =>
        BeSlowerThan(Single(other, nameof(BeSlowerThan)), because, threshold, otherText);

    /// <inheritdoc cref="BeSlowerThan(BenchmarkResult, string, string, string)"/>
    public ShouldResult<BenchmarkShould> BeSlowerThan(BenchmarkCaseResult other, string because = "", string threshold = BenchmarkComparison.DefaultThreshold, [CallerArgumentExpression(nameof(other))] string? otherText = null)
    {
        Compare(other, otherText, nameof(BeSlowerThan), "slower than", threshold, because, passes: verdict => verdict == Verdict.Slower);
        return new(this);
    }

    /// <summary>
    /// Checks that BenchmarkDotNet's statistical test does not find the subject slower than <paramref name="other"/>
    /// by more than <paramref name="threshold"/>. A subject that is faster, or that the test cannot tell apart, passes.
    /// It needs the iterations of <see cref="BeFasterThan(BenchmarkResult, string, string, string)"/>.
    /// </summary>
    /// <param name="other">The result the subject must not be slower than. It must have one case.</param>
    /// <param name="because">Why the check must pass, shown in the failure as written.</param>
    /// <param name="threshold">How much slower the subject may be, such as <c>10%</c>, or a time such as <c>5ns</c>.</param>
    /// <param name="otherText">The source text of <paramref name="other"/>. The compiler fills it in.</param>
    /// <exception cref="InvalidOperationException"><paramref name="other"/> has more than one case.</exception>
    /// <exception cref="ArgumentException"><paramref name="threshold"/> is not a threshold.</exception>
    public ShouldResult<BenchmarkShould> NotBeSlowerThan(BenchmarkResult other, string because = "", string threshold = BenchmarkComparison.DefaultThreshold, [CallerArgumentExpression(nameof(other))] string? otherText = null) =>
        NotBeSlowerThan(Single(other, nameof(NotBeSlowerThan)), because, threshold, otherText);

    /// <inheritdoc cref="NotBeSlowerThan(BenchmarkResult, string, string, string)"/>
    public ShouldResult<BenchmarkShould> NotBeSlowerThan(BenchmarkCaseResult other, string because = "", string threshold = BenchmarkComparison.DefaultThreshold, [CallerArgumentExpression(nameof(other))] string? otherText = null)
    {
        Compare(other, otherText, nameof(NotBeSlowerThan), "not slower than", threshold, because, passes: verdict => verdict is Verdict.Faster or Verdict.Same or Verdict.Unknown);
        return new(this);
    }

    /// <summary>
    /// Checks that an operation of the subject allocates no more bytes than an operation of <paramref name="other"/>.
    /// The bytes come from BenchmarkDotNet's memory diagnoser and do not depend on the machine.
    /// </summary>
    /// <param name="other">The result whose bytes the subject must not pass. It must have one case.</param>
    /// <param name="because">Why the check must pass, shown in the failure as written.</param>
    /// <param name="otherText">The source text of <paramref name="other"/>. The compiler fills it in.</param>
    /// <exception cref="InvalidOperationException"><paramref name="other"/> has more than one case.</exception>
    public ShouldResult<BenchmarkShould> NotAllocateMoreThan(BenchmarkResult other, string because = "", [CallerArgumentExpression(nameof(other))] string? otherText = null) =>
        NotAllocateMoreThan(Single(other, nameof(NotAllocateMoreThan)), because, otherText);

    /// <inheritdoc cref="NotAllocateMoreThan(BenchmarkResult, string, string)"/>
    public ShouldResult<BenchmarkShould> NotAllocateMoreThan(BenchmarkCaseResult other, string because = "", [CallerArgumentExpression(nameof(other))] string? otherText = null)
    {
        ArgumentNullException.ThrowIfNull(other);
        var subject = Subject.AllocatedBytes;
        var bound = other.AllocatedBytes;
        if (subject > bound)
        {
            var name = otherText ?? other.Name;
            Site.Fail(
                $"NotAllocateMoreThan({name})",
                BenchmarkFormat.Bytes(subject) + " for each operation",
                $"at most the {BenchmarkFormat.Bytes(bound)} of {name}",
                because,
                null,
                Subject.DetailLine + "\n" + other.DetailLine);
        }

        return new(this);
    }

    private static BenchmarkCaseResult Single(BenchmarkResult other, string check)
    {
        ArgumentNullException.ThrowIfNull(other);
        return other.SingleCase($"{check} has no single case to compare with", "Pass");
    }

    private void Compare(BenchmarkCaseResult other, string? otherText, string check, string relation, string threshold, string because, Func<Verdict, bool> passes)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(threshold);
        var parsed = BenchmarkComparison.ParseThreshold(threshold);
        var verdict = BenchmarkComparison.Compare(Subject.Times, other.Times, parsed);
        if (passes(verdict))
        {
            return;
        }

        var name = otherText ?? other.Name;
        var call = threshold == BenchmarkComparison.DefaultThreshold ? $"{check}({name})" : $"{check}({name}, threshold: \"{threshold}\")";
        var (actual, explanation) = BenchmarkComparison.Describe(verdict, name, Subject.Statistics, other.Statistics);
        Site.Fail(
            call,
            actual,
            $"{relation} {name} by more than {threshold}, Mann-Whitney at {BenchmarkComparison.SignificanceText}",
            because,
            null,
            (explanation is null ? "" : explanation + "\n") + Subject.DetailLine + "\n" + other.DetailLine);
    }
}
#pragma warning restore RS0026

/// <summary>What BenchmarkDotNet's statistical test found for a subject against another case.</summary>
internal enum Verdict
{
    /// <summary>The subject is faster by more than the threshold.</summary>
    Faster,

    /// <summary>The subject is slower by more than the threshold.</summary>
    Slower,

    /// <summary>The test cannot tell the two apart by more than the threshold.</summary>
    Same,

    /// <summary>The test gave no answer.</summary>
    Unknown,

    /// <summary>A side has fewer iterations than the test needs.</summary>
    TooFewIterations,
}

/// <summary>
/// The statistical test of the speed checks: <c>SimpleEquivalenceTest</c> with Mann-Whitney at 1E-05, as
/// BenchmarkDotNet's <c>StatisticalTestColumn.CreateDefault()</c> runs it, after the iteration rule.
/// </summary>
internal static class BenchmarkComparison
{
    public const string DefaultThreshold = "10%";

    public const string SignificanceText = "1E-05";

    /// <summary>
    /// The fewest iterations on each side with which the significance test can answer at 1E-05. With fewer, only
    /// the shift between the samples can, and that answer ignores the iterations.
    /// </summary>
    public const int MinimumIterations = 10;

    private static readonly SimpleEquivalenceTest s_test = new(MannWhitneyTest.Instance);

    public static Threshold ParseThreshold(string threshold)
    {
        try
        {
            return Threshold.Parse(threshold);
        }
        catch (Exception failure) when (failure is FormatException or ArgumentException or InvalidOperationException)
        {
            throw new ArgumentException($"\"{threshold}\" is not a threshold. Write a percentage such as \"10%\" or a time such as \"5ns\".", nameof(threshold), failure);
        }
    }

    public static Verdict Compare(IReadOnlyList<double> subject, IReadOnlyList<double> other, Threshold threshold)
    {
        if (subject.Count < MinimumIterations || other.Count < MinimumIterations)
        {
            return Verdict.TooFewIterations;
        }

        if (subject.SequenceEqual(other))
        {
            return Verdict.Same;
        }

        // The unit lets a threshold that is a time, such as 5ns, apply to the samples, as BenchmarkDotNet's own samples have it.
        return s_test.Perform(new Sample(subject.ToArray(), TimeUnit.Nanosecond), new Sample(other.ToArray(), TimeUnit.Nanosecond), threshold, SignificanceLevel.P1E5) switch
        {
            ComparisonResult.Lesser => Verdict.Faster,
            ComparisonResult.Greater => Verdict.Slower,
            ComparisonResult.Indistinguishable => Verdict.Same,
            _ => Verdict.Unknown,
        };
    }

    /// <summary>The <c>actual</c> text of a failed speed check, and a line that explains it, or null.</summary>
    public static (string Actual, string? Explanation) Describe(Verdict verdict, string other, BenchmarkDotNet.Mathematics.Statistics subject, BenchmarkDotNet.Mathematics.Statistics against)
    {
        var means = BenchmarkFormat.MeanAndError(subject.Mean, subject.ConfidenceInterval.Margin) + " against " +
            BenchmarkFormat.MeanAndError(against.Mean, against.ConfidenceInterval.Margin);
        return verdict switch
        {
            Verdict.Faster => ($"faster than {other}: {means}", null),
            Verdict.Slower => ($"slower than {other}: {means}", null),
            Verdict.Same => ($"not significantly different from {other}: {means}", null),
            Verdict.TooFewIterations => (
                $"{subject.N} iterations against {against.N} of {other}: too few to decide",
                $"The statistical test needs {MinimumIterations} iterations of each side to decide at {SignificanceText}. " +
                "Run with BenchmarkJob.Test, the default, or BenchmarkJob.Default."),
            _ => ($"no answer from the statistical test against {other}: {means}", null),
        };
    }
}

/// <summary>
/// The <c>Should()</c> calls of the benchmark results. Each one takes the subject's source text, file and line from
/// the compiler, as the <c>Should()</c> calls of <c>VerificationGlue.Fluent</c> do.
/// </summary>
// RS0026 flags each Should overload. Their optional parameters are the caller information the compiler fills in,
// as on every Should overload of VerificationGlue.Fluent.
#pragma warning disable RS0026
public static class BenchmarkShouldExtensions
{
    /// <summary>Starts the checks that compare the only case of <paramref name="subject"/> with another result.</summary>
    /// <param name="subject">The result to check.</param>
    /// <param name="subjectText">The source text of the subject. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public static BenchmarkShould Should(this BenchmarkResult subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(subject);
        return new(subject.SingleCase($"{subjectText ?? "the result"}.Should() has no single case to compare", "Call Should() on"), new ShouldSite(subjectText, file, line));
    }

    /// <summary>Starts the checks that compare <paramref name="subject"/> with another case.</summary>
    /// <inheritdoc cref="Should(BenchmarkResult, string, string, int)"/>
    public static BenchmarkShould Should(this BenchmarkCaseResult subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(subject);
        return new(subject, new ShouldSite(subjectText, file, line));
    }

    /// <summary>
    /// Starts the checks of a number that BenchmarkDotNet measured, such as <c>parse.Allocated.Should().Be(0)</c>.
    /// They are the checks of any number, and a failure adds the case's <c>detail</c> line.
    /// </summary>
    /// <typeparam name="T">The type of the number.</typeparam>
    /// <param name="subject">The value to check.</param>
    /// <param name="subjectText">The source text of the subject. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static NumericShould<T> Should<T>(this BenchmarkValue<T> subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : struct, INumber<T> =>
        new(subject.Value, new ShouldSite(subjectText, file, line).WithDetail(subject.Case?.DetailLine));
}
#pragma warning restore RS0026
