using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.AspNetCore.Specs;

/// <summary>
/// A leased instance's settings and overrides in the app of the test that holds it, checked through
/// test/VerificationGlue.Tests.AspNetCore.Fixture/LeaseTests.cs. Each test there logs
/// "lease <c>test</c> began with <c>name</c>" and "lease <c>test</c> ended with <c>name</c>".
/// </summary>
public partial class LeaseSpecs
{
    private static readonly string[] s_tests =
    [
        "First_app_reads_its_leased_shop",
        "Second_app_reads_its_leased_shop",
        "Third_app_reads_its_leased_shop",
        "Fourth_app_reads_its_leased_shop",
        "Fifth_app_reads_its_leased_shop",
        "Sixth_app_reads_its_leased_shop",
    ];

    [VerifyTest]
    public void The_app_of_each_test_reads_the_setting_and_returns_the_override_of_the_instance_the_test_leased()
    {
        foreach (var test in s_tests)
        {
            var result = Fixture.Results[test];
            Assert.True(result.Outcome == "Passed", $"{test}: {result.Outcome}\n{result.Message}\n{result.Output}");
        }
    }

    [VerifyTest]
    public void More_tests_than_the_pool_holds_run_two_at_a_time_and_no_instance_serves_two_tests_at_once()
    {
        var entries = Entries();
        Assert.Equal(s_tests.Length * 2, entries.Count);
        Assert.Equal(s_tests.Order(StringComparer.Ordinal), entries.Where(entry => entry.Began).Select(entry => entry.Test).Order(StringComparer.Ordinal));
        Assert.InRange(entries.Select(entry => entry.Instance).Distinct().Count(), 1, 2);

        var holders = new Dictionary<string, string>();
        var most = 0;
        foreach (var (test, began, instance) in entries)
        {
            if (began)
            {
                Assert.True(holders.TryAdd(instance, test), $"{test} began with {instance} while {holders.GetValueOrDefault(instance)} held it.\n{string.Join('\n', Fixture.Log)}");
                most = Math.Max(most, holders.Count);
            }
            else
            {
                Assert.True(holders.Remove(instance, out var holder) && holder == test, string.Join('\n', Fixture.Log));
            }
        }

        Assert.True(most == 2, $"At most {most} tests held an instance at once.\n{string.Join('\n', Fixture.Log)}");
    }

    [VerifyTest]
    public void A_leased_override_fails_its_test_under_a_shared_app_with_VGT0008()
    {
        var result = Fixture.Results["A_leased_override_fails_its_test_under_a_shared_app"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("VGT0008: The test has overrides for IOrderStore, but its container WebAppBootstrap<FixtureShopEntry> is shared with Scope = Class", result.Message);
    }

    [VerifyTest]
    public void A_leased_setting_fails_its_test_under_a_shared_app()
    {
        var result = Fixture.Results["A_leased_setting_fails_its_test_under_a_shared_app"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("The test adds the settings ConnectionStrings:Leased, but its container WebAppBootstrap<FixtureShopEntry> is shared with Scope = Class", result.Message);
    }

    private static List<(string Test, bool Began, string Instance)> Entries() =>
        [.. Fixture.Log.Select(line => LeaseLine().Match(line)).Where(match => match.Success).Select(match => (
            match.Groups["test"].Value,
            match.Groups["event"].Value == "began",
            match.Groups["instance"].Value))];

    [GeneratedRegex(@"^lease (?<test>\w+) (?<event>began|ended) with (?<instance>\w+)$")]
    private static partial Regex LeaseLine();
}
