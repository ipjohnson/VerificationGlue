using Checkout;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace MigrateFromTUnit;

public partial class PricingTests
{
    #region migrate-from-tunit-test-after
    [VerifyTest]
    public void Total_multiplies_quantity_and_price()
    {
        Pricing.Total(2, 10).Should().Be(20);
    }
    #endregion

    #region migrate-from-tunit-arguments-after
    [VerifyTest]
    [Row(2, 10, 20)]
    [Row(3, 5, 15, DisplayName = "Three at five")]
    public void Totals(int qty, int price, int expected)
    {
        Pricing.Total(qty, price).Should().Be(expected);
    }
    #endregion

    #region migrate-from-tunit-method-data-source-after
    public static IEnumerable<(string Code, int Expected)> Codes()
    {
        yield return ("SAVE10", 90);
        yield return ("HALF", 50);
    }

    [VerifyTest]
    [RowSource(nameof(Codes))]
    public void Discounts(string code, int expected)
    {
        Pricing.Discounted(100, code).Should().Be(expected);
    }
    #endregion

    #region migrate-from-tunit-matrix-after
    [VerifyTest]
    public void Unknown_codes_keep_the_total([Values(100, 250)] int total, [Values("NONE", "save10")] string code)
    {
        Pricing.Discounted(total, code).Should().Be(total);
    }
    #endregion

    #region migrate-from-tunit-category-after
    [VerifyTest]
    [Trait("Category", "Fast")]
    [Trait("Owner", "payments")]
    public void Unknown_code_keeps_the_total()
    {
        Pricing.Discounted(100, "NONE").Should().Be(100);
    }
    #endregion
}

#region migrate-from-tunit-class-data-source-after
public sealed class LoadedPrices : ITestFixture<LoadedPrices>
{
    private LoadedPrices(PriceList prices) => Prices = prices;

    public PriceList Prices { get; }

    public static async ValueTask<LoadedPrices> StartAsync(TestFixtureContext context) => new(await PriceList.LoadAsync());

    public ValueTask DisposeAsync() => Prices.DisposeAsync();
}

[Fixture<LoadedPrices>]
public partial class SharedPriceListTests(LoadedPrices loaded)
{
    [VerifyTest]
    public void Pen_costs_two()
    {
        loaded.Prices["pen"].Should().Be(2);
    }

    [VerifyTest]
    public void Ink_costs_five()
    {
        loaded.Prices["ink"].Should().Be(5);
    }
}
#endregion

#region migrate-from-tunit-before-test-after
public partial class ReceiptTests
{
    private readonly Receipts _receipts;

    public ReceiptTests() => _receipts = new Receipts();

    [VerifyTest]
    public async Task Prints_the_total(CancellationToken cancellationToken)
    {
        (await _receipts.PrintAsync(20, cancellationToken)).Should().Be("Total: 20");
    }
}
#endregion

#region migrate-from-tunit-async-hooks-after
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

#region migrate-from-tunit-class-hooks-after
[Fixture<LoadedPrices>]
public partial class ClassPriceListTests
{
    [VerifyTest]
    public void Pen_costs_two(LoadedPrices loaded)
    {
        loaded.Prices["pen"].Should().Be(2);
    }
}
#endregion

public partial class SkippedTests
{
    #region migrate-from-tunit-skip-after
    [VerifyTest]
    [Skip("Gift cards are not supported yet.")]
    public void Pays_with_a_gift_card()
    {
    }
    #endregion

    #region migrate-from-tunit-exclude-on-after
    [VerifyTest]
    [SkipWhen<OnWindows>]
    public void Writes_unix_line_endings()
    {
        Environment.NewLine.Should().Be("\n");
    }
    #endregion

    #region migrate-from-tunit-skip-unless-after
    [VerifyTest]
    public void Refunds_through_the_sandbox()
    {
        var url = Sandbox.Url;
        Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");

        url.Should().StartWith("https://");
    }
    #endregion
}

#region migrate-from-tunit-depends-on-after
[ScheduleGroup("print")]
public partial class PrintReceiptTests
{
    public static string? Receipt { get; private set; }

    [VerifyTest]
    public async Task Prints_the_receipt(CancellationToken cancellationToken)
    {
        Receipt = await new Receipts().PrintAsync(20, cancellationToken);
        Receipt.Should().StartWith("Total");
    }
}

[ScheduleGroup("read")]
[RunAfter("print")]
public partial class ReadReceiptTests
{
    [VerifyTest]
    public void Reads_the_printed_receipt()
    {
        PrintReceiptTests.Receipt.Should().Be("Total: 20");
    }
}
#endregion
