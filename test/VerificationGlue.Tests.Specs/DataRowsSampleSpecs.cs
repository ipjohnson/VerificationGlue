namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Runs samples/TestsDataRows and checks the display names that docs/guide/data-rows.md and
/// docs/guide/extending.md show.
/// </summary>
public class DataRowsSampleSpecs
{
    [Fact]
    public void Lists_one_test_per_row_with_the_names_the_guides_show()
    {
        var project = Path.Combine(Fixture.RepositoryRoot, "samples", "TestsDataRows", "TestsDataRows.csproj");
        var build = Fixture.Dotnet(Fixture.RepositoryRoot, "build", project, "-c", Fixture.Configuration);
        Assert.True(build.ExitCode == 0, build.Output);

        var output = Path.Combine(Fixture.RepositoryRoot, "samples", "TestsDataRows", "bin", Fixture.Configuration, Fixture.TargetFramework);
        var run = Fixture.Dotnet(output, Path.Combine(output, "TestsDataRows.dll"), "--list-tests");

        Assert.True(run.ExitCode == 0, run.Output);
        Assert.Contains("found 35 test(s)", run.Output);
        Assert.All(
            [
                "Totals(qty: 2, price: 10, expected: 20)",
                "Totals(qty: 3, price: 5, expected: 15)",
                "Labels(amount: 1, currency: \"EUR\")",
                "Labels(amount: 1, currency: \"USD\")",
                "Labels(amount: 100, currency: \"EUR\")",
                "Labels(amount: 100, currency: \"USD\")",
                "a small order",
                "Charges(qty: 0, price: 10)",
                "Charges(qty: 500, price: 10)",
                "ships to Europe",
                "Ships_to(region: \"mars\")",
                "Ships_to(region: \"us\")",
                "Discounts(code: \"SAVE10\", expected: 90)",
                "Discounts(code: \"HALF\", expected: 50)",
                "Order_totals(qty: 1, price: 4, expected: 4)",
                "Order_totals(qty: 6, price: 2, expected: 12)",
                "Bills_large_orders(qty: 11, price: 3)",
                "Bills_large_orders(qty: 20, price: 2)",
                "Splits_bulk_orders(qty: 101, price: 3)",
                "Splits_bulk_orders(qty: 200, price: 2)",
                "Earns_points(customer: Customer { Name = ann, Points = 10 })",
                "Earns_points(customer: Customer { Name = bob, Points = 0 })",
                "Is_free_at_zero(receipt: Receipt { Code = HALF, Total = 50 }, free: false)",
                "Is_free_at_zero(receipt: Receipt { Code = GIFT, Total = 0 }, free: true)",
                "Ships 1 / \"standard\"",
                "Ships 5 / \"express\"",
                "Ends_with_the_currency [currency: \"EUR\"]",
                "Ends_with_the_currency [currency: \"USD\"]",
                "Starts_with_the_amount(amount: 1) [currency: \"EUR\"]",
                "Starts_with_the_amount(amount: 100) [currency: \"EUR\"]",
                "Starts_with_the_amount(amount: 1) [currency: \"USD\"]",
                "Starts_with_the_amount(amount: 100) [currency: \"USD\"]",
                "Swaps<Int32>(left: 1, right: 2)",
                "Swaps<String>(left: \"a\", right: \"b\")",
                "Parses_seven",
            ],
            name => Assert.Contains("  " + name + "\n", run.Output.Replace("\r\n", "\n")));
    }
}
