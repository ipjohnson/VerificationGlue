using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Filters;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using BenchmarkDotNet.Toolchains.InProcess.NoEmit;
using Perfolizer.Horology;

namespace BenchmarkSpike;

/// <summary>Builds the configs the tests run and writes what a summary holds.</summary>
public static class Bdn
{
    /// <summary>A job with fewer and shorter iterations than <see cref="Job.ShortRun"/>, to fit a test's time limit.</summary>
    public static Job TestJob(int iterations) => Job.Default
        .WithWarmupCount(1)
        .WithIterationCount(iterations)
        .WithIterationTime(TimeInterval.FromMilliseconds(50))
        .WithId($"Test{iterations}");

    public static Job Named(string job) => job switch
    {
        "dry" => Job.Dry,
        "short" => Job.ShortRun,
        "default" => Job.Default,
        _ when job.StartsWith("test", StringComparison.Ordinal) => TestJob(int.Parse(job[4..], CultureInfo.InvariantCulture)),
        _ => throw new ArgumentOutOfRangeException(nameof(job), job, null),
    };

    public static IToolchain Toolchain(string toolchain) => toolchain switch
    {
        "emit" => InProcessEmitToolchain.Instance,
        "noemit" => InProcessNoEmitToolchain.Instance,
        _ => throw new ArgumentOutOfRangeException(nameof(toolchain), toolchain, null),
    };

    /// <summary>
    /// A config with no default validators, loggers or exporters but the ones added here. BenchmarkDotNet adds its
    /// mandatory validators to every config.
    /// </summary>
    public static ManualConfig Config(Job job, IToolchain toolchain, ILogger logger, string[] methods, [CallerFilePath] string source = "")
    {
        var config = ManualConfig.CreateEmpty()
            .AddJob(job.WithToolchain(toolchain))
            .AddDiagnoser(MemoryDiagnoser.Default)
            .AddColumnProvider(DefaultColumnProviders.Instance)
            .AddExporter(MarkdownExporter.GitHub)
            .AddLogger(logger)
            .WithArtifactsPath(Path.Combine(Path.GetDirectoryName(source)!, "bin", "BenchmarkDotNet.Artifacts"));
        if (methods.Length > 0)
        {
            config.AddFilter(new SimpleFilter(benchmarkCase => methods.Contains(benchmarkCase.Descriptor.WorkloadMethod.Name)));
        }

        return config;
    }

    /// <summary>Runs <typeparamref name="T"/> and writes the time it took and each validation error.</summary>
    public static Summary Run<T>(Results results, IConfig config)
    {
        var watch = Stopwatch.StartNew();
        var summary = BenchmarkRunner.Run<T>(config);
        results.Line($"BenchmarkRunner.Run<{typeof(T).Name}>: {watch.Elapsed.TotalSeconds:F2} s wall, Summary.TotalTime {summary.TotalTime.TotalSeconds:F2} s, {summary.Reports.Length} reports, {summary.Reports.Count(report => report.Success)} succeeded");
        results.Line($"  HasCriticalValidationErrors {summary.HasCriticalValidationErrors}, ValidationErrors {summary.ValidationErrors.Length}");
        foreach (var error in summary.ValidationErrors)
        {
            results.Line($"  validation: IsCritical {error.IsCritical}: {error.Message.ReplaceLineEndings(" ")}");
        }

        return summary;
    }
}

/// <summary>Keeps BenchmarkDotNet's log in memory, so the test can count it and write a part of it.</summary>
public sealed class MemoryLogger : ILogger
{
    private readonly StringWriter _text = new();

    public string Id => nameof(MemoryLogger);

    public int Priority => 0;

    public string Text => _text.ToString();

    public void Write(LogKind logKind, string text) => _text.Write(text);

    public void WriteLine() => _text.WriteLine();

    public void WriteLine(LogKind logKind, string text) => _text.WriteLine(text);

    public void Flush()
    {
    }
}
