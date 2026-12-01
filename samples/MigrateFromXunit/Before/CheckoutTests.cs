using Checkout;
using Xunit;

namespace MigrateFromXunit;

public class PricingTests
{
    #region migrate-from-xunit-fact-before
    [Fact]
    public void Total_multiplies_quantity_and_price()
    {
        Assert.Equal(20, Pricing.Total(2, 10));
    }
    #endregion

    #region migrate-from-xunit-inline-data-before
    [Theory]
    [InlineData(2, 10, 20)]
    [InlineData(3, 5, 15)]
    public void Totals(int qty, int price, int expected)
    {
        Assert.Equal(expected, Pricing.Total(qty, price));
    }
    #endregion

    #region migrate-from-xunit-member-data-before
    public static TheoryData<string, int> Codes => new()
    {
        { "SAVE10", 90 },
        { "HALF", 50 },
    };

    [Theory]
    [MemberData(nameof(Codes))]
    public void Discounts(string code, int expected)
    {
        Assert.Equal(expected, Pricing.Discounted(100, code));
    }
    #endregion

    #region migrate-from-xunit-trait-before
    [Fact]
    [Trait("Speed", "Fast")]
    public void Unknown_code_keeps_the_total()
    {
        Assert.Equal(100, Pricing.Discounted(100, "NONE"));
    }
    #endregion
}

public class EnvironmentTests
{
    #region migrate-from-xunit-skip-unless-before
    [Fact]
    public void Refunds_through_the_sandbox()
    {
        var url = Sandbox.Url;
        Assert.SkipUnless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
        Assert.StartsWith("https://", url);
    }
    #endregion

    #region migrate-from-xunit-skip-when-before
    [Fact]
    public void Writes_unix_line_endings()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows writes CRLF line endings.");
        Assert.Equal("\n", Environment.NewLine);
    }
    #endregion

    #region migrate-from-xunit-skip-before
    [Fact]
    public void Pays_with_a_gift_card()
    {
        Assert.Skip("Gift cards are not supported yet.");
    }
    #endregion
}

#region migrate-from-xunit-fact-skip-before
public class SkippedFactTests
{
    public static bool HasSandbox => Sandbox.Url is not null;

    [Fact(Skip = "Store credit is not supported yet.")]
    public void Pays_with_store_credit()
    {
    }

    [Fact(Skip = "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.", SkipUnless = nameof(HasSandbox))]
    public void Charges_through_the_sandbox()
    {
        Assert.StartsWith("https://", Sandbox.Url);
    }

    [Fact(Skip = "Windows writes CRLF line endings.", SkipType = typeof(Platforms), SkipWhen = nameof(Platforms.IsWindows))]
    public void Writes_unix_line_endings_to_the_receipt()
    {
        Assert.Equal("\n", Environment.NewLine);
    }
}

public static class Platforms
{
    public static bool IsWindows => OperatingSystem.IsWindows();
}
#endregion

#region migrate-from-xunit-context-before
public class ReceiptTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Prints_the_total()
    {
        var receipt = await new Receipts().PrintAsync(20, TestContext.Current.CancellationToken);

        output.WriteLine(receipt);
        Assert.Equal("Total: 20", receipt);
    }
}
#endregion

#region migrate-from-xunit-async-lifetime-before
public class PriceListTests : IAsyncLifetime
{
    private PriceList _prices = null!;

    public async ValueTask InitializeAsync() => _prices = await PriceList.LoadAsync();

    public ValueTask DisposeAsync() => _prices.DisposeAsync();

    [Fact]
    public void Pen_costs_two()
    {
        Assert.Equal(2, _prices["pen"]);
    }
}
#endregion

#region migrate-from-xunit-collection-before
[Collection("stock")]
public class TakeTests
{
    [Fact]
    public async Task Taking_two_leaves_eight()
    {
        Stock.Reset(10);
        Assert.Equal(8, await Stock.TakeAsync(2));
    }
}

[Collection("stock")]
public class RestockTests
{
    [Fact]
    public async Task Taking_five_leaves_five()
    {
        Stock.Reset(10);
        Assert.Equal(5, await Stock.TakeAsync(5));
    }
}
#endregion

#region migrate-from-xunit-disable-parallelization-before
[CollectionDefinition("tax-rate", DisableParallelization = true)]
public class TaxRateCollection;

[Collection("tax-rate")]
public class TaxTests
{
    [Fact]
    public void Adds_the_tax_rate()
    {
        TaxRate.Percent = 20;
        try
        {
            Assert.Equal(120, TaxRate.WithTax(100));
        }
        finally
        {
            TaxRate.Percent = 0;
        }
    }
}
#endregion

#region migrate-from-xunit-context-current-before
public static class ReceiptLog
{
    public static void Write(string line) => TestContext.Current.TestOutputHelper?.WriteLine(line);
}

public class ReceiptLogTests
{
    [Fact]
    public async Task Logs_the_receipt()
    {
        var receipt = await new Receipts().PrintAsync(20, TestContext.Current.CancellationToken);

        ReceiptLog.Write(receipt);
        Assert.NotNull(TestContext.Current.Test);
    }
}
#endregion
