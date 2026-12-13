using System;
using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Reports;

namespace VerificationGlue.Tests.Benchmarks;

/// <summary>
/// What BenchmarkDotNet measured for one <c>[Benchmark]</c> method. A method runs once for each case, one for each
/// combination of its <c>[Params]</c> and <c>[Arguments]</c> values, and <see cref="Cases"/> holds each. The value
/// properties read the method's only case, and throw on a method with more than one.
/// </summary>
public sealed class BenchmarkResult
{
    internal BenchmarkResult(Type benchmarkType, string method, IReadOnlyList<BenchmarkCaseResult> cases, bool isBaseline)
    {
        BenchmarkType = benchmarkType;
        Method = method;
        Cases = cases;
        IsBaseline = isBaseline;
    }

    /// <summary>The benchmark class.</summary>
    public Type BenchmarkType { get; }

    /// <summary>The name of the <c>[Benchmark]</c> method.</summary>
    public string Method { get; }

    /// <summary>A result for each case of the method, in BenchmarkDotNet's order.</summary>
    public IReadOnlyList<BenchmarkCaseResult> Cases { get; }

    /// <summary>True for the <c>[Benchmark(Baseline = true)]</c> method.</summary>
    public bool IsBaseline { get; }

    /// <summary>BenchmarkDotNet's report of the only case.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public BenchmarkReport Report => Single(nameof(Report)).Report;

    /// <summary>The mean time of an operation of the only case, in nanoseconds.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public double Mean => Single(nameof(Mean)).Mean;

    /// <summary>The median time of an operation of the only case, in nanoseconds.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public double Median => Single(nameof(Median)).Median;

    /// <summary>The standard deviation of the time of an operation of the only case, in nanoseconds.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public double StdDev => Single(nameof(StdDev)).StdDev;

    /// <summary>Half of the 99.9% confidence interval of <see cref="Mean"/> of the only case, in nanoseconds: BenchmarkDotNet's Error column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public double Error => Single(nameof(Error)).Error;

    /// <summary>The iterations of the only case that BenchmarkDotNet kept after it removed the outliers.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public int Iterations => Single(nameof(Iterations)).Iterations;

    /// <summary>The bytes that an operation of the only case allocated: BenchmarkDotNet's Allocated column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public long Allocated => Single(nameof(Allocated)).Allocated;

    /// <summary>Generation 0 collections for each 1,000 operations of the only case: BenchmarkDotNet's Gen0 column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public double Gen0 => Single(nameof(Gen0)).Gen0;

    /// <summary>Generation 1 collections for each 1,000 operations of the only case: BenchmarkDotNet's Gen1 column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public double Gen1 => Single(nameof(Gen1)).Gen1;

    /// <summary>Generation 2 collections for each 1,000 operations of the only case: BenchmarkDotNet's Gen2 column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public double Gen2 => Single(nameof(Gen2)).Gen2;

    /// <inheritdoc/>
    public override string ToString() => $"{BenchmarkType.Name}.{Method}";

    private BenchmarkCaseResult Single(string property) =>
        Cases.Count == 1
            ? Cases[0]
            : throw new InvalidOperationException(
                $"{BenchmarkType.Name}.{Method} has {Cases.Count} cases, so {property} has no single value. " +
                $"Read {property} on each of Cases: {BenchmarkSession.List(Cases.Select(item => item.ParameterText))}.");
}

/// <summary>What BenchmarkDotNet measured for one case of a <c>[Benchmark]</c> method.</summary>
public sealed class BenchmarkCaseResult
{
    internal BenchmarkCaseResult(BenchmarkReport report)
    {
        Report = report;
        Parameters = report.BenchmarkCase.Parameters.Items.ToDictionary(item => item.Name, item => (object?)item.Value, StringComparer.Ordinal);
    }

    /// <summary>The name of the <c>[Benchmark]</c> method.</summary>
    public string Method => Report.BenchmarkCase.Descriptor.WorkloadMethod.Name;

    /// <summary>BenchmarkDotNet's name of the case, such as <c>CaseBenchmarks.Allocate: Test(...) [Size=16]</c>.</summary>
    public string DisplayInfo => Report.BenchmarkCase.DisplayInfo;

    /// <summary>Each <c>[Params]</c> and <c>[Arguments]</c> value of the case by its name. An argument has the name of the method's parameter.</summary>
    public IReadOnlyDictionary<string, object?> Parameters { get; }

    /// <summary>BenchmarkDotNet's report of the case, for what this type does not wrap.</summary>
    public BenchmarkReport Report { get; }

    /// <summary>The mean time of an operation, in nanoseconds.</summary>
    public double Mean => Statistics.Mean;

    /// <summary>The median time of an operation, in nanoseconds.</summary>
    public double Median => Statistics.Median;

    /// <summary>The standard deviation of the time of an operation, in nanoseconds.</summary>
    public double StdDev => Statistics.StandardDeviation;

    /// <summary>Half of the 99.9% confidence interval of <see cref="Mean"/>, in nanoseconds: BenchmarkDotNet's Error column.</summary>
    public double Error => Statistics.ConfidenceInterval.Margin;

    /// <summary>The iterations that BenchmarkDotNet kept after it removed the outliers.</summary>
    public int Iterations => Statistics.N;

    /// <summary>The bytes that an operation allocated: BenchmarkDotNet's Allocated column.</summary>
    /// <exception cref="InvalidOperationException">BenchmarkDotNet measured no allocations for the case.</exception>
    public long Allocated => Report.GcStats.GetBytesAllocatedPerOperation(Report.BenchmarkCase)
        ?? throw new InvalidOperationException($"BenchmarkDotNet measured no allocations for {DisplayInfo}.");

    /// <summary>Generation 0 collections for each 1,000 operations: BenchmarkDotNet's Gen0 column.</summary>
    public double Gen0 => PerThousand(Report.GcStats.Gen0Collections);

    /// <summary>Generation 1 collections for each 1,000 operations: BenchmarkDotNet's Gen1 column.</summary>
    public double Gen1 => PerThousand(Report.GcStats.Gen1Collections);

    /// <summary>Generation 2 collections for each 1,000 operations: BenchmarkDotNet's Gen2 column.</summary>
    public double Gen2 => PerThousand(Report.GcStats.Gen2Collections);

    /// <summary>The parameters as BenchmarkDotNet shows them, such as <c>[Size=16]</c>, or the method's name for a case without any.</summary>
    internal string ParameterText =>
        Parameters.Count == 0 ? Method : "[" + BenchmarkSession.List(Parameters.Select(parameter => $"{parameter.Key}={parameter.Value}")) + "]";

    private BenchmarkDotNet.Mathematics.Statistics Statistics => Report.ResultStatistics
        ?? throw new InvalidOperationException($"BenchmarkDotNet has no statistics for {DisplayInfo}.");

    /// <inheritdoc/>
    public override string ToString() => DisplayInfo;

    private double PerThousand(int collections) =>
        Report.GcStats.TotalOperations == 0 ? 0 : collections * 1000.0 / Report.GcStats.TotalOperations;
}
