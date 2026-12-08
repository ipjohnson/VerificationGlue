using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ColdBuild;

/// <summary>How a build of the <c>--registration</c> benchmark registers its tests.</summary>
public enum Registration
{
    /// <summary>The registration generator does not run, so the build registers no test.</summary>
    Off,

    /// <summary>The registration generator with <c>VerificationGlueRegistration=Descriptors</c>.</summary>
    Descriptors,

    /// <summary>The registration generator with <c>VerificationGlueRegistration=Compact</c>.</summary>
    Compact,
}

/// <summary>
/// The <c>--registration</c> benchmark: the tests of the default run with the real <c>[VerifyTest]</c> in place of
/// the stand-in, built cold without the registration generator and with each value of
/// <c>VerificationGlueRegistration</c>. It reports the user CPU seconds that registration adds to one assembly,
/// and the time that <c>--list-tests</c> takes to discover every test of each build.
/// </summary>
public static class RegistrationBenchmark
{
    /// <summary>The runs of <c>--list-tests</c> for each build. Each run is short, so it runs more often than a build.</summary>
    public const int DiscoveryRuns = 10;

    /// <summary>The longest one build may run before the benchmark stops it and fails.</summary>
    public static readonly TimeSpan BuildLimit = TimeSpan.FromMinutes(15);

    /// <summary>The longest one run of <c>--list-tests</c> may run before the benchmark stops it and fails.</summary>
    public static readonly TimeSpan DiscoveryLimit = TimeSpan.FromMinutes(2);

    /// <summary>The exit code of a Microsoft.Testing.Platform application that found no test.</summary>
    private const int ZeroTestsExitCode = 8;

    private static readonly string[] Packages =
    [
        "Microsoft.Testing.Platform",
        "Microsoft.Testing.Platform.MSBuild",
        "Microsoft.Testing.Extensions.TrxReport.Abstractions",
    ];

    public static int Run(int testCount, int callsPerTest, int assemblies, int repeat, string output, string work, string lib)
    {
        if (OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("--registration reads the CPU time of the builds with getrusage, which Windows does not have.");
        }

        FrameworksBenchmark.CopyPackage(lib);
        var versions = Packages.ToDictionary(package => package, Program.PackageVersion);
        var registrations = Enum.GetValues<Registration>();
        var projects = registrations.ToDictionary(registration => registration, _ => new List<string>());
        var classes = 0;
        var calls = 0;
        for (var index = 0; index < assemblies; index++)
        {
            var tests = (testCount / assemblies) + (index < testCount % assemblies ? 1 : 0);
            var sources = new TestSources($"Bench.Tests{index}", tests, callsPerTest, realVerifyTest: true);
            classes += sources.Classes;
            calls += sources.Calls;
            foreach (var registration in registrations)
            {
                // Each build has its own folder, so discovery reads the assembly of its own build.
                var directory = Path.Combine(work, registration.ToString(), $"Bench.Tests{index}");
                Directory.CreateDirectory(directory);
                foreach (var (path, text) in sources.Files())
                {
                    File.WriteAllText(Path.Combine(directory, path), text);
                }

                var project = Path.Combine(directory, $"Bench.Tests{index}.csproj");
                File.WriteAllText(project, ProjectFile(registration, versions));
                projects[registration].Add(project);
                var restore = RunWithin($"The restore of {project}", BuildLimit, "dotnet", ["restore", project, "--nologo", "-v:q"]);
                if (restore.ExitCode != 0)
                {
                    throw new InvalidOperationException($"The restore of {project} exited with {restore.ExitCode}.\n{restore.Output}\n{restore.Error}");
                }
            }
        }

        Console.WriteLine($"Wrote {testCount:N0} tests with {calls:N0} calls in {classes:N0} classes and {assemblies} assemblies for each of {registrations.Length} builds under {work}.");

        var builds = new List<RegistrationBuild>();
        for (var index = 0; index < repeat; index++)
        {
            // Rotating the order spreads any drift in machine load across the builds.
            for (var step = 0; step < registrations.Length; step++)
            {
                var registration = registrations[(index + step) % registrations.Length];
                var measured = projects[registration].Select(project => Build(registration, project)).ToArray();
                var build = new RegistrationBuild(registration, index, measured.Select(item => item.Wall).ToArray(), measured.Select(item => item.Cpu).ToArray());
                builds.Add(build);
                Console.WriteLine($"Run {index + 1}, {RegistrationReport.Name(registration)}: {Join(build.AssemblyCpuSeconds)} CPU s, {Join(build.AssemblyWallSeconds)} s");
                Check(registration, CountRegistryCalls(projects[registration]), assemblies);
            }
        }

        var discoveries = new List<RegistrationDiscovery>();
        for (var index = 0; index < DiscoveryRuns; index++)
        {
            for (var step = 0; step < registrations.Length; step++)
            {
                var registration = registrations[(index + step) % registrations.Length];
                var measured = projects[registration].Select(project => Discover(registration, project)).ToArray();
                var discovery = new RegistrationDiscovery(registration, index, measured.Sum(item => item.Wall), measured.Sum(item => item.Cpu), measured.Sum(item => item.Tests));
                discoveries.Add(discovery);
                var expected = registration == Registration.Off ? 0 : testCount;
                if (discovery.Tests != expected)
                {
                    throw new InvalidOperationException($"{RegistrationReport.Name(registration)} listed {discovery.Tests} tests, and {expected} were expected.");
                }
            }
        }

        var commit = Environment.GetEnvironmentVariable("GITHUB_SHA") is { Length: > 0 } sha ? sha : Program.Capture("git", "rev-parse", "HEAD").Trim();
        var report = new RegistrationReport(assemblies, testCount, calls, classes, builds, discoveries, versions, $"{Program.Describe()} Commit: `{commit}`.");
        var markdown = report.ToMarkdown();
        Console.WriteLine();
        Console.WriteLine(markdown);
        File.WriteAllText(Path.Combine(output, "registration-report.md"), markdown);
        File.WriteAllText(Path.Combine(output, "registration-report.json"), JsonSerializer.Serialize(new
        {
            report.Assemblies,
            report.Tests,
            report.Calls,
            report.Classes,
            report.Environment,
            report.Packages,
            Builds = report.BuildResults.Select(result => new
            {
                Build = RegistrationReport.Name(result.Registration),
                result.CpuSecondsPerAssembly,
                result.AddedCpuSecondsPerAssembly,
                result.CpuRatioToOff,
                result.WallSecondsPerAssembly,
            }),
            Discovery = report.DiscoveryResults.Select(result => new
            {
                Build = RegistrationReport.Name(result.Registration),
                result.Tests,
                result.WallSeconds,
                result.WallSecondsOverOff,
                result.CpuSeconds,
                result.CpuSecondsOverOff,
            }),
            BuildRuns = builds.Select(run => new
            {
                Build = RegistrationReport.Name(run.Registration),
                Run = run.Repeat + 1,
                run.AssemblyCpuSeconds,
                run.AssemblyWallSeconds,
            }),
            DiscoveryRuns = discoveries.Select(run => new
            {
                Build = RegistrationReport.Name(run.Registration),
                Run = run.Run + 1,
                run.WallSeconds,
                run.CpuSeconds,
                run.Tests,
            }),
        }, new JsonSerializerOptions { WriteIndented = true }));

        if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
        {
            File.AppendAllText(summary, markdown);
        }

        return 0;
    }

    /// <summary>
    /// The project of one build. It references VerificationGlue.Tests, VerificationGlue and VerificationGlue.Mocks,
    /// imports their props and targets, and runs the VerificationGlue and VerificationGlue.Mocks generators, as a
    /// project that references the VerificationGlue.Tests package does. Only <see cref="Registration.Off"/> leaves
    /// out the registration generator.
    /// </summary>
    public static string ProjectFile(Registration registration, IReadOnlyDictionary<string, string> versions)
    {
        string Package(string id) => $"""    <PackageReference Include="{id}" Version="{versions[id]}" />""";

        var shape = registration == Registration.Off ? "" : $"    <VerificationGlueRegistration>{registration}</VerificationGlueRegistration>\n";
        var generator = registration == Registration.Off ? "" : """    <Analyzer Include="../../lib/VerificationGlue.Tests.Generator.dll" />""" + "\n";
        return $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <LangVersion>latest</LangVersion>
            {shape}  </PropertyGroup>
              <Import Project="../../lib/VerificationGlue.props" />
              <Import Project="../../lib/VerificationGlue.Mocks.props" />
              <Import Project="../../lib/VerificationGlue.Tests.props" />
              <ItemGroup>
                <Reference Include="VerificationGlue" HintPath="../../lib/VerificationGlue.dll" />
                <Reference Include="VerificationGlue.Mocks" HintPath="../../lib/VerificationGlue.Mocks.dll" />
                <Reference Include="VerificationGlue.Tests" HintPath="../../lib/VerificationGlue.Tests.dll" />
            {Package("Microsoft.Testing.Platform")}
            {Package("Microsoft.Testing.Platform.MSBuild")}
            {Package("Microsoft.Testing.Extensions.TrxReport.Abstractions")}
                <Analyzer Include="../../lib/VerificationGlue.Generator.dll" />
                <Analyzer Include="../../lib/VerificationGlue.Mocks.Generator.dll" />
            {generator}  </ItemGroup>
              <Import Project="../../lib/VerificationGlue.targets" />
              <Import Project="../../lib/VerificationGlue.Mocks.targets" />
              <Import Project="../../lib/VerificationGlue.Tests.targets" />
            </Project>

            """;
    }

    /// <summary>
    /// Fails the run when a build did not write the registration it is meant to time. <paramref name="calls"/>
    /// counts the assemblies that call <c>TestRegistry.Add</c>, which the descriptors shape writes, and those that
    /// call <c>TestRegistry.AddClass</c>, which the compact shape writes.
    /// </summary>
    public static void Check(Registration registration, (int Add, int AddClass) calls, int assemblies)
    {
        var expected = registration switch
        {
            Registration.Off => (0, 0),
            Registration.Descriptors => (assemblies, 0),
            _ => (0, assemblies),
        };
        if (calls != expected)
        {
            throw new InvalidOperationException(
                $"The {RegistrationReport.Name(registration)} build has {calls.Add} assemblies that call TestRegistry.Add and {calls.AddClass} that call TestRegistry.AddClass, and {expected.Item1} and {expected.Item2} were expected.");
        }
    }

    /// <summary>The number of tests in the summary line that ends the output of <c>--list-tests</c>.</summary>
    public static int CountListed(string output)
    {
        var match = Regex.Match(output, @"^Test discovery summary: found (\d+) test\(s\)", RegexOptions.Multiline);
        return match.Success
            ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
            : throw new InvalidOperationException($"The output of --list-tests has no discovery summary.\n{output}");
    }

    /// <summary>
    /// Runs <paramref name="fileName"/> and times it in wall-clock seconds and user CPU seconds. When it runs
    /// longer than <paramref name="limit"/>, it stops the process and every process it started, and throws a
    /// <see cref="TimeoutException"/> that names <paramref name="what"/> and holds the last lines of its output.
    /// </summary>
    public static ChildRun RunWithin(string what, TimeSpan limit, string fileName, IEnumerable<string> args, IReadOnlyDictionary<string, string>? environment = null)
    {
        var info = new ProcessStartInfo(fileName) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        foreach (var (name, value) in environment ?? new Dictionary<string, string>())
        {
            info.Environment[name] = value;
        }

        var output = new List<string>();
        var error = new List<string>();
        var before = ChildProcessorTime.UserSeconds();
        var timer = Stopwatch.StartNew();
        using var process = new Process { StartInfo = info };
        process.OutputDataReceived += (_, line) => Add(output, line.Data);
        process.ErrorDataReceived += (_, line) => Add(error, line.Data);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(limit))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(TimeSpan.FromSeconds(30));
            throw new TimeoutException(
                $"{what} ran longer than {limit.TotalSeconds.ToString(CultureInfo.InvariantCulture)} seconds and was stopped.\nLast lines of its error output:\n{Tail(error)}\nLast lines of its output:\n{Tail(output)}");
        }

        // The second wait returns when the redirected output has been read to its end.
        process.WaitForExit();
        var wall = timer.Elapsed.TotalSeconds;
        return new ChildRun(wall, ChildProcessorTime.UserSeconds() - before, process.ExitCode, Text(output), Text(error));
    }

    /// <summary>Times a cold rebuild of <paramref name="project"/>, as <see cref="Program.Build"/> runs it.</summary>
    private static (double Wall, double Cpu) Build(Registration registration, string project)
    {
        var run = RunWithin(
            $"The {RegistrationReport.Name(registration)} build of {project}",
            BuildLimit,
            "dotnet",
            ["build", project, "-c", "Release", "--no-restore", "--no-incremental", "--disable-build-servers", "--nologo", "-v:q"]);
        return run.ExitCode == 0
            ? (run.WallSeconds, run.CpuSeconds)
            : throw new InvalidOperationException($"The {RegistrationReport.Name(registration)} build of {project} exited with {run.ExitCode}.\n{run.Output}\n{run.Error}");
    }

    /// <summary>Times <c>--list-tests</c> on the assembly of <paramref name="project"/> and counts the tests it lists.</summary>
    private static (double Wall, double Cpu, int Tests) Discover(Registration registration, string project)
    {
        var what = $"--list-tests on the {RegistrationReport.Name(registration)} assembly {Assembly(project)}";
        var run = RunWithin(
            what,
            DiscoveryLimit,
            "dotnet",
            [Assembly(project), "--list-tests"],
            new Dictionary<string, string> { ["TESTINGPLATFORM_TELEMETRY_OPTOUT"] = "1", ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1" });
        var tests = CountListed(run.Output);
        return run.ExitCode == (tests == 0 ? ZeroTestsExitCode : 0)
            ? (run.WallSeconds, run.CpuSeconds, tests)
            : throw new InvalidOperationException($"{what} exited with {run.ExitCode}.\n{run.Output}\n{run.Error}");
    }

    private static void Add(List<string> lines, string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (lines)
        {
            lines.Add(line);
        }
    }

    private static string Text(List<string> lines)
    {
        lock (lines)
        {
            return string.Join('\n', lines);
        }
    }

    private static string Tail(List<string> lines)
    {
        lock (lines)
        {
            return string.Join('\n', lines.Skip(Math.Max(0, lines.Count - 20)));
        }
    }

    private static string Assembly(string project) =>
        Path.Combine(Path.GetDirectoryName(project)!, "bin", "Release", "net10.0", Path.GetFileNameWithoutExtension(project) + ".dll");

    private static (int Add, int AddClass) CountRegistryCalls(IEnumerable<string> projects)
    {
        var add = 0;
        var addClass = 0;
        foreach (var project in projects)
        {
            using var stream = File.OpenRead(Assembly(project));
            using var pe = new PEReader(stream);
            var metadata = pe.GetMetadataReader();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var handle in metadata.MemberReferences)
            {
                var member = metadata.GetMemberReference(handle);
                if (member.Parent.Kind == HandleKind.TypeReference &&
                    metadata.GetString(metadata.GetTypeReference((TypeReferenceHandle)member.Parent).Name) == "TestRegistry")
                {
                    names.Add(metadata.GetString(member.Name));
                }
            }

            add += names.Contains("Add") ? 1 : 0;
            addClass += names.Contains("AddClass") ? 1 : 0;
        }

        return (add, addClass);
    }

    private static string Join(IEnumerable<double> values) => string.Join(" + ", values.Select(value => value.ToString("F1", CultureInfo.InvariantCulture)));
}

/// <summary>A child process that exited within its limit, with its times and its output.</summary>
public sealed record ChildRun(double WallSeconds, double CpuSeconds, int ExitCode, string Output, string Error);

/// <summary>One cold build of every assembly of one registration.</summary>
public sealed record RegistrationBuild(Registration Registration, int Repeat, IReadOnlyList<double> AssemblyWallSeconds, IReadOnlyList<double> AssemblyCpuSeconds)
{
    public double TotalWallSeconds => AssemblyWallSeconds.Sum();

    public double TotalCpuSeconds => AssemblyCpuSeconds.Sum();
}

/// <summary>One run of <c>--list-tests</c> on every assembly of one registration, with the summed times and tests.</summary>
public sealed record RegistrationDiscovery(Registration Registration, int Run, double WallSeconds, double CpuSeconds, int Tests);

/// <param name="CpuSecondsPerAssembly">The median over runs of the summed user CPU seconds of all assemblies, divided by the assemblies.</param>
/// <param name="AddedCpuSecondsPerAssembly">What <see cref="CpuSecondsPerAssembly"/> adds to the build with registration off.</param>
/// <param name="CpuRatioToOff">The ratio of <see cref="CpuSecondsPerAssembly"/> to the build with registration off.</param>
/// <param name="WallSecondsPerAssembly">The median over runs of the summed wall-clock seconds of all assemblies, divided by the assemblies.</param>
public sealed record RegistrationBuildResult(Registration Registration, double CpuSecondsPerAssembly, double AddedCpuSecondsPerAssembly, double CpuRatioToOff, double WallSecondsPerAssembly);

/// <param name="WallSeconds">The median over runs of the summed wall-clock seconds of <c>--list-tests</c> on all assemblies.</param>
/// <param name="CpuSeconds">The median over runs of the summed user CPU seconds of <c>--list-tests</c> on all assemblies.</param>
public sealed record RegistrationDiscoveryResult(Registration Registration, int Tests, double WallSeconds, double WallSecondsOverOff, double CpuSeconds, double CpuSecondsOverOff);

/// <summary>The medians of the <c>--registration</c> benchmark, compared with the build that registers no test.</summary>
public sealed class RegistrationReport
{
    public RegistrationReport(int assemblies, int tests, int calls, int classes, IReadOnlyList<RegistrationBuild> builds, IReadOnlyList<RegistrationDiscovery> discoveries, IReadOnlyDictionary<string, string> packages, string environment)
    {
        Assemblies = assemblies;
        Tests = tests;
        Calls = calls;
        Classes = classes;
        Builds = builds;
        Discoveries = discoveries;
        Packages = packages;
        Environment = environment;

        double Build(Registration registration, Func<RegistrationBuild, double> value) =>
            Median(registration, builds.Where(build => build.Registration == registration).Select(value)) / assemblies;
        double Discovery(Registration registration, Func<RegistrationDiscovery, double> value) =>
            Median(registration, discoveries.Where(run => run.Registration == registration).Select(value));

        var offCpu = Build(Registration.Off, build => build.TotalCpuSeconds);
        BuildResults = Enum.GetValues<Registration>().Select(registration =>
        {
            var cpu = Build(registration, build => build.TotalCpuSeconds);
            return new RegistrationBuildResult(registration, cpu, cpu - offCpu, cpu / offCpu, Build(registration, build => build.TotalWallSeconds));
        }).ToArray();

        var offWall = Discovery(Registration.Off, run => run.WallSeconds);
        var offDiscoveryCpu = Discovery(Registration.Off, run => run.CpuSeconds);
        DiscoveryResults = Enum.GetValues<Registration>().Select(registration =>
        {
            var wall = Discovery(registration, run => run.WallSeconds);
            var cpu = Discovery(registration, run => run.CpuSeconds);
            var listed = discoveries.First(run => run.Registration == registration).Tests;
            return new RegistrationDiscoveryResult(registration, listed, wall, wall - offWall, cpu, cpu - offDiscoveryCpu);
        }).ToArray();
    }

    public int Assemblies { get; }

    public int Tests { get; }

    public int Calls { get; }

    public int Classes { get; }

    public IReadOnlyList<RegistrationBuild> Builds { get; }

    public IReadOnlyList<RegistrationDiscovery> Discoveries { get; }

    /// <summary>Each package's version, by package ID.</summary>
    public IReadOnlyDictionary<string, string> Packages { get; }

    public string Environment { get; }

    public IReadOnlyList<RegistrationBuildResult> BuildResults { get; }

    public IReadOnlyList<RegistrationDiscoveryResult> DiscoveryResults { get; }

    public static string Name(Registration registration) => registration switch
    {
        Registration.Off => "Registration off",
        Registration.Descriptors => "Descriptors",
        _ => "Compact",
    };

    public string ToMarkdown()
    {
        var text = new StringBuilder();
        text.Append("## Cold-build benchmark of test registration\n\n");
        text.Append(CultureInfo.InvariantCulture, $"{Tests:N0} tests and {Calls:N0} calls in {Classes:N0} classes and {Assemblies} assemblies, the tests of the default run with `[VerifyTest]` from VerificationGlue.Tests in place of the stand-in. ");
        text.Append("Each project references VerificationGlue.Tests, VerificationGlue and VerificationGlue.Mocks, imports their props and targets, and runs the VerificationGlue and VerificationGlue.Mocks generators. ");
        text.Append("Registration off runs no registration generator. Descriptors and Compact run it with `VerificationGlueRegistration` set to that value. ");
        text.Append(CultureInfo.InvariantCulture, $"Each build is a cold rebuild with build servers off, run {Builds.Count(build => build.Registration == Registration.Off)} times per build in rotating order. ");
        text.Append("CPU seconds are the user CPU time of the build and every process it waited for. ");
        text.Append("A figure per assembly is the median over runs of the summed figures of all assemblies, divided by the assemblies. ");
        text.Append(Environment);
        text.Append("\n\nPackages: ");
        text.Append(string.Join(", ", Packages.OrderBy(package => package.Key, StringComparer.Ordinal).Select(package => $"{package.Key} {package.Value}")));
        text.Append(".\n\n### Build\n\n");
        text.Append("| Build | CPU seconds per assembly | CPU seconds added per assembly | CPU ratio to registration off | Wall seconds per assembly |\n|---|---:|---:|---:|---:|\n");
        foreach (var result in BuildResults)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"| {Name(result.Registration)} | {result.CpuSecondsPerAssembly:F1} | {result.AddedCpuSecondsPerAssembly:F1} | {result.CpuRatioToOff:F2} | {result.WallSecondsPerAssembly:F1} |\n");
        }

        text.Append(CultureInfo.InvariantCulture, $"\n### Discovery of {Tests:N0} tests\n\n");
        text.Append(CultureInfo.InvariantCulture, $"`dotnet <assembly> --list-tests` on each assembly, run {Discoveries.Count(run => run.Registration == Registration.Off)} times per build in rotating order. ");
        text.Append("A figure is the median over runs of the summed figures of all assemblies. The build with registration off lists no test, so its figure is the start and stop of the test applications.\n\n");
        text.Append("| Build | Tests listed | Wall seconds | Wall seconds over registration off | CPU seconds | CPU seconds over registration off |\n|---|---:|---:|---:|---:|---:|\n");
        foreach (var result in DiscoveryResults)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"| {Name(result.Registration)} | {result.Tests:N0} | {result.WallSeconds:F2} | {result.WallSecondsOverOff:F2} | {result.CpuSeconds:F2} | {result.CpuSecondsOverOff:F2} |\n");
        }

        text.Append("\n### Build runs\n\n| Run | Build | CPU seconds per assembly | Total CPU seconds | Total wall seconds |\n|---|---|---|---:|---:|\n");
        foreach (var build in Builds)
        {
            var perAssembly = string.Join(", ", build.AssemblyCpuSeconds.Select(seconds => seconds.ToString("F1", CultureInfo.InvariantCulture)));
            text.Append(CultureInfo.InvariantCulture, $"| {build.Repeat + 1} | {Name(build.Registration)} | {perAssembly} | {build.TotalCpuSeconds:F1} | {build.TotalWallSeconds:F1} |\n");
        }

        text.Append("\n### Discovery runs\n\n| Run | Build | Wall seconds | CPU seconds |\n|---|---|---:|---:|\n");
        foreach (var run in Discoveries)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {run.Run + 1} | {Name(run.Registration)} | {run.WallSeconds:F2} | {run.CpuSeconds:F2} |\n");
        }

        return text.ToString();
    }

    private static double Median(Registration registration, IEnumerable<double> runs)
    {
        var values = runs.Order().ToArray();
        if (values.Length == 0)
        {
            throw new InvalidOperationException($"No runs of {Name(registration)}.");
        }

        var middle = values.Length / 2;
        return values.Length % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2;
    }
}
