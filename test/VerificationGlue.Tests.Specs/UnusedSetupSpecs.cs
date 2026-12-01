using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The unused setup check at the end of a test. The fixture's UnusedSetupTests.cs runs it through
/// <c>[VerifyTest]</c>. The projects in test/UnusedSetupFixtures run it through the hooks of the
/// samples MocksInXunit, MocksInNUnit, MocksInMSTest and MocksInTUnit. Each test finds the line of
/// an unused setup by the "unused setup" comment on it.
/// </summary>
public class UnusedSetupSpecs
{
    internal static readonly string[] Passing =
    [
        "Passes_when_each_setup_answered_a_call",
        "Passes_with_the_test_switch",
        "Passes_with_the_setup_switch",
        "Passes_with_an_unused_setup_on_a_mock_it_made",
        "Passes_with_the_assembly_switch",
    ];

    internal static readonly string[] Failing =
    [
        "Fails_with_an_unused_setup",
        "Fails_with_each_unused_setup_of_each_mock",
        "Reports_only_its_own_failure",
    ];

    private static readonly Lazy<Dictionary<string, TrxResult>> Results = new(TrxReport.Run);

    [Fact]
    public void A_verify_test_with_an_unused_setup_fails_with_its_file_and_line()
    {
        var result = Results.Value["Fails_with_an_unused_setup"];
        var file = Path.Combine(Fixture.RepositoryRoot, "test", "VerificationGlue.Tests.Fixture", "UnusedSetupTests.cs");
        var lines = UnusedSetupLines(file);

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("1 setup on the test's mocks matched no call:", result.Message);
        Assert.Contains($"Fixture_IPrices_Mock.PriceOf(pear) at {file}:{lines[0]}", result.Message);
    }

    [Fact]
    public void A_verify_test_lists_each_unused_setup_of_each_mock_parameter()
    {
        var result = Results.Value["Fails_with_each_unused_setup_of_each_mock"];
        var file = Path.Combine(Fixture.RepositoryRoot, "test", "VerificationGlue.Tests.Fixture", "UnusedSetupTests.cs");
        var lines = UnusedSetupLines(file);

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("3 setups on the test's mocks matched no call:", result.Message);
        Assert.Contains($"Fixture_IPrices_Mock.PriceOf(kiwi) at {file}:{lines[1]}", result.Message);
        Assert.Contains($"Fixture_IPrices_Mock.Reset() at {file}:{lines[2]}", result.Message);
        Assert.Contains($"Fixture_IClock_Mock.get_Now() at {file}:{lines[3]}", result.Message);
    }

    [Fact]
    public void A_verify_test_that_failed_reports_only_its_own_failure()
    {
        var result = Results.Value["Reports_only_its_own_failure"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("The test failed before it priced the pear.", result.Message);
        Assert.DoesNotContain("matched no call", result.Message);
    }

    [Fact]
    public void A_verify_test_passes_when_its_setups_answered_or_a_switch_allows_them()
    {
        Assert.All(Passing, name => Assert.Equal("Passed", Results.Value[name].Outcome));
    }

    [Theory]
    [InlineData("Xunit")]
    [InlineData("NUnit")]
    [InlineData("MSTest")]
    [InlineData("TUnit")]
    public void The_framework_hook_fails_only_the_test_with_an_unused_setup(string framework)
    {
        var name = "UnusedSetups." + framework;
        var project = Path.Combine(Fixture.RepositoryRoot, "test", "UnusedSetupFixtures", name, name + ".csproj");
        var build = Fixture.Dotnet(Fixture.RepositoryRoot, "build", project, "-c", Fixture.Configuration);
        Assert.True(build.ExitCode == 0, build.Output);

        var output = Path.Combine(Fixture.RepositoryRoot, "test", "UnusedSetupFixtures", name, "bin", Fixture.Configuration, Fixture.TargetFramework);
        var run = Fixture.Dotnet(output, Path.Combine(output, name + ".dll"));

        var file = Path.Combine(Fixture.RepositoryRoot, "test", "UnusedSetupFixtures", "UnusedSetupTests.cs");
        Assert.True(run.ExitCode != 0, run.Output);
        Assert.Contains("Fails_with_an_unused_setup", run.Output);
        Assert.Contains($"Billing_IPriceList_Mock.PriceOf(pear) at {file}:{UnusedSetupLines(file)[0]}", run.Output);
        Assert.Matches(new Regex(@"total: 5\b.*failed: 1\b", RegexOptions.IgnoreCase | RegexOptions.Singleline), run.Output);
    }

    /// <summary>The numbers of the lines of <paramref name="file"/> that end with the "unused setup" comment, in order.</summary>
    private static int[] UnusedSetupLines(string file) =>
        [.. File.ReadAllLines(file)
            .Select((line, index) => (line, number: index + 1))
            .Where(entry => entry.line.EndsWith("// unused setup", StringComparison.Ordinal))
            .Select(entry => entry.number)];
}
