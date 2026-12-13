using Checkout;
using TUnit.Core.Enums;

namespace MigrateFromTUnit;

public class PricingTests
{
    #region migrate-from-tunit-test-before
    [Test]
    public async Task Total_multiplies_quantity_and_price()
    {
        await Assert.That(Pricing.Total(2, 10)).IsEqualTo(20);
    }
    #endregion

    #region migrate-from-tunit-arguments-before
    [Test]
    [Arguments(2, 10, 20)]
    [Arguments(3, 5, 15, DisplayName = "Three at five")]
    public async Task Totals(int qty, int price, int expected)
    {
        await Assert.That(Pricing.Total(qty, price)).IsEqualTo(expected);
    }
    #endregion

    #region migrate-from-tunit-method-data-source-before
    public static IEnumerable<(string Code, int Expected)> Codes()
    {
        yield return ("SAVE10", 90);
        yield return ("HALF", 50);
    }

    [Test]
    [MethodDataSource(nameof(Codes))]
    public async Task Discounts(string code, int expected)
    {
        await Assert.That(Pricing.Discounted(100, code)).IsEqualTo(expected);
    }
    #endregion

    #region migrate-from-tunit-matrix-before
    [Test]
    [MatrixDataSource]
    public async Task Unknown_codes_keep_the_total([Matrix(100, 250)] int total, [Matrix("NONE", "save10")] string code)
    {
        await Assert.That(Pricing.Discounted(total, code)).IsEqualTo(total);
    }
    #endregion

    #region migrate-from-tunit-category-before
    [Test]
    [Category("Fast")]
    [Property("Owner", "payments")]
    public async Task Unknown_code_keeps_the_total()
    {
        await Assert.That(Pricing.Discounted(100, "NONE")).IsEqualTo(100);
    }
    #endregion
}

#region migrate-from-tunit-class-data-source-before
public sealed class LoadedPrices : TUnit.Core.Interfaces.IAsyncInitializer, IAsyncDisposable
{
    public PriceList Prices { get; private set; } = null!;

    public async Task InitializeAsync() => Prices = await PriceList.LoadAsync();

    public ValueTask DisposeAsync() => Prices.DisposeAsync();
}

[ClassDataSource<LoadedPrices>(Shared = SharedType.PerClass)]
public class SharedPriceListTests(LoadedPrices loaded)
{
    [Test]
    public async Task Pen_costs_two()
    {
        await Assert.That(loaded.Prices["pen"]).IsEqualTo(2);
    }

    [Test]
    public async Task Ink_costs_five()
    {
        await Assert.That(loaded.Prices["ink"]).IsEqualTo(5);
    }
}
#endregion

#region migrate-from-tunit-before-test-before
public class ReceiptTests
{
    private Receipts _receipts = null!;

    [Before(Test)]
    public void CreateReceipts() => _receipts = new Receipts();

    [Test]
    public async Task Prints_the_total(CancellationToken cancellationToken)
    {
        await Assert.That(await _receipts.PrintAsync(20, cancellationToken)).IsEqualTo("Total: 20");
    }
}
#endregion

#region migrate-from-tunit-async-hooks-before
public class PriceListTests
{
    private PriceList _prices = null!;

    [Before(Test)]
    public async Task LoadPrices() => _prices = await PriceList.LoadAsync();

    [After(Test)]
    public async Task ReleasePrices() => await _prices.DisposeAsync();

    [Test]
    public async Task Pen_costs_two()
    {
        await Assert.That(_prices["pen"]).IsEqualTo(2);
    }
}
#endregion

#region migrate-from-tunit-class-hooks-before
public class ClassPriceListTests
{
    private static PriceList s_prices = null!;

    [Before(Class)]
    public static async Task LoadPrices() => s_prices = await PriceList.LoadAsync();

    [After(Class)]
    public static async Task ReleasePrices() => await s_prices.DisposeAsync();

    [Test]
    public async Task Pen_costs_two()
    {
        await Assert.That(s_prices["pen"]).IsEqualTo(2);
    }
}
#endregion

#region migrate-from-tunit-assembly-hooks-before
public static class TaxSetup
{
    [Before(Assembly)]
    public static void SetTheTaxRate() => TaxRate.Percent = 20;

    [After(Assembly)]
    public static void ResetTheTaxRate() => TaxRate.Percent = 0;
}

public class TaxTests
{
    [Test]
    public async Task Adds_the_tax_rate()
    {
        await Assert.That(TaxRate.WithTax(100)).IsEqualTo(120);
    }
}
#endregion

public class SkippedTests
{
    #region migrate-from-tunit-skip-before
    [Test]
    [Skip("Gift cards are not supported yet.")]
    public void Pays_with_a_gift_card()
    {
    }
    #endregion

    #region migrate-from-tunit-exclude-on-before
    [Test]
    [ExcludeOn(OS.Windows)]
    public async Task Writes_unix_line_endings()
    {
        await Assert.That(Environment.NewLine).IsEqualTo("\n");
    }
    #endregion

    #region migrate-from-tunit-skip-unless-before
    [Test]
    public async Task Refunds_through_the_sandbox()
    {
        var url = Sandbox.Url;
        Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");

        await Assert.That(url).StartsWith("https://");
    }
    #endregion
}

#region migrate-from-tunit-depends-on-before
public class PrintedReceiptTests
{
    private static string? s_receipt;

    [Test]
    public async Task Prints_the_receipt()
    {
        s_receipt = await new Receipts().PrintAsync(20, CancellationToken.None);
        await Assert.That(s_receipt).StartsWith("Total");
    }

    [Test]
    [DependsOn(nameof(Prints_the_receipt))]
    public async Task Reads_the_printed_receipt()
    {
        await Assert.That(s_receipt).IsEqualTo("Total: 20");
    }
}
#endregion
