using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using BenchmarkDotNet.Attributes;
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
    public BenchmarkValue<double> Mean => Single(nameof(Mean)).Mean;

    /// <summary>The median time of an operation of the only case, in nanoseconds.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public BenchmarkValue<double> Median => Single(nameof(Median)).Median;

    /// <summary>The standard deviation of the time of an operation of the only case, in nanoseconds.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public BenchmarkValue<double> StdDev => Single(nameof(StdDev)).StdDev;

    /// <summary>Half of the 99.9% confidence interval of <see cref="Mean"/> of the only case, in nanoseconds: BenchmarkDotNet's Error column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public BenchmarkValue<double> Error => Single(nameof(Error)).Error;

    /// <summary>The iterations of the only case that BenchmarkDotNet kept after it removed the outliers.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public BenchmarkValue<int> Iterations => Single(nameof(Iterations)).Iterations;

    /// <summary>The bytes that an operation of the only case allocated: BenchmarkDotNet's Allocated column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public BenchmarkValue<long> Allocated => Single(nameof(Allocated)).Allocated;

    /// <summary>Generation 0 collections for each 1,000 operations of the only case: BenchmarkDotNet's Gen0 column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public BenchmarkValue<double> Gen0 => Single(nameof(Gen0)).Gen0;

    /// <summary>Generation 1 collections for each 1,000 operations of the only case: BenchmarkDotNet's Gen1 column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public BenchmarkValue<double> Gen1 => Single(nameof(Gen1)).Gen1;

    /// <summary>Generation 2 collections for each 1,000 operations of the only case: BenchmarkDotNet's Gen2 column.</summary>
    /// <exception cref="InvalidOperationException">The method has more than one case. The message lists them.</exception>
    public BenchmarkValue<double> Gen2 => Single(nameof(Gen2)).Gen2;

    /// <summary>
    /// The time of the only case over the time of the baseline: BenchmarkDotNet's Ratio column. 0.8 means the case
    /// takes 80% of the baseline's time.
    /// </summary>
    /// <exception cref="InvalidOperationException">The method has more than one case, or no baseline ran. The message says which.</exception>
    public BenchmarkValue<double> Ratio => Single(nameof(Ratio)).Ratio;

    /// <inheritdoc/>
    public override string ToString() => $"{BenchmarkType.Name}.{Method}";

    /// <summary>The only case, or an exception that says to read <paramref name="property"/> on each of <see cref="Cases"/>.</summary>
    internal BenchmarkCaseResult Single(string property) =>
        Cases.Count == 1
            ? Cases[0]
            : throw new InvalidOperationException(
                $"{BenchmarkType.Name}.{Method} has {Cases.Count} cases, so {property} has no single value. " +
                $"Read {property} on each of Cases: {BenchmarkSession.List(Cases.Select(item => item.ParameterText))}.");

    /// <summary>The only case, or an exception that says <paramref name="reason"/> and lists the cases to use instead.</summary>
    internal BenchmarkCaseResult SingleCase(string reason, string fix) =>
        Cases.Count == 1
            ? Cases[0]
            : throw new InvalidOperationException(
                $"{BenchmarkType.Name}.{Method} has {Cases.Count} cases, so {reason}. {fix} each of Cases: {BenchmarkSession.List(Cases.Select(item => item.ParameterText))}.");
}

/// <summary>What BenchmarkDotNet measured for one case of a <c>[Benchmark]</c> method.</summary>
public sealed class BenchmarkCaseResult
{
    private readonly Summary _summary;
    private readonly string? _reportName;
    private readonly bool _nonOptimized;
    private string? _detail;

    internal BenchmarkCaseResult(BenchmarkReport report, Summary summary, string? reportPath, bool nonOptimized)
    {
        Report = report;
        _summary = summary;
        _reportName = reportPath is null ? null : Path.GetFileName(reportPath);
        _nonOptimized = nonOptimized;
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
    public BenchmarkValue<double> Mean => new(Statistics.Mean, this);

    /// <summary>The median time of an operation, in nanoseconds.</summary>
    public BenchmarkValue<double> Median => new(Statistics.Median, this);

    /// <summary>The standard deviation of the time of an operation, in nanoseconds.</summary>
    public BenchmarkValue<double> StdDev => new(Statistics.StandardDeviation, this);

    /// <summary>Half of the 99.9% confidence interval of <see cref="Mean"/>, in nanoseconds: BenchmarkDotNet's Error column.</summary>
    public BenchmarkValue<double> Error => new(Statistics.ConfidenceInterval.Margin, this);

    /// <summary>The iterations that BenchmarkDotNet kept after it removed the outliers.</summary>
    public BenchmarkValue<int> Iterations => new(Statistics.N, this);

    /// <summary>The bytes that an operation allocated: BenchmarkDotNet's Allocated column.</summary>
    /// <exception cref="InvalidOperationException">BenchmarkDotNet measured no allocations for the case.</exception>
    public BenchmarkValue<long> Allocated => new(AllocatedBytes, this);

    /// <summary>Generation 0 collections for each 1,000 operations: BenchmarkDotNet's Gen0 column.</summary>
    public BenchmarkValue<double> Gen0 => new(PerThousand(Report.GcStats.Gen0Collections), this);

    /// <summary>Generation 1 collections for each 1,000 operations: BenchmarkDotNet's Gen1 column.</summary>
    public BenchmarkValue<double> Gen1 => new(PerThousand(Report.GcStats.Gen1Collections), this);

    /// <summary>Generation 2 collections for each 1,000 operations: BenchmarkDotNet's Gen2 column.</summary>
    public BenchmarkValue<double> Gen2 => new(PerThousand(Report.GcStats.Gen2Collections), this);

    /// <summary>
    /// The time of the case over the time of the baseline case with the same parameters: BenchmarkDotNet's Ratio
    /// column. It divides the two distributions, as BenchmarkDotNet does, so it is not the mean over the baseline's
    /// mean, and the baseline's ratio to itself can differ from 1.
    /// </summary>
    /// <exception cref="InvalidOperationException">No baseline case ran with this one. The message says how to add it.</exception>
    public BenchmarkValue<double> Ratio => new(RatioToBaseline(), this);

    /// <summary>The parameters as BenchmarkDotNet shows them, such as <c>[Size=16]</c>, or the method's name for a case without any.</summary>
    internal string ParameterText =>
        Parameters.Count == 0 ? Method : "[" + BenchmarkSession.List(Parameters.Select(parameter => $"{parameter.Key}={parameter.Value}")) + "]";

    /// <summary>The class, the method and the parameters, such as <c>CaseBenchmarks.Allocate [Size=16]</c>.</summary>
    internal string Name =>
        Report.BenchmarkCase.Descriptor.Type.Name + "." + Method + (Parameters.Count == 0 ? "" : " " + ParameterText);

    /// <summary>
    /// The <c>detail</c> line of a failed check on the case: the mean and its error, Gen0, the iterations and the
    /// file name of the report, such as
    /// <c>ParserBenchmarks.Parse: 137.7 ns ± 2.1 ns, Gen0 0 per 1,000 operations, 15 iterations; report Fixture.ParserBenchmarks-report-github.md</c>.
    /// </summary>
    internal string DetailLine => _detail ??=
        (_nonOptimized ? "non-optimized build: " : "") + Name + ": " +
        BenchmarkFormat.MeanAndError(Statistics.Mean, Statistics.ConfidenceInterval.Margin) +
        ", Gen0 " + BenchmarkFormat.Collections(PerThousand(Report.GcStats.Gen0Collections)) + " per 1,000 operations, " +
        Statistics.N.ToString(CultureInfo.InvariantCulture) + " iterations" +
        (_reportName is null ? "" : "; report " + _reportName);

    /// <summary>The time of each iteration that BenchmarkDotNet kept, in nanoseconds, for the statistical test.</summary>
    internal IReadOnlyList<double> Times => Statistics.OriginalValues;

    internal long AllocatedBytes => Report.GcStats.GetBytesAllocatedPerOperation(Report.BenchmarkCase)
        ?? throw new InvalidOperationException($"BenchmarkDotNet measured no allocations for {DisplayInfo}.");

    internal BenchmarkDotNet.Mathematics.Statistics Statistics => Report.ResultStatistics
        ?? throw new InvalidOperationException($"BenchmarkDotNet has no statistics for {DisplayInfo}.");

    /// <inheritdoc/>
    public override string ToString() => DisplayInfo;

    private double PerThousand(int collections) =>
        Report.GcStats.TotalOperations == 0 ? 0 : collections * 1000.0 / Report.GcStats.TotalOperations;

    private double RatioToBaseline()
    {
        var type = Report.BenchmarkCase.Descriptor.Type;
        var baseline = _summary.GetBaseline(_summary.GetLogicalGroupKey(Report.BenchmarkCase));
        if (baseline is null)
        {
            var marked = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                .FirstOrDefault(method => method.GetCustomAttribute<BenchmarkAttribute>(inherit: true) is { Baseline: true });
            throw new InvalidOperationException(marked is null
                ? $"{Name} has no Ratio, because {type.Name} has no [Benchmark(Baseline = true)] method to divide by."
                : $"{Name} has no Ratio, because its baseline {type.Name}.{marked.Name} did not run. " +
                  $"Add {marked.Name} to the filter of [BenchmarkTest<{type.Name}>], or leave the filter empty.");
        }

        var baselineStatistics = _summary[baseline]?.ResultStatistics
            ?? throw new InvalidOperationException($"BenchmarkDotNet has no statistics for the baseline {baseline.DisplayInfo}.");
        return BenchmarkDotNet.Mathematics.Statistics.Divide(Statistics, baselineStatistics).Mean;
    }
}
