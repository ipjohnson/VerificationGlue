namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The fixture's ClassRowTests: two class rows and two tests give four results with four test IDs. A UID filter
/// runs the one test it names, and a retry in a fresh process runs the failed class row's test again.
/// </summary>
public class ClassRowSpecs
{
    private const string Saves = "Fixture.ClassRowTests.Saves_an_order()";
    private const string Loads = "Fixture.ClassRowTests.Loads_an_order()";
    private const string SqlServer = "#class-row(System.String:\"SqlServer\")";
    private const string Postgres = "#class-row(System.String:\"Postgres\")";

    internal static readonly string[] Passing =
    [
        "Loads_an_order [database: \"Postgres\"]",
        "Loads_an_order [database: \"SqlServer\"]",
        "Saves_an_order [database: \"Postgres\"]",
        "Saves_an_order [database: \"SqlServer\"]",
    ];

    [Fact]
    public void Two_class_rows_and_two_tests_report_four_results_in_a_class_scope_for_each_class_row()
    {
        var run = TrxReport.RunLogged("--vg-filter", "name:Fixture.ClassRowTests.*");

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        Assert.Equal(Passing, run.Results.Keys.Order(StringComparer.Ordinal));
        Assert.All(run.Results.Values, result => Assert.Equal("Passed", result.Outcome));
        Assert.Equal(
            [
                "class row ran Loads_an_order on Postgres in attempt 1",
                "class row ran Loads_an_order on SqlServer in attempt 1",
                "class row ran Saves_an_order on Postgres in attempt 1",
                "class row ran Saves_an_order on SqlServer in attempt 1",
            ],
            Ran(run.Log));
        Assert.Equal(
            ["Class scope created: Fixture.ClassRowTests" + Postgres, "Class scope created: Fixture.ClassRowTests" + SqlServer],
            run.Log.Where(line => line.StartsWith("Class scope created: ", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Equal(2, run.Log.Count(line => line.StartsWith("Class scope disposing: Fixture.ClassRowTests#class-row(", StringComparison.Ordinal)));
    }

    [Fact]
    public void Each_test_id_selects_one_class_row()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string>(),
            "--filter-uid", Saves + Postgres,
            "--filter-uid", Loads + SqlServer);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 2", result.Output);
        Assert.Equal(
            ["class row ran Loads_an_order on SqlServer in attempt 1", "class row ran Saves_an_order on Postgres in attempt 1"],
            Ran(log));
    }

    [Fact]
    public void A_fresh_process_retry_runs_the_failed_class_row_again()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_CLASS_ROW_FAIL_FIRST"] = "1" },
            "--filter-uid", Saves + SqlServer,
            "--filter-uid", Saves + Postgres,
            "--filter-uid", Loads + SqlServer,
            "--filter-uid", Loads + Postgres,
            "--retry-failed-tests", "2");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("Passed! after 2/3 attempts", result.Output);
        Assert.Equal(
            [
                "class row ran Loads_an_order on Postgres in attempt 1",
                "class row ran Loads_an_order on Postgres in attempt 2",
                "class row ran Loads_an_order on SqlServer in attempt 1",
                "class row ran Saves_an_order on Postgres in attempt 1",
                "class row ran Saves_an_order on SqlServer in attempt 1",
            ],
            Ran(log));
    }

    private static string[] Ran(string[] log) =>
        [.. log.Where(line => line.StartsWith("class row ran ", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
}
