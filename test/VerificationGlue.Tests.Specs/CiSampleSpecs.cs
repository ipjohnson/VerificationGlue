using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Runs the <c>dotnet test</c> command of samples/TestsCi/ci.yml on samples/TestsCi and checks what
/// docs/guide/ci-setup-with-trx-and-retries.md says it does.
/// </summary>
public class CiSampleSpecs
{
    [Fact]
    public void The_workflow_command_writes_trx_retries_only_the_failed_row_and_skips_manual_tests()
    {
        var results = Directory.CreateTempSubdirectory("vg-ci-");
        var log = Path.Combine(results.FullName, "rates.log");
        try
        {
            var arguments = WorkflowCommand();
            arguments[arguments.IndexOf("--project") + 1] = Path.Combine("samples", "TestsCi");
            arguments[arguments.IndexOf("--results-directory") + 1] = results.FullName;
            arguments[arguments.IndexOf("-c") + 1] = Fixture.Configuration;

            var run = Fixture.Dotnet(new Dictionary<string, string> { ["TESTSCI_LOG"] = log }, Fixture.RepositoryRoot, [.. arguments]);

            Assert.True(run.ExitCode == 0, run.Output);
            Assert.Equal(["rate EUR", "rate GBP", "rate GBP"], File.ReadAllLines(log).Order(StringComparer.Ordinal));

            var last = Outcomes(Path.Combine(results.FullName, "TestsCi_" + Fixture.TargetFramework + "_" + Architecture + ".trx"));
            var first = Outcomes(Assert.Single(Directory.GetFiles(Path.Combine(results.FullName, "Retries"), "*.trx", SearchOption.AllDirectories)));
            Assert.Equal(["Converts(code: \"GBP\") Passed"], last);
            Assert.Equal(["Adds_tax Passed", "Converts(code: \"EUR\") Passed", "Converts(code: \"GBP\") Failed"], first);
        }
        finally
        {
            results.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("trait:Category=Checkout", new[] { "Adds_tax", "Prints_a_receipt" })]
    [InlineData("!trait:Category=Manual", new[] { "Adds_tax", "Converts(code: \"EUR\")", "Converts(code: \"GBP\")" })]
    [InlineData("name:Converts(code: \"GBP\")", new[] { "Converts(code: \"GBP\")" })]
    [InlineData("name:TestsCi.CheckoutTests.* & !trait:Category=Manual", new[] { "Adds_tax" })]
    [InlineData("name:Adds_* | name:Converts*", new[] { "Adds_tax", "Converts(code: \"EUR\")", "Converts(code: \"GBP\")" })]
    [InlineData("group:default & trait:Category", new[] { "Adds_tax", "Prints_a_receipt" })]
    public void Each_filter_in_the_guide_selects_the_tests_it_lists(string filter, string[] expected) =>
        Assert.Equal(expected, Listed("--vg-filter", filter));

    [Theory]
    [InlineData("FullyQualifiedName~CheckoutTests", new[] { "Adds_tax", "Prints_a_receipt" })]
    [InlineData("FullyQualifiedName=TestsCi.CurrencyTests.Converts", new[] { "Converts(code: \"EUR\")", "Converts(code: \"GBP\")" })]
    [InlineData("Name=Adds_tax", new[] { "Adds_tax" })]
    [InlineData("Converts", new[] { "Converts(code: \"EUR\")", "Converts(code: \"GBP\")" })]
    [InlineData("DisplayName=Converts\\(code: \"GBP\"\\)", new[] { "Converts(code: \"GBP\")" })]
    [InlineData("Category=Manual", new[] { "Prints_a_receipt" })]
    [InlineData("category!=manual", new[] { "Adds_tax", "Converts(code: \"EUR\")", "Converts(code: \"GBP\")" })]
    [InlineData("(Category=Checkout | Name=Converts) & DisplayName!~GBP", new[] { "Adds_tax", "Converts(code: \"EUR\")", "Prints_a_receipt" })]
    public void Each_vstest_filter_in_the_guide_selects_the_tests_it_lists(string filter, string[] expected) =>
        Assert.Equal(expected, Listed("--filter", filter));

    [Fact]
    public void The_guide_example_with_both_filters_runs_the_tests_that_match_both() =>
        Assert.Equal(["Adds_tax"], Listed("--filter", "Category=Checkout", "--vg-filter", "!trait:Category=Manual"));

    /// <summary>The display names that <c>--list-tests</c> prints for samples/TestsCi with <paramref name="arguments"/>, in order.</summary>
    private static string[] Listed(params string[] arguments)
    {
        var output = Path.Combine(Fixture.RepositoryRoot, "samples", "TestsCi", "bin", Fixture.Configuration, Fixture.TargetFramework);
        var build = Fixture.Dotnet(Fixture.RepositoryRoot, "build", Path.Combine("samples", "TestsCi", "TestsCi.csproj"), "-c", Fixture.Configuration);
        Assert.True(build.ExitCode == 0, build.Output);

        var run = Fixture.Dotnet(output, [Path.Combine(output, "TestsCi.dll"), "--list-tests", .. arguments]);

        Assert.True(run.ExitCode == 0, run.Output);
        return run.Output.Replace("\r\n", "\n").Split('\n')
            .TakeWhile(line => !line.StartsWith("Test discovery summary", StringComparison.Ordinal))
            .Where(line => line.StartsWith("  ", StringComparison.Ordinal))
            .Select(line => line.Trim())
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    [Theory]
    [InlineData("TestsCi", "Microsoft.Testing.Extensions.TrxReport")]
    [InlineData("TestsCi", "Microsoft.Testing.Extensions.Retry")]
    [InlineData("TestsPartitions", "Microsoft.Testing.Extensions.TrxReport")]
    [InlineData("TestsPartitions", "Microsoft.Testing.Extensions.Retry")]
    public void The_sample_references_the_extension_versions_the_repository_uses(string sample, string package)
    {
        string Version(string file, string item) => XDocument.Load(Path.Combine(Fixture.RepositoryRoot, file)).Descendants(item)
            .Single(element => element.Attribute("Include")?.Value == package).Attribute("Version")!.Value;

        Assert.Equal(Version("Directory.Packages.props", "PackageVersion"), Version(Path.Combine("samples", sample, sample + ".csproj"), "PackageReference"));
    }

    private static string Architecture => System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

    [Fact]
    public void The_matrix_jobs_together_run_each_test_once()
    {
        var workflow = File.ReadAllLines(Path.Combine(Fixture.RepositoryRoot, "samples", "TestsPartitions", "ci.yml")).Select(text => text.Trim()).ToArray();
        var partitions = workflow.Single(text => text.StartsWith("partition: [", StringComparison.Ordinal))["partition: [".Length..^1]
            .Split(',', StringSplitOptions.TrimEntries);
        Assert.Equal(["1", "2", "3", "4"], partitions);

        var results = Directory.CreateTempSubdirectory("vg-matrix-");
        try
        {
            var ran = new List<string>();
            foreach (var partition in partitions)
            {
                var arguments = WorkflowCommand(Path.Combine("samples", "TestsPartitions", "ci.yml"), partition);
                var directory = Path.Combine(results.FullName, partition);
                arguments[arguments.IndexOf("--project") + 1] = Path.Combine("samples", "TestsPartitions");
                arguments[arguments.IndexOf("--results-directory") + 1] = directory;
                arguments[arguments.IndexOf("-c") + 1] = Fixture.Configuration;

                var run = Fixture.Dotnet(Fixture.RepositoryRoot, [.. arguments]);

                Assert.True(run.ExitCode == 0, run.Output);
                var outcomes = Outcomes(Assert.Single(Directory.GetFiles(directory, "*.trx")));
                Assert.NotEmpty(outcomes);
                ran.AddRange(outcomes);
            }

            Assert.Equal(
                ["Adds_an_item Passed", "Adds_tax Passed", "Charges_a_card Passed", "Charges_shipping_below_fifty Passed", "Refunds_a_card Passed",
                 "Ships_free_above_fifty Passed", "Takes_ten_percent_off Passed", "Totals_an_empty_basket Passed", "Totals_every_line Passed"],
                ran.Order(StringComparer.Ordinal));
        }
        finally
        {
            results.Delete(recursive: true);
        }
    }

    /// <summary>
    /// The words of the <c>dotnet test</c> line of <paramref name="workflow"/> after <c>dotnet</c>, with quotes
    /// removed and <c>${{ matrix.partition }}</c> replaced by <paramref name="partition"/>.
    /// </summary>
    private static List<string> WorkflowCommand(string workflow = "samples/TestsCi/ci.yml", string? partition = null)
    {
        var line = File.ReadLines(Path.Combine(Fixture.RepositoryRoot, workflow))
            .Select(text => text.Trim())
            .Single(text => text.StartsWith("run: dotnet test ", StringComparison.Ordinal));
        if (partition is not null)
        {
            line = line.Replace("${{ matrix.partition }}", partition, StringComparison.Ordinal);
        }

        return Regex.Matches(line["run: dotnet ".Length..], "\"([^\"]*)\"|(\\S+)")
            .Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value)
            .ToList();
    }

    private static string[] Outcomes(string trxFile)
    {
        XNamespace trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
        return XDocument.Load(trxFile).Descendants(trx + "UnitTestResult")
            .Select(result => result.Attribute("testName")!.Value + " " + result.Attribute("outcome")!.Value)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}
