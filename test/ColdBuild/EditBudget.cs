using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ColdBuild;

/// <summary>
/// The <c>--edit-budget</c> measure: the seconds that the four VerificationGlue generators take in a build after an
/// edit of the first <c>Checks</c> project of the VerificationGlue comparison suite, 3,334 tests with 10 fluent checks
/// each. It reads them from the compiler's <c>/reportanalyzer</c> output, because the sum of the four is what an edit
/// costs, and one generator alone looks cheap when another binds the same code first. With <c>--budget</c>, it exits
/// with 1 when the median of <see cref="Runs"/> runs is over <see cref="Budgets.MaxGeneratorSecondsAfterAnEdit"/>.
/// </summary>
public static partial class EditBudget
{
    public const int Runs = 5;

    /// <summary>The generators that the VerificationGlue.Tests package runs, by full type name.</summary>
    public static IReadOnlyList<string> Generators { get; } =
    [
        "VerificationGlue.Generator.VerificationGlueGenerator",
        "VerificationGlue.Tests.Generator.TestGenerator",
        "VerificationGlue.Mocks.Generator.MockGenerator",
        "VerificationGlue.Data.Generator.PlanGenerator",
    ];

    public static int Run(string output, string work, string lib, string? budgetFile)
    {
        FrameworksBenchmark.CopyPackage(lib);
        var suites = Path.Combine(AppContext.BaseDirectory, "Suites");
        var size = SuiteSize.Default;
        var name = SuiteWriter.ProjectName(SuiteProjectKind.Checks, 0);
        var directory = Path.Combine(work, name);
        Directory.CreateDirectory(directory);
        var project = Path.Combine(directory, name + ".csproj");
        var writer = new SuiteWriter(SharedTexts.Load(suites), "unused");
        foreach (var (path, text) in writer.Files(SuiteTemplate.Load(suites, "VerificationGlue"), SuiteProjectKind.Checks, name, size.TestsIn(0)))
        {
            File.WriteAllText(Path.Combine(directory, path), path == name + ".csproj" ? FrameworksBenchmark.VerificationGlueProject() : text);
        }

        Program.Dotnet("restore", project, "--nologo", "-v:q");
        Console.WriteLine($"Wrote {size.TestsIn(0):N0} tests of the VerificationGlue suite under {directory}.");

        // The first edit and build is untimed. It starts the build servers and leaves them warm, as ComparisonRun does.
        var seconds = new double[Runs];
        for (var edit = 0; edit <= Runs; edit++)
        {
            var file = Path.Combine(directory, $"OrderTests{edit / SuiteSize.TestsPerClass}.cs");
            File.WriteAllText(file, ComparisonRun.EditCheck(File.ReadAllText(file), $"Test{edit}", $"\"edit{edit}\""));
            var log = Build(project);
            if (edit > 0)
            {
                seconds[edit - 1] = GeneratorSeconds(log);
                Console.WriteLine($"Run {edit}: {seconds[edit - 1].ToString("F2", CultureInfo.InvariantCulture)} s in the VerificationGlue generators");
            }
        }

        var median = seconds.Order().ElementAt(Runs / 2);
        var limit = budgetFile is null ? (double?)null : Budgets.Load(budgetFile).MaxGeneratorSecondsAfterAnEdit;
        var markdown = ToMarkdown(seconds, median, limit);
        Console.WriteLine();
        Console.WriteLine(markdown);
        File.WriteAllText(Path.Combine(output, "edit-budget.md"), markdown);
        if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
        {
            File.AppendAllText(summary, markdown);
        }

        return limit is { } line && median > line ? 1 : 0;
    }

    /// <summary>Builds <paramref name="project"/> after an edit, with build servers on, and returns its detailed log.</summary>
    private static string Build(string project)
    {
        var info = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in new[] { "build", project, "-c", "Release", "--no-restore", "--nologo", "-v:d", "-p:ReportAnalyzer=true" })
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info)!;
        var stderr = process.StandardError.ReadToEndAsync();
        var log = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0
            ? log
            : throw new InvalidOperationException($"dotnet build {project} exited with {process.ExitCode}.\n{log[^Math.Min(log.Length, 20_000)..]}\n{stderr.Result}");
    }

    /// <summary>
    /// The sum of the seconds of <see cref="Generators"/> in the generator table of one build's <c>/reportanalyzer</c>
    /// output. Fails when the output has no table or a generator is missing from it, so a renamed generator cannot
    /// leave the measure.
    /// </summary>
    public static double GeneratorSeconds(string log)
    {
        var start = log.IndexOf("Total generator execution time", StringComparison.Ordinal);
        if (start < 0)
        {
            throw new InvalidDataException("The build wrote no generator execution times. It needs -p:ReportAnalyzer=true and -v:d.");
        }

        var found = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (Match match in GeneratorLine().Matches(log[start..]))
        {
            var generator = match.Groups["name"].Value;
            if (Generators.Contains(generator))
            {
                found.TryAdd(generator, double.Parse(match.Groups["seconds"].Value, CultureInfo.InvariantCulture));
            }
        }

        var missing = Generators.Where(generator => !found.ContainsKey(generator)).ToArray();
        return missing.Length > 0
            ? throw new InvalidDataException($"The generator execution times leave out {string.Join(", ", missing)}.")
            : found.Values.Sum();
    }

    public static string ToMarkdown(IReadOnlyList<double> seconds, double median, double? limit)
    {
        var text = new StringBuilder("\n### Generators in a build after an edit\n\n");
        text.Append(CultureInfo.InvariantCulture, $"The four VerificationGlue generators in {Runs} builds after an edit of 3,334 tests: ");
        text.Append(string.Join(", ", seconds.Select(value => value.ToString("F2", CultureInfo.InvariantCulture)))).Append(" s.\n\n");
        text.Append("| Measure | Limit | Median | Result |\n|---|---:|---:|---|\n");
        text.Append(CultureInfo.InvariantCulture, $"| Generator seconds | {(limit is { } line ? line.ToString("F2", CultureInfo.InvariantCulture) : "none")} | {median:F2} | ");
        text.Append(limit is null ? "Not checked" : median <= limit ? "Passed" : "Over budget").Append(" |\n");
        return text.ToString();
    }

    [GeneratedRegex(@"^\s*(?<seconds>\d+\.\d+)\s+\S+\s+(?<name>[\w.]+)\s*$", RegexOptions.Multiline)]
    private static partial Regex GeneratorLine();
}
