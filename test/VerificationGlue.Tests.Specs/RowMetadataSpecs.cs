namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The fixture's RowMetadataTests: a literal row and a source row each carry their own display name, skip
/// reason and traits, and the other rows of the test are not affected.
/// </summary>
public class RowMetadataSpecs
{
    private const string Prices = "Fixture.RowMetadataTests.Prices(System.Int32,System.Int32)";
    private const string Ships = "Fixture.RowMetadataTests.Ships(System.String)";

    /// <summary>The fixture's rows with a <c>Skip</c>, by display name.</summary>
    internal static readonly string[] SkippedRows = ["Prices(quantity: 0, price: 10)", "Ships(region: \"mars\")"];

    [Theory]
    [InlineData(Prices + "#row(System.Int32:2,System.Int32:10)", "a small order", "Prices(2, 10) ran")]
    [InlineData(Ships + "#row(System.String:\"eu\")", "ships to Europe", "Ships(eu) ran")]
    public void A_row_with_a_display_name_shows_it_and_keeps_the_id_of_its_values(string uid, string name, string ran)
    {
        var run = TrxReport.RunLogged("--filter-uid", uid);

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        Assert.Equal("Passed", Assert.Single(run.Results, result => result.Key == name).Value.Outcome);
        Assert.Equal([ran], run.Log);
    }

    [Theory]
    [InlineData(
        "name:Fixture.RowMetadataTests.Prices", "Prices(quantity: 0, price: 10)", "zero quantity is not decided yet",
        new[] { "a small order", "Prices(quantity: 5, price: 10)" }, new[] { "Prices(2, 10) ran", "Prices(5, 10) ran" })]
    [InlineData(
        "name:Fixture.RowMetadataTests.Ships", "Ships(region: \"mars\")", "no route to mars yet",
        new[] { "ships to Europe", "Ships(region: \"us\")" }, new[] { "Ships(eu) ran", "Ships(us) ran" })]
    public void A_skipped_row_is_reported_with_its_reason_and_the_other_rows_run(string filter, string skipped, string reason, string[] passed, string[] ran)
    {
        var run = TrxReport.RunLogged("--vg-filter", filter);

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        Assert.Contains("skipped: 1", run.Result.Output);
        Assert.Equal("NotExecuted", run.Results[skipped].Outcome);
        Assert.Equal(reason, run.Results[skipped].Message);
        Assert.All(passed, name => Assert.Equal("Passed", run.Results[name].Outcome));
        Assert.Equal(ran, run.Log.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("--vg-filter", "trait:Size=Small", new[] { "Prices(2, 10) ran" })]
    [InlineData("--vg-filter", "trait:Size=Large", new[] { "Prices(5, 10) ran", "Ships(us) ran" })]
    [InlineData("--filter", "Size=Small", new[] { "Prices(2, 10) ran" })]
    [InlineData("--vg-filter", "trait:Category=Bulk", new[] { "Prices(5, 10) ran" })]
    [InlineData("--filter", "Category=Bulk", new[] { "Prices(5, 10) ran" })]
    public void A_trait_filter_selects_the_rows_with_that_trait(string option, string filter, string[] ran)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), option, filter);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains($"total: {ran.Length}", result.Output);
        Assert.Equal(ran, log.Order(StringComparer.Ordinal));
    }
}
