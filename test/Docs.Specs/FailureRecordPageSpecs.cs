using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Docs.Specs;

/// <summary>
/// <c>docs/guide/messages.md</c> shows the failure records of the tests in <c>samples/FailureRecords</c>.
/// Each record on the page sits in a block marked with its test's name. These specs build the sample,
/// run its tests with <c>--vg-seed 81723</c> and compare each record in the TRX report with its block. Run with
/// <c>VERIFICATIONGLUE_ACCEPT_MESSAGES=1</c> to write the fresh records into the page.
/// </summary>
public partial class FailureRecordPageSpecs
{
    private const string AcceptVariable = "VERIFICATIONGLUE_ACCEPT_MESSAGES";

    private static readonly XNamespace Trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";

    private static readonly string Page = Path.Combine(RepositoryRoot.Path, "docs", "guide", "messages.md");

    [VerifyTest]
    [Resource(FrameworkReportSpecs.SampleBuild)]
    public void Every_record_on_the_page_matches_a_fresh_run()
    {
        var records = Run();
        var page = File.ReadAllText(Page).Replace("\r\n", "\n");
        var names = Block().Matches(page).Select(match => match.Groups["name"].Value).ToList();
        Assert.Equal(records.Keys.Order(), names.Order());

        var fresh = Block().Replace(page, match => $"<!-- record: {match.Groups["name"].Value} -->\n```text\n{records[match.Groups["name"].Value]}\n```\n<!-- endRecord -->");
        if (fresh == page)
        {
            return;
        }

        if (Environment.GetEnvironmentVariable(AcceptVariable) == "1")
        {
            File.WriteAllText(Page, fresh);
            return;
        }

        var stale = Block().Matches(page)
            .Where(match => records[match.Groups["name"].Value] != match.Groups["body"].Value)
            .Select(match => $"'{match.Groups["name"].Value}' shows:\n{match.Groups["body"].Value}\nA fresh run gives:\n{records[match.Groups["name"].Value]}");
        Assert.Fail($"docs/guide/messages.md differs from a fresh run of samples/FailureRecords. Rerun with {AcceptVariable}=1 to update it.\n\n{string.Join("\n\n", stale)}");
    }

    /// <summary>Builds and runs the sample's tests, and returns the record of each by its test name.</summary>
    private static Dictionary<string, string> Run()
    {
        var configuration = FrameworkReportSpecs.Metadata("VerificationGlue.Configuration");
        var targetFramework = FrameworkReportSpecs.Metadata("VerificationGlue.TargetFramework");
        var solution = Path.Combine(RepositoryRoot.Path, "samples", "FailureRecords", "FailureRecords.slnx");
        var build = FrameworkReportSpecs.Run("dotnet", RepositoryRoot.Path, "build", solution, "-c", configuration);
        Assert.True(build.ExitCode == 0, "dotnet build of samples/FailureRecords failed:\n" + build.Output);

        var output = Path.Combine(RepositoryRoot.Path, "samples", "FailureRecords", "Orders.Tests", "bin", configuration, targetFramework);
        var results = Directory.CreateTempSubdirectory("vg-records-");
        try
        {
            // The seed fixes the generated values, so the record of a test with [Generate] is the same in every run.
            var run = FrameworkReportSpecs.Run("dotnet", output, "Orders.Tests.dll", "--vg-seed", "81723", "--report-trx", "--report-trx-filename", "records.trx", "--results-directory", results.FullName);
            Assert.True(run.ExitCode == 2, run.Output);
            return XDocument.Load(Path.Combine(results.FullName, "records.trx"))
                .Descendants(Trx + "UnitTestResult")
                .ToDictionary(
                    result => result.Attribute("testName")!.Value,
                    result => result.Descendants(Trx + "Message").Single().Value.Replace("\r\n", "\n"));
        }
        finally
        {
            results.Delete(recursive: true);
        }
    }

    [GeneratedRegex("<!-- record: (?<name>[A-Za-z0-9_]+) -->\n```text\n(?<body>.*?)\n```\n<!-- endRecord -->", RegexOptions.Singleline)]
    private static partial Regex Block();
}
