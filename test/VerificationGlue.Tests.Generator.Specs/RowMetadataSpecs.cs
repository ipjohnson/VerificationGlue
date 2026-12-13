namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A <c>[Row]</c> or a <c>TestRow</c> carries its own <c>DisplayName</c>, <c>Skip</c> and <c>Traits</c>, and a <c>[Row]</c>
/// its <c>Categories</c>. They apply to that row and no other, and never change its test ID.
/// </summary>
public class RowMetadataSpecs
{
    private const string Method = "Shop.OrderTests.Totals(System.Int32,System.Int32)";
    private const string Small = Method + "#row(System.Int32:2,System.Int32:10)";
    private const string Zero = Method + "#row(System.Int32:0,System.Int32:10)";
    private const string Bills = "Shop.OrderTests.Bills(System.String,System.Int32)";

    private static string Source(string attributes, params string[] rows) => $$"""
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        namespace Shop;

        public sealed class Upper : ITestNameFormatter
        {
            public static string Format(in TestNameContext context) => context.MethodName.ToUpperInvariant();
        }

        public partial class OrderTests
        {
            [VerifyTest]
            {{attributes}}
            {{string.Join("\n    ", rows)}}
            public void Totals(int quantity, int price) => quantity.Should().BePositive();
        }
        """;

    private static string Customers(string rows) => $$"""
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        namespace Shop;

        public sealed class CustomersAttribute : Attribute, ITestDataSource
        {
            public async IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context)
            {
                await Task.Yield();
                {{rows}}
            }
        }

        public partial class OrderTests
        {
            [VerifyTest]
            [Trait("Area", "Billing")]
            [Customers]
            public void Bills(string name, int total) => total.Should().BePositive();
        }
        """;

    [VerifyTest]
    public void A_row_display_name_replaces_the_formatted_name_and_keeps_the_id()
    {
        var plain = Registrations.Names(Source("", "[Row(2, 10)]", "[Row(3, 10)]"));
        var named = Registrations.Names(Source("", "[Row(2, 10, DisplayName = \"a small order\")]", "[Row(3, 10)]"));
        var formatted = Registrations.Names(Source("[NameFormatter<Upper>]", "[Row(2, 10, DisplayName = \"a small order\")]", "[Row(3, 10)]"));

        Assert.Equal(plain.Select(name => name.Uid), named.Select(name => name.Uid));
        Assert.Equal(["Totals(quantity: 2, price: 10)", "Totals(quantity: 3, price: 10)"], plain.Select(name => name.DisplayName));
        Assert.Equal(["a small order", "Totals(quantity: 3, price: 10)"], named.Select(name => name.DisplayName));
        Assert.Equal(["a small order", "TOTALS"], formatted.Select(name => name.DisplayName));
    }

    [VerifyTest]
    public async Task A_skipped_row_is_skipped_with_its_reason_and_the_other_rows_run()
    {
        var tests = Registrations.LoadSkips(Source("", "[Row(2, 10)]", "[Row(0, 10, Skip = \"zero quantity is not decided yet\")]"));

        Assert.Equal([Small, Zero], tests.Keys);
        var skipped = await tests[Zero]();
        Assert.Empty(skipped.Failures);
        Assert.Equal("zero quantity is not decided yet", skipped.SkipReason);
        var ran = await tests[Small]();
        Assert.Empty(ran.Failures);
        Assert.Null(ran.SkipReason);
    }

    [VerifyTest]
    public async Task A_row_skip_is_asked_before_the_skip_of_the_method()
    {
        var tests = Registrations.LoadSkips(Source("[Skip(\"the method is off\")]", "[Row(2, 10)]", "[Row(0, 10, Skip = \"zero quantity is not decided yet\")]"));

        Assert.Equal("zero quantity is not decided yet", (await tests[Zero]()).SkipReason);
        Assert.Equal("the method is off", (await tests[Small]()).SkipReason);
    }

    [VerifyTest]
    public void Row_traits_add_to_the_traits_of_the_class_and_the_method_for_that_row_only()
    {
        var traits = Registrations.Traits(Source(
            "[Trait(\"Area\", \"Orders\")]",
            "[Row(2, 10, Traits = new[] { \"Size=Small\", \"Area=Orders\", \"Note=a=b\" })]",
            "[Row(3, 10)]"));

        Assert.Equal(
            [
                (Small, "Area=Orders, Size=Small, Note=a=b"),
                (Method + "#row(System.Int32:3,System.Int32:10)", "Area=Orders"),
            ],
            traits);
    }

    [VerifyTest]
    public void Row_categories_add_the_trait_Category_for_that_row_only_beside_its_traits()
    {
        var traits = Registrations.Traits(Source(
            "[Category(\"Orders\")]",
            "[Row(2, 10, Categories = [\"Slow\", \"Orders\"])]",
            "[Row(3, 10, Traits = new[] { \"Size=Large\" }, Categories = [\"Bulk\"])]",
            "[Row(4, 10, Traits = new[] { \"Category=Slow\" })]",
            "[Row(5, 10)]"));

        Assert.Equal(
            [
                (Small, "Category=Orders, Category=Slow"),
                (Method + "#row(System.Int32:3,System.Int32:10)", "Category=Orders, Size=Large, Category=Bulk"),
                (Method + "#row(System.Int32:4,System.Int32:10)", "Category=Orders, Category=Slow"),
                (Method + "#row(System.Int32:5,System.Int32:10)", "Category=Orders"),
            ],
            traits);
    }

    [VerifyTest]
    public void Identical_rows_with_the_same_metadata_keep_their_occurrence_suffix()
    {
        var names = Registrations.Names(Source("", "[Row(2, 10, DisplayName = \"small\")]", "[Row(2, 10, DisplayName = \"small\")]"));

        Assert.Equal([Small, Small + "#2"], names.Select(name => name.Uid));
    }

    [VerifyTest]
    public async Task A_data_source_row_carries_its_display_name_skip_and_traits()
    {
        const string Ann = Bills + "#row(System.String:\"ann\",System.Int32:5)";
        const string Bob = Bills + "#key(\"bob\")";
        const string Cy = Bills + "#row(System.String:\"cy\",System.Int32:0)";
        var source = Customers("""
            yield return new TestRow("ann", 5) { DisplayName = "ann pays", Traits = [new("Size", "Small")] };
            yield return new TestRow("bob", 7) { Key = "bob" };
            yield return new TestRow("cy", 0) { Skip = "cy has no total yet" };
            """);

        var names = Registrations.Names(source);
        var traits = Registrations.Traits(source);
        var tests = Registrations.LoadSkips(source);

        Assert.Equal([(Ann, "ann pays"), (Bob, "Bills(name: \"bob\", total: 7)"), (Cy, "Bills(name: \"cy\", total: 0)")], names);
        Assert.Equal([(Ann, "Area=Billing, Size=Small"), (Bob, "Area=Billing"), (Cy, "Area=Billing")], traits);
        var skipped = await tests[Cy]();
        Assert.Empty(skipped.Failures);
        Assert.Equal("cy has no total yet", skipped.SkipReason);
        Assert.Null((await tests[Ann]()).SkipReason);
        Assert.Null((await tests[Bob]()).SkipReason);
    }

    [VerifyTest]
    [Row(
        """yield return new TestRow("ann", 5); yield return new TestRow("ann", 5) { DisplayName = "again" };""",
        "Row 1 of the data source CustomersAttribute of " + Bills + " has the values of an earlier row but a different DisplayName, Skip or Traits.")]
    [Row(
        """yield return new TestRow("ann", 5) { Traits = [new("", "x")] };""",
        "Row 0 of the data source CustomersAttribute of " + Bills + " has a trait with no name.")]
    public async Task A_data_source_row_whose_metadata_cannot_apply_fails_under_the_method_id(string rows, string message)
    {
        var tests = Registrations.Load(Customers(rows), new TestGenerator());

        var test = Assert.Single(tests);
        Assert.Equal(Bills, test.Key);
        var failure = Assert.Single(await test.Value());
        Assert.StartsWith(message, failure.Message);
    }
}
