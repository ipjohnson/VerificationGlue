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

namespace ColdBuild;

/// <summary>
/// The <c>--frameworks</c> benchmark: the same tests built cold as a plain library, as xunit v3, NUnit and MSTest
/// test projects, and as a VerificationGlue.Tests project with its generators on and off, once with empty test
/// bodies and once with checks in them. The report gives each build's seconds over the plain library and its
/// ratio to it.
/// </summary>
public static class FrameworksBenchmark
{
    private static readonly string[] Libraries = ["VerificationGlue.Tests.dll", "VerificationGlue.Mocks.dll", "VerificationGlue.Data.dll"];

    private static readonly string[] Generators = ["VerificationGlue.Tests.Generator.dll", "VerificationGlue.Mocks.Generator.dll", "VerificationGlue.Data.Generator.dll"];

    /// <summary>The packages the projects reference, with versions from the repository's Directory.Packages.props.</summary>
    private static readonly string[] Packages =
    [
        "xunit.v3",
        "NUnit",
        "NUnit3TestAdapter",
        "MSTest",
        "Microsoft.Testing.Platform",
        "Microsoft.Testing.Platform.MSBuild",
        "Microsoft.Testing.Extensions.TrxReport.Abstractions",
    ];

    public static int Run(int testCount, int checksPerTest, int assemblies, int repeat, string output, string work, string lib)
    {
        CopyPackage(lib);
        var versions = Packages.ToDictionary(package => package, Program.PackageVersion);
        versions["VerificationGlue"] = FileVersionInfo.GetVersionInfo(Path.Combine(lib, "VerificationGlue.dll")).ProductVersion ?? "unknown";
        var frameworks = Enum.GetValues<Framework>();
        var shapes = Enum.GetValues<BodyShape>();
        int Tests(int index) => (testCount / assemblies) + (index < testCount % assemblies ? 1 : 0);
        var classes = Enumerable.Range(0, assemblies).Sum(index => (Tests(index) + FrameworkSources.TestsPerClass - 1) / FrameworkSources.TestsPerClass);
        var projects = new Dictionary<(BodyShape, Framework), List<string>>();
        foreach (var shape in shapes)
        {
            foreach (var framework in frameworks)
            {
                var list = projects[(shape, framework)] = [];
                for (var index = 0; index < assemblies; index++)
                {
                    var name = $"Bench.{framework}.{shape}{index}";
                    var sources = new FrameworkSources(framework, shape, name, Tests(index), checksPerTest);
                    var directory = Path.Combine(work, name);
                    Directory.CreateDirectory(directory);
                    foreach (var (path, text) in sources.Files())
                    {
                        File.WriteAllText(Path.Combine(directory, path), text);
                    }

                    var project = Path.Combine(directory, name + ".csproj");
                    File.WriteAllText(project, ProjectFile(framework, versions));
                    list.Add(project);
                    Program.Dotnet("restore", project, "--nologo", "-v:q");
                }
            }
        }

        Console.WriteLine($"Wrote {testCount:N0} tests in {classes:N0} classes and {assemblies} assemblies for each of {frameworks.Length} builds and {shapes.Length} body shapes under {work}.");

        var runs = new List<FrameworksRun>();
        for (var index = 0; index < repeat; index++)
        {
            foreach (var shape in shapes)
            {
                // Rotating the order spreads any drift in machine load across the builds.
                for (var step = 0; step < frameworks.Length; step++)
                {
                    var framework = frameworks[(index + step) % frameworks.Length];
                    var seconds = projects[(shape, framework)].Select(project => Program.Build(project)).ToArray();
                    runs.Add(new FrameworksRun(shape, framework, index, seconds));
                    Console.WriteLine($"Run {index + 1}, {shape}, {FrameworksReport.Name(framework)}: {string.Join(" + ", seconds.Select(value => value.ToString("F1", CultureInfo.InvariantCulture)))} s");
                    Check(framework, projects[(shape, framework)], classes);
                }
            }
        }

        var commit = Environment.GetEnvironmentVariable("GITHUB_SHA") is { Length: > 0 } sha ? sha : Program.Capture("git", "rev-parse", "HEAD").Trim();
        var report = new FrameworksReport(assemblies, testCount, classes, checksPerTest, runs, versions, $"{Program.Describe()} Commit: `{commit}`.");
        var markdown = report.ToMarkdown();
        Console.WriteLine();
        Console.WriteLine(markdown);
        File.WriteAllText(Path.Combine(output, "frameworks-report.md"), markdown);
        File.WriteAllText(Path.Combine(output, "frameworks-report.json"), JsonSerializer.Serialize(new
        {
            report.Assemblies,
            report.Tests,
            report.Classes,
            report.ChecksPerTest,
            report.Environment,
            report.Packages,
            Results = report.Results.Select(result => new
            {
                Shape = result.Shape.ToString(),
                Build = FrameworksReport.Name(result.Framework),
                result.MedianSeconds,
                result.SecondsOverPlain,
                result.RatioToPlain,
            }),
            Runs = runs.Select(run => new
            {
                Shape = run.Shape.ToString(),
                Build = FrameworksReport.Name(run.Framework),
                Run = run.Repeat + 1,
                run.AssemblySeconds,
                run.TotalSeconds,
            }),
        }, new JsonSerializerOptions { WriteIndented = true }));

        if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
        {
            File.AppendAllText(summary, markdown);
        }

        return 0;
    }

    /// <summary>
    /// Copies the assemblies, generators, props and targets of VerificationGlue.Tests, VerificationGlue.Mocks and
    /// VerificationGlue.Data into <paramref name="lib"/>, which already holds VerificationGlue and its generator.
    /// </summary>
    internal static void CopyPackage(string lib)
    {
        foreach (var library in Libraries)
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, "lib", library), Path.Combine(lib, library));
        }

        foreach (var generator in Generators)
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, "generator", generator), Path.Combine(lib, generator));
        }

        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "package")))
        {
            File.Copy(file, Path.Combine(lib, Path.GetFileName(file)));
        }
    }

    /// <summary>The project of the VerificationGlue build with its four generators on, for a project in a folder beside <c>lib</c>.</summary>
    internal static string VerificationGlueProject() =>
        ProjectFile(Framework.VerificationGlue, Packages.ToDictionary(package => package, Program.PackageVersion));

    /// <summary>
    /// The project of one build. The test frameworks get the package set their own templates use. The
    /// VerificationGlue build references the assemblies of VerificationGlue.Tests, VerificationGlue,
    /// VerificationGlue.Mocks and VerificationGlue.Data, imports their props and targets, and runs their four generators, as the
    /// VerificationGlue.Tests package does. With the generators off it runs none of them.
    /// </summary>
    private static string ProjectFile(Framework framework, IReadOnlyDictionary<string, string> versions)
    {
        string Package(string id) => $"""    <PackageReference Include="{id}" Version="{versions[id]}" />""";

        var (properties, imports, items, targets) = framework switch
        {
            Framework.Plain => ("", "", "", ""),
            Framework.XunitV3 => ("    <OutputType>Exe</OutputType>\n", "", Package("xunit.v3"), ""),
            Framework.NUnit => (
                "    <OutputType>Exe</OutputType>\n    <EnableNUnitRunner>true</EnableNUnitRunner>\n",
                "",
                Package("NUnit") + "\n" + Package("NUnit3TestAdapter"),
                ""),
            Framework.MSTest => ("    <OutputType>Exe</OutputType>\n    <EnableMSTestRunner>true</EnableMSTestRunner>\n", "", Package("MSTest"), ""),
            _ => (
                "",
                """
                  <Import Project="../lib/VerificationGlue.props" />
                  <Import Project="../lib/VerificationGlue.Mocks.props" />
                  <Import Project="../lib/VerificationGlue.Tests.props" />

                """,
                string.Join("\n",
                [
                    """    <Reference Include="VerificationGlue" HintPath="../lib/VerificationGlue.dll" />""",
                    """    <Reference Include="VerificationGlue.Mocks" HintPath="../lib/VerificationGlue.Mocks.dll" />""",
                    """    <Reference Include="VerificationGlue.Tests" HintPath="../lib/VerificationGlue.Tests.dll" />""",
                    """    <Reference Include="VerificationGlue.Data" HintPath="../lib/VerificationGlue.Data.dll" />""",
                    Package("Microsoft.Testing.Platform"),
                    Package("Microsoft.Testing.Platform.MSBuild"),
                    Package("Microsoft.Testing.Extensions.TrxReport.Abstractions"),
                    .. framework == Framework.VerificationGlue
                        ? new[]
                        {
                            """    <Analyzer Include="../lib/VerificationGlue.Generator.dll" />""",
                            """    <Analyzer Include="../lib/VerificationGlue.Mocks.Generator.dll" />""",
                            """    <Analyzer Include="../lib/VerificationGlue.Tests.Generator.dll" />""",
                            """    <Analyzer Include="../lib/VerificationGlue.Data.Generator.dll" />""",
                        }
                        : [],
                ]),
                """
                  <Import Project="../lib/VerificationGlue.targets" />
                  <Import Project="../lib/VerificationGlue.Mocks.targets" />
                  <Import Project="../lib/VerificationGlue.Tests.targets" />

                """),
        };

        return $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <LangVersion>latest</LangVersion>
            {properties}  </PropertyGroup>
            {imports}{(items.Length == 0 ? "" : $"  <ItemGroup>\n{items}\n  </ItemGroup>\n")}{targets}</Project>

            """;
    }

    /// <summary>
    /// Fails the run when a build did not write what it is meant to time. Every test framework build is an
    /// executable and the plain library is not. Only the VerificationGlue build with its generators on has the
    /// registration generator's module initializer, one for each test class.
    /// </summary>
    private static void Check(Framework framework, IEnumerable<string> projects, int classes)
    {
        var registrations = 0;
        foreach (var project in projects)
        {
            var name = Path.GetFileNameWithoutExtension(project);
            var assembly = Path.Combine(Path.GetDirectoryName(project)!, "bin", "Release", "net10.0", name + ".dll");
            using var stream = File.OpenRead(assembly);
            using var pe = new PEReader(stream);
            var executable = pe.PEHeaders.CorHeader!.EntryPointTokenOrRelativeVirtualAddress != 0;
            if (executable != (framework != Framework.Plain))
            {
                throw new InvalidOperationException($"{name} is {(executable ? "" : "not ")}an executable.");
            }

            var metadata = pe.GetMetadataReader();
            foreach (var typeHandle in metadata.TypeDefinitions)
            {
                var type = metadata.GetTypeDefinition(typeHandle);
                if (metadata.GetString(type.Name).EndsWith("Registration", StringComparison.Ordinal))
                {
                    registrations += type.GetMethods().Count(handle => metadata.GetString(metadata.GetMethodDefinition(handle).Name) == "Register");
                }
            }
        }

        var expected = framework == Framework.VerificationGlue ? classes : 0;
        if (registrations != expected)
        {
            throw new InvalidOperationException($"The {FrameworksReport.Name(framework)} build has {registrations} test registrations, and {expected} were expected.");
        }
    }
}

/// <summary>One cold build of every assembly of one build and body shape of the <c>--frameworks</c> benchmark.</summary>
public sealed record FrameworksRun(BodyShape Shape, Framework Framework, int Repeat, IReadOnlyList<double> AssemblySeconds)
{
    public double TotalSeconds => AssemblySeconds.Sum();
}

public sealed record FrameworksResult(BodyShape Shape, Framework Framework, double MedianSeconds, double SecondsOverPlain, double RatioToPlain);

/// <summary>The medians of the <c>--frameworks</c> benchmark, compared with the plain library of the same body shape.</summary>
public sealed class FrameworksReport
{
    public FrameworksReport(int assemblies, int tests, int classes, int checksPerTest, IReadOnlyList<FrameworksRun> runs, IReadOnlyDictionary<string, string> packages, string environment)
    {
        Assemblies = assemblies;
        Tests = tests;
        Classes = classes;
        ChecksPerTest = checksPerTest;
        Runs = runs;
        Packages = packages;
        Environment = environment;
        Results = Enum.GetValues<BodyShape>().SelectMany(shape =>
        {
            var plain = Median(shape, Framework.Plain);
            return Enum.GetValues<Framework>().Select(framework =>
            {
                var median = Median(shape, framework);
                return new FrameworksResult(shape, framework, median, median - plain, median / plain);
            });
        }).ToArray();
    }

    public int Assemblies { get; }

    public int Tests { get; }

    public int Classes { get; }

    public int ChecksPerTest { get; }

    public IReadOnlyList<FrameworksRun> Runs { get; }

    /// <summary>Each package's version, by package ID.</summary>
    public IReadOnlyDictionary<string, string> Packages { get; }

    public string Environment { get; }

    public IReadOnlyList<FrameworksResult> Results { get; }

    public static string Name(Framework framework) => framework switch
    {
        Framework.Plain => "Plain library",
        Framework.XunitV3 => "xunit v3",
        Framework.NUnit => "NUnit",
        Framework.MSTest => "MSTest",
        Framework.VerificationGlue => "VerificationGlue",
        _ => "VerificationGlue, generators off",
    };

    public string ToMarkdown()
    {
        var text = new StringBuilder();
        text.Append("## Cold-build comparison of test frameworks\n\n");
        text.Append(CultureInfo.InvariantCulture, $"{Tests:N0} tests in {Classes:N0} classes and {Assemblies} assemblies, built as a plain class library, as xunit v3, NUnit and MSTest test projects, and as a VerificationGlue.Tests project. ");
        text.Append("The plain library has no test framework, and its test methods have no attribute. ");
        text.Append("The VerificationGlue build uses `[VerifyTest]` and runs the VerificationGlue, VerificationGlue.Mocks, VerificationGlue.Tests and VerificationGlue.Data generators, as the VerificationGlue.Tests package does. ");
        text.Append("The build with the generators off runs none of them. ");
        text.Append(CultureInfo.InvariantCulture, $"Empty bodies hold nothing. Checks bodies hold {ChecksPerTest} checks of the same conditions, written as `if (...) throw` in the plain library, `Assert.*` in xunit v3 and MSTest, `Assert.That` in NUnit, and fluent checks in VerificationGlue. ");
        text.Append(CultureInfo.InvariantCulture, $"Each build is a cold rebuild with build servers off, run {Runs.Count(run => run.Shape == BodyShape.Empty && run.Framework == Framework.Plain)} times per build in rotating order. ");
        text.Append(CultureInfo.InvariantCulture, $"Seconds are the median over runs of the summed build time of all assemblies. {Environment}\n\n");
        text.Append("Packages: ");
        text.Append(string.Join(", ", Packages.OrderBy(package => package.Key, StringComparer.Ordinal).Select(package => $"{package.Key} {package.Value}")));
        text.Append(".\n");
        foreach (var shape in Enum.GetValues<BodyShape>())
        {
            text.Append(CultureInfo.InvariantCulture, $"\n### {(shape == BodyShape.Empty ? "Empty bodies" : $"Checks bodies, {ChecksPerTest} checks per test")}\n\n");
            text.Append("| Build | Median seconds | Seconds over plain | Ratio to plain |\n|---|---:|---:|---:|\n");
            foreach (var result in Results.Where(result => result.Shape == shape))
            {
                text.Append(CultureInfo.InvariantCulture, $"| {Name(result.Framework)} | {result.MedianSeconds:F1} | {result.SecondsOverPlain:F1} | {result.RatioToPlain:F2} |\n");
            }
        }

        text.Append("\n### Runs\n\n| Run | Body | Build | Seconds per assembly | Total seconds |\n|---|---|---|---|---:|\n");
        foreach (var run in Runs)
        {
            var perAssembly = string.Join(", ", run.AssemblySeconds.Select(seconds => seconds.ToString("F1", CultureInfo.InvariantCulture)));
            text.Append(CultureInfo.InvariantCulture, $"| {run.Repeat + 1} | {run.Shape} | {Name(run.Framework)} | {perAssembly} | {run.TotalSeconds:F1} |\n");
        }

        return text.ToString();
    }

    private double Median(BodyShape shape, Framework framework)
    {
        var totals = Runs.Where(run => run.Shape == shape && run.Framework == framework).Select(run => run.TotalSeconds).Order().ToArray();
        if (totals.Length == 0)
        {
            throw new InvalidOperationException($"No runs of {Name(framework)} with {shape} bodies.");
        }

        var middle = totals.Length / 2;
        return totals.Length % 2 == 1 ? totals[middle] : (totals[middle - 1] + totals[middle]) / 2;
    }
}
