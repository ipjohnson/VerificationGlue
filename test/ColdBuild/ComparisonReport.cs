using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ColdBuild;

/// <summary>
/// The figures of one <c>--compare</c> run: for each mode it ran, the median of each measure of each suite and the
/// size of its output, as tables and as JSON.
/// </summary>
public sealed class ComparisonReport(
    SuiteSize size,
    IReadOnlyDictionary<Measure, int> runs,
    IReadOnlyList<MeasureRun> measured,
    IReadOnlyList<SuiteRecord> suites,
    IReadOnlyList<OutputSize> sizes,
    IReadOnlyList<StoppedStep> stopped,
    string? runtimeIdentifier,
    ComparisonMachine machine,
    string commit,
    DateOnly date)
{
    public const int SchemaVersion = 1;

    public const int ChecksPerTest = 10;

    private const string SizeHeader = "Size of the output (MB)";

    public static string SuiteName(string suite) => suite switch
    {
        "Plain" => "Plain library",
        "XunitV3" => "xunit v3",
        _ => suite,
    };

    public static string ModeName(CompareMode mode) => mode == CompareMode.Jit ? "the JIT" : "Native AOT";

    public static string ModeKey(CompareMode mode) => mode == CompareMode.Jit ? "jit" : "aot";

    /// <summary>The measures of a mode, in the order of the run. Publish is timed under Native AOT only.</summary>
    public static IReadOnlyList<Measure> MeasuresOf(CompareMode mode) =>
        Enum.GetValues<Measure>().Where(measure => mode == CompareMode.Aot || measure != Measure.Publish).ToArray();

    public static string MeasureName(Measure measure) => measure switch
    {
        Measure.Restore => "Restore",
        Measure.ColdBuild => "Cold build",
        Measure.EditBuild => "Build after an edit to one test",
        Measure.Publish => "Publish",
        Measure.Discovery => "Discovery",
        Measure.Run => "Run of the whole suite",
        _ => "Run of one test by ID",
    };

    /// <summary>What each measure times in a mode, for the table under the figures.</summary>
    public static string MeasureCommand(Measure measure, CompareMode mode)
    {
        var runtime = mode == CompareMode.Aot ? " -r <runtime>" : "";
        var executable = mode == CompareMode.Aot ? "The published binary" : "The test executable";
        return measure switch
        {
            Measure.Restore => $"`dotnet restore{runtime} --disable-build-servers` of each assembly with no `obj` folder and the packages already on the machine, summed",
            Measure.ColdBuild => $"`dotnet build -c Release{runtime} --no-restore --no-incremental --disable-build-servers` of each assembly, summed",
            Measure.EditBuild => $"`dotnet build -c Release{runtime} --no-restore` of the first assembly with build servers on, after the `\"x\"` of check 3 in a different test changes",
            Measure.Publish => $"`dotnet publish -c Release{runtime} --no-build --disable-build-servers` of each assembly after the cold build, with its native code and publish folder deleted, summed. A publish over {ComparisonRun.PublishLimit.TotalMinutes:F0} minutes stops and is not repeated",
            Measure.Discovery => $"{executable} with the arguments of the suite's `ListTests.txt`, for each assembly, summed",
            Measure.Run => $"{executable} with no arguments, for each assembly in turn, summed",
            _ => $"{executable} with the arguments of the suite's `OneTest.txt` for the middle test of the first assembly",
        };
    }

    /// <summary>The modes of the run, in the order of <see cref="CompareMode"/>.</summary>
    public IReadOnlyList<CompareMode> Modes => suites.Select(suite => suite.Mode).Distinct().Order().ToArray();

    /// <summary>The median of the summed seconds of each run, or null when the suite has no runs of the measure.</summary>
    public double? Median(string suite, CompareMode mode, Measure measure)
    {
        var totals = measured.Where(run => run.Suite == suite && run.Mode == mode && run.Measure == measure).Select(run => run.TotalSeconds).Order().ToArray();
        if (totals.Length == 0)
        {
            return null;
        }

        var middle = totals.Length / 2;
        return totals.Length % 2 == 1 ? totals[middle] : (totals[middle - 1] + totals[middle]) / 2;
    }

    /// <summary>Whether a step of the measure stopped at its time limit.</summary>
    public bool Stopped(string suite, CompareMode mode, Measure measure) =>
        stopped.Contains(new StoppedStep(suite, mode, measure));

    /// <summary>The summed bytes of the output of the suite's assemblies, or null when it has no output in the mode.</summary>
    public long? OutputBytes(string suite, CompareMode mode) =>
        sizes.FirstOrDefault(output => output.Suite == suite && output.Mode == mode)?.TotalBytes;

    /// <summary>The median cold build of the suite over that of the plain library in the same mode, rounded to two decimals.</summary>
    public double? ColdBuildRatioToPlain(string suite, CompareMode mode) =>
        Median(suite, mode, Measure.ColdBuild) is { } seconds && Median("Plain", mode, Measure.ColdBuild) is { } plain and > 0
            ? Math.Round(seconds / plain, 2, MidpointRounding.AwayFromZero)
            : null;

    public string ToMarkdown()
    {
        var text = new StringBuilder();
        foreach (var mode in Modes)
        {
            AppendMode(text, mode);
        }

        text.Append(CultureInfo.InvariantCulture, $"Machine: {machine.Os}, {machine.Architecture}, {machine.Cpu ?? "unknown CPU"}, {machine.LogicalProcessors} logical processors, {machine.MemoryBytes / (1024.0 * 1024 * 1024):F1} GiB of memory, .NET SDK {machine.Sdk}. ");
        text.Append(CultureInfo.InvariantCulture, $"Commit: `{commit}`. Date: {date:yyyy-MM-dd}.\n");
        return text.ToString();
    }

    private void AppendMode(StringBuilder text, CompareMode mode)
    {
        var records = suites.Where(suite => suite.Mode == mode).ToArray();
        var aot = mode == CompareMode.Aot;
        text.Append(CultureInfo.InvariantCulture, $"## Test frameworks under {ModeName(mode)}\n\n");
        text.Append(CultureInfo.InvariantCulture, $"{size.Tests:N0} tests with {ChecksPerTest} checks each, in {size.Classes:N0} classes and {size.Assemblies} assemblies, for each suite of `test/ColdBuild/Suites`. ");
        if (aot)
        {
            text.Append(CultureInfo.InvariantCulture, $"Each suite builds and publishes for `{runtimeIdentifier}`, and discovery and the runs call the published binary. ");
        }

        text.Append("Each figure is the median seconds over its runs, and the order of the suites rotates from one run to the next. ");
        text.Append(aot
            ? "The size is the bytes of the publish folder without symbol files. The plain library has no test executable, so it has no figure for publish, size, discovery and the runs.\n\n"
            : "The size is the bytes of `bin/Release/net10.0` without symbol files. The plain library has no test executable, so it has no figure for discovery and the runs.\n\n");

        var measures = MeasuresOf(mode);
        var sizeAfter = aot ? Measure.Publish : Measure.EditBuild;
        var headers = measures.SelectMany(measure => measure == sizeAfter ? [MeasureName(measure), SizeHeader] : new[] { MeasureName(measure) });
        text.Append("| Suite | ").Append(string.Join(" | ", headers)).Append(" | Cold build, ratio to plain |\n");
        text.Append("|---|").Append(string.Concat(headers.Select(_ => "---:|"))).Append("---:|\n");
        foreach (var suite in records)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {SuiteName(suite.Suite)} |");
            foreach (var measure in measures)
            {
                text.Append(' ').Append(Cell(suite, measure, Median(suite.Suite, mode, measure)?.ToString("F2", CultureInfo.InvariantCulture))).Append(" |");
                if (measure == sizeAfter)
                {
                    text.Append(' ').Append(Cell(suite, Measure.Discovery, OutputBytes(suite.Suite, mode) is { } bytes ? (bytes / 1_000_000.0).ToString("F2", CultureInfo.InvariantCulture) : null)).Append(" |");
                }
            }

            text.Append(' ').Append(ColdBuildRatioToPlain(suite.Suite, mode)?.ToString("F2", CultureInfo.InvariantCulture) ?? "").Append(" |\n");
        }

        var unsupported = records.Where(suite => suite.NoNativeAot is not null).ToArray();
        if (unsupported.Length > 0)
        {
            text.Append('\n');
            foreach (var suite in unsupported)
            {
                text.Append(CultureInfo.InvariantCulture, $"{SuiteName(suite.Suite)} is not supported under Native AOT. {suite.NoNativeAot}\n");
            }
        }

        text.Append("\n| Measure | Runs | What is timed |\n|---|---:|---|\n");
        foreach (var measure in measures)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {MeasureName(measure)} | {runs[measure]} | {MeasureCommand(measure, mode)} |\n");
            if (measure == sizeAfter)
            {
                var folder = aot ? "The publish folder" : "`bin/Release/net10.0`";
                text.Append(CultureInfo.InvariantCulture, $"| {SizeHeader} | 1 | {folder} of each assembly without `.pdb` and `.dbg` files and `.dSYM` folders, summed, in millions of bytes |\n");
            }
        }

        text.Append("\n| Suite | Packages | Discovery | One test | Last commit of the suite folder |\n|---|---|---|---|---|\n");
        foreach (var suite in records)
        {
            var packages = string.Join(", ", suite.Packages.Select(package => $"{package.Key} {package.Value}"));
            var folder = suite.FolderCommit is { Length: >= 7 } sha ? $"`{sha[..7]}`" : "";
            text.Append(CultureInfo.InvariantCulture, $"| {SuiteName(suite.Suite)} | {packages} | {Code(suite.ListTests)} | {Code(suite.OneTest)} | {folder} |\n");
        }

        text.Append('\n');

        // A measure after the publish has no binary to run when the publish stopped. Otherwise only the plain library has no figure.
        string Cell(SuiteRecord suite, Measure measure, string? figure) =>
            suite.NoNativeAot is not null ? "not supported"
            : Stopped(suite.Suite, mode, measure) ? $"over {ComparisonRun.PublishLimit.TotalMinutes:F0} min"
            : figure is not null ? figure
            : measure > Measure.Publish && Stopped(suite.Suite, mode, Measure.Publish) ? "no binary"
            : "no runner";
    }

    private static string Code(IReadOnlyList<string> arguments) => arguments.Count == 0 ? "" : $"`{string.Join(' ', arguments)}`";

    public string ToJson() => JsonSerializer.Serialize(
        new
        {
            SchemaVersion,
            Date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Commit = commit,
            Modes = Modes.Select(ModeKey),
            RuntimeIdentifier = runtimeIdentifier,
            Settings = new
            {
                size.Tests,
                size.Assemblies,
                size.Classes,
                ChecksPerTest,
                Runs = Enum.GetValues<Measure>().ToDictionary(measure => measure.ToString(), measure => runs[measure]),
                PublishLimitMinutes = ComparisonRun.PublishLimit.TotalMinutes,
            },
            Machine = machine,
            Suites = suites.GroupBy(suite => suite.Suite).Select(group => new
            {
                Suite = group.Key,
                Name = SuiteName(group.Key),
                group.First().FolderCommit,
                group.First().ListTests,
                group.First().OneTest,
                Modes = group.Select(suite => new
                {
                    Mode = ModeKey(suite.Mode),
                    suite.NoNativeAot,
                    suite.Packages,
                    ColdBuildRatioToPlain = ColdBuildRatioToPlain(suite.Suite, suite.Mode),
                    OutputBytes = sizes.FirstOrDefault(output => output.Suite == suite.Suite && output.Mode == suite.Mode) is { } output
                        ? new { output.Bytes, output.TotalBytes }
                        : null,
                    Measures = MeasuresOf(suite.Mode)
                        .Where(measure => Median(suite.Suite, suite.Mode, measure) is not null || Stopped(suite.Suite, suite.Mode, measure))
                        .Select(measure => new
                        {
                            Measure = measure.ToString(),
                            MedianSeconds = Median(suite.Suite, suite.Mode, measure),
                            Stopped = Stopped(suite.Suite, suite.Mode, measure),
                            Runs = measured
                                .Where(run => run.Suite == suite.Suite && run.Mode == suite.Mode && run.Measure == measure)
                                .Select(run => new { run.Run, run.Seconds, run.TotalSeconds }),
                        }),
                }),
            }),
        },
        new JsonSerializerOptions { WriteIndented = true });
}
