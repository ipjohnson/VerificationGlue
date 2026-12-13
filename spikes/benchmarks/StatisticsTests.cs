using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Reports;
using Perfolizer.Mathematics.Common;
using Perfolizer.Mathematics.SignificanceTesting;
using Perfolizer.Mathematics.SignificanceTesting.Base;
using Perfolizer.Mathematics.SignificanceTesting.MannWhitney;
using Perfolizer.Metrology;
using Pragmastat;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace BenchmarkSpike;

/// <summary>
/// Question 3: can our code run BenchmarkDotNet's statistical test on two reports, and through which public API?
/// </summary>
[ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]
public class StatisticsTests
{
    [VerifyTest]
    [Row("short")]
    [Row("test5")]
    [Row("test7")]
    [Row("test15")]
    public void Compares_two_reports(string job, ITestOutput output)
    {
        using var results = new Results(output, $"statistics-{job}");
        var parser = Bdn.Run<ParserBenchmarks>(results, Bdn.Config(Bdn.Named(job), Bdn.Toolchain("emit"), new MemoryLogger(), []));
        var same = Bdn.Run<SameBenchmarks>(results, Bdn.Config(Bdn.Named(job), Bdn.Toolchain("emit"), new MemoryLogger(), []));

        var column = StatisticalTestColumn.CreateDefault();
        results.Line($"StatisticalTestColumn.CreateDefault(): Threshold {column.Threshold}, SignificanceLevel {column.SignificanceLevel}");

        Compare(results, Report(parser, "Parse"), Report(parser, "ParseLegacy"));
        Compare(results, Report(parser, "ParseLegacy"), Report(parser, "Parse"));
        Compare(results, Report(same, "SumA"), Report(same, "SumB"));

        foreach (var report in parser.Reports)
        {
            results.Line($"StatisticalTestColumn on {Name(report)} in its summary: \"{((IColumn)column).GetValue(parser, report.BenchmarkCase)}\"");
        }

        foreach (var report in same.Reports)
        {
            results.Line($"StatisticalTestColumn on {Name(report)}, a summary with no baseline: \"{((IColumn)column).GetValue(same, report.BenchmarkCase)}\"");
        }

        parser.Reports.Should().HaveCount(2);
    }

    private static void Compare(Results results, BenchmarkReport x, BenchmarkReport y)
    {
        var xs = new Sample(x.ResultStatistics!.OriginalValues);
        var ys = new Sample(y.ResultStatistics!.OriginalValues);
        var threshold = Threshold.Parse("10%");
        results.Line($"{Name(x)} (n {xs.Size}, mean {x.ResultStatistics.Mean:F2} ns) against {Name(y)} (n {ys.Size}, mean {y.ResultStatistics.Mean:F2} ns), mean ratio {x.ResultStatistics.Mean / y.ResultStatistics.Mean:F3}");
        foreach (var alpha in new[] { SignificanceLevel.P05, SignificanceLevel.P001 })
        {
            var mannWhitney = new SimpleEquivalenceTest(MannWhitneyTest.Instance).Perform(xs, ys, threshold, alpha);
            var welch = new SimpleEquivalenceTest(WelchTest.Instance).Perform(xs, ys, threshold, alpha);
            results.Line($"  SimpleEquivalenceTest, threshold 10%, alpha {alpha}: MannWhitneyTest {mannWhitney}, WelchTest {welch}");
        }

        var less = MannWhitneyTest.Instance.Perform(xs, ys, AlternativeHypothesis.Less, Threshold.Zero);
        var welchLess = WelchTest.Instance.Perform(xs, ys, AlternativeHypothesis.Less, Threshold.Zero);
        results.Line($"  p-value that x is less than y: MannWhitneyTest {less.PValueString}, WelchTest {welchLess.PValueString}");
    }

    private static BenchmarkReport Report(Summary summary, string method) =>
        summary.Reports.Single(report => report.BenchmarkCase.Descriptor.WorkloadMethod.Name == method);

    private static string Name(BenchmarkReport report) => report.BenchmarkCase.Descriptor.WorkloadMethod.Name;
}
