using Checkout;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace MigrateFromXunit;

public partial class PricingTests
{
    #region migrate-from-xunit-fact-after
    [VerifyTest]
    public void Total_multiplies_quantity_and_price()
    {
        Verify(Pricing.Total(2, 10) == 20);
    }
    #endregion

    #region migrate-from-xunit-inline-data-after
    [VerifyTest]
    [Row(2, 10, 20)]
    [Row(3, 5, 15)]
    public void Totals(int qty, int price, int expected)
    {
        Verify(Pricing.Total(qty, price) == expected);
    }
    #endregion

    #region migrate-from-xunit-member-data-after
    public static IEnumerable<(string Code, int Expected)> Codes =>
    [
        ("SAVE10", 90),
        ("HALF", 50),
    ];

    [VerifyTest]
    [RowSource(nameof(Codes))]
    public void Discounts(string code, int expected)
    {
        Verify(Pricing.Discounted(100, code) == expected);
    }
    #endregion

    #region migrate-from-xunit-trait-after
    [VerifyTest]
    [Trait("Speed", "Fast")]
    public void Unknown_code_keeps_the_total()
    {
        Verify(Pricing.Discounted(100, "NONE") == 100);
    }
    #endregion
}

public partial class EnvironmentTests
{
    #region migrate-from-xunit-skip-unless-after
    [VerifyTest]
    public void Refunds_through_the_sandbox()
    {
        var url = Sandbox.Url;
        Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
        Verify(url.StartsWith("https://", StringComparison.Ordinal));
    }
    #endregion

    #region migrate-from-xunit-skip-when-after
    [VerifyTest]
    public void Writes_unix_line_endings()
    {
        Skip.When(OperatingSystem.IsWindows(), "Windows writes CRLF line endings.");
        Verify(Environment.NewLine == "\n");
    }
    #endregion

    #region migrate-from-xunit-skip-after
    [VerifyTest]
    public void Pays_with_a_gift_card()
    {
        Skip.Test("Gift cards are not supported yet.");
    }
    #endregion
}

#region migrate-from-xunit-fact-skip-after
public partial class SkippedFactTests
{
    [VerifyTest]
    [Skip("Store credit is not supported yet.")]
    public void Pays_with_store_credit()
    {
    }

    [VerifyTest]
    [SkipWhen<Not<HasSandbox>>("Set PAYMENTS_SANDBOX_URL to run the sandbox tests.")]
    public void Charges_through_the_sandbox()
    {
        Verify(Sandbox.Url!.StartsWith("https://", StringComparison.Ordinal));
    }

    [VerifyTest]
    [SkipWhen<OnWindows>("Windows writes CRLF line endings.")]
    public void Writes_unix_line_endings_to_the_receipt()
    {
        Verify(Environment.NewLine == "\n");
    }
}

public sealed class HasSandbox
{
    public static bool Skip => Sandbox.Url is not null;
}
#endregion

#region migrate-from-xunit-context-after
public partial class ReceiptTests
{
    [VerifyTest]
    public async Task Prints_the_total(ITestOutput output, CancellationToken cancellationToken)
    {
        var receipt = await new Receipts().PrintAsync(20, cancellationToken);

        output.WriteLine(receipt);
        Verify(receipt == "Total: 20");
    }
}
#endregion

#region migrate-from-xunit-async-lifetime-after
public sealed partial class PriceListTests : IAsyncInitializer, IAsyncDisposable
{
    private PriceList _prices = null!;

    public async ValueTask InitializeAsync() => _prices = await PriceList.LoadAsync();

    public ValueTask DisposeAsync() => _prices.DisposeAsync();

    [VerifyTest]
    public void Pen_costs_two()
    {
        Verify(_prices["pen"] == 2);
    }
}
#endregion

#region migrate-from-xunit-collection-after
[Resource("stock")]
public partial class TakeTests
{
    [VerifyTest]
    public async Task Taking_two_leaves_eight()
    {
        Stock.Reset(10);
        Verify(await Stock.TakeAsync(2) == 8);
    }
}

[Resource("stock")]
public partial class RestockTests
{
    [VerifyTest]
    public async Task Taking_five_leaves_five()
    {
        Stock.Reset(10);
        Verify(await Stock.TakeAsync(5) == 5);
    }
}
#endregion

#region migrate-from-xunit-disable-parallelization-after
[ScheduleGroup("tax-rate", MaxParallel = 1, Exclusive = true)]
public partial class TaxTests
{
    [VerifyTest]
    public void Adds_the_tax_rate()
    {
        TaxRate.Percent = 20;
        try
        {
            Verify(TaxRate.WithTax(100) == 120);
        }
        finally
        {
            TaxRate.Percent = 0;
        }
    }
}
#endregion

#region migrate-from-xunit-context-current
/// <summary>Writes to the output of the test whose code is running, and does nothing outside a test.</summary>
public static class ReceiptLog
{
    public static void Write(string line) => TestContext.Current?.Output.WriteLine(line);
}

public partial class ReceiptLogTests
{
    [VerifyTest]
    public async Task Logs_the_receipt(CancellationToken cancellationToken)
    {
        var receipt = await new Receipts().PrintAsync(20, cancellationToken);

        ReceiptLog.Write(receipt);
        Verify(TestContext.Current is not null);
    }
}
#endregion
