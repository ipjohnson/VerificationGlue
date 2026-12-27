using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;

namespace ColdBuild;

/// <summary>
/// Writes the benchmark assemblies, rebuilds each one cold with the generator off and with the
/// generator on, and reports the added seconds and the ratio to the generator-off build. With
/// <c>--budget</c>, it exits with 1 when a configuration is over a limit in the budget file.
/// </summary>
/// <remarks>
/// Options: <c>--tests</c> (10000), <c>--calls-per-test</c> (10), <c>--assemblies</c> (3),
/// <c>--repeat</c> (3), <c>--output</c> (artifacts/cold-build) and <c>--budget</c> (none). <c>--writers</c>,
/// which takes no value, runs <see cref="WritersBenchmark"/> in place of the configurations, with <c>--tests</c>,
/// <c>--assemblies</c>, <c>--repeat</c> and <c>--output</c>. <c>--frameworks</c>, which takes no value, runs
/// <see cref="FrameworksBenchmark"/> in their place, with <c>--tests</c>, <c>--calls-per-test</c> as the checks in
/// each test, <c>--assemblies</c>, <c>--repeat</c> and <c>--output</c>. <c>--registration</c>, which takes no value,
/// runs <see cref="RegistrationBenchmark"/> in their place, with <c>--tests</c>, <c>--calls-per-test</c>,
/// <c>--assemblies</c>, <c>--repeat</c> and <c>--output</c>. <c>--edit-budget</c>, which takes no value, runs
/// <see cref="EditBudget"/> in their place, with <c>--output</c> and <c>--budget</c>. <c>--suites</c>, which takes no value, runs
/// <see cref="ComparisonSuites"/> in their place, with <c>--tests</c>, <c>--assemblies</c>, <c>--output</c>,
/// <c>--packages</c> (the folder of the packed VerificationGlue packages) and <c>--check</c>, which takes no value.
/// <c>--compare</c>, which takes no value, runs <see cref="ComparisonRun"/> in their place, with <c>--tests</c>,
/// <c>--assemblies</c>, <c>--packages</c>, <c>--output</c> (artifacts/comparison) and <c>--repeat</c>, which sets the
/// runs of every measure in place of <see cref="ComparisonRun.DefaultRuns"/>. <c>--jit</c> or <c>--aot</c>, which
/// take no value, run one half of <c>--compare</c>, and it runs both without them. <c>--reason</c> gives the reason
/// for the run that its result records: <c>schedule</c>, <c>release</c> or <c>manual</c>, the default.
/// <c>--page</c> writes the page of <see cref="ComparisonPage"/> from the result files in its folder to the file of
/// <c>--write</c>. <c>--join</c>, given once for each result file, joins the halves of one comparison into one result
/// file in the folder of <c>--store</c>.
/// </remarks>
public static class Program
{
    public static int Main(string[] args)
    {
        var options = Options.Parse(args);
        if (options.Page is { } results)
        {
            var page = ComparisonPage.Write(StoredRun.Load(results), ComparisonSettings.Load(ComparisonSettings.HarnessFile));
            File.WriteAllText(options.Write!, page);
            Console.WriteLine($"Wrote the page of the result files in {results} to {options.Write}.");
            return 0;
        }

        if (options.Join.Count > 0)
        {
            var joined = ComparisonReport.Join(options.Join.Select(file => ComparisonReport.FromJson(File.ReadAllText(file))).ToArray());
            Directory.CreateDirectory(options.Store!);
            var file = Path.Combine(options.Store!, joined.FileName);
            File.WriteAllText(file, joined.ToJson());
            Console.WriteLine($"Joined {string.Join(" and ", options.Join)} into {file}.");
            return 0;
        }

        var output = Path.GetFullPath(options.Output);
        var work = Path.Combine(output, "work");
        if (Directory.Exists(work))
        {
            Directory.Delete(work, recursive: true);
        }

        Directory.CreateDirectory(work);
        var lib = Path.Combine(work, "lib");
        Directory.CreateDirectory(lib);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "VerificationGlue.dll"), Path.Combine(lib, "VerificationGlue.dll"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "generator", "VerificationGlue.Generator.dll"), Path.Combine(lib, "VerificationGlue.Generator.dll"));

        // Keeps the repository's props, targets and central package versions out of the benchmark projects.
        foreach (var name in new[] { "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props" })
        {
            File.WriteAllText(Path.Combine(work, name), "<Project />\n");
        }

        if (options.Writers)
        {
            return WritersBenchmark.Run(options.Tests, options.Assemblies, options.Repeat, output, work, lib);
        }

        if (options.Frameworks)
        {
            return FrameworksBenchmark.Run(options.Tests, options.CallsPerTest, options.Assemblies, options.Repeat, output, work, lib);
        }

        if (options.Registration)
        {
            return RegistrationBenchmark.Run(options.Tests, options.CallsPerTest, options.Assemblies, options.Repeat, output, work, lib);
        }

        if (options.EditBudget)
        {
            return ColdBuild.EditBudget.Run(output, work, lib, options.Budget);
        }

        if (options.Suites)
        {
            return ComparisonSuites.Run(new SuiteSize(options.Tests, options.Assemblies), options.Packages, options.Check, output, work);
        }

        if (options.Compare)
        {
            return ComparisonRun.Run(new SuiteSize(options.Tests, options.Assemblies), options.Packages, options.CompareRuns, options.CompareModes, options.Reason, output, work);
        }

        var projects = new List<string>();
        var calls = 0;
        var equivalentCalls = 0;
        for (var index = 0; index < options.Assemblies; index++)
        {
            var name = $"Bench.Tests{index}";
            var tests = (options.Tests / options.Assemblies) + (index < options.Tests % options.Assemblies ? 1 : 0);
            var sources = new TestSources(name, tests, options.CallsPerTest);
            calls += sources.Calls;
            equivalentCalls += sources.EquivalentCalls;
            var directory = Path.Combine(work, name);
            Directory.CreateDirectory(directory);
            foreach (var (path, text) in sources.Files())
            {
                File.WriteAllText(Path.Combine(directory, path), text);
            }

            var project = Path.Combine(directory, name + ".csproj");
            File.WriteAllText(project, ProjectFile);
            projects.Add(project);
            Dotnet("restore", project, "--nologo", "-v:q");
        }

        Console.WriteLine($"Wrote {options.Tests:N0} tests with {calls:N0} calls, {equivalentCalls:N0} of them VerifyEquivalent, in {options.Assemblies} assemblies under {work}.");

        var configurations = Enum.GetValues<Configuration>();
        var runs = new List<Run>();
        var generated = new Dictionary<Configuration, GeneratedCounts>();
        for (var repeat = 0; repeat < options.Repeat; repeat++)
        {
            // Rotating the order spreads any drift in machine load across the configurations.
            for (var step = 0; step < configurations.Length; step++)
            {
                var configuration = configurations[(repeat + step) % configurations.Length];
                var seconds = projects.Select(project => Build(project, $"-p:ColdBuildConfiguration={configuration}")).ToArray();
                runs.Add(new Run(configuration, repeat, seconds));
                Console.WriteLine($"Run {repeat + 1}, {Report.Name(configuration)}: {string.Join(" + ", seconds.Select(value => value.ToString("F1", CultureInfo.InvariantCulture)))} s");
                generated[configuration] = Count(projects);
            }
        }

        var report = new Report(options.Assemblies, options.Tests, calls, equivalentCalls, runs, generated, Describe());
        Check(report);
        var markdown = report.ToMarkdown();
        IReadOnlyList<BudgetCheck> checks = options.Budget is null ? [] : Budgets.Load(options.Budget).Check(report);
        if (checks.Count > 0)
        {
            markdown += Budgets.ToMarkdown(checks);
        }

        Console.WriteLine();
        Console.WriteLine(markdown);
        File.WriteAllText(Path.Combine(output, "report.md"), markdown);
        File.WriteAllText(Path.Combine(output, "report.json"), JsonSerializer.Serialize(new
        {
            report.Assemblies,
            report.Tests,
            report.Calls,
            report.Environment,
            Results = report.Results.Select(result => new
            {
                Build = Report.Name(result.Configuration),
                result.MedianSeconds,
                result.AddedSeconds,
                result.AddedSecondsAt100000Calls,
                result.RatioToGeneratorOff,
                result.Generated,
            }),
            Runs = report.Runs.Select(run => new { Build = Report.Name(run.Configuration), Run = run.Repeat + 1, run.AssemblySeconds, run.TotalSeconds }),
            Budget = checks.Select(check => new { Build = Report.Name(check.Configuration), check.Measure, check.Limit, check.Measured, check.Passed }),
        }, new JsonSerializerOptions { WriteIndented = true }));

        if (System.Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
        {
            File.AppendAllText(summary, markdown);
        }

        var over = checks.Where(check => !check.Passed).ToArray();
        foreach (var check in over)
        {
            Console.Error.WriteLine($"{Report.Name(check.Configuration)} is over budget: {check.Measure} is {check.Measured.ToString("F2", CultureInfo.InvariantCulture)}, and the limit is {check.Limit.ToString("F2", CultureInfo.InvariantCulture)}.");
        }

        return over.Length == 0 ? 0 : 1;
    }

    private const string ProjectFile = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <LangVersion>latest</LangVersion>
            <InterceptorsNamespaces>$(InterceptorsNamespaces);VerificationGlue.Generated</InterceptorsNamespaces>
          </PropertyGroup>
          <ItemGroup>
            <Reference Include="VerificationGlue" HintPath="../lib/VerificationGlue.dll" />
            <Analyzer Include="../lib/VerificationGlue.Generator.dll" Condition="'$(ColdBuildConfiguration)' != 'GeneratorOff'" />
          </ItemGroup>
        </Project>

        """;

    /// <summary>Times a cold rebuild of <paramref name="project"/> in Release with build servers off.</summary>
    internal static double Build(string project, params string[] properties)
    {
        var timer = Stopwatch.StartNew();
        Dotnet(["build", project, "-c", "Release", "--no-restore", "--no-incremental", "--disable-build-servers", "--nologo", "-v:q", .. properties]);
        return timer.Elapsed.TotalSeconds;
    }

    /// <summary>The version of a package in the repository's Directory.Packages.props, which ColdBuild.csproj writes into this assembly.</summary>
    internal static string PackageVersion(string id) =>
        typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(attribute => attribute.Key == "ColdBuild.PackageVersion." + id)?.Value
        ?? throw new InvalidOperationException($"ColdBuild.csproj does not give the version of {id}.");

    /// <summary>
    /// Counts the <c>VerifyEquivalent</c> and <c>CheckEquivalent</c> interceptors, the
    /// <c>EquivalenceRegistrations.RegisterComparers</c> module initializers and their comparers in the
    /// assemblies the last build wrote.
    /// </summary>
    private static GeneratedCounts Count(IEnumerable<string> projects)
    {
        var interceptors = 0;
        var initializers = 0;
        var comparers = 0;
        foreach (var project in projects)
        {
            var name = Path.GetFileNameWithoutExtension(project);
            var assembly = Path.Combine(Path.GetDirectoryName(project)!, "bin", "Release", "net10.0", name + ".dll");
            using var stream = File.OpenRead(assembly);
            using var pe = new PEReader(stream);
            var metadata = pe.GetMetadataReader();
            foreach (var typeHandle in metadata.TypeDefinitions)
            {
                var type = metadata.GetTypeDefinition(typeHandle);
                var registrations = metadata.GetString(type.Namespace) == "VerificationGlue.Generated" && metadata.GetString(type.Name) == "EquivalenceRegistrations";
                foreach (var handle in type.GetMethods())
                {
                    var method = metadata.GetString(metadata.GetMethodDefinition(handle).Name);
                    interceptors += method.StartsWith("VerifyEquivalent_", StringComparison.Ordinal) || method.StartsWith("CheckEquivalent_", StringComparison.Ordinal) ? 1 : 0;
                    initializers += registrations && method == "RegisterComparers" ? 1 : 0;
                    comparers += registrations && method.StartsWith("Compare_", StringComparison.Ordinal) ? 1 : 0;
                }
            }
        }

        return new GeneratedCounts(interceptors, initializers, comparers);
    }

    /// <summary>
    /// Fails the run when a configuration did not get the generator output it is meant to time. The
    /// generator-on build has no equivalence interceptor and registers comparers in each assembly.
    /// </summary>
    public static void Check(Report report)
    {
        foreach (var result in report.Results)
        {
            var generated = result.Generated;
            var expected = result.Configuration switch
            {
                Configuration.GeneratorOff => generated == new GeneratedCounts(0, 0, 0),
                _ => generated.Interceptors == 0 && generated.Initializers == report.Assemblies && generated.Comparers > 0,
            };
            if (!expected)
            {
                throw new InvalidOperationException($"{Report.Name(result.Configuration)} built with unexpected generator output: {generated}.");
            }
        }
    }

    internal static string Describe() =>
        $"Machine: {RuntimeInformation.OSDescription.Trim()}, {RuntimeInformation.OSArchitecture}, {System.Environment.ProcessorCount} logical processors, .NET SDK {Capture("dotnet", "--version").Trim()}.";

    internal static void Dotnet(params string[] args) => RunWithin(Timeout.InfiniteTimeSpan, "dotnet", args);

    /// <summary>
    /// Runs <paramref name="fileName"/> and fails when it exits with a code other than 0. Returns false when it runs
    /// longer than <paramref name="limit"/>, after it stops the process and every process it started.
    /// </summary>
    public static bool RunWithin(TimeSpan limit, string fileName, params string[] args)
    {
        var info = new ProcessStartInfo(fileName) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(limit))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            return false;
        }

        process.WaitForExit();
        return process.ExitCode == 0
            ? true
            : throw new InvalidOperationException($"{fileName} {string.Join(' ', args)} exited with {process.ExitCode}.\n{stdout.Result}\n{stderr.Result}");
    }

    internal static string Capture(string fileName, params string[] args)
    {
        var info = new ProcessStartInfo(fileName, args) { RedirectStandardOutput = true };
        using var process = Process.Start(info)!;
        var text = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return text;
    }

    public sealed record Options(int Tests, int CallsPerTest, int Assemblies, int Repeat, string Output, string? Budget, bool Writers, bool Frameworks)
    {
        /// <summary>The modes that <c>--jit</c> and <c>--aot</c> name.</summary>
        public IReadOnlyList<CompareMode> Modes { get; init; } = [];

        /// <summary>The modes of <c>--compare</c>: those of <c>--jit</c> and <c>--aot</c>, or both when neither is given.</summary>
        public IReadOnlyList<CompareMode> CompareModes => Modes.Count == 0 ? Enum.GetValues<CompareMode>() : Modes.Distinct().Order().ToArray();

        public bool Registration { get; init; }

        public bool EditBudget { get; init; }

        public bool Suites { get; init; }

        public bool Check { get; init; }

        public string? Packages { get; init; }

        public bool Compare { get; init; }

        /// <summary>The runs of each measure of <c>--compare</c>: <c>--repeat</c> for every measure when it is given.</summary>
        public IReadOnlyDictionary<Measure, int> CompareRuns { get; init; } = ComparisonRun.DefaultRuns;

        /// <summary>The reason for a run of <c>--compare</c>, one of <see cref="ComparisonReport.Reasons"/>.</summary>
        public string Reason { get; init; } = "manual";

        /// <summary>The folder of result files that <c>--page</c> writes the page from.</summary>
        public string? Page { get; init; }

        /// <summary>The file <c>--page</c> writes.</summary>
        public string? Write { get; init; }

        /// <summary>The result files that <c>--join</c> joins.</summary>
        public IReadOnlyList<string> Join { get; init; } = [];

        /// <summary>The folder that <c>--join</c> writes the joined result file to.</summary>
        public string? Store { get; init; }

        public static Options Parse(string[] args)
        {
            var options = new Options(10_000, 10, 3, 3, Path.Combine("artifacts", "cold-build"), null, false, false);
            var outputGiven = false;
            for (var index = 0; index < args.Length; index += 2)
            {
                if (args[index] is "--jit" or "--aot")
                {
                    options = options with { Modes = [.. options.Modes, args[index] == "--jit" ? CompareMode.Jit : CompareMode.Aot] };
                    index--;
                    continue;
                }

                if (args[index] is "--writers" or "--frameworks" or "--registration" or "--edit-budget" or "--suites" or "--compare" or "--check")
                {
                    options = args[index] switch
                    {
                        "--writers" => options with { Writers = true },
                        "--frameworks" => options with { Frameworks = true },
                        "--registration" => options with { Registration = true },
                        "--edit-budget" => options with { EditBudget = true },
                        "--suites" => options with { Suites = true },
                        "--compare" => options with { Compare = true },
                        _ => options with { Check = true },
                    };
                    if (new[] { options.Writers, options.Frameworks, options.Registration, options.EditBudget, options.Suites, options.Compare }.Count(mode => mode) > 1)
                    {
                        throw new ArgumentException("--writers, --frameworks, --registration, --edit-budget, --suites and --compare are separate runs.");
                    }

                    index--;
                    continue;
                }

                if (index + 1 >= args.Length)
                {
                    throw new ArgumentException($"{args[index]} needs a value.");
                }

                var value = args[index + 1];
                options = args[index] switch
                {
                    "--tests" => options with { Tests = int.Parse(value, CultureInfo.InvariantCulture) },
                    "--calls-per-test" => options with { CallsPerTest = int.Parse(value, CultureInfo.InvariantCulture) },
                    "--assemblies" => options with { Assemblies = int.Parse(value, CultureInfo.InvariantCulture) },
                    "--repeat" => options with
                    {
                        Repeat = int.Parse(value, CultureInfo.InvariantCulture),
                        CompareRuns = Enum.GetValues<Measure>().ToDictionary(measure => measure, _ => int.Parse(value, CultureInfo.InvariantCulture)),
                    },
                    "--output" => options with { Output = value },
                    "--budget" => options with { Budget = value },
                    "--packages" => options with { Packages = value },
                    "--reason" => ComparisonReport.Reasons.Contains(value)
                        ? options with { Reason = value }
                        : throw new ArgumentException($"--reason is one of {string.Join(", ", ComparisonReport.Reasons)}."),
                    "--page" => options with { Page = value },
                    "--write" => options with { Write = value },
                    "--join" => options with { Join = [.. options.Join, value] },
                    "--store" => options with { Store = value },
                    _ => throw new ArgumentException($"Unknown option {args[index]}."),
                };
                outputGiven |= args[index] == "--output";
            }

            if ((options.Page is null) != (options.Write is null))
            {
                throw new ArgumentException("--page and --write go together: the folder of result files and the page to write.");
            }

            if ((options.Join.Count == 0) != (options.Store is null))
            {
                throw new ArgumentException("--join and --store go together: the result files to join and the folder to store the joined file in.");
            }

            if (options.Compare && !outputGiven)
            {
                options = options with { Output = Path.Combine("artifacts", "comparison") };
            }

            if (options.Modes.Count > 0 && !options.Compare)
            {
                throw new ArgumentException("--jit and --aot choose the halves of --compare.");
            }

            return options.Check && !options.Suites ? throw new ArgumentException("--check checks the suites of --suites.") : options;
        }
    }
}
