namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The fixture's GenericMethodTests and Int32GenericTests: rows of two types close a generic method twice, each
/// closed form with its own test ID, and a closed class derived from a generic class runs its test.
/// </summary>
public class GenericSpecs
{
    private const string SwapsOfInt32 = "Fixture.GenericMethodTests.Swaps<System.Int32>(T,T)#row(System.Int32:2,System.Int32:3)";
    private const string SwapsOfString = "Fixture.GenericMethodTests.Swaps<System.String>(T,T)#row(System.String:\"a\",System.String:\"b\")";
    private const string HoldsAValue = "Fixture.Int32GenericTests.Holds_a_value()";

    internal static readonly string[] Passing =
    [
        "Holds_a_value",
        "Swaps<Int32>(left: 2, right: 3)",
        "Swaps<String>(left: \"a\", right: \"b\")",
    ];

    [Fact]
    public void Rows_of_two_types_and_a_closed_class_report_their_own_results()
    {
        var run = TrxReport.RunLogged("--vg-filter", "name:Fixture.*Generic*Tests.*");

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        Assert.Equal(Passing, run.Results.Keys.Order(StringComparer.Ordinal));
        Assert.All(run.Results.Values, result => Assert.Equal("Passed", result.Outcome));
        Assert.Equal(
            ["Fixture.GenericMethodTests", "Fixture.GenericMethodTests", "Fixture.Int32GenericTests"],
            run.Results.Values.Select(result => result.ClassName).Order(StringComparer.Ordinal));
        Assert.Equal(
            ["generic ran Holds_a_value with Int32", "generic ran Swaps with Int32", "generic ran Swaps with String"],
            Ran(run.Log));
    }

    [Fact]
    public void Each_test_id_selects_its_own_closed_form()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", SwapsOfString, "--filter-uid", HoldsAValue);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 2", result.Output);
        Assert.Equal(["generic ran Holds_a_value with Int32", "generic ran Swaps with String"], Ran(log));
    }

    [Fact]
    public void The_test_id_of_the_other_closed_form_runs_only_that_form()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", SwapsOfInt32);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 1", result.Output);
        Assert.Equal(["generic ran Swaps with Int32"], Ran(log));
    }

    private static string[] Ran(string[] log) =>
        [.. log.Where(line => line.StartsWith("generic ran ", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
}
