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

/// <summary>The two halves of docs/design/comparison.md: the suites under the JIT and under Native AOT.</summary>
public enum CompareMode
{
    Jit,
    Aot,
}

/// <summary>
/// A timed measure of docs/design/comparison.md, in the order the run takes them. Publish is timed under Native AOT
/// only, and the cold build of the empty bodies under the JIT only.
/// </summary>
public enum Measure
{
    Restore,
    ColdBuild,
    EditBuild,
    Publish,
    Discovery,
    Run,
    OneTest,
    EmptyColdBuild,
}

/// <summary>One timed run of one measure of one suite in one mode: the seconds of each assembly, or of the one edited assembly.</summary>
public sealed record MeasureRun(string Suite, CompareMode Mode, Measure Measure, int Run, IReadOnlyList<double> Seconds)
{
    public double TotalSeconds => Seconds.Sum();
}

/// <summary>The bytes of the output of each assembly of one suite in one mode, without symbol files.</summary>
public sealed record OutputSize(string Suite, CompareMode Mode, IReadOnlyList<long> Bytes)
{
    public long TotalBytes => Bytes.Sum();
}

/// <summary>A measure of a suite that stopped at its time limit and was not repeated.</summary>
public sealed record StoppedStep(string Suite, CompareMode Mode, Measure Measure);

/// <summary>
/// What a run records of one suite in one mode: the resolved version of each package its project references and of
/// the Microsoft Testing Platform, the last commit of its folder, the arguments that list the tests and that run the
/// one test of the measure, and under Native AOT the reason its framework cannot publish, when it cannot.
/// </summary>
public sealed record SuiteRecord(
    string Suite,
    CompareMode Mode,
    IReadOnlyDictionary<string, string> Packages,
    string? FolderCommit,
    IReadOnlyList<string> ListTests,
    IReadOnlyList<string> OneTest)
{
    public string? NoNativeAot { get; init; }
}

/// <summary>The machine of a run. <see cref="Image"/> is the runner image of a GitHub-hosted runner, and null elsewhere.</summary>
public sealed record ComparisonMachine(string Os, string Architecture, string? Cpu, int LogicalProcessors, long MemoryBytes, string Sdk)
{
    public string? Image { get; init; }
}

/// <summary>
/// What the failing test of one suite printed in one mode, after <see cref="ComparisonRun.Normalize"/>, with the
/// line and the text of its check in <see cref="SuiteWriter.FailingFile"/>.
/// </summary>
public sealed record FailureOutput(string Suite, CompareMode Mode, int Line, string Check, string Output);

/// <summary>
/// The <c>--compare</c> mode: writes the suites of <see cref="ComparisonSuites"/> and checks the failing test and the
/// break tests of each. Then, under the JIT and under Native AOT, it times restore, cold build, build after an edit
/// to one test, discovery, the run of the whole suite and the run of one test by ID for each suite, and under Native
/// AOT the publish too, and under the JIT the cold build of the empty bodies. It records the bytes of the output of
/// each suite and the output of its failing test in each mode, and writes <c>results.json</c> and <c>comparison.md</c>.
/// Under Native AOT a suite whose folder holds <see cref="SuiteTemplate.NoNativeAotFile"/> is
/// listed with its reason and not timed, and discovery and the runs call the published binary. Each measure runs its
/// runs in turn, and the order of the suites rotates from one run to the next. Every timed step must exit with 0.
/// </summary>
public static partial class ComparisonRun
{
    /// <summary>The runs of each measure that docs/design/comparison.md sets.</summary>
    public static IReadOnlyDictionary<Measure, int> DefaultRuns { get; } = new Dictionary<Measure, int>
    {
        [Measure.Restore] = 3,
        [Measure.ColdBuild] = 3,
        [Measure.EditBuild] = 5,
        [Measure.Publish] = 3,
        [Measure.Discovery] = 10,
        [Measure.Run] = 10,
        [Measure.OneTest] = 10,
        [Measure.EmptyColdBuild] = 3,
    };

    /// <summary>The time a publish of one assembly may take before it stops. The research records a publish of 84 minutes.</summary>
    public static TimeSpan PublishLimit { get; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Runs the comparison and writes <c>results.json</c> and <c>comparison.md</c>, the page of <see cref="ComparisonPage"/>
    /// from this one run. <paramref name="reason"/> is one of <see cref="ComparisonReport.Reasons"/>.
    /// </summary>
    public static int Run(SuiteSize size, string? packages, IReadOnlyDictionary<Measure, int> runs, IReadOnlyList<CompareMode> modes, string reason, string output, string work)
    {
        var settings = ComparisonSettings.Load(ComparisonSettings.HarnessFile);
        var feed = Path.GetFullPath(packages ?? throw new ArgumentException("--compare needs --packages, the folder that holds the packed VerificationGlue packages."));
        var pinned = PinSdk(settings.Sdk, work);
        var projects = ComparisonSuites.Write(size, feed, output, work);
        var templates = SuiteTemplate.Names.ToDictionary(name => name, name => SuiteTemplate.Load(ComparisonSuites.SuitesFolder, name));
        Console.WriteLine("Checking the failing test and the break tests of each suite.");
        if (ComparisonSuites.Check(projects.Where(project => project.Kind is SuiteProjectKind.Failing or SuiteProjectKind.Breaks).ToArray()) != 0)
        {
            return 1;
        }

        var results = new Results();
        var machine = Machine();
        string? runtimeIdentifier = null;
        foreach (var mode in modes)
        {
            results.Machines[mode] = machine;
            if (mode == CompareMode.Aot)
            {
                runtimeIdentifier = RuntimeInformation.RuntimeIdentifier;
                TimeMode(mode, ComparisonSuites.WriteAot(size, feed, Path.Combine(work, "aot"), runtimeIdentifier), templates, size, runs, results, work);
            }
            else
            {
                // ComparisonSuites.Check built the failing test of each suite under the JIT.
                foreach (var failing in projects.Where(project => project.Kind == SuiteProjectKind.Failing && ComparisonSuites.IsExecutable(project)))
                {
                    results.Failures.Add(RunFailing(failing, mode, work));
                }

                TimeMode(mode, projects, templates, size, runs, results, work);
            }
        }

        var report = new ComparisonReport(size, runs, results.Measured, results.Suites, results.Sizes, results.Stopped, runtimeIdentifier, results.Machines, Commit(), DateOnly.FromDateTime(DateTime.UtcNow))
        {
            Failures = results.Failures,
            Reason = reason,
            Runner = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" ? settings.Runner : null,
            PinnedSdk = pinned ? settings.Sdk : null,
        };
        var markdown = ComparisonPage.Write([new StoredRun(null, report)], settings);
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

    /// <summary>
    /// Makes <paramref name="work"/> the current folder, because <c>dotnet</c> reads <c>global.json</c> from there, and
    /// writes a <c>global.json</c> that pins <paramref name="sdk"/> with roll forward off. Returns false, and pins
    /// nothing, when that SDK is not on this machine.
    /// </summary>
    private static bool PinSdk(string sdk, string work)
    {
        Environment.CurrentDirectory = work;
        if (!Program.Capture("dotnet", "--list-sdks").Split('\n').Any(line => line.StartsWith(sdk + " ", StringComparison.Ordinal)))
        {
            Console.WriteLine($"The .NET SDK {sdk} of {ComparisonSettings.FileName} is not on this machine, so the suites build with the SDK that dotnet picks.");
            return false;
        }

        File.WriteAllText(Path.Combine(work, "global.json"), $$"""{ "sdk": { "version": "{{sdk}}", "rollForward": "disable" } }""" + "\n");
        return true;
    }

    /// <summary>Runs the failing test of a suite, checks that it fails, and keeps its output.</summary>
    private static FailureOutput RunFailing(SuiteProject project, CompareMode mode, string work)
    {
        var (counts, exitCode, text) = ComparisonSuites.RunExecutable(project);
        if (counts != new RunCounts(1, 1) || exitCode == 0)
        {
            throw new InvalidOperationException($"{project.Suite}/{project.Name} ran {counts?.ToString() ?? "no summary"} with exit code {exitCode} under {ComparisonReport.ModeName(mode)}, and one failed test was expected.\n{text}");
        }

        Console.WriteLine($"Under {ComparisonReport.ModeName(mode)}, kept the output of {project.Suite}/{project.Name}.");
        return new(project.Suite, mode, project.Check!.Line, project.Check.Text, Normalize(text, work));
    }

    /// <summary>
    /// The output of a test executable with the parts that change from one run or machine to the next replaced: the
    /// work folder with <c>&lt;work&gt;</c>, each duration with <c>&lt;time&gt;</c>, a random seed with
    /// <c>&lt;seed&gt;</c>, and a hash of 32 or more hex digits with <c>&lt;hash&gt;</c>. The work folder is replaced in
    /// full and as a relative path of two or more of its last folders, such as <c>artifacts/comparison/work</c>. Colour
    /// codes go, line ends become <c>\n</c>, and spaces at the end of a line go.
    /// </summary>
    public static string Normalize(string output, string work)
    {
        var text = Ansi().Replace(output.Replace("\r\n", "\n", StringComparison.Ordinal), "");
        var parts = work.Replace('\\', '/').TrimEnd('/').Split('/');
        text = text.Replace(work.TrimEnd('/', '\\'), "<work>", StringComparison.Ordinal);
        for (var start = 0; start <= parts.Length - 2; start++)
        {
            var tail = string.Join('/', parts[start..]);
            if (tail.Trim('/').Contains('/', StringComparison.Ordinal))
            {
                text = text.Replace(tail, "<work>", StringComparison.Ordinal);
            }
        }

        text = Duration().Replace(text, "<time>");
        text = Seed().Replace(text, "<seed>");
        text = Hash().Replace(text, "<hash>");
        return string.Join('\n', text.Split('\n').Select(line => line.TrimEnd())).Trim('\n') + "\n";
    }

    /// <summary>Times every measure of <paramref name="mode"/> for the <c>Checks</c> projects of each suite in <paramref name="projects"/>.</summary>
    private static void TimeMode(
        CompareMode mode,
        IReadOnlyList<SuiteProject> projects,
        IReadOnlyDictionary<string, SuiteTemplate> templates,
        SuiteSize size,
        IReadOnlyDictionary<Measure, int> runs,
        Results results,
        string work)
    {
        var modeName = ComparisonReport.ModeName(mode);
        var checks = SuiteTemplate.Names.ToDictionary(name => name, name => projects.Where(project => project.Suite == name && project.Kind == SuiteProjectKind.Checks).ToArray());
        var timed = SuiteTemplate.Names.Where(name => checks[name].Length > 0).ToArray();
        var stopped = new HashSet<string>();

        void Each(Measure measure, Func<string, int, IReadOnlyList<double>?> time)
        {
            for (var run = 0; run < runs[measure]; run++)
            {
                foreach (var suite in Rotate(timed, run))
                {
                    if (time(suite, run) is not { } seconds)
                    {
                        continue;
                    }

                    results.Measured.Add(new(suite, mode, measure, run + 1, seconds));
                    Console.WriteLine($"Under {modeName}, {ComparisonReport.MeasureName(measure)}, run {run + 1}, {ComparisonReport.SuiteName(suite)}: {string.Join(" + ", seconds.Select(value => value.ToString("F2", CultureInfo.InvariantCulture)))} s");
                }
            }
        }

        foreach (var suite in SuiteTemplate.Names.Except(timed))
        {
            Console.WriteLine($"Under {modeName}, {ComparisonReport.SuiteName(suite)} is not supported: {templates[suite].NoNativeAot}");
        }

        // An untimed restore fills the package folder, so that no timed restore downloads.
        foreach (var project in timed.SelectMany(suite => checks[suite]))
        {
            Program.Dotnet(["restore", project.ProjectFile, .. project.RuntimeArguments, "--nologo", "-v:q"]);
        }

        Each(Measure.Restore, (suite, _) => checks[suite].Select(Restore).ToArray());
        var records = SuiteTemplate.Names.ToDictionary(name => name, name => new SuiteRecord(
            name,
            mode,
            checks[name].Length > 0 ? ResolvedPackages(File.ReadAllText(Path.Combine(checks[name][0].Directory, "obj", "project.assets.json"))) : new Dictionary<string, string>(),
            FolderCommit(name),
            templates[name].ListTests,
            templates[name].OneTestArguments(SuiteWriter.ProjectName(SuiteProjectKind.Checks, 0), size.TestsIn(0) / 2))
        {
            NoNativeAot = checks[name].Length > 0 ? null : templates[name].NoNativeAot,
        });
        results.Suites.AddRange(records.Values);

        Each(Measure.ColdBuild, (suite, _) => checks[suite].Select(project => Program.Build(project.ProjectFile, [.. project.RuntimeArguments])).ToArray());

        if (mode == CompareMode.Jit)
        {
            var empty = timed.ToDictionary(name => name, name => projects.Where(project => project.Suite == name && project.Kind == SuiteProjectKind.Empty).ToArray());
            foreach (var project in timed.SelectMany(suite => empty[suite]))
            {
                Program.Dotnet("restore", project.ProjectFile, "--nologo", "-v:q");
            }

            Each(Measure.EmptyColdBuild, (suite, _) => empty[suite].Select(project => Program.Build(project.ProjectFile)).ToArray());
        }

        // The first edit and build of each suite is untimed. It starts the build servers and leaves them warm.
        var edited = timed.ToDictionary(suite => suite, suite => checks[suite][0]);
        foreach (var suite in timed)
        {
            EditBuild(edited[suite], 0, size);
        }

        Each(Measure.EditBuild, (suite, run) => [EditBuild(edited[suite], run + 1, size)]);
        Program.Dotnet("build-server", "shutdown");

        var executables = timed.Where(name => ComparisonSuites.IsExecutable(checks[name][0])).ToHashSet();
        if (mode == CompareMode.Aot)
        {
            Each(Measure.Publish, (suite, _) => executables.Contains(suite) && !stopped.Contains(suite) ? Publish(checks[suite], mode, results, stopped) : null);
        }

        executables.ExceptWith(stopped);
        if (mode == CompareMode.Aot)
        {
            foreach (var suite in executables)
            {
                var failing = projects.Single(project => project.Suite == suite && project.Kind == SuiteProjectKind.Failing);
                Program.Dotnet(["restore", failing.ProjectFile, .. failing.RuntimeArguments, "--nologo", "-v:q"]);
                Program.Dotnet(["build", failing.ProjectFile, "-c", "Release", .. failing.RuntimeArguments, "--no-restore", "--nologo", "-v:q"]);
                if (!Program.RunWithin(PublishLimit, "dotnet", ["publish", failing.ProjectFile, "-c", "Release", .. failing.RuntimeArguments, "--no-build", "--nologo", "-v:q"]))
                {
                    Console.WriteLine($"Under {modeName}, the publish of {suite}/{failing.Name} stopped after {PublishLimit.TotalMinutes:F0} minutes, so the page has no output of its failing test.");
                    continue;
                }

                results.Failures.Add(RunFailing(failing, mode, work));
            }
        }

        foreach (var suite in mode == CompareMode.Jit ? timed : executables.ToArray())
        {
            var sizes = checks[suite].Select(project => FolderBytes(mode == CompareMode.Jit ? project.Output : project.PublishFolder)).ToArray();
            results.Sizes.Add(new(suite, mode, sizes));
            Console.WriteLine($"Under {modeName}, size of the output, {ComparisonReport.SuiteName(suite)}: {string.Join(" + ", sizes.Select(bytes => bytes.ToString("N0", CultureInfo.InvariantCulture)))} bytes");
        }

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
                Console.WriteLine($"Under {modeName}, {project.Suite}/{project.Name}, {string.Join(' ', templates[suite].ListTests)}: {listed} tests.");
                if (listed != project.Tests)
                {
                    throw new InvalidOperationException($"{project.Suite}/{project.Name} listed {listed} tests under {modeName}, and it has {project.Tests}.\n{text}");
                }
            }
        }

        Each(Measure.Discovery, (suite, _) => executables.Contains(suite) ? checks[suite].Select(project => Time(project, templates[suite].ListTests)).ToArray() : null);

        foreach (var suite in timed)
        {
            foreach (var project in checks[suite])
            {
                if (executables.Contains(suite))
                {
                    var (counts, exitCode, _) = ComparisonSuites.RunExecutable(project);
                    Expect(project, counts, exitCode, new RunCounts(project.Tests, 0), $"the whole suite under {modeName}");
                }
                else if (mode == CompareMode.Jit)
                {
                    Expect(project, ComparisonSuites.RunLibrary(project.Assembly), 0, new RunCounts(project.Tests, 0), "the whole suite");
                }
            }
        }

        Each(Measure.Run, (suite, _) => executables.Contains(suite) ? checks[suite].Select(project => Time(project)).ToArray() : null);

        foreach (var suite in executables)
        {
            var (counts, exitCode, _) = ComparisonSuites.RunExecutable(checks[suite][0], records[suite].OneTest);
            Expect(checks[suite][0], counts, exitCode, new RunCounts(1, 0), $"{string.Join(' ', records[suite].OneTest)} under {modeName}");
        }

        Each(Measure.OneTest, (suite, _) => executables.Contains(suite) ? [Time(checks[suite][0], records[suite].OneTest)] : null);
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
    /// The bytes of the files in <paramref name="folder"/> and its subfolders, without symbol files: files that end
    /// in <c>.pdb</c> or <c>.dbg</c>, and the <c>.dSYM</c> folders that Native AOT writes on macOS.
    /// </summary>
    public static long FolderBytes(string folder) =>
        new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories)
            .Where(file => file.Extension is not (".pdb" or ".dbg")
                && !Path.GetRelativePath(folder, file.FullName).Split(Path.DirectorySeparatorChar).Any(part => part.EndsWith(".dSYM", StringComparison.Ordinal)))
            .Sum(file => file.Length);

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
        Program.Dotnet(["restore", project.ProjectFile, .. project.RuntimeArguments, "--disable-build-servers", "--nologo", "-v:q"]);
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
        Program.Dotnet(["build", project.ProjectFile, "-c", "Release", .. project.RuntimeArguments, "--no-restore", "--nologo", "-v:q"]);
        return timer.Elapsed.TotalSeconds;
    }

    /// <summary>
    /// Times the publish of each project of a suite after the cold build. A publish with <c>--no-build</c> skips the
    /// native compile when its output is current, so the native code and the publish folder are deleted first. A
    /// publish over <see cref="PublishLimit"/> stops, adds the suite to <paramref name="stopped"/> and gives null.
    /// </summary>
    private static double[]? Publish(IReadOnlyList<SuiteProject> projects, CompareMode mode, Results results, HashSet<string> stopped)
    {
        var seconds = new double[projects.Count];
        for (var index = 0; index < projects.Count; index++)
        {
            var project = projects[index];
            foreach (var folder in new[] { project.NativeFolder, project.PublishFolder })
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, recursive: true);
                }
            }

            var timer = Stopwatch.StartNew();
            if (!Program.RunWithin(PublishLimit, "dotnet", ["publish", project.ProjectFile, "-c", "Release", .. project.RuntimeArguments, "--no-build", "--disable-build-servers", "--nologo", "-v:q"]))
            {
                Console.WriteLine($"Under {ComparisonReport.ModeName(mode)}, the publish of {project.Suite}/{project.Name} stopped after {PublishLimit.TotalMinutes:F0} minutes, and is not repeated.");
                stopped.Add(project.Suite);
                results.Stopped.Add(new(project.Suite, mode, Measure.Publish));
                return null;
            }

            seconds[index] = timer.Elapsed.TotalSeconds;
        }

        return seconds;
    }

    private static double Time(SuiteProject project, params IReadOnlyList<string> args)
    {
        var timer = Stopwatch.StartNew();
        var (_, exitCode, text) = ComparisonSuites.RunExecutable(project, args);
        var seconds = timer.Elapsed.TotalSeconds;
        return exitCode == 0
            ? seconds
            : throw new InvalidOperationException($"{project.Executable} {string.Join(' ', args)} exited with {exitCode}.\n{text}");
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
            return Program.Capture("git", "-C", AppContext.BaseDirectory, "log", "-1", "--format=%H", "--", $":/test/ColdBuild/Suites/{suite}").Trim() is { Length: > 0 } commit ? commit : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static string Commit() =>
        Environment.GetEnvironmentVariable("GITHUB_SHA") is { Length: > 0 } sha ? sha : Program.Capture("git", "-C", AppContext.BaseDirectory, "rev-parse", "HEAD").Trim();

    private static ComparisonMachine Machine() => new(
        RuntimeInformation.OSDescription.Trim(),
        RuntimeInformation.OSArchitecture.ToString(),
        Cpu(),
        Environment.ProcessorCount,
        GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
        Program.Capture("dotnet", "--version").Trim())
    {
        Image = Environment.GetEnvironmentVariable("ImageOS") is { Length: > 0 } os && Environment.GetEnvironmentVariable("ImageVersion") is { Length: > 0 } version
            ? $"{os} {version}"
            : null,
    };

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

    /// <summary>A duration such as <c>1s 013ms</c>, <c>0.123s</c>, <c>12 ms</c>, <c>1m 2s</c> or <c>00:00:01.234</c>.</summary>
    [GeneratedRegex(@"(?<![\w.:])(?:(?:\d+h ?)?(?:\d+m ?)?(?:\d+(?:\.\d+)? ?s ?)?\d+(?:\.\d+)? ?ms|(?:\d+h ?)?(?:\d+m ?)?\d+(?:\.\d+)? ?s|\d{2}:\d{2}:\d{2}(?:\.\d+)?)(?![\w.])")]
    private static partial Regex Duration();

    [GeneratedRegex(@"(?<=\bseed\s?[=:]\s?)\d+", RegexOptions.IgnoreCase)]
    private static partial Regex Seed();

    [GeneratedRegex(@"(?<![0-9A-Fa-f])[0-9A-Fa-f]{32,}(?![0-9A-Fa-f])")]
    private static partial Regex Hash();

    [GeneratedRegex(@"\x1B\[[0-9;]*[A-Za-z]")]
    private static partial Regex Ansi();

    /// <summary>What the modes of one run collect for the report.</summary>
    private sealed class Results
    {
        public Dictionary<CompareMode, ComparisonMachine> Machines { get; } = [];

        public List<FailureOutput> Failures { get; } = [];

        public List<MeasureRun> Measured { get; } = [];

        public List<SuiteRecord> Suites { get; } = [];

        public List<OutputSize> Sizes { get; } = [];

        public List<StoppedStep> Stopped { get; } = [];
    }
}
