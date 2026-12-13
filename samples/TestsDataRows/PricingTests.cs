using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsDataRows;

public static class Pricing
{
    public static int Total(int quantity, int price) => quantity * price;

    public static int Discounted(int total, string code) => code switch
    {
        "SAVE10" => total * 90 / 100,
        "HALF" => total / 2,
        _ => total,
    };

    public static string Label(int amount, string currency) => $"{amount} {currency}";
}

public partial class PricingTests
{
    #region tests-literal-rows
    [VerifyTest]
    [Row(2, 10, 20)]
    [Row(3, 5, 15)]
    public void Totals(int qty, int price, int expected) => Pricing.Total(qty, price).Should().Be(expected);
    #endregion

    #region tests-row-metadata
    [VerifyTest]
    [Row(2, 10, DisplayName = "a small order")]
    [Row(0, 10, Skip = "zero quantity is not decided yet")]
    [Row(500, 10, Traits = new[] { "Size=Bulk" }, Categories = ["Slow"])]
    public void Charges(int qty, int price) => Pricing.Total(qty, price).Should().BeGreaterThan(0);
    #endregion

    #region tests-values
    [VerifyTest]
    public void Labels([Values(1, 100)] int amount, [Values("EUR", "USD")] string currency) =>
        Pricing.Label(amount, currency).Should().EndWith(currency);
    #endregion

    [VerifyTest]
    [Regions]
    public void Ships_to(string region) => region.Should().NotBe("mars");

    #region tests-row-and-other-parameters
    [VerifyTest]
    [Row("SAVE10", 90)]
    [Row("HALF", 50)]
    public void Discounts(string code, int expected, ITestOutput output)
    {
        output.WriteLine($"Applying {code} to 100");
        Pricing.Discounted(100, code).Should().Be(expected);
    }
    #endregion

    #region tests-row-source
    public static IEnumerable<(int Qty, int Price, int Expected)> Orders() =>
    [
        (1, 4, 4),
        (6, 2, 12),
    ];

    [VerifyTest]
    [RowSource(nameof(Orders))]
    public void Order_totals(int qty, int price, int expected) => Pricing.Total(qty, price).Should().Be(expected);
    #endregion

    #region tests-data-source-usage
    [VerifyTest]
    [Customers]
    public void Earns_points(Customer customer) => customer.Points.Should().BeGreaterThanOrEqualTo(0);
    #endregion
}

#region tests-row-source-shared
public static class OrderCases
{
    public static IEnumerable<(int Qty, int Price)> Above(int minimum) =>
    [
        (minimum + 1, 3),
        (minimum * 2, 2),
    ];
}

public partial class InvoiceTests
{
    [VerifyTest]
    [RowSource(nameof(OrderCases.Above), 10, MemberType = typeof(OrderCases))]
    public void Bills_large_orders(int qty, int price) => Pricing.Total(qty, price).Should().BeGreaterThan(30);
}

public partial class WarehouseTests
{
    [VerifyTest]
    [RowSource(nameof(OrderCases.Above), 100, MemberType = typeof(OrderCases))]
    public void Splits_bulk_orders(int qty, int price) => qty.Should().BeGreaterThan(100);
}
#endregion

public sealed record Customer(string Name, int Points);

public static class CustomerStore
{
    public static IEnumerable<Customer> All() => [new("ann", 10), new("bob", 0)];
}

#region tests-data-source
/// <summary>Gives one row per stored customer, keyed by the customer's name.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CustomersAttribute : Attribute, ITestDataSource
{
    public async IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context)
    {
        await Task.Yield();
        foreach (var customer in CustomerStore.All())
        {
            yield return new TestRow(customer) { Key = customer.Name };
        }
    }
}
#endregion

#region tests-test-row-metadata
/// <summary>Gives one row per region. Each row sets one of DisplayName, Skip and Traits.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RegionsAttribute : Attribute, ITestDataSource
{
    public async IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context)
    {
        await Task.Yield();
        yield return new TestRow("eu") { DisplayName = "ships to Europe" };
        yield return new TestRow("mars") { Skip = "no route to mars yet" };
        yield return new TestRow("us") { Traits = [new("Market", "Home")] };
    }
}
#endregion

#region tests-name-formatter
/// <summary>Writes the method name and the row values, without the parameter names.</summary>
public sealed class ValuesOnlyNameFormatter : ITestNameFormatter
{
    public static string Format(in TestNameContext context) =>
        context.Arguments.Count == 0
            ? context.MethodName
            : context.MethodName + " " + string.Join(" / ", context.Arguments.Select(DefaultNameFormatter.FormatValue));
}
#endregion

#region tests-name-formatter-usage
[NameFormatter<ValuesOnlyNameFormatter>]
public partial class ShippingTests
{
    [VerifyTest]
    [Row(1, "standard")]
    [Row(5, "express")]
    public void Ships(int days, string speed)
    {
        days.Should().BeGreaterThan(0);
        speed.Length.Should().BeGreaterThan(0);
    }
}
#endregion

#region tests-class-rows
[Row("EUR")]
[Row("USD")]
public partial class LabelTests(string currency)
{
    [VerifyTest]
    public void Ends_with_the_currency() => Pricing.Label(5, currency).Should().EndWith(currency);

    [VerifyTest]
    [Row(1)]
    [Row(100)]
    public void Starts_with_the_amount(int amount) => Pricing.Label(amount, currency).Should().StartWith($"{amount} ");
}
#endregion
