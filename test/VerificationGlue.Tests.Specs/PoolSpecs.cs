namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Pools and leases from docs/design/fixtures-and-leases.md, checked through the tests in
/// test/VerificationGlue.Tests.Fixture/PoolTests.cs: four tests share a pool of two databases.
/// </summary>
public class PoolSpecs
{
    internal static readonly string[] Passing =
    [
        "First_leases_a_clean_database",
        "Second_leases_a_clean_database",
        "Third_leases_a_clean_database",
        "Fourth_leases_a_clean_database",
    ];

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged("--vg-filter", "name:Fixture.LeaseTests.*"));

    [Fact]
    public void Each_test_takes_its_leased_instance_as_a_parameter_and_finds_it_clean()
    {
        var run = Run.Value;

        foreach (var test in Passing)
        {
            var result = run.Results[test];
            Assert.True(result.Outcome == "Passed", $"{test}: {result.Outcome}\n{result.Message}\n{string.Join('\n', run.Log)}");
            Assert.Single(run.Log, line => line.StartsWith(test + " used pool_", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void The_pool_starts_no_more_instances_than_its_size_resets_each_after_each_lease_and_disposes_each_once_after_the_last_test()
    {
        var log = Run.Value.Log;
        var started = Names(log, "leased database started: ");

        Assert.InRange(started.Length, 1, 2);
        Assert.Equal(started.Order(StringComparer.Ordinal), Names(log, "leased database disposed: ").Order(StringComparer.Ordinal));
        Assert.Equal(4, Names(log, "leased database reset: ").Length);
        var lastUse = Array.FindLastIndex(log, line => line.Contains(" used pool_", StringComparison.Ordinal));
        var lastReset = Array.FindLastIndex(log, line => line.StartsWith("leased database reset: ", StringComparison.Ordinal));
        var firstDispose = Array.FindIndex(log, line => line.StartsWith("leased database disposed: ", StringComparison.Ordinal));
        Assert.True(firstDispose > lastUse && firstDispose > lastReset, string.Join('\n', log));
    }

    private static string[] Names(string[] log, string prefix) =>
        log.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).Select(line => line[prefix.Length..]).ToArray();
}
