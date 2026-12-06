using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ColdBuild;

public enum Configuration
{
    GeneratorOff,
    GeneratorOn,
}

/// <summary>One cold build of every benchmark assembly in one configuration.</summary>
public sealed record Run(Configuration Configuration, int Repeat, IReadOnlyList<double> AssemblySeconds)
{
    public double TotalSeconds => AssemblySeconds.Sum();
}

/// <summary>What the generator put into the built assemblies, read from their metadata.</summary>
/// <param name="Interceptors">The <c>VerifyEquivalent</c> and <c>CheckEquivalent</c> interceptors.</param>
/// <param name="Initializers">The module initializers that register comparers, at most one in each assembly.</param>
/// <param name="Comparers">The compare methods of the registered comparers.</param>
public sealed record GeneratedCounts(int Interceptors, int Initializers, int Comparers);

public sealed record ConfigurationResult(
    Configuration Configuration,
    double MedianSeconds,
    double AddedSeconds,
    double AddedSecondsAt100000Calls,
    double RatioToGeneratorOff,
    GeneratedCounts Generated);

public sealed class Report
{
    public const int ReferenceCalls = 100_000;

    public Report(int assemblies, int tests, int calls, int equivalentCalls, IReadOnlyList<Run> runs, IReadOnlyDictionary<Configuration, GeneratedCounts> generated, string environment)
    {
        Assemblies = assemblies;
        Tests = tests;
        Calls = calls;
        EquivalentCalls = equivalentCalls;
        Runs = runs;
        Environment = environment;

        var baseline = Median(Configuration.GeneratorOff);
        Results = Enum.GetValues<Configuration>().Select(configuration =>
        {
            var median = Median(configuration);
            var added = median - baseline;
            return new ConfigurationResult(configuration, median, added, added * ReferenceCalls / calls, median / baseline, generated[configuration]);
        }).ToArray();
    }

    public int Assemblies { get; }

    public int Tests { get; }

    public int Calls { get; }

    /// <summary>The <c>VerifyEquivalent</c> calls among <see cref="Calls"/>.</summary>
    public int EquivalentCalls { get; }

    public IReadOnlyList<Run> Runs { get; }

    public string Environment { get; }

    public IReadOnlyList<ConfigurationResult> Results { get; }

    public static string Name(Configuration configuration) => configuration switch
    {
        Configuration.GeneratorOff => "Generator off",
        _ => "Generator on",
    };

    public string ToMarkdown()
    {
        var text = new StringBuilder();
        text.Append("## Cold-build benchmark\n\n");
        text.Append(CultureInfo.InvariantCulture, $"{Tests:N0} tests and {Calls:N0} calls in {Assemblies} assemblies, of which {EquivalentCalls:N0} are `VerifyEquivalent` and the rest are fluent checks. ");
        text.Append(CultureInfo.InvariantCulture, $"Each build is a cold rebuild with build servers off, run {Runs.Count(run => run.Configuration == Configuration.GeneratorOff)} times per configuration in rotating order. ");
        text.Append("Seconds are the median over runs of the summed build time of all assemblies. ");
        text.Append(CultureInfo.InvariantCulture, $"Added seconds are scaled to {ReferenceCalls:N0} calls. {Environment}\n\n");
        text.Append("| Build | Median seconds | Added seconds | Added seconds at 100,000 calls | Ratio to generator off | Interceptors | Registered comparers |\n");
        text.Append("|---|---:|---:|---:|---:|---:|---:|\n");
        foreach (var result in Results)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"| {Name(result.Configuration)} | {result.MedianSeconds:F1} | {result.AddedSeconds:F1} | {result.AddedSecondsAt100000Calls:F1} | {result.RatioToGeneratorOff:F2} | {result.Generated.Interceptors:N0} | {result.Generated.Comparers:N0} |\n");
        }

        text.Append("\n| Run | Build | Seconds per assembly | Total seconds |\n|---|---|---|---:|\n");
        foreach (var run in Runs)
        {
            var perAssembly = string.Join(", ", run.AssemblySeconds.Select(seconds => seconds.ToString("F1", CultureInfo.InvariantCulture)));
            text.Append(CultureInfo.InvariantCulture, $"| {run.Repeat + 1} | {Name(run.Configuration)} | {perAssembly} | {run.TotalSeconds:F1} |\n");
        }

        return text.ToString();
    }

    private double Median(Configuration configuration)
    {
        var totals = Runs.Where(run => run.Configuration == configuration).Select(run => run.TotalSeconds).Order().ToArray();
        if (totals.Length == 0)
        {
            throw new InvalidOperationException($"No runs of {configuration}.");
        }

        var middle = totals.Length / 2;
        return totals.Length % 2 == 1 ? totals[middle] : (totals[middle - 1] + totals[middle]) / 2;
    }
}
