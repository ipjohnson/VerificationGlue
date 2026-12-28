using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ColdBuild;

/// <summary>
/// test/ColdBuild/comparison.json: the .NET SDK and the runner label that every published run pins, and the result
/// file of the baseline run, the last run before Goal 1 changes the build. A change to the SDK or the runner starts a
/// new series in the history of the page.
/// </summary>
public sealed record ComparisonSettings(string Sdk, string Runner, string? Baseline)
{
    public const string FileName = "comparison.json";

    /// <summary>The copy of comparison.json that the build puts next to the harness.</summary>
    public static string HarnessFile => Path.Combine(AppContext.BaseDirectory, FileName);

    public static ComparisonSettings Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        return new(root.GetProperty("Sdk").GetString()!, root.GetProperty("Runner").GetString()!, root.GetProperty("Baseline").GetString());
    }
}

/// <summary>A run on the page: its result and the name of its stored result file, without <c>.json</c>. Null for a run not stored.</summary>
public sealed record StoredRun(string? Name, ComparisonReport Report)
{
    public string Label => Name ?? $"{Report.Date:yyyy-MM-dd}-{Report.Commit[..Math.Min(7, Report.Commit.Length)]}";

    /// <summary>Every result file in <paramref name="folder"/>, oldest first. A folder that does not exist holds no run.</summary>
    public static IReadOnlyList<StoredRun> Load(string folder) =>
        Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*.json")
                .Select(file => new StoredRun(Path.GetFileNameWithoutExtension(file), ComparisonReport.FromJson(File.ReadAllText(file))))
                .OrderBy(run => run.Report.Date)
                .ThenBy(run => run.Name, StringComparer.Ordinal)
                .ToArray()
            : [];
}

/// <summary>
/// The comparison page of docs/design/comparison.md, written from stored runs: the headline, where VerificationGlue
/// is slower and where it is faster, every measure in each mode, the cold build with empty bodies, the output of the
/// failing test, the history, the run's versions and machine, and how to correct a suite. The figures come from the
/// latest run. <c>--page</c> writes it from a folder of stored results, and <c>--compare</c> from its own run.
/// </summary>
public static partial class ComparisonPage
{
    private const string Us = "VerificationGlue";

    private const string SizeHeader = "Size of the output (MB)";

    public static string Write(IReadOnlyList<StoredRun> runs, ComparisonSettings settings)
    {
        var text = new StringBuilder();
        text.Append("# Test framework comparison\n\n");
        text.Append("<!-- docs-pages.yml writes this page from the stored results with dotnet run --project test/ColdBuild -c Release -- --page <folder> --write docs/comparison.md when it builds the site. Do not edit it by hand. -->\n\n");
        text.Append("This page compares xunit v3, NUnit, MSTest, TUnit and VerificationGlue from a fresh clone to a test result. ");
        text.Append("Each framework runs the same tests with 10 checks each, written as its own documentation recommends. ");
        text.Append("A plain class library with the same methods and no test framework is the baseline. ");
        text.Append("The workflow [`comparison.yml`](../.github/workflows/comparison.yml) runs the comparison each Monday and for each release. ");
        text.Append("A release keeps its result on its GitHub release, and a weekly run keeps its result for 90 days. ");
        text.Append("[The design](design/comparison.md) gives the rules of every measure.\n\n");

        if (runs.Count == 0)
        {
            text.Append("No run is stored yet. The site shows the results once `comparison.yml` has run. ");
            text.Append("To run the comparison on your own machine, run `eng/compare-frameworks.sh`. It writes this page with your machine in it to `artifacts/comparison/comparison.md`.\n\n");
            AppendCorrections(text);
            return text.ToString();
        }

        var latest = runs[^1].Report;
        AppendHeadline(text, latest);
        AppendWinsAndLosses(text, latest);
        text.Append("## The measures\n\n");
        foreach (var mode in latest.Modes)
        {
            AppendMode(text, latest, mode);
        }

        AppendEmptyBodies(text, latest);
        AppendFailures(text, latest);
        AppendHistory(text, runs, settings);
        AppendRun(text, runs[^1]);
        AppendCorrections(text);
        return text.ToString();
    }

    /// <summary>Whether the output of a failing test holds the text of its check as written, without its <c>;</c> and an <c>await</c> before it.</summary>
    public static bool ShowsSource(FailureOutput failure)
    {
        var check = failure.Check.Trim().TrimEnd(';');
        check = check.StartsWith("await ", StringComparison.Ordinal) ? check["await ".Length..] : check;
        return failure.Output.Contains(check, StringComparison.Ordinal);
    }

    /// <summary>Whether the output of a failing test holds both values: 40, the value of <c>total</c>, and 30, the value the check expects.</summary>
    public static bool ShowsValues(FailureOutput failure) =>
        Regex.IsMatch(failure.Output, @"(?<![\w.])40(?![\w.])") && Regex.IsMatch(failure.Output, @"(?<![\w.])30(?![\w.])");

    /// <summary>
    /// Whether the output of a failing test holds <c>Failing.cs</c> with the line of the check, as <c>Failing.cs:line 9</c>,
    /// <c>Failing.cs:9</c> or <c>Failing.cs(9</c>.
    /// </summary>
    public static bool ShowsFileAndLine(FailureOutput failure) =>
        Regex.IsMatch(failure.Output, $@"{Regex.Escape(SuiteWriter.FailingFile)}(?::line |:|\()\s?{failure.Line}(?!\d)");

    private static IEnumerable<string> Frameworks(ComparisonReport report) =>
        SuiteTemplate.Names.Where(name => name != "Plain" && report.Suites.Any(suite => suite.Suite == name));

    private static string Seconds(double? seconds) => seconds?.ToString("F2", CultureInfo.InvariantCulture) ?? "";

    private static string Ratio(double value) => value.ToString("F2", CultureInfo.InvariantCulture);

    private static string Megabytes(long bytes) => (bytes / 1_000_000.0).ToString("F2", CultureInfo.InvariantCulture);

    /// <summary>A figure of a suite in a mode, or why it has none.</summary>
    private static string Cell(ComparisonReport report, string suite, CompareMode mode, Measure measure, string? figure)
    {
        var record = report.Record(suite, mode);
        return record is null ? "not run"
            : record.NoNativeAot is not null ? "not supported"
            : report.Stopped(suite, mode, measure) ? $"over {ComparisonRun.PublishLimit.TotalMinutes:F0} min"
            : figure is { Length: > 0 } ? figure
            : measure > Measure.Publish && report.Stopped(suite, mode, Measure.Publish) ? "no binary"
            : "no runner";
    }

    private static void AppendHeadline(StringBuilder text, ComparisonReport report)
    {
        text.Append("## Fresh clone to first result\n\n");
        text.Append("Each figure is the restore, the cold build, the publish under Native AOT and the run of the whole suite, summed from their medians, in seconds. ");
        text.Append("The ratio is to the fastest framework in the same mode. ");
        text.Append(CultureInfo.InvariantCulture, $"Each suite has {report.Size.Tests:N0} tests in {report.Size.Assemblies} assemblies. ");
        text.Append("The clone and the install of the .NET SDK are the same for every suite, so they are left out.\n\n");
        text.Append("| Framework | Under the JIT (s) | Ratio to the fastest | Under Native AOT (s) | Ratio to the fastest |\n|---|---:|---:|---:|---:|\n");
        var fastest = Enum.GetValues<CompareMode>().ToDictionary(
            mode => mode,
            mode => Frameworks(report).Select(suite => report.FreshClone(suite, mode)).Where(seconds => seconds is not null).Min());
        foreach (var suite in Frameworks(report))
        {
            text.Append(CultureInfo.InvariantCulture, $"| {ComparisonReport.SuiteName(suite)} |");
            foreach (var mode in Enum.GetValues<CompareMode>())
            {
                var seconds = report.FreshClone(suite, mode);
                var stopped = report.Stopped(suite, mode, Measure.Publish);
                text.Append(' ').Append(Cell(report, suite, mode, stopped ? Measure.Publish : Measure.Run, Seconds(seconds))).Append(" |");
                text.Append(' ').Append(seconds is { } value && fastest[mode] is { } best and > 0 ? Ratio(value / best) : "").Append(" |");
            }

            text.Append('\n');
        }

        text.Append('\n');
    }

    /// <summary>One figure of VerificationGlue beside the best of the other frameworks. Lower is better for every measure.</summary>
    private sealed record Standing(CompareMode Mode, string Measure, string Unit, double Ours, string Best, double BestValue)
    {
        public double Ratio => BestValue > 0 ? Ours / BestValue : 1;
    }

    private static List<Standing> Standings(ComparisonReport report)
    {
        var standings = new List<Standing>();
        var others = Frameworks(report).Where(suite => suite != Us).ToArray();
        foreach (var mode in report.Modes)
        {
            void Add(string measure, string unit, Func<string, double?> figure)
            {
                var best = others.Select(suite => (Suite: suite, Value: figure(suite))).Where(other => other.Value is not null).OrderBy(other => other.Value).FirstOrDefault();
                if (figure(Us) is { } ours && best.Value is { } value)
                {
                    standings.Add(new(mode, measure, unit, ours, ComparisonReport.SuiteName(best.Suite), value));
                }
            }

            Add("Fresh clone to first result", "s", suite => report.FreshClone(suite, mode));
            foreach (var measure in ComparisonReport.MeasuresOf(mode))
            {
                Add(ComparisonReport.MeasureName(measure), "s", suite => report.Median(suite, mode, measure));
            }

            Add(SizeHeader, "MB", suite => report.OutputBytes(suite, mode) is { } bytes ? bytes / 1_000_000.0 : null);
        }

        return standings;
    }

    private static void AppendWinsAndLosses(StringBuilder text, ComparisonReport report)
    {
        text.Append("## Where VerificationGlue is slower, and where it is faster\n\n");
        text.Append("Each row puts the figure of VerificationGlue beside the lowest figure of xunit v3, NUnit, MSTest and TUnit in the same measure and mode. ");
        text.Append("A ratio over 1 means VerificationGlue takes longer or writes more bytes.\n\n");
        text.Append("The build measures compare the same work only under Native AOT. ");
        text.Append("Under the JIT, xunit v3, NUnit and MSTest generate no code for their tests and find them by reflection when the test executable starts. ");
        text.Append("TUnit and VerificationGlue generate the code that registers and calls each test in every build, so their builds under the JIT do work that the other three leave to the run. ");
        text.Append("Under Native AOT every framework that supports it generates that code in the build.\n\n");
        var standings = Standings(report);
        foreach (var (heading, rows) in new[]
        {
            ("Measures where another framework is faster or smaller", standings.Where(standing => standing.Ours > standing.BestValue).OrderByDescending(standing => standing.Ratio).ToArray()),
            ("Measures where VerificationGlue is the fastest or the smallest", standings.Where(standing => standing.Ours <= standing.BestValue).OrderBy(standing => standing.Ratio).ToArray()),
        })
        {
            text.Append(CultureInfo.InvariantCulture, $"### {heading}\n\n");
            if (rows.Length == 0)
            {
                text.Append("None in this run.\n\n");
                continue;
            }

            text.Append("| Mode | Measure | VerificationGlue | Best other framework | Its figure | Ratio |\n|---|---|---:|---|---:|---:|\n");
            foreach (var row in rows)
            {
                text.Append(CultureInfo.InvariantCulture, $"| {ComparisonReport.ModeName(row.Mode)} | {row.Measure} | {Seconds(row.Ours)} {row.Unit} | {row.Best} | {Seconds(row.BestValue)} {row.Unit} | {Ratio(row.Ratio)} |\n");
            }

            text.Append('\n');
        }

        if (report.ColdBuildRatioToPlain(Us, CompareMode.Jit) is { } ratio)
        {
            text.Append(CultureInfo.InvariantCulture, $"Under the JIT the cold build of VerificationGlue took {Ratio(ratio)} times as long as the cold build of the plain library. ");
            text.Append("[Open decision 8](next-star.md#open-decisions) sets the build-time budget as this ratio.\n\n");
        }
    }

    private static void AppendMode(StringBuilder text, ComparisonReport report, CompareMode mode)
    {
        var records = report.Suites.Where(suite => suite.Mode == mode).ToArray();
        var aot = mode == CompareMode.Aot;
        var size = report.Size;
        text.Append(CultureInfo.InvariantCulture, $"### Under {ComparisonReport.ModeName(mode)}\n\n");
        text.Append(CultureInfo.InvariantCulture, $"{size.Tests:N0} tests with {ComparisonReport.ChecksPerTest} checks each, in {size.Classes:N0} classes and {size.Assemblies} assemblies, for each suite of `test/ColdBuild/Suites`. ");
        if (aot)
        {
            text.Append(CultureInfo.InvariantCulture, $"Each suite builds and publishes for `{report.RuntimeIdentifier}`, and discovery and the runs call the published binary. ");
        }

        text.Append("Each figure is the median seconds over its runs, and the order of the suites rotates from one run to the next. ");
        text.Append(aot
            ? "The size is the bytes of the publish folder without symbol files. The plain library has no test executable, so it has no figure for publish, size, discovery and the runs.\n\n"
            : "The size is the bytes of `bin/Release/net10.0` without symbol files. The plain library has no test executable, so it has no figure for discovery and the runs.\n\n");

        var measures = ComparisonReport.MeasuresOf(mode);
        var sizeAfter = aot ? Measure.Publish : Measure.EditBuild;
        var headers = measures.SelectMany(measure => measure == sizeAfter ? [ComparisonReport.MeasureName(measure), SizeHeader] : new[] { ComparisonReport.MeasureName(measure) });
        text.Append("| Suite | ").Append(string.Join(" | ", headers)).Append(" | Cold build, ratio to plain |\n");
        text.Append("|---|").Append(string.Concat(headers.Select(_ => "---:|"))).Append("---:|\n");
        foreach (var suite in records)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {ComparisonReport.SuiteName(suite.Suite)} |");
            foreach (var measure in measures)
            {
                text.Append(' ').Append(Cell(report, suite.Suite, mode, measure, Seconds(report.Median(suite.Suite, mode, measure)))).Append(" |");
                if (measure == sizeAfter)
                {
                    text.Append(' ').Append(Cell(report, suite.Suite, mode, Measure.Discovery, report.OutputBytes(suite.Suite, mode) is { } bytes ? Megabytes(bytes) : null)).Append(" |");
                }
            }

            text.Append(' ').Append(report.ColdBuildRatioToPlain(suite.Suite, mode) is { } ratio ? Ratio(ratio) : "").Append(" |\n");
        }

        var unsupported = records.Where(suite => suite.NoNativeAot is not null).ToArray();
        if (unsupported.Length > 0)
        {
            text.Append('\n');
            foreach (var suite in unsupported)
            {
                text.Append(CultureInfo.InvariantCulture, $"{ComparisonReport.SuiteName(suite.Suite)} is not supported under Native AOT. {suite.NoNativeAot}\n");
            }
        }

        text.Append("\n| Measure | Runs | What is timed |\n|---|---:|---|\n");
        foreach (var measure in measures)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {ComparisonReport.MeasureName(measure)} | {report.Runs[measure]} | {ComparisonReport.MeasureCommand(measure, mode)} |\n");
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
            text.Append(CultureInfo.InvariantCulture, $"| {ComparisonReport.SuiteName(suite.Suite)} | {packages} | {Code(suite.ListTests)} | {Code(suite.OneTest)} | {folder} |\n");
        }

        text.Append('\n');
    }

    private static string Code(IReadOnlyList<string> arguments) => arguments.Count == 0 ? "" : $"`{string.Join(' ', arguments)}`";

    private static void AppendEmptyBodies(StringBuilder text, ComparisonReport report)
    {
        text.Append("## The cold build with empty bodies\n\n");
        var suites = SuiteTemplate.Names.Where(suite => report.Median(suite, CompareMode.Jit, Measure.EmptyColdBuild) is not null).ToArray();
        if (suites.Length == 0)
        {
            text.Append("This run did not time the cold build with empty bodies, which runs under the JIT.\n\n");
            return;
        }

        text.Append("Other published benchmarks build tests with empty bodies. An empty body favours a framework that does work at build time for each check, so every other figure on this page uses the checks bodies. ");
        text.Append("This table gives both shapes under the JIT, in median seconds of the cold build.\n\n");
        text.Append("| Suite | Empty bodies (s) | Checks bodies (s) | Empty bodies, ratio to plain | Checks bodies, ratio to plain |\n|---|---:|---:|---:|---:|\n");
        foreach (var suite in suites)
        {
            var emptyRatio = report.RatioToPlain(suite, CompareMode.Jit, Measure.EmptyColdBuild);
            var checksRatio = report.RatioToPlain(suite, CompareMode.Jit, Measure.ColdBuild);
            text.Append(CultureInfo.InvariantCulture, $"| {ComparisonReport.SuiteName(suite)} | {Seconds(report.Median(suite, CompareMode.Jit, Measure.EmptyColdBuild))} | {Seconds(report.Median(suite, CompareMode.Jit, Measure.ColdBuild))} | {(emptyRatio is { } empty ? Ratio(empty) : "")} | {(checksRatio is { } checks ? Ratio(checks) : "")} |\n");
        }

        text.Append('\n');
    }

    private static void AppendFailures(StringBuilder text, ComparisonReport report)
    {
        text.Append("## What a failure shows\n\n");
        text.Append("Each framework runs one test that checks that `total` equals 30, when `total` is 40. The setup is the same in each, and only the check differs. ");
        text.Append("A column is yes when the output of the test executable holds the text of the check as written, both values, or `Failing.cs` with the line of the check. ");
        text.Append("Before the output is stored, the work folder becomes `<work>`, each duration `<time>`, a random seed `<seed>` and a long hex hash `<hash>`, and colour codes go. So two runs of the same versions give the same text.\n\n");
        text.Append("| Framework | Check | Source text | Both values | File and line under the JIT | File and line under Native AOT |\n|---|---|---|---|---|---|\n");
        string Answer(FailureOutput? failure, Func<FailureOutput, bool> test, CompareMode mode, string suite) =>
            failure is not null ? (test(failure) ? "Yes" : "No")
            : report.Record(suite, mode) is not { } record ? "not run"
            : record.NoNativeAot is not null ? "not supported"
            : "no binary";
        foreach (var suite in Frameworks(report))
        {
            var jit = report.Failure(suite, CompareMode.Jit);
            var aot = report.Failure(suite, CompareMode.Aot);
            var any = jit ?? aot;
            var check = any is null ? "" : $"`{any.Check}`";
            var source = any is null ? "no output" : ShowsSource(any) || (aot is not null && ShowsSource(aot)) ? "Yes" : "No";
            var values = any is null ? "no output" : ShowsValues(any) || (aot is not null && ShowsValues(aot)) ? "Yes" : "No";
            text.Append(CultureInfo.InvariantCulture, $"| {ComparisonReport.SuiteName(suite)} | {check} | {source} | {values} | {Answer(jit, ShowsFileAndLine, CompareMode.Jit, suite)} | {Answer(aot, ShowsFileAndLine, CompareMode.Aot, suite)} |\n");
        }

        text.Append('\n');
        foreach (var suite in Frameworks(report))
        {
            text.Append(CultureInfo.InvariantCulture, $"### {ComparisonReport.SuiteName(suite)}\n\n");
            foreach (var mode in Enum.GetValues<CompareMode>())
            {
                if (report.Failure(suite, mode) is { } failure)
                {
                    text.Append(CultureInfo.InvariantCulture, $"Under {ComparisonReport.ModeName(mode)}, line {failure.Line} of `Failing.cs` is `{failure.Check}`, and the test executable prints:\n\n");
                    var fence = failure.Output.Contains("```", StringComparison.Ordinal) ? "~~~~" : "```";
                    text.Append(fence).Append("text\n").Append(failure.Output.TrimEnd('\n')).Append('\n').Append(fence).Append("\n\n");
                }
                else
                {
                    var reason = report.Record(suite, mode) switch
                    {
                        null => "this run did not run that mode",
                        { NoNativeAot: not null } => "the framework cannot publish with Native AOT",
                        _ when report.Stopped(suite, mode, Measure.Publish) => "the publish stopped at its time limit",
                        _ => "the publish of its failing test stopped at its time limit",
                    };
                    text.Append(CultureInfo.InvariantCulture, $"Under {ComparisonReport.ModeName(mode)} there is no output, because {reason}.\n\n");
                }
            }
        }
    }

    private static void AppendHistory(StringBuilder text, IReadOnlyList<StoredRun> runs, ComparisonSettings settings)
    {
        text.Append("## History\n\n");
        text.Append("Each stored run, oldest first, with the fresh clone to first result of VerificationGlue and its cold build over that of the plain library. ");
        text.Append("A GitHub-hosted runner is a shared virtual machine, and its CPU model can change from one run to the next. ");
        text.Append("So the seconds of two runs compare only when they have the same CPU model. ");
        text.Append("The ratios compare between any two runs, because every suite of a run runs on the same machine in rotating order. ");
        text.Append("A change to the SDK or the runner of `test/ColdBuild/comparison.json` starts a new series.\n\n");
        text.Append("| Run | Reason | CPU | Fresh clone under the JIT (s) | Ratio to the fastest | Fresh clone under Native AOT (s) | Ratio to the fastest | Cold build, ratio to plain | Note |\n|---|---|---|---:|---:|---:|---:|---:|---|\n");
        (string? Sdk, string? Runner)? series = null;
        foreach (var run in runs)
        {
            var report = run.Report;
            var notes = new List<string>();
            if (series is null)
            {
                notes.Add("First run");
            }
            else if (series != (report.PinnedSdk, report.Runner))
            {
                notes.Add($"New series: SDK {report.PinnedSdk ?? "not pinned"}, runner {report.Runner ?? "not GitHub-hosted"}");
            }

            series = (report.PinnedSdk, report.Runner);
            if (run.Name is not null && run.Name == settings.Baseline)
            {
                notes.Add("Baseline");
            }

            var cpu = report.Machines.Values.Select(machine => machine.Cpu ?? "unknown").Distinct();
            text.Append(CultureInfo.InvariantCulture, $"| {run.Label} | {report.Reason} | {string.Join(", ", cpu)} |");
            foreach (var mode in Enum.GetValues<CompareMode>())
            {
                var ours = report.FreshClone(Us, mode);
                var best = Frameworks(report).Select(suite => report.FreshClone(suite, mode)).Where(seconds => seconds is not null).Min();
                text.Append(' ').Append(Seconds(ours)).Append(" | ").Append(ours is { } value && best is { } fastest and > 0 ? Ratio(value / fastest) : "").Append(" |");
            }

            text.Append(CultureInfo.InvariantCulture, $" {(report.ColdBuildRatioToPlain(Us, CompareMode.Jit) is { } ratio ? Ratio(ratio) : "")} | {string.Join(". ", notes)} |\n");
        }

        text.Append('\n');
        var baseline = runs.FirstOrDefault(run => run.Name is not null && run.Name == settings.Baseline);
        if (baseline is null)
        {
            text.Append("`test/ColdBuild/comparison.json` names no baseline run yet. It will name the last run before [Goal 1](next-star.md) changes the build, and this part will give the gap at the baseline and at the latest run.\n\n");
        }
        else if (baseline.Report.ColdBuildRatioToPlain(Us, CompareMode.Jit) is { } before && runs[^1].Report.ColdBuildRatioToPlain(Us, CompareMode.Jit) is { } after)
        {
            text.Append(CultureInfo.InvariantCulture, $"At the baseline run, {baseline.Label}, the cold build of VerificationGlue under the JIT took {Ratio(before)} times as long as that of the plain library. At the latest run, {runs[^1].Label}, it took {Ratio(after)} times as long.\n\n");
        }
    }

    private static void AppendRun(StringBuilder text, StoredRun run)
    {
        var report = run.Report;
        text.Append("## The run\n\n");
        text.Append(CultureInfo.InvariantCulture, $"The figures above come from run {run.Label}, of commit `{report.Commit}` on {report.Date:yyyy-MM-dd}. ");
        text.Append(CultureInfo.InvariantCulture, $"The reason for the run was {(report.Reason == "manual" ? "a run by hand" : report.Reason == "release" ? "a release" : "the weekly schedule")}. ");
        text.Append(report.Runner is { } runner ? $"It ran on the GitHub-hosted runner `{runner}`. " : "It did not run on a GitHub-hosted runner. ");
        text.Append(report.PinnedSdk is { } sdk ? $"The work folder pinned the .NET SDK {sdk} with roll forward off. " : "The .NET SDK of `test/ColdBuild/comparison.json` was not on the machine, so the SDK was not pinned. ");
        text.Append("The measures table of each mode gives the resolved version of every package of each suite.\n\n");
        text.Append("| Mode | OS | Runner image | CPU | Logical processors | Memory (GiB) | .NET SDK |\n|---|---|---|---|---:|---:|---|\n");
        foreach (var (mode, machine) in report.Machines.OrderBy(machine => machine.Key))
        {
            text.Append(CultureInfo.InvariantCulture, $"| {ComparisonReport.ModeName(mode)} | {machine.Os}, {machine.Architecture} | {machine.Image ?? ""} | {machine.Cpu ?? "unknown"} | {machine.LogicalProcessors} | {machine.MemoryBytes / (1024.0 * 1024 * 1024):F1} | {machine.Sdk} |\n");
        }

        text.Append('\n');
    }

    private static void AppendCorrections(StringBuilder text)
    {
        text.Append("## Correct a suite\n\n");
        text.Append("Each framework's suite is one folder of [`test/ColdBuild/Suites`](../test/ColdBuild/Suites/README.md). ");
        text.Append("A framework's authors change how their suite is written with a pull request that changes only that folder. ");
        text.Append("The pull request runs the checks of each suite and a comparison of 1,000 tests under the JIT, and its job summary shows this page. ");
        text.Append("The design gives [the rules that a change keeps](design/comparison.md#how-another-frameworks-authors-change-their-suite). ");
        text.Append("The next scheduled run uses the change.\n");
    }
}
