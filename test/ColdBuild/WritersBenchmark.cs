using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.Json;

namespace ColdBuild;

/// <summary>
/// The <c>--writers</c> benchmark: tests built against VerificationGlue.Tests, rebuilt cold with the generated
/// JSON writers off and on. Off defines <c>VERIFICATIONGLUE_NO_VALUE_WRITERS</c>, which stops the registration
/// generator from looking for the writers' types and from writing them. Tier 3 is off in both builds.
/// </summary>
public static class WritersBenchmark
{
    private const string WriterPrefix = "WriteValue_";

    private static readonly string[] Libraries = ["VerificationGlue.Tests.dll", "VerificationGlue.Mocks.dll"];

    public static int Run(int testCount, int assemblies, int repeat, string output, string work, string lib)
    {
        foreach (var library in Libraries)
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, "lib", library), Path.Combine(lib, library));
        }

        File.Copy(
            Path.Combine(AppContext.BaseDirectory, "generator", "VerificationGlue.Tests.Generator.dll"),
            Path.Combine(lib, "VerificationGlue.Tests.Generator.dll"));

        var platformVersion = typeof(WritersBenchmark).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "ColdBuild.TestingPlatformVersion").Value;
        var projects = new List<string>();
        var classes = 0;
        for (var index = 0; index < assemblies; index++)
        {
            var name = $"Bench.Writers{index}";
            var tests = (testCount / assemblies) + (index < testCount % assemblies ? 1 : 0);
            var sources = new WriterSources(name, tests);
            classes += sources.Classes;
            var directory = Path.Combine(work, name);
            Directory.CreateDirectory(directory);
            foreach (var (path, text) in sources.Files())
            {
                File.WriteAllText(Path.Combine(directory, path), text);
            }

            var project = Path.Combine(directory, name + ".csproj");
            File.WriteAllText(project, ProjectFile.Replace("$PlatformVersion$", platformVersion, StringComparison.Ordinal));
            projects.Add(project);
            Program.Dotnet("restore", project, "--nologo", "-v:q");
        }

        Console.WriteLine($"Wrote {testCount:N0} tests in {classes:N0} classes, each class with one field and each test with one parameter, in {assemblies} assemblies under {work}.");

        var runs = new List<WritersRun>();
        var writers = new Dictionary<bool, int>();
        for (var index = 0; index < repeat; index++)
        {
            // Rotating the order spreads any drift in machine load across both builds.
            foreach (var on in index % 2 == 0 ? new[] { false, true } : [true, false])
            {
                var seconds = projects.Select(project => Build(project, on)).ToArray();
                runs.Add(new WritersRun(on, index, seconds));
                Console.WriteLine($"Run {index + 1}, writers {(on ? "on" : "off")}: {string.Join(" + ", seconds.Select(value => value.ToString("F1", CultureInfo.InvariantCulture)))} s");
                writers[on] = CountWriters(projects);
            }
        }

        if (writers[false] != 0 || writers[true] == 0)
        {
            throw new InvalidOperationException($"The builds have {writers[false]} writer methods with the writers off and {writers[true]} with them on.");
        }

        var report = new WritersReport(assemblies, testCount, classes, runs, writers[true], Program.Describe());
        var markdown = report.ToMarkdown();
        Console.WriteLine();
        Console.WriteLine(markdown);
        File.WriteAllText(Path.Combine(output, "writers-report.md"), markdown);
        File.WriteAllText(Path.Combine(output, "writers-report.json"), JsonSerializer.Serialize(new
        {
            report.Assemblies,
            report.Tests,
            report.Classes,
            report.Environment,
            report.OffSeconds,
            report.OnSeconds,
            report.AddedSeconds,
            report.WriterMethods,
            Runs = runs.Select(run => new { Writers = run.On ? "on" : "off", Run = run.Repeat + 1, run.AssemblySeconds, run.TotalSeconds }),
        }, new JsonSerializerOptions { WriteIndented = true }));

        if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
        {
            File.AppendAllText(summary, markdown);
        }

        return 0;
    }

    private const string ProjectFile = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <LangVersion>latest</LangVersion>
            <VerificationGlueRewrite>false</VerificationGlueRewrite>
            <DefineConstants Condition="'$(ColdBuildWriters)' == 'Off'">$(DefineConstants);VERIFICATIONGLUE_NO_VALUE_WRITERS</DefineConstants>
          </PropertyGroup>
          <ItemGroup>
            <Reference Include="VerificationGlue" HintPath="../lib/VerificationGlue.dll" />
            <Reference Include="VerificationGlue.Mocks" HintPath="../lib/VerificationGlue.Mocks.dll" />
            <Reference Include="VerificationGlue.Tests" HintPath="../lib/VerificationGlue.Tests.dll" />
            <PackageReference Include="Microsoft.Testing.Platform" Version="$PlatformVersion$" />
            <Analyzer Include="../lib/VerificationGlue.Tests.Generator.dll" />
            <CompilerVisibleProperty Include="VerificationGlueRewrite" />
          </ItemGroup>
        </Project>

        """;

    private static double Build(string project, bool writers)
    {
        var timer = Stopwatch.StartNew();
        Program.Dotnet("build", project, "-c", "Release", "--no-restore", "--no-incremental", "--disable-build-servers", "--nologo", "-v:q", $"-p:ColdBuildWriters={(writers ? "On" : "Off")}");
        return timer.Elapsed.TotalSeconds;
    }

    /// <summary>Counts the generated writer methods in the assemblies the last build wrote.</summary>
    private static int CountWriters(IEnumerable<string> projects)
    {
        var count = 0;
        foreach (var project in projects)
        {
            var name = Path.GetFileNameWithoutExtension(project);
            var assembly = Path.Combine(Path.GetDirectoryName(project)!, "bin", "Release", "net10.0", name + ".dll");
            using var stream = File.OpenRead(assembly);
            using var pe = new PEReader(stream);
            var metadata = pe.GetMetadataReader();
            count += metadata.MethodDefinitions.Count(handle =>
                metadata.GetString(metadata.GetMethodDefinition(handle).Name).StartsWith(WriterPrefix, StringComparison.Ordinal));
        }

        return count;
    }
}

/// <summary>One cold build of every assembly of the <c>--writers</c> benchmark, with the writers off or on.</summary>
public sealed record WritersRun(bool On, int Repeat, IReadOnlyList<double> AssemblySeconds)
{
    public double TotalSeconds => AssemblySeconds.Sum();
}

/// <summary>The medians of the <c>--writers</c> benchmark and the seconds the writers add.</summary>
public sealed class WritersReport(int assemblies, int tests, int classes, IReadOnlyList<WritersRun> runs, int writerMethods, string environment)
{
    public int Assemblies { get; } = assemblies;

    public int Tests { get; } = tests;

    public int Classes { get; } = classes;

    public IReadOnlyList<WritersRun> Runs { get; } = runs;

    public int WriterMethods { get; } = writerMethods;

    public string Environment { get; } = environment;

    public double OffSeconds => Median(false);

    public double OnSeconds => Median(true);

    public double AddedSeconds => OnSeconds - OffSeconds;

    public string ToMarkdown()
    {
        var text = new StringBuilder();
        text.Append("## Cold-build benchmark of the JSON writers\n\n");
        text.Append(CultureInfo.InvariantCulture, $"{Tests:N0} `[VerifyTest]` methods in {Classes:N0} classes and {Assemblies} assemblies, built against VerificationGlue.Tests with tier 3 off. ");
        text.Append("Each class has one field of a nested type, and each test has one parameter of a type the runner constructs. ");
        text.Append(CultureInfo.InvariantCulture, $"Each build is a cold rebuild with build servers off, run {Runs.Count(run => !run.On)} times per configuration in rotating order. ");
        text.Append(CultureInfo.InvariantCulture, $"Seconds are the median over runs of the summed build time of all assemblies. {Environment}\n\n");
        text.Append("| Build | Median seconds | Writer methods |\n|---|---:|---:|\n");
        text.Append(CultureInfo.InvariantCulture, $"| Writers off | {OffSeconds:F1} | 0 |\n");
        text.Append(CultureInfo.InvariantCulture, $"| Writers on | {OnSeconds:F1} | {WriterMethods:N0} |\n");
        text.Append(CultureInfo.InvariantCulture, $"\nThe writers add {AddedSeconds:F2} seconds.\n");
        text.Append("\n| Run | Build | Seconds per assembly | Total seconds |\n|---|---|---|---:|\n");
        foreach (var run in Runs)
        {
            var perAssembly = string.Join(", ", run.AssemblySeconds.Select(seconds => seconds.ToString("F1", CultureInfo.InvariantCulture)));
            text.Append(CultureInfo.InvariantCulture, $"| {run.Repeat + 1} | Writers {(run.On ? "on" : "off")} | {perAssembly} | {run.TotalSeconds:F1} |\n");
        }

        return text.ToString();
    }

    private double Median(bool on)
    {
        var totals = Runs.Where(run => run.On == on).Select(run => run.TotalSeconds).Order().ToArray();
        if (totals.Length == 0)
        {
            throw new InvalidOperationException($"No runs with the writers {(on ? "on" : "off")}.");
        }

        var middle = totals.Length / 2;
        return totals.Length % 2 == 1 ? totals[middle] : (totals[middle - 1] + totals[middle]) / 2;
    }
}
