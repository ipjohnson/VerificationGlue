using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Reports;
using Perfolizer.Mathematics.Common;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace BenchmarkSpike;

/// <summary>Question 4: which values does a report expose for each case?</summary>
[ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]
public class ReportTests
{
    [VerifyTest]
    public void Writes_each_value_of_each_case(ITestOutput output)
    {
        using var results = new Results(output, "report-values");
        var cases = Bdn.Run<CaseBenchmarks>(results, Bdn.Config(Bdn.Named("test5"), Bdn.Toolchain("emit"), new MemoryLogger(), []));
        var parser = Bdn.Run<ParserBenchmarks>(results, Bdn.Config(Bdn.Named("test5"), Bdn.Toolchain("emit"), new MemoryLogger(), []));

        foreach (var summary in new[] { cases, parser })
        {
            foreach (var report in summary.Reports)
            {
                Write(results, summary, report);
            }
        }

        results.Line($"Files in Summary.ResultsDirectoryPath: {string.Join(", ", Directory.GetFiles(parser.ResultsDirectoryPath).Select(Path.GetFileName))}");
        cases.Reports.Should().HaveCount(6);
    }

    private static void Write(Results results, Summary summary, BenchmarkReport report)
    {
        var benchmarkCase = report.BenchmarkCase;
        var statistics = report.ResultStatistics!;
        results.Line($"{benchmarkCase.Descriptor.WorkloadMethod.Name}: DisplayInfo \"{benchmarkCase.DisplayInfo}\"");
        results.Line($"  Parameters: {string.Join(", ", benchmarkCase.Parameters.Items.Select(item => $"{item.Name} = {item.Value} (IsArgument {item.IsArgument})"))}");
        results.Line($"  Descriptor.Baseline {benchmarkCase.Descriptor.Baseline}, Summary.IsBaseline {summary.IsBaseline(benchmarkCase)}");
        results.Line($"  ResultStatistics: N {statistics.N}, Mean {statistics.Mean:F3}, Median {statistics.Median:F3}, StandardError {statistics.StandardError:F3}, StandardDeviation {statistics.StandardDeviation:F3}, Min {statistics.Min:F3}, Max {statistics.Max:F3}");
        results.Line($"  ResultStatistics.ConfidenceInterval (legacy): Margin {statistics.ConfidenceInterval.Margin:F3}, Level {statistics.ConfidenceInterval.Level}");
        var interval = statistics.GetConfidenceInterval(ConfidenceLevel.L999);
        results.Line($"  GetConfidenceInterval(L999): Lower {interval.Lower:F3}, Upper {interval.Upper:F3}, Margin {interval.Margin:F3}");
        results.Line($"  Percentiles: P0 {statistics.Percentiles.P0:F3}, P50 {statistics.Percentiles.P50:F3}, P90 {statistics.Percentiles.P90:F3}, P95 {statistics.Percentiles.P95:F3}, P100 {statistics.Percentiles.P100:F3}, Percentile(99) {statistics.Percentiles.Percentile(99):F3}");
        results.Line($"  OriginalValues: {string.Join(", ", statistics.OriginalValues.Select(value => value.ToString("F2")))}");
        results.Line($"  GcStats: Gen0Collections {report.GcStats.Gen0Collections}, Gen1Collections {report.GcStats.Gen1Collections}, Gen2Collections {report.GcStats.Gen2Collections}, TotalOperations {report.GcStats.TotalOperations}, GetBytesAllocatedPerOperation {report.GcStats.GetBytesAllocatedPerOperation(benchmarkCase)}");
        results.Line($"  Metrics: {string.Join(", ", report.Metrics.Select(metric => $"{metric.Key} = {metric.Value.Value} ({metric.Value.Descriptor.Legend})"))}");
        var workload = report.AllMeasurements.Where(measurement => measurement.IterationMode == IterationMode.Workload).GroupBy(measurement => measurement.IterationStage).Select(group => $"{group.Key} {group.Count()}");
        results.Line($"  AllMeasurements of the workload: {string.Join(", ", workload)}; GetResultRuns() {report.GetResultRuns().Count}");
        results.Line($"  Columns: Mean \"{StatisticColumn.Mean.GetValue(summary, benchmarkCase)}\", Error \"{StatisticColumn.Error.GetValue(summary, benchmarkCase)}\", Ratio \"{BaselineRatioColumn.RatioMean.GetValue(summary, benchmarkCase)}\"");
    }
}
