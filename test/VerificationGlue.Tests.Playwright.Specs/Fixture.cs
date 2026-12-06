using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Xml.Linq;

namespace VerificationGlue.Tests.Playwright.Specs;

/// <summary>
/// Builds test/VerificationGlue.Tests.Playwright.Fixture once in the configuration of these specs, runs every
/// test in it with <c>--report-trx</c>, and reads the results by test name, with the files on each result.
/// </summary>
internal static class Fixture
{
    private const string Executable = "VerificationGlue.Tests.Playwright.Fixture";
    private static readonly XNamespace Trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
    private static readonly string s_configuration = Metadata("VerificationGlue.Configuration");
    private static readonly string s_targetFramework = Metadata("VerificationGlue.TargetFramework");
    private static readonly Lazy<IReadOnlyDictionary<string, TrxResult>> s_results = new(Run, LazyThreadSafetyMode.ExecutionAndPublication);

    public static IReadOnlyDictionary<string, TrxResult> Results => s_results.Value;

    private static IReadOnlyDictionary<string, TrxResult> Run()
    {
        var project = Path.Combine(FindRoot(), "test", "VerificationGlue.Tests.Playwright.Fixture");
        var build = Process("dotnet", project, ["build", "-c", s_configuration]);
        Assert.True(build.ExitCode == 0, "dotnet build of the fixture failed:\n" + build.Output);

        var results = Directory.CreateTempSubdirectory("vg-playwright-trx-");
        try
        {
            var output = Path.Combine(project, "bin", s_configuration, s_targetFramework);
            var executable = Path.Combine(output, OperatingSystem.IsWindows() ? Executable + ".exe" : Executable);
            var run = Process(executable, results.FullName, ["--report-trx", "--report-trx-filename", "fixture.trx", "--results-directory", results.FullName]);
            Assert.True(run.ExitCode == 2, run.Output);

            var document = XDocument.Load(Path.Combine(results.FullName, "fixture.trx"));
            var root = document.Descendants(Trx + "Deployment").Single().Attribute("runDeploymentRoot")!.Value;
            return document.Descendants(Trx + "UnitTestResult").ToDictionary(
                test => test.Attribute("testName")!.Value,
                test => new TrxResult(
                    test.Attribute("outcome")!.Value,
                    test.Descendants(Trx + "Message").FirstOrDefault()?.Value ?? "",
                    test.Descendants(Trx + "StdOut").FirstOrDefault()?.Value.Replace("\r\n", "\n") ?? "",
                    test.Descendants(Trx + "ResultFile").ToDictionary(
                        file => Path.GetFileName(file.Attribute("path")!.Value),
                        file => Read(Path.Combine(results.FullName, root, "In", test.Attribute("relativeResultsDirectory")!.Value, file.Attribute("path")!.Value)))));
        }
        finally
        {
            results.Delete(recursive: true);
        }
    }

    /// <summary>What a result file holds: the entries of a zip file, or the length and first bytes of another file.</summary>
    private static ResultFile Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (!path.EndsWith(".zip", StringComparison.Ordinal))
        {
            return new ResultFile(bytes.Length, bytes.Take(8).ToArray(), []);
        }

        using var zip = ZipFile.OpenRead(path);
        return new ResultFile(bytes.Length, bytes.Take(8).ToArray(), zip.Entries.Select(entry => entry.FullName).ToArray());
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

        // The first run on a machine installs the browser.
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

    private static string Metadata(string key) => typeof(Fixture).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == key).Value!;
}

internal sealed record TrxResult(string Outcome, string Message, string Output, IReadOnlyDictionary<string, ResultFile> Files)
{
    /// <summary>The message of the first exception in the failure record, without its type.</summary>
    public string Thrown => VerificationGlue.Tests.Specs.Record.Thrown(Message);

    public override string ToString() => $"{Outcome}\n{Message}\n{Output}\nfiles: {string.Join(", ", Files.Keys)}";
}

internal sealed record ResultFile(int Length, byte[] Start, string[] Entries);
