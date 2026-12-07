using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ColdBuild;

/// <summary>A measure of docs/design/comparison.md under the JIT, in the order the run takes them.</summary>
public enum Measure
{
    Restore,
    ColdBuild,
    EditBuild,
    Discovery,
    Run,
    OneTest,
}

/// <summary>One timed run of one measure of one suite: the seconds of each assembly, or of the one edited assembly.</summary>
public sealed record MeasureRun(string Suite, Measure Measure, int Run, IReadOnlyList<double> Seconds)
{
    public double TotalSeconds => Seconds.Sum();
}

/// <summary>
/// What a run records of one suite: the resolved version of each package its project references and of the
/// Microsoft Testing Platform, the last commit of its folder, and the arguments that list the tests and that run the
/// one test of the measure.
/// </summary>
public sealed record SuiteRecord(
    string Suite,
    IReadOnlyDictionary<string, string> Packages,
    string? FolderCommit,
    IReadOnlyList<string> ListTests,
    IReadOnlyList<string> OneTest);

/// <summary>The machine of a run.</summary>
public sealed record ComparisonMachine(string Os, string Architecture, string? Cpu, int LogicalProcessors, long MemoryBytes, string Sdk);

/// <summary>
/// The <c>--compare</c> mode under the JIT: writes the suites of <see cref="ComparisonSuites"/>, checks the failing
/// test and the break tests of each, then times restore, cold build, build after an edit to one test, discovery,
/// the run of the whole suite and the run of one test by ID for each suite, and writes <c>results.json</c> and
/// <c>comparison.md</c>. Each measure runs its runs in turn, and the order of the suites rotates from one run to the
/// next. Every timed step must exit with 0.
/// </summary>
public static partial class ComparisonRun
{
    /// <summary>The runs of each measure that docs/design/comparison.md sets.</summary>
    public static IReadOnlyDictionary<Measure, int> DefaultRuns { get; } = new Dictionary<Measure, int>
    {
        [Measure.Restore] = 3,
        [Measure.ColdBuild] = 3,
        [Measure.EditBuild] = 5,
        [Measure.Discovery] = 10,
        [Measure.Run] = 10,
        [Measure.OneTest] = 10,
    };

    public static int Run(SuiteSize size, string? packages, IReadOnlyDictionary<Measure, int> runs, string output, string work)
    {
        var projects = ComparisonSuites.Write(size, packages, output, work);
        var templates = SuiteTemplate.Names.ToDictionary(name => name, name => SuiteTemplate.Load(ComparisonSuites.SuitesFolder, name));
        Console.WriteLine("Checking the failing test and the break tests of each suite.");
        if (ComparisonSuites.Check(projects.Where(project => project.Kind is SuiteProjectKind.Failing or SuiteProjectKind.Breaks).ToArray()) != 0)
        {
            return 1;
        }

        var checks = SuiteTemplate.Names.ToDictionary(name => name, name => projects.Where(project => project.Suite == name && project.Kind == SuiteProjectKind.Checks).ToArray());
        var measured = new List<MeasureRun>();

        void Each(Measure measure, Func<string, int, IReadOnlyList<double>?> time)
        {
            for (var run = 0; run < runs[measure]; run++)
            {
                foreach (var suite in Rotate(SuiteTemplate.Names, run))
                {
                    if (time(suite, run) is not { } seconds)
                    {
                        continue;
                    }

                    measured.Add(new(suite, measure, run + 1, seconds));
                    Console.WriteLine($"{ComparisonReport.MeasureName(measure)}, run {run + 1}, {ComparisonReport.SuiteName(suite)}: {string.Join(" + ", seconds.Select(value => value.ToString("F2", CultureInfo.InvariantCulture)))} s");
                }
            }
        }

        Each(Measure.Restore, (suite, _) => checks[suite].Select(Restore).ToArray());
        var records = SuiteTemplate.Names.Select(name => new SuiteRecord(
            name,
            ResolvedPackages(File.ReadAllText(Path.Combine(checks[name][0].Directory, "obj", "project.assets.json"))),
            FolderCommit(name),
            templates[name].ListTests,
            templates[name].OneTestArguments(checks[name][0].Name, size.TestsIn(0) / 2))).ToArray();

        Each(Measure.ColdBuild, (suite, _) => checks[suite].Select(project => Program.Build(project.ProjectFile)).ToArray());

        // The first edit and build of each suite is untimed. It starts the build servers and leaves them warm.
        var edited = checks.ToDictionary(pair => pair.Key, pair => pair.Value[0]);
        foreach (var suite in SuiteTemplate.Names)
        {
            EditBuild(edited[suite], 0, size);
        }

        Each(Measure.EditBuild, (suite, run) => [EditBuild(edited[suite], run + 1, size)]);
        Program.Dotnet("build-server", "shutdown");

        var executables = SuiteTemplate.Names.Where(name => ComparisonSuites.IsExecutable(checks[name][0])).ToHashSet();
        foreach (var suite in executables)
        {
            if (templates[suite].ListTests.Count == 0 || templates[suite].OneTest.Count == 0)
            {
                throw new InvalidDataException($"Suites/{suite} has a test executable, and it needs {SuiteTemplate.ListTestsFile} and {SuiteTemplate.OneTestFile}.");
            }

            foreach (var project in checks[suite])
            {
                var (_, _, text) = ComparisonSuites.RunExecutable(project, templates[suite].ListTests);
                var listed = ListedTests(text, project.Name);
                Console.WriteLine($"{project.Suite}/{project.Name}, {string.Join(' ', templates[suite].ListTests)}: {listed} tests.");
                if (listed != project.Tests)
                {
                    throw new InvalidOperationException($"{project.Suite}/{project.Name} listed {listed} tests, and it has {project.Tests}.\n{text}");
                }
            }
        }

        Each(Measure.Discovery, (suite, _) => executables.Contains(suite) ? checks[suite].Select(project => Time(project, templates[suite].ListTests)).ToArray() : null);

        foreach (var suite in SuiteTemplate.Names)
        {
            foreach (var project in checks[suite])
            {
                var (counts, exitCode, _) = executables.Contains(suite) ? ComparisonSuites.RunExecutable(project) : (ComparisonSuites.RunLibrary(project.Assembly), 0, "");
                Expect(project, counts, exitCode, new RunCounts(project.Tests, 0), "the whole suite");
            }
        }

        Each(Measure.Run, (suite, _) => executables.Contains(suite) ? checks[suite].Select(project => Time(project)).ToArray() : null);

        var oneTest = records.Where(record => executables.Contains(record.Suite)).ToDictionary(record => record.Suite, record => record.OneTest);
        foreach (var (suite, arguments) in oneTest)
        {
            var (counts, exitCode, _) = ComparisonSuites.RunExecutable(checks[suite][0], arguments);
            Expect(checks[suite][0], counts, exitCode, new RunCounts(1, 0), string.Join(' ', arguments));
        }

        Each(Measure.OneTest, (suite, _) => oneTest.TryGetValue(suite, out var arguments) ? [Time(checks[suite][0], arguments)] : null);

        var report = new ComparisonReport(size, runs, measured, records, Machine(), Commit(), DateOnly.FromDateTime(DateTime.UtcNow));
        var markdown = report.ToMarkdown();
        Console.WriteLine();
        Console.WriteLine(markdown);
        File.WriteAllText(Path.Combine(output, "comparison.md"), markdown);
        File.WriteAllText(Path.Combine(output, "results.json"), report.ToJson());
        if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
        {
            File.AppendAllText(summary, markdown);
        }

        return 0;
    }

    /// <summary>The suites in the order of run <paramref name="run"/>: the list turned left by <paramref name="run"/> places.</summary>
    public static IReadOnlyList<string> Rotate(IReadOnlyList<string> suites, int run) =>
        Enumerable.Range(0, suites.Count).Select(index => suites[(run + index) % suites.Count]).ToArray();

    /// <summary>
    /// Changes the first <c>"x"</c> in method <paramref name="method"/> of <paramref name="source"/> to
    /// <paramref name="literal"/>. Check 3 of every suite holds the only <c>"x"</c> of a test.
    /// </summary>
    public static string EditCheck(string source, string method, string literal)
    {
        var start = source.IndexOf($" {method}()", StringComparison.Ordinal);
        var end = start < 0 ? -1 : source.IndexOf("\n    }", start, StringComparison.Ordinal);
        var x = start < 0 ? -1 : source.IndexOf("\"x\"", start, StringComparison.Ordinal);
        return x < 0 || x > end
            ? throw new InvalidDataException($"{method} has no \"x\" to edit.")
            : string.Concat(source.AsSpan(0, x), literal, source.AsSpan(x + 3));
    }

    /// <summary>
    /// The number of tests a listing of project <paramref name="name"/> gives: the <c>found 10 test(s)</c> of the
    /// Microsoft Testing Platform, or else the lines that name a test of the project, as <c>-list tests</c> of the
    /// xunit v3 command line writes them.
    /// </summary>
    public static int ListedTests(string output, string name)
    {
        var found = Found().Match(output);
        return found.Success
            ? int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture)
            : output.Split('\n').Count(line => Regex.IsMatch(line.Trim(), $@"^{Regex.Escape(name)}\.OrderTests\d+\.Test\d+$"));
    }

    /// <summary>
    /// The resolved version of each package that a project references, and of Microsoft.Testing.Platform when the
    /// project has it, from the text of its <c>project.assets.json</c>.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ResolvedPackages(string assets)
    {
        using var document = JsonDocument.Parse(assets);
        var root = document.RootElement;
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Microsoft.Testing.Platform" };
        foreach (var framework in root.GetProperty("project").GetProperty("frameworks").EnumerateObject())
        {
            if (framework.Value.TryGetProperty("dependencies", out var dependencies))
            {
                wanted.UnionWith(dependencies.EnumerateObject().Select(dependency => dependency.Name));
            }
        }

        var resolved = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var library in root.GetProperty("libraries").EnumerateObject())
        {
            var slash = library.Name.IndexOf('/', StringComparison.Ordinal);
            if (library.Value.GetProperty("type").GetString() == "package" && wanted.Contains(library.Name[..slash]))
            {
                resolved[library.Name[..slash]] = library.Name[(slash + 1)..];
            }
        }

        return resolved;
    }

    /// <summary>Deletes the <c>obj</c> folder, as a fresh clone has none, and times a restore.</summary>
    private static double Restore(SuiteProject project)
    {
        var obj = Path.Combine(project.Directory, "obj");
        if (Directory.Exists(obj))
        {
            Directory.Delete(obj, recursive: true);
        }

        var timer = Stopwatch.StartNew();
        Program.Dotnet("restore", project.ProjectFile, "--disable-build-servers", "--nologo", "-v:q");
        return timer.Elapsed.TotalSeconds;
    }

    /// <summary>Edits check 3 of test <paramref name="edit"/> of the project and times an incremental build with build servers on.</summary>
    private static double EditBuild(SuiteProject project, int edit, SuiteSize size)
    {
        if (edit >= size.TestsIn(0))
        {
            throw new InvalidOperationException($"The build after an edit edits a different test in each run, and {project.Name} has {size.TestsIn(0)} tests.");
        }

        var file = Path.Combine(project.Directory, $"OrderTests{edit / SuiteSize.TestsPerClass}.cs");
        File.WriteAllText(file, EditCheck(File.ReadAllText(file), $"Test{edit}", $"\"edit{edit}\""));
        var timer = Stopwatch.StartNew();
        Program.Dotnet("build", project.ProjectFile, "-c", "Release", "--no-restore", "--nologo", "-v:q");
        return timer.Elapsed.TotalSeconds;
    }

    private static double Time(SuiteProject project, params IReadOnlyList<string> args)
    {
        var timer = Stopwatch.StartNew();
        var (_, exitCode, text) = ComparisonSuites.RunExecutable(project, args);
        var seconds = timer.Elapsed.TotalSeconds;
        return exitCode == 0
            ? seconds
            : throw new InvalidOperationException($"{project.Host} {string.Join(' ', args)} exited with {exitCode}.\n{text}");
    }

    private static void Expect(SuiteProject project, RunCounts? counts, int? exitCode, RunCounts expected, string what)
    {
        var ran = $"{counts?.ToString() ?? "no summary"} with exit code {exitCode}";
        Console.WriteLine($"{project.Suite}/{project.Name}, {what}: {ran}.");
        if (counts != expected || exitCode != 0)
        {
            throw new InvalidOperationException($"{project.Suite}/{project.Name} ran {ran} for {what}, and {expected} with exit code 0 was expected.");
        }
    }

    private static string? FolderCommit(string suite)
    {
        try
        {
            return Program.Capture("git", "log", "-1", "--format=%H", "--", $":/test/ColdBuild/Suites/{suite}").Trim() is { Length: > 0 } commit ? commit : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static string Commit() =>
        Environment.GetEnvironmentVariable("GITHUB_SHA") is { Length: > 0 } sha ? sha : Program.Capture("git", "rev-parse", "HEAD").Trim();

    private static ComparisonMachine Machine() => new(
        RuntimeInformation.OSDescription.Trim(),
        RuntimeInformation.OSArchitecture.ToString(),
        Cpu(),
        Environment.ProcessorCount,
        GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
        Program.Capture("dotnet", "--version").Trim());

    private static string? Cpu()
    {
        if (OperatingSystem.IsLinux() && File.Exists("/proc/cpuinfo"))
        {
            return File.ReadLines("/proc/cpuinfo").FirstOrDefault(line => line.StartsWith("model name", StringComparison.Ordinal))?.Split(':', 2)[1].Trim();
        }

        return OperatingSystem.IsMacOS() ? Program.Capture("sysctl", "-n", "machdep.cpu.brand_string").Trim() : null;
    }

    [GeneratedRegex(@"\bfound (\d+) test\(s\)")]
    private static partial Regex Found();
}
