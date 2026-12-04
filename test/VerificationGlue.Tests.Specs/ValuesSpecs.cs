namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The fixture's CombinedValueTests: two parameters with two values each give four results, each with the
/// test ID of a <c>[Row]</c> with its values.
/// </summary>
public class ValuesSpecs
{
    private const string Method = "Fixture.CombinedValueTests.Converts(System.Int32,System.String,VerificationGlue.Tests.TestContext)";

    internal static readonly string[] Passing =
    [
        "Converts(amount: 1, currency: \"EUR\")",
        "Converts(amount: 1, currency: \"USD\")",
        "Converts(amount: 100, currency: \"EUR\")",
        "Converts(amount: 100, currency: \"USD\")",
    ];

    [Fact]
    public void Two_parameters_with_two_values_each_report_four_results()
    {
        var run = TrxReport.RunLogged("--vg-filter", "name:Fixture.CombinedValueTests.Converts");

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        Assert.Equal(Passing, run.Results.Keys.Order(StringComparer.Ordinal));
        Assert.All(run.Results.Values, result => Assert.Equal("Passed", result.Outcome));
        Assert.Equal(
            ["Converts(1, EUR) ran", "Converts(1, USD) ran", "Converts(100, EUR) ran", "Converts(100, USD) ran"],
            run.Log.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Each_combination_has_an_id_from_its_values()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string>(),
            "--filter-uid", Method + "#row(System.Int32:100,System.String:\"EUR\")",
            "--filter-uid", Method + "#row(System.Int32:1,System.String:\"USD\")");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 2", result.Output);
        Assert.Equal(["Converts(1, USD) ran", "Converts(100, EUR) ran"], log.Order(StringComparer.Ordinal));
    }
}
