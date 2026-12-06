using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace Docs.Specs;

/// <summary>
/// <c>docs/guide/failed-verify-in-each-framework.md</c> has a table from a run of the projects under
/// <c>samples/VerifyFailureReports</c>. Each project has a failed fluent check alone and one inside the
/// framework's multiple-assertion scope, and a test with two failed fluent checks in a <c>VerifyScope</c>.
/// These specs build and run the projects. They check whether each run reports the message of the check in
/// the framework's scope, as the table says, and that it lists both failures of the <c>VerifyScope</c>.
/// </summary>
public class FrameworkReportSpecs
{
    /// <summary>The key of the specs that build a sample solution, whose builds share the projects under src.</summary>
    internal const string SampleBuild = "sample-build";

    private const string VerifyMessage = "check     order.Total.Should().Be(30)";

    private static readonly string[] CheckMessages = ["2 checks failed", "check     order.Id.Should().Be(8)", "check     order.Total.Should().Be(35)"];

    private static readonly string SamplesDirectory = Path.Combine(RepositoryRoot.Path, "samples", "VerifyFailureReports");

    private static readonly string Configuration = Metadata("VerificationGlue.Configuration");

    private static readonly string TargetFramework = Metadata("VerificationGlue.TargetFramework");

    private static readonly Lazy<string> Built = new(Build, LazyThreadSafetyMode.ExecutionAndPublication);

    [VerifyTest]
    [Resource(SampleBuild)]
    [Row("Xunit", true)]
    [Row("NUnit", true)]
    [Row("MSTest", false)]
    [Row("TUnit", false)]
    public void The_run_matches_the_table(string framework, bool scopeReportsVerify)
    {
        _ = Built.Value;
        var name = "VerifyFailureReports." + framework;
        var output = Path.Combine(SamplesDirectory, framework, "bin", Configuration, TargetFramework);

        var (exitCode, text) = Run("dotnet", output, name + ".dll");

        Assert.True(exitCode != 0, text);
        var reported = text.Split(VerifyMessage).Length - 1;
        Assert.True(reported == (scopeReportsVerify ? 2 : 1), $"The run shows '{VerifyMessage}' {reported} times:\n{text}");
        foreach (var line in CheckMessages)
        {
            Assert.True(text.Contains(line, StringComparison.Ordinal), $"The run does not show '{line}':\n{text}");
        }
    }

    private static string Build()
    {
        var (exitCode, text) = Run("dotnet", RepositoryRoot.Path, "build", Path.Combine(SamplesDirectory, "VerifyFailureReports.slnx"), "-c", Configuration);
        Assert.True(exitCode == 0, "dotnet build of samples/VerifyFailureReports failed:\n" + text);
        return SamplesDirectory;
    }

    internal static (int ExitCode, string Output) Run(string fileName, string directory, params string[] arguments)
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
        start.Environment["NO_COLOR"] = "1";

        // A coding agent that runs these specs would otherwise turn on the output for an agent.
        start.Environment["VERIFICATIONGLUE_AGENT"] = "0";
        start.Environment["VerificationGlueTargetFramework"] = TargetFramework;

        using var process = Process.Start(start)!;
        var output = new StringBuilder();
        process.OutputDataReceived += (_, line) => { if (line.Data is not null) { lock (output) { output.AppendLine(line.Data); } } };
        process.ErrorDataReceived += (_, line) => { if (line.Data is not null) { lock (output) { output.AppendLine(line.Data); } } };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(TimeSpan.FromMinutes(5)))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"{fileName} {string.Join(' ', arguments)} did not finish in 5 minutes. Output so far:\n{output}");
        }

        process.WaitForExit();
        return (process.ExitCode, output.ToString());
    }

    internal static string Metadata(string key) =>
        typeof(FrameworkReportSpecs).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == key).Value!;
}
