namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Runs samples/TestsRunParameters with and without <c>--test-parameter</c>, as docs/guide/pass-values-to-a-run.md
/// shows, and checks what each test reads.
/// </summary>
public class RunParametersSampleSpecs
{
    private static readonly Lazy<string> Output = new(() =>
    {
        var project = Path.Combine(Fixture.RepositoryRoot, "samples", "TestsRunParameters", "TestsRunParameters.csproj");
        var build = Fixture.Dotnet(Fixture.RepositoryRoot, "build", project, "-c", Fixture.Configuration);
        Assert.True(build.ExitCode == 0, build.Output);
        return Path.Combine(Fixture.RepositoryRoot, "samples", "TestsRunParameters", "bin", Fixture.Configuration, Fixture.TargetFramework);
    });

    [Fact]
    public void Dotnet_test_passes_the_option_to_the_tests()
    {
        _ = Output.Value;
        var project = Path.Combine("samples", "TestsRunParameters");

        var set = Fixture.Dotnet(Fixture.RepositoryRoot, "test", "--project", project, "-c", Fixture.Configuration, "--no-build", "--test-parameter", "region=eu");
        var unset = Fixture.Dotnet(Fixture.RepositoryRoot, "test", "--project", project, "-c", Fixture.Configuration, "--no-build");

        Assert.True(set.ExitCode == 0, set.Output);
        Assert.Contains("succeeded: 5", set.Output);
        Assert.Contains("skipped: 0", set.Output);
        Assert.True(unset.ExitCode == 0, unset.Output);
        Assert.Contains("skipped: 1", unset.Output);
    }

    [Fact]
    public void Each_test_fixture_and_child_process_reads_the_values_of_the_run()
    {
        var output = Run("--test-parameter", "region=eu", "shop-url=https://shop.test/");

        Assert.Contains("    Prices in eu\n", output);
        Assert.Contains("    Charges in EUR\n", output);
        Assert.Contains("    Calls https://shop.test/\n", output);
        Assert.Matches(@"    Process \d+ reads eu\n", output);
        Assert.Contains("passed Adds_vat", output);
    }

    [Fact]
    public void Without_the_option_each_test_uses_its_default_and_the_condition_skips()
    {
        var output = Run();

        Assert.Contains("    Prices in us\n", output);
        Assert.Contains("    Charges in USD\n", output);
        Assert.Contains("    Calls http://localhost:5000/\n", output);
        Assert.Matches(@"    Process \d+ reads us\n", output);
        Assert.Contains("skipped Adds_vat", output);
        Assert.Contains("  VAT applies only in the eu region.\n", output);
    }

    private static string Run(params string[] arguments)
    {
        var directory = Output.Value;
        var run = Fixture.Dotnet(directory, [Path.Combine(directory, "TestsRunParameters.dll"), "--show-stdout", "All", "--show-test-results", "all", .. arguments]);
        Assert.True(run.ExitCode == 0, run.Output);
        return run.Output.Replace("\r\n", "\n");
    }
}
