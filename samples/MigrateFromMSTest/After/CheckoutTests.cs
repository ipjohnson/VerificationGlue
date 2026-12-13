using Checkout;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

#region migrate-from-mstest-schedule-after
[assembly: ScheduleGroup("default", MaxParallel = 1)]
#endregion

namespace MigrateFromMSTest;

public partial class PricingTests
{
    #region migrate-from-mstest-test-after
    [VerifyTest]
    public void Total_multiplies_quantity_and_price()
    {
        Pricing.Total(2, 10).Should().Be(20);
    }
    #endregion

    #region migrate-from-mstest-data-row-after
    [VerifyTest]
    [Row(2, 10, 20)]
    [Row(3, 5, 15, DisplayName = "Three at five")]
    public void Totals(int qty, int price, int expected)
    {
        Pricing.Total(qty, price).Should().Be(expected);
    }
    #endregion

    #region migrate-from-mstest-dynamic-data-after
    public static IEnumerable<(string Code, int Expected)> Codes =>
    [
        ("SAVE10", 90),
        ("HALF", 50),
    ];

    [VerifyTest]
    [RowSource(nameof(Codes))]
    public void Discounts(string code, int expected)
    {
        Pricing.Discounted(100, code).Should().Be(expected);
    }
    #endregion

    #region migrate-from-mstest-category-after
    [VerifyTest]
    [Trait("TestCategory", "Fast")]
    public void Unknown_code_keeps_the_total()
    {
        Pricing.Discounted(100, "NONE").Should().Be(100);
    }
    #endregion
}

#region migrate-from-mstest-initialize-after
public partial class ReceiptTests
{
    private readonly Receipts _receipts;

    public ReceiptTests() => _receipts = new Receipts();

    [VerifyTest]
    public async Task Prints_the_total()
    {
        (await _receipts.PrintAsync(20, CancellationToken.None)).Should().Be("Total: 20");
    }
}
#endregion

#region migrate-from-mstest-async-initialize-after
public sealed partial class PriceListTests : IAsyncInitializer, IAsyncDisposable
{
    private PriceList _prices = null!;

    public async ValueTask InitializeAsync() => _prices = await PriceList.LoadAsync();

    public ValueTask DisposeAsync() => _prices.DisposeAsync();

    [VerifyTest]
    public void Pen_costs_two()
    {
        _prices["pen"].Should().Be(2);
    }
}
#endregion

#region migrate-from-mstest-class-initialize-after
public sealed class LoadedPrices : ITestFixture<LoadedPrices>
{
    private LoadedPrices(PriceList prices) => Prices = prices;

    public PriceList Prices { get; }

    public static async ValueTask<LoadedPrices> StartAsync(TestFixtureContext context) => new(await PriceList.LoadAsync());

    public ValueTask DisposeAsync() => Prices.DisposeAsync();
}

[Fixture<LoadedPrices>]
public partial class SharedPriceListTests
{
    [VerifyTest]
    public void Pen_costs_two(LoadedPrices loaded)
    {
        loaded.Prices["pen"].Should().Be(2);
    }

    [VerifyTest]
    public void Ink_costs_five(LoadedPrices loaded)
    {
        loaded.Prices["ink"].Should().Be(5);
    }
}
#endregion

public partial class SkippedTests
{
    #region migrate-from-mstest-ignore-after
    [VerifyTest]
    [Skip("Gift cards are not supported yet.")]
    public void Pays_with_a_gift_card()
    {
    }
    #endregion

    #region migrate-from-mstest-os-condition-after
    [VerifyTest]
    [SkipWhen<OnWindows>("Windows writes CRLF line endings.")]
    public void Writes_unix_line_endings()
    {
        Environment.NewLine.Should().Be("\n");
    }
    #endregion

    #region migrate-from-mstest-inconclusive-after
    [VerifyTest]
    public void Refunds_through_the_sandbox()
    {
        var url = Sandbox.Url;
        Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");

        url.Should().StartWith("https://");
    }
    #endregion
}

#region migrate-from-mstest-context-after
public partial class ReceiptOutputTests
{
    [VerifyTest]
    public async Task Prints_the_receipt(TestContext context)
    {
        var receipt = await new Receipts().PrintAsync(20, context.CancellationToken);

        context.Output.WriteLine($"{context.DisplayName}: {receipt}");
        receipt.Should().Be("Total: 20");
    }
}
#endregion
