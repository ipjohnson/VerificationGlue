using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Filters;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Perfolizer.Horology;
using VerificationGlue.Tests;

namespace VerificationGlue.Tests.Benchmarks;

/// <summary>
/// One BenchmarkDotNet run of a benchmark class, kept on the assembly scope for each key, and the folder of its
/// artifacts, which it deletes when the scope disposes it. A run that failed keeps its message, and each test of its
/// key fails with it.
/// </summary>
internal sealed partial class BenchmarkSession : IDisposable
{
    internal const string NativeAotReason = "Skipped under Native AOT. BenchmarkDotNet's in-process toolchain needs the JIT.";

    private readonly DirectoryInfo _folder;

    private BenchmarkSession(DirectoryInfo folder, BenchmarkRun? run, string? failure, Exception? thrown, string? reportPath, string? logPath)
    {
        _folder = folder;
        Run = run;
        Failure = failure;
        Thrown = thrown;
        ReportPath = reportPath;
        LogPath = logPath;
    }

    /// <summary>The run, or null when it failed.</summary>
    public BenchmarkRun? Run { get; }

    /// <summary>Why the run failed, with BenchmarkDotNet's messages, or null.</summary>
    public string? Failure { get; }

    /// <summary>The exception that BenchmarkDotNet threw, or null.</summary>
    public Exception? Thrown { get; }

    /// <summary>The GitHub Markdown report, or null when BenchmarkDotNet wrote none.</summary>
    public string? ReportPath { get; }

    /// <summary>BenchmarkDotNet's log, or null when it wrote none.</summary>
    public string? LogPath { get; }

    /// <summary>
    /// Skips the test when it cannot run here, checks the filter and the <see cref="BenchmarkResult"/> parameters,
    /// gets the run of the key or starts it, and gives the test the report and the log.
    /// </summary>
    /// <exception cref="SkipException">In a Native AOT binary, or in a non-optimized build without <paramref name="runNonOptimized"/>.</exception>
    /// <exception cref="InvalidOperationException">A name of the filter or a parameter fits no method, or the run failed.</exception>
    public static async ValueTask<BenchmarkRun> GetRunAsync(TestContext context, Type type, IReadOnlyList<string> filter, BenchmarkJob job, bool runNonOptimized)
    {
        if (NativeAot.Skip)
        {
            Skip.Test(NativeAotReason);
        }

        if (!runNonOptimized && NonOptimizedReason(type) is { } reason)
        {
            Skip.Test(reason);
        }

        var all = BenchmarkMethods(type);
        var selected = Select(type, all, filter);
        CheckParameters(type, all, selected, context.Parameters);

        var assembly = context.Scope;
        while (assembly.Parent is { } parent)
        {
            assembly = parent;
        }

        var key = new RunKey(type, string.Join(",", selected.Order(StringComparer.Ordinal)), job, runNonOptimized);
        var session = await assembly.GetOrStartAsync<BenchmarkSession>(key, owner => ValueTask.FromResult(Start(owner.Output, type, selected, job, runNonOptimized)));
        session.Publish(context, type);
        if (session.Run is null)
        {
            throw new InvalidOperationException(session.Failure, session.Thrown);
        }

        return session.Run;
    }

    public void Dispose()
    {
        if (_folder.Exists)
        {
            _folder.Delete(recursive: true);
        }
    }

    /// <summary>
    /// The reason to skip a benchmark of <paramref name="type"/>: the first non-optimized assembly among its own and
    /// the ones it references, as BenchmarkDotNet's <c>JitOptimizationsValidator</c> reads them, or null.
    /// </summary>
    internal static string? NonOptimizedReason(Type type)
    {
        const string Fix = "Build with -c Release, or set RunNonOptimized = true on [BenchmarkTest].";
        var own = type.Assembly;
        if (IsNonOptimized(own))
        {
            return $"Skipped because {type.Name} is in a non-optimized build of {Describe(own)}. {Fix}";
        }

        foreach (var name in own.GetReferencedAssemblies())
        {
            Assembly referenced;
            try
            {
                referenced = Assembly.Load(name);
            }
            catch (Exception failure) when (failure is FileNotFoundException or FileLoadException or BadImageFormatException)
            {
                continue;
            }

            if (IsNonOptimized(referenced))
            {
                return $"Skipped because {type.Name} is in {own.GetName().Name}, which references a non-optimized build of {Describe(referenced)}. {Fix}";
            }
        }

        return null;
    }

    private static bool IsNonOptimized(Assembly assembly) =>
        assembly.GetCustomAttribute<DebuggableAttribute>() is { IsJITOptimizerDisabled: true };

    private static string Describe(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyConfigurationAttribute>() is { Configuration: { Length: > 0 } configuration }
            ? $"{assembly.GetName().Name} ({configuration})"
            : assembly.GetName().Name!;

    /// <summary>The names of the <c>[Benchmark]</c> methods of <paramref name="type"/>, in the order reflection gives them.</summary>
    private static string[] BenchmarkMethods(Type type)
    {
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
            .Where(method => method.IsDefined(typeof(BenchmarkAttribute), inherit: true))
            .Select(method => method.Name)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return methods.Length > 0
            ? methods
            : throw new InvalidOperationException($"[BenchmarkTest<{type.Name}>] runs {type.FullName}, which has no [Benchmark] method.");
    }

    private static string[] Select(Type type, string[] all, IReadOnlyList<string> filter)
    {
        foreach (var name in filter)
        {
            if (!all.Contains(name, StringComparer.Ordinal))
            {
                throw new InvalidOperationException(
                    $"[BenchmarkTest<{type.Name}>] names {name}, which is not a [Benchmark] method of {type.Name}. Its [Benchmark] methods are {List(all)}.");
            }
        }

        return filter.Count == 0 ? all : all.Where(name => filter.Contains(name, StringComparer.Ordinal)).ToArray();
    }

    /// <summary>Fails a <see cref="BenchmarkResult"/> parameter that does not name exactly one method of the run.</summary>
    private static void CheckParameters(Type type, string[] all, string[] selected, IReadOnlyList<TestParameter> parameters)
    {
        foreach (var parameter in parameters)
        {
            if (parameter.Type != typeof(BenchmarkResult))
            {
                continue;
            }

            var matches = selected.Where(method => string.Equals(method, parameter.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 1)
            {
                continue;
            }

            if (matches.Length > 1)
            {
                throw new InvalidOperationException(
                    $"The parameter {parameter.Name} matches {List(matches)} of {type.Name}, whose names differ only in case. " +
                    $"Take a BenchmarkRun parameter and read run[\"{matches[0]}\"] instead.");
            }

            var outside = all.FirstOrDefault(method => string.Equals(method, parameter.Name, StringComparison.OrdinalIgnoreCase));
            throw new InvalidOperationException(outside is not null
                ? $"The parameter {parameter.Name} names {type.Name}.{outside}, but the filter of [BenchmarkTest<{type.Name}>] leaves it out. " +
                  $"The run holds {List(selected)}. Add {outside} to the filter or remove the parameter."
                : $"The parameter {parameter.Name} names no [Benchmark] method of {type.Name}. A BenchmarkResult parameter binds to the method " +
                  $"of its name, ignoring case. The run holds {List(selected)}.");
        }
    }

    internal static string List(IEnumerable<string> names) => string.Join(", ", names);

    private static BenchmarkSession Start(ITestOutput output, Type type, string[] selected, BenchmarkJob job, bool runNonOptimized)
    {
        var folder = Directory.CreateTempSubdirectory("vg-benchmarks-");
        var logger = new OutputLogger(output);
        var config = Config(folder.FullName, logger, selected, job, runNonOptimized);
        var watch = Stopwatch.StartNew();
        Summary summary;
        try
        {
            summary = BenchmarkRunner.Run(type, config);
        }
        catch (Exception failure)
        {
            logger.Flush();
            return new BenchmarkSession(folder, null, $"BenchmarkDotNet threw while it ran {type.Name}: {failure.Message}", failure, null, null);
        }

        logger.Flush();
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Ran BenchmarkDotNet on {type.Name} ({List(selected)}) with the {job} job in {watch.Elapsed.TotalSeconds:F1} s."));

        var reportPath = Directory.Exists(summary.ResultsDirectoryPath)
            ? Directory.GetFiles(summary.ResultsDirectoryPath, "*-report-github.md").FirstOrDefault()
            : null;
        var logPath = File.Exists(summary.LogFilePath) ? summary.LogFilePath : null;
        var message = FailureOf(type, summary, logger.Problems);
        return message is not null
            ? new BenchmarkSession(folder, null, message, null, reportPath, logPath)
            : new BenchmarkSession(folder, BenchmarkRun.From(type, summary, selected, reportPath, runNonOptimized && NonOptimizedReason(type) is not null), null, null, reportPath, logPath);
    }

    /// <summary>
    /// The message of a run with a validation error or a case that did not succeed, or null. The message of a case
    /// that did not succeed ends with the exceptions and errors of BenchmarkDotNet's log.
    /// </summary>
    private static string? FailureOf(Type type, Summary summary, IReadOnlyList<string> problems)
    {
        var text = new StringBuilder();
        if (summary.ValidationErrors.Length > 0)
        {
            text.Append(summary.HasCriticalValidationErrors
                ? $"BenchmarkDotNet did not run {type.Name}, because its validators reported errors:"
                : $"BenchmarkDotNet ran {type.Name}, but its validators reported errors:");
            foreach (var error in summary.ValidationErrors)
            {
                text.Append("\n- ").Append(error.Message.Trim());
            }
        }
        else if (summary.Reports.Length == 0)
        {
            text.Append($"BenchmarkDotNet ran no case of {type.Name}.");
        }

        var failed = summary.Reports.Where(report => !report.Success).Select(report => report.BenchmarkCase.DisplayInfo).ToArray();
        if (failed.Length > 0)
        {
            text.Append(text.Length > 0 ? "\n" : "").Append($"BenchmarkDotNet ran {type.Name}, but these cases did not succeed: {List(failed)}.");
        }

        if (text.Length == 0)
        {
            return null;
        }

        if (summary.ValidationErrors.Length == 0 && problems.Count > 0)
        {
            text.Append("\nBenchmarkDotNet's log has:");
            foreach (var problem in problems.Distinct(StringComparer.Ordinal))
            {
                text.Append("\n  ").Append(problem);
            }
        }

        return text.ToString();
    }

    private static ManualConfig Config(string artifacts, ILogger logger, string[] selected, BenchmarkJob job, bool runNonOptimized)
    {
        var config = ManualConfig.CreateEmpty()
            .AddJob(Job(job).WithToolchain(InProcessEmitToolchain.Instance))
            .AddDiagnoser(MemoryDiagnoser.Default)
            .AddColumnProvider(DefaultColumnProviders.Instance)
            .AddExporter(MarkdownExporter.GitHub)
            .AddLogger(logger)
            .AddFilter(new SimpleFilter(benchmarkCase => selected.Contains(benchmarkCase.Descriptor.WorkloadMethod.Name, StringComparer.Ordinal)))
            .WithArtifactsPath(artifacts);
        return runNonOptimized ? config.WithOptions(ConfigOptions.DisableOptimizationsValidator) : config;
    }

    private static Job Job(BenchmarkJob job) => job switch
    {
        BenchmarkJob.Test => BenchmarkDotNet.Jobs.Job.Default
            .WithWarmupCount(1)
            .WithIterationCount(15)
            .WithIterationTime(TimeInterval.FromMilliseconds(50))
            .WithId("Test"),
        BenchmarkJob.Short => BenchmarkDotNet.Jobs.Job.ShortRun,
        BenchmarkJob.Default => BenchmarkDotNet.Jobs.Job.Default,
        _ => throw new ArgumentOutOfRangeException(nameof(job), job, "BenchmarkJob has no such value."),
    };

    /// <summary>Writes BenchmarkDotNet's report to the test's output and attaches the report and the log.</summary>
    private void Publish(TestContext context, Type type)
    {
        if (ReportPath is not null)
        {
            context.Output.WriteLine(File.ReadAllText(ReportPath).TrimEnd());
            context.AddFile(ReportPath, $"BenchmarkDotNet's report of {type.Name}");
        }

        if (LogPath is not null)
        {
            context.AddFile(LogPath, $"BenchmarkDotNet's log of the run of {type.Name}");
        }
    }

    /// <summary>The run's key: the class, the names of the methods it runs in order, the job, and whether it runs non-optimized.</summary>
    private sealed record RunKey(Type Type, string Methods, BenchmarkJob Job, bool RunNonOptimized)
    {
        public override string ToString() => $"{Type.Name}({Methods}) {Job}{(RunNonOptimized ? " non-optimized" : "")}";
    }

    /// <summary>
    /// Writes BenchmarkDotNet's log to the output of the test that started the run, a line at a time. It keeps the
    /// error lines and the first line of each exception, which the in-process toolchain logs as ordinary text.
    /// </summary>
    private sealed partial class OutputLogger(ITestOutput output) : ILogger
    {
        private readonly StringBuilder _line = new();
        private readonly List<string> _problems = [];
        private bool _lineHasError;

        public string Id => nameof(OutputLogger);

        public int Priority => 0;

        public IReadOnlyList<string> Problems => _problems;

        public void Write(LogKind logKind, string text)
        {
            _line.Append(text);
            _lineHasError |= logKind == LogKind.Error;
        }

        public void WriteLine() => EndLine();

        public void WriteLine(LogKind logKind, string text)
        {
            Write(logKind, text);
            EndLine();
        }

        public void Flush()
        {
            if (_line.Length > 0)
            {
                EndLine();
            }
        }

        private void EndLine()
        {
            var line = _line.ToString();
            output.WriteLine(line);
            if ((_lineHasError || ExceptionLine().IsMatch(line)) && line.Trim().Length > 0)
            {
                _problems.Add(line.Trim());
            }

            _line.Clear();
            _lineHasError = false;
        }

        [GeneratedRegex(@"^\s*(---> )?[A-Za-z_][\w.]*Exception: ")]
        private static partial Regex ExceptionLine();
    }
}
