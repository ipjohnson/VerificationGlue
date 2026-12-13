using BenchmarkDotNet.Loggers;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace BenchmarkSpike;

/// <summary>
/// Question 1: does the in-process toolchain run inside a test under Microsoft.Testing.Platform, and how long does
/// each job take? The class runs alone, as [BenchmarkTest&lt;T&gt;] will.
/// </summary>
[ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]
public class ToolchainTests
{
    [VerifyTest]
    [Row("emit", "dry")]
    [Row("emit", "test5")]
    [Row("emit", "test7")]
    [Row("emit", "test15")]
    [Row("emit", "short")]
    [Row("noemit", "short")]
    [Row("emit", "default")]
    public void Runs_ParserBenchmarks_in_process(string toolchain, string job, ITestOutput output)
    {
        using var results = new Results(output, $"toolchain-{toolchain}-{job}");
        var logger = new MemoryLogger();
        var config = Bdn.Config(Bdn.Named(job), Bdn.Toolchain(toolchain), logger, []);

        var summary = Bdn.Run<ParserBenchmarks>(results, config);

        results.Line($"Environment.ProcessId {Environment.ProcessId}, TestContext.Current set: {TestContext.Current is not null}");
        results.Line($"BenchmarkDotNet log: {logger.Text.Split('\n').Length} lines");
        results.Line($"Summary.ResultsDirectoryPath {Relative(summary.ResultsDirectoryPath)}");
        results.Line($"Summary.LogFilePath {Relative(summary.LogFilePath)}");
        foreach (var report in summary.Reports)
        {
            results.Line($"  {report.BenchmarkCase.Descriptor.WorkloadMethod.Name}: Success {report.Success}, N {report.ResultStatistics?.N}, mean {report.ResultStatistics?.Mean:F2} ns, allocated {report.GcStats.GetBytesAllocatedPerOperation(report.BenchmarkCase)} B/op");
        }

        if (job == "short")
        {
            results.Line("The log's summary table:");
            foreach (var line in logger.Text.Split('\n').SkipWhile(line => !line.StartsWith("| Method", StringComparison.Ordinal)).TakeWhile(line => line.StartsWith('|')))
            {
                results.Line("  " + line.TrimEnd());
            }
        }

        summary.Reports.Should().HaveCount(2);
        summary.Reports.Should().OnlyContain(report => report.Success);
    }

    /// <summary>A filter that names one method runs only that method's cases.</summary>
    [VerifyTest]
    public void A_filter_runs_only_the_named_method(ITestOutput output)
    {
        using var results = new Results(output, "toolchain-filter");
        var config = Bdn.Config(Bdn.Named("test5"), Bdn.Toolchain("emit"), new MemoryLogger(), [nameof(ParserBenchmarks.Parse)]);

        var summary = Bdn.Run<ParserBenchmarks>(results, config);

        results.Line("Methods run: " + string.Join(", ", summary.Reports.Select(report => report.BenchmarkCase.Descriptor.WorkloadMethod.Name)));
        summary.Reports.Should().ContainSingle();
    }

    /// <summary>BenchmarkDotNet's console logger writes through Console, which the runner sends to the test's output.</summary>
    [VerifyTest]
    public void The_console_logger_runs_inside_the_test(ITestOutput output)
    {
        using var results = new Results(output, "toolchain-console");
        var config = Bdn.Config(Bdn.Named("dry"), Bdn.Toolchain("emit"), ConsoleLogger.Default, []);
        var before = Console.Out;

        var summary = Bdn.Run<ParserBenchmarks>(results, config);

        results.Line($"Console.Out during the test: {before.GetType().FullName}");
        summary.Reports.Should().OnlyContain(report => report.Success);
    }

    private static string Relative(string path) =>
        Path.GetRelativePath(Path.GetDirectoryName(typeof(ToolchainTests).Assembly.Location)!, path);
}
