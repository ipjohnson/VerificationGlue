using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ColdBuild;

/// <summary>The figures of one <c>--compare</c> run: the median of each measure of each suite, as a table and as JSON.</summary>
public sealed class ComparisonReport(
    SuiteSize size,
    IReadOnlyDictionary<Measure, int> runs,
    IReadOnlyList<MeasureRun> measured,
    IReadOnlyList<SuiteRecord> suites,
    ComparisonMachine machine,
    string commit,
    DateOnly date)
{
    public const int SchemaVersion = 1;

    public const int ChecksPerTest = 10;

    public static string SuiteName(string suite) => suite switch
    {
        "Plain" => "Plain library",
        "XunitV3" => "xunit v3",
        _ => suite,
    };

    public static string MeasureName(Measure measure) => measure switch
    {
        Measure.Restore => "Restore",
        Measure.ColdBuild => "Cold build",
        Measure.EditBuild => "Build after an edit to one test",
        Measure.Discovery => "Discovery",
        Measure.Run => "Run of the whole suite",
        _ => "Run of one test by ID",
    };

    /// <summary>What each measure times, for the table under the figures.</summary>
    public static string MeasureCommand(Measure measure) => measure switch
    {
        Measure.Restore => "`dotnet restore --disable-build-servers` of each assembly with no `obj` folder and the packages already on the machine, summed",
        Measure.ColdBuild => "`dotnet build -c Release --no-restore --no-incremental --disable-build-servers` of each assembly, summed",
        Measure.EditBuild => "`dotnet build -c Release --no-restore` of the first assembly with build servers on, after the `\"x\"` of check 3 in a different test changes",
        Measure.Discovery => "The test executable with the arguments of the suite's `ListTests.txt`, for each assembly, summed",
        Measure.Run => "The test executable with no arguments, for each assembly in turn, summed",
        _ => "The test executable with the arguments of the suite's `OneTest.txt` for the middle test of the first assembly",
    };

    /// <summary>The median of the summed seconds of each run, or null when the suite has no runs of the measure.</summary>
    public double? Median(string suite, Measure measure)
    {
        var totals = measured.Where(run => run.Suite == suite && run.Measure == measure).Select(run => run.TotalSeconds).Order().ToArray();
        if (totals.Length == 0)
        {
            return null;
        }

        var middle = totals.Length / 2;
        return totals.Length % 2 == 1 ? totals[middle] : (totals[middle - 1] + totals[middle]) / 2;
    }

    /// <summary>The median cold build of the suite over that of the plain library, rounded to two decimals.</summary>
    public double? ColdBuildRatioToPlain(string suite) =>
        Median(suite, Measure.ColdBuild) is { } seconds && Median("Plain", Measure.ColdBuild) is { } plain and > 0
            ? Math.Round(seconds / plain, 2, MidpointRounding.AwayFromZero)
            : null;

    public string ToMarkdown()
    {
        var text = new StringBuilder();
        text.Append("## Test frameworks under the JIT\n\n");
        text.Append(CultureInfo.InvariantCulture, $"{size.Tests:N0} tests with {ChecksPerTest} checks each, in {size.Classes:N0} classes and {size.Assemblies} assemblies, for each suite of `test/ColdBuild/Suites`. ");
        text.Append("Each figure is the median seconds over its runs, and the order of the suites rotates from one run to the next. ");
        text.Append("The plain library has no test executable, so it has no figure for discovery and the runs.\n\n");
        var measures = Enum.GetValues<Measure>();
        text.Append("| Suite | ").Append(string.Join(" | ", measures.Select(MeasureName))).Append(" | Cold build, ratio to plain |\n");
        text.Append("|---|").Append(string.Concat(measures.Select(_ => "---:|"))).Append("---:|\n");
        foreach (var suite in suites)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {SuiteName(suite.Suite)} |");
            foreach (var measure in measures)
            {
                text.Append(' ').Append(Median(suite.Suite, measure)?.ToString("F2", CultureInfo.InvariantCulture) ?? "no runner").Append(" |");
            }

            text.Append(' ').Append(ColdBuildRatioToPlain(suite.Suite)?.ToString("F2", CultureInfo.InvariantCulture) ?? "").Append(" |\n");
        }

        text.Append("\n| Measure | Runs | What is timed |\n|---|---:|---|\n");
        foreach (var measure in measures)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {MeasureName(measure)} | {runs[measure]} | {MeasureCommand(measure)} |\n");
        }

        text.Append("\n| Suite | Packages | Discovery | One test | Last commit of the suite folder |\n|---|---|---|---|---|\n");
        foreach (var suite in suites)
        {
            var packages = string.Join(", ", suite.Packages.Select(package => $"{package.Key} {package.Value}"));
            var folder = suite.FolderCommit is { Length: >= 7 } sha ? $"`{sha[..7]}`" : "";
            text.Append(CultureInfo.InvariantCulture, $"| {SuiteName(suite.Suite)} | {packages} | {Code(suite.ListTests)} | {Code(suite.OneTest)} | {folder} |\n");
        }

        text.Append(CultureInfo.InvariantCulture, $"\nMachine: {machine.Os}, {machine.Architecture}, {machine.Cpu ?? "unknown CPU"}, {machine.LogicalProcessors} logical processors, {machine.MemoryBytes / (1024.0 * 1024 * 1024):F1} GiB of memory, .NET SDK {machine.Sdk}. ");
        text.Append(CultureInfo.InvariantCulture, $"Commit: `{commit}`. Date: {date:yyyy-MM-dd}.\n");
        return text.ToString();
    }

    private static string Code(IReadOnlyList<string> arguments) => arguments.Count == 0 ? "" : $"`{string.Join(' ', arguments)}`";

    public string ToJson() => JsonSerializer.Serialize(
        new
        {
            SchemaVersion,
            Date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Commit = commit,
            Mode = "jit",
            Settings = new
            {
                size.Tests,
                size.Assemblies,
                size.Classes,
                ChecksPerTest,
                Runs = Enum.GetValues<Measure>().ToDictionary(measure => measure.ToString(), measure => runs[measure]),
            },
            Machine = machine,
            Suites = suites.Select(suite => new
            {
                suite.Suite,
                Name = SuiteName(suite.Suite),
                suite.Packages,
                suite.FolderCommit,
                suite.ListTests,
                suite.OneTest,
                ColdBuildRatioToPlain = ColdBuildRatioToPlain(suite.Suite),
                Measures = Enum.GetValues<Measure>()
                    .Where(measure => Median(suite.Suite, measure) is not null)
                    .Select(measure => new
                    {
                        Measure = measure.ToString(),
                        MedianSeconds = Median(suite.Suite, measure),
                        Runs = measured
                            .Where(run => run.Suite == suite.Suite && run.Measure == measure)
                            .Select(run => new { run.Run, run.Seconds, run.TotalSeconds }),
                    }),
            }),
        },
        new JsonSerializerOptions { WriteIndented = true });
}
