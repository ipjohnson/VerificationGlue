using System;
using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Reports;

namespace VerificationGlue.Tests.Benchmarks;

/// <summary>
/// One BenchmarkDotNet run of a benchmark class: a <see cref="BenchmarkResult"/> for each method that ran, and
/// BenchmarkDotNet's <see cref="BenchmarkDotNet.Reports.Summary"/>. A test parameter of this type binds to the run of
/// the test's <see cref="BenchmarkTestAttribute{T}"/>, whatever its name.
/// </summary>
public sealed class BenchmarkRun
{
    private BenchmarkRun(Type benchmarkType, Summary summary, IReadOnlyList<BenchmarkResult> results, string? reportPath)
    {
        BenchmarkType = benchmarkType;
        Summary = summary;
        Results = results;
        ReportPath = reportPath;
    }

    /// <summary>The benchmark class that ran.</summary>
    public Type BenchmarkType { get; }

    /// <summary>A result for each <c>[Benchmark]</c> method that ran, in the order of <see cref="BenchmarkType"/>.</summary>
    public IReadOnlyList<BenchmarkResult> Results { get; }

    /// <summary>The result of the <c>[Benchmark(Baseline = true)]</c> method, or null when none ran.</summary>
    public BenchmarkResult? Baseline => Results.FirstOrDefault(result => result.IsBaseline);

    /// <summary>BenchmarkDotNet's summary of the run, for what the results do not wrap.</summary>
    public Summary Summary { get; }

    /// <summary>
    /// The path of BenchmarkDotNet's GitHub Markdown report, or null when it wrote none. The file stays until the
    /// test session ends, and each test of the run has a copy among its result files.
    /// </summary>
    public string? ReportPath { get; }

    /// <summary>The result of <paramref name="method"/>, by its name, ignoring case when no name equals it.</summary>
    /// <param name="method">The name of a <c>[Benchmark]</c> method that ran.</param>
    /// <exception cref="KeyNotFoundException">No method of that name ran. The message lists the methods that did.</exception>
    public BenchmarkResult this[string method]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(method);
            return Find(method) ?? throw new KeyNotFoundException(
                $"{BenchmarkType.Name} ran no method named {method}. The run holds {BenchmarkSession.List(Results.Select(result => result.Method))}.");
        }
    }

    /// <inheritdoc/>
    public override string ToString() => $"{BenchmarkType.Name}: {BenchmarkSession.List(Results.Select(result => result.Method))}";

    internal static BenchmarkRun From(Type type, Summary summary, IReadOnlyList<string> methods, string? reportPath, bool nonOptimized)
    {
        var results = methods
            .Select(method => (Method: method, Reports: summary.Reports.Where(report => report.BenchmarkCase.Descriptor.WorkloadMethod.Name == method).ToArray()))
            .Where(entry => entry.Reports.Length > 0)
            .Select(entry => new BenchmarkResult(
                type,
                entry.Method,
                entry.Reports.Select(report => new BenchmarkCaseResult(report, summary, reportPath, nonOptimized)).ToArray(),
                entry.Reports[0].BenchmarkCase.Descriptor.Baseline))
            .ToArray();
        return new BenchmarkRun(type, summary, results, reportPath);
    }

    /// <summary>The result whose method has the name, or the one result whose name differs only in case, or null.</summary>
    internal BenchmarkResult? Find(string method)
    {
        if (Results.FirstOrDefault(result => result.Method == method) is { } exact)
        {
            return exact;
        }

        var matches = Results.Where(result => string.Equals(result.Method, method, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}
