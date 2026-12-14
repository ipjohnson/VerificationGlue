using System.Diagnostics;
using System.Reflection;
using System.Xml.Linq;

namespace VerificationGlue.Tests.Benchmarks.Specs;

/// <summary>
/// Builds test/VerificationGlue.Tests.Benchmarks.Fixture once in Release and once in Debug, whatever the configuration
/// of these specs, runs every test of each build with <c>--report-trx</c>, and reads the results by test name. The
/// benchmark tests run only in the optimized Release build. The builds run one after the other, because they
/// share the fixture's restore.
/// </summary>
internal static class Fixture
{
    private const string Executable = "VerificationGlue.Tests.Benchmarks.Fixture";
    private static readonly XNamespace Trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
    private static readonly string s_targetFramework = typeof(Fixture).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == "VerificationGlue.TargetFramework").Value!;

    private static readonly Lazy<(IReadOnlyDictionary<string, TrxResult> Release, IReadOnlyDictionary<string, TrxResult> Debug)> s_results =
        new(() => (Run("Release", expectedExitCode: 2), Run("Debug", expectedExitCode: 2)), LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>The results of the Release build, where the benchmark tests run.</summary>
    public static IReadOnlyDictionary<string, TrxResult> Release => s_results.Value.Release;

    /// <summary>The results of the Debug build, where the benchmark tests skip.</summary>
    public static IReadOnlyDictionary<string, TrxResult> Debug => s_results.Value.Debug;

    /// <summary>The folder of VerificationGlue.slnx.</summary>
    public static string Root { get; } = FindRoot();

    private static IReadOnlyDictionary<string, TrxResult> Run(string configuration, int expectedExitCode)
    {
        var project = Path.Combine(Root, "test", "VerificationGlue.Tests.Benchmarks.Fixture");
        var build = Process("dotnet", project, ["build", "-c", configuration]);
        Assert.True(build.ExitCode == 0, $"dotnet build -c {configuration} of the fixture failed:\n" + build.Output);

        var results = Directory.CreateTempSubdirectory("vg-benchmarks-trx-");
        try
        {
            var output = Path.Combine(project, "bin", configuration, s_targetFramework);
            var executable = Path.Combine(output, OperatingSystem.IsWindows() ? Executable + ".exe" : Executable);
            var run = Process(executable, results.FullName, ["--report-trx", "--report-trx-filename", "fixture.trx", "--results-directory", results.FullName]);
            Assert.True(run.ExitCode == expectedExitCode, $"The {configuration} fixture exited with {run.ExitCode}, not {expectedExitCode}:\n" + run.Output);

            var document = XDocument.Load(Path.Combine(results.FullName, "fixture.trx"));
            return document.Descendants(Trx + "UnitTestResult").ToDictionary(
                test => test.Attribute("testName")!.Value,
                test => new TrxResult(
                    test.Attribute("outcome")!.Value,
                    test.Descendants(Trx + "Message").FirstOrDefault()?.Value.Replace("\r\n", "\n") ?? "",
                    test.Descendants(Trx + "StdOut").FirstOrDefault()?.Value.Replace("\r\n", "\n") ?? "",
                    test.Descendants(Trx + "ResultFile").Select(file => Path.GetFileName(file.Attribute("path")!.Value)).Order(StringComparer.Ordinal).ToArray()));
        }
        finally
        {
            results.Delete(recursive: true);
        }
    }

    private static (int ExitCode, string Output) Process(string fileName, string directory, string[] arguments)
    {
        var start = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        // An MTP application started by these specs would otherwise take them for its dotnet test host.
        foreach (var variable in start.Environment.Keys.Where(key => key.StartsWith("TESTINGPLATFORM_", StringComparison.Ordinal)).ToList())
        {
            start.Environment.Remove(variable);
        }

        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";

        // A coding agent that runs these specs would otherwise turn on the output for an agent.
        start.Environment["VERIFICATIONGLUE_AGENT"] = "0";
        start.Environment["VerificationGlueTargetFramework"] = s_targetFramework;

        using var process = System.Diagnostics.Process.Start(start)!;
        var standardError = process.StandardError.ReadToEndAsync();
        var standardOutput = process.StandardOutput.ReadToEnd();
        if (!process.WaitForExit(TimeSpan.FromMinutes(10)))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"{fileName} did not finish in 10 minutes.");
        }

        return (process.ExitCode, standardOutput + standardError.Result);
    }

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VerificationGlue.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"No VerificationGlue.slnx above {AppContext.BaseDirectory}.");
    }
}

internal sealed record TrxResult(string Outcome, string Message, string Output, string[] Files)
{
    /// <summary>The message of the first exception in the failure record, without its type.</summary>
    public string Thrown => VerificationGlue.Tests.Specs.Record.Thrown(Message);

    /// <summary>The lines of the output that say this test's run of BenchmarkDotNet started and how long it took.</summary>
    public string[] RanLines => Output.Split('\n').Where(line => line.StartsWith("Ran BenchmarkDotNet on ", StringComparison.Ordinal)).ToArray();

    public override string ToString() => $"{Outcome}\n{Message}\n{Output}\nfiles: {string.Join(", ", Files)}";
}
