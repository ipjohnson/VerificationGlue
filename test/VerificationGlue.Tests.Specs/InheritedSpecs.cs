namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The fixture's InheritedContract: two derived classes each run its two tests under their own class and test IDs.
/// A UID filter runs the one test it names, a retry in a fresh process runs the failed test of its own class again,
/// and the <c>[LogScopes]</c> of one derived class applies only to its tests.
/// </summary>
public class InheritedSpecs
{
    private const string MemorySaves = "Fixture.MemoryInheritedTests.Saves_an_order()";
    private const string MemoryLoads = "Fixture.MemoryInheritedTests.Loads_an_order()";
    private const string SqlSaves = "Fixture.SqlInheritedTests.Saves_an_order()";
    private const string SqlLoads = "Fixture.SqlInheritedTests.Loads_an_order()";

    internal static readonly string[] Passing =
    [
        TrxReport.Key("Loads_an_order", "Fixture.MemoryInheritedTests"),
        TrxReport.Key("Loads_an_order", "Fixture.SqlInheritedTests"),
        TrxReport.Key("Saves_an_order", "Fixture.MemoryInheritedTests"),
        TrxReport.Key("Saves_an_order", "Fixture.SqlInheritedTests"),
    ];

    [Fact]
    public void Two_derived_classes_report_the_base_tests_under_their_own_classes()
    {
        var run = TrxReport.RunLogged("--vg-filter", "name:Fixture.*InheritedTests.*");

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        Assert.Equal(Passing, run.Results.Keys.Order(StringComparer.Ordinal));
        Assert.All(run.Results.Values, result => Assert.Equal("Passed", result.Outcome));
        Assert.Equal(
            ["Fixture.MemoryInheritedTests", "Fixture.MemoryInheritedTests", "Fixture.SqlInheritedTests", "Fixture.SqlInheritedTests"],
            run.Results.Values.Select(result => result.ClassName).Order(StringComparer.Ordinal));
        Assert.Equal(
            [
                "inherited ran Loads_an_order on memory in attempt 1",
                "inherited ran Loads_an_order on sql in attempt 1",
                "inherited ran Saves_an_order on memory in attempt 1",
                "inherited ran Saves_an_order on sql in attempt 1",
            ],
            Ran(run.Log));
    }

    [Fact]
    public void The_class_attributes_of_a_derived_class_apply_only_to_its_inherited_tests()
    {
        var run = TrxReport.RunLogged("--vg-filter", "name:Fixture.*InheritedTests.*");

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        Assert.Equal(
            ["Class scope created: Fixture.MemoryInheritedTests"],
            run.Log.Where(line => line.StartsWith("Class scope created: Fixture.", StringComparison.Ordinal) && line.Contains("InheritedTests", StringComparison.Ordinal)));
    }

    [Fact]
    public void Each_test_id_selects_the_test_of_its_own_class()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", MemorySaves, "--filter-uid", SqlLoads);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 2", result.Output);
        Assert.Equal(["inherited ran Loads_an_order on sql in attempt 1", "inherited ran Saves_an_order on memory in attempt 1"], Ran(log));
    }

    [Fact]
    public void A_fresh_process_retry_runs_the_failed_test_of_its_own_class_again()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_INHERITED_FAIL_FIRST"] = "1" },
            "--filter-uid", MemorySaves,
            "--filter-uid", MemoryLoads,
            "--filter-uid", SqlSaves,
            "--filter-uid", SqlLoads,
            "--retry-failed-tests", "2");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("Passed! after 2/3 attempts", result.Output);
        Assert.Equal(
            [
                "inherited ran Loads_an_order on memory in attempt 1",
                "inherited ran Loads_an_order on sql in attempt 1",
                "inherited ran Loads_an_order on sql in attempt 2",
                "inherited ran Saves_an_order on memory in attempt 1",
                "inherited ran Saves_an_order on sql in attempt 1",
            ],
            Ran(log));
    }

    private static string[] Ran(string[] log) =>
        [.. log.Where(line => line.StartsWith("inherited ran ", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
}
