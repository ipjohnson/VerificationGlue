using Checkout;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#region migrate-from-mstest-schedule-before
[assembly: DoNotParallelize]
#endregion

namespace MigrateFromMSTest;

[TestClass]
public class PricingTests
{
    #region migrate-from-mstest-test-before
    [TestMethod]
    public void Total_multiplies_quantity_and_price()
    {
        Assert.AreEqual(20, Pricing.Total(2, 10));
    }
    #endregion

    #region migrate-from-mstest-data-row-before
    [TestMethod]
    [DataRow(2, 10, 20)]
    [DataRow(3, 5, 15, DisplayName = "Three at five")]
    public void Totals(int qty, int price, int expected)
    {
        Assert.AreEqual(expected, Pricing.Total(qty, price));
    }
    #endregion

    #region migrate-from-mstest-dynamic-data-before
    public static IEnumerable<object[]> Codes =>
    [
        ["SAVE10", 90],
        ["HALF", 50],
    ];

    [TestMethod]
    [DynamicData(nameof(Codes))]
    public void Discounts(string code, int expected)
    {
        Assert.AreEqual(expected, Pricing.Discounted(100, code));
    }
    #endregion

    #region migrate-from-mstest-category-before
    [TestMethod]
    [TestCategory("Fast")]
    public void Unknown_code_keeps_the_total()
    {
        Assert.AreEqual(100, Pricing.Discounted(100, "NONE"));
    }
    #endregion
}

#region migrate-from-mstest-initialize-before
[TestClass]
public class ReceiptTests
{
    private Receipts _receipts = null!;

    [TestInitialize]
    public void CreateReceipts() => _receipts = new Receipts();

    [TestMethod]
    public async Task Prints_the_total()
    {
        Assert.AreEqual("Total: 20", await _receipts.PrintAsync(20, CancellationToken.None));
    }
}
#endregion

#region migrate-from-mstest-async-initialize-before
[TestClass]
public class PriceListTests
{
    private PriceList _prices = null!;

    [TestInitialize]
    public async Task LoadPrices() => _prices = await PriceList.LoadAsync();

    [TestCleanup]
    public async Task ReleasePrices() => await _prices.DisposeAsync();

    [TestMethod]
    public void Pen_costs_two()
    {
        Assert.AreEqual(2, _prices["pen"]);
    }
}
#endregion

#region migrate-from-mstest-class-initialize-before
[TestClass]
public class SharedPriceListTests
{
    private static PriceList s_prices = null!;

    [ClassInitialize]
    public static async Task LoadPrices(TestContext context) => s_prices = await PriceList.LoadAsync();

    [ClassCleanup]
    public static async Task ReleasePrices() => await s_prices.DisposeAsync();

    [TestMethod]
    public void Pen_costs_two()
    {
        Assert.AreEqual(2, s_prices["pen"]);
    }

    [TestMethod]
    public void Ink_costs_five()
    {
        Assert.AreEqual(5, s_prices["ink"]);
    }
}
#endregion

#region migrate-from-mstest-assembly-initialize-before
[TestClass]
public class TaxSetup
{
    [AssemblyInitialize]
    public static void SetTheTaxRate(TestContext context) => TaxRate.Percent = 20;

    [AssemblyCleanup]
    public static void ResetTheTaxRate() => TaxRate.Percent = 0;
}

[TestClass]
public class TaxTests
{
    [TestMethod]
    public void Adds_the_tax_rate()
    {
        Assert.AreEqual(120, TaxRate.WithTax(100));
    }
}
#endregion

[TestClass]
public class SkippedTests
{
    #region migrate-from-mstest-ignore-before
    [TestMethod]
    [Ignore("Gift cards are not supported yet.")]
    public void Pays_with_a_gift_card()
    {
    }
    #endregion

    #region migrate-from-mstest-os-condition-before
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows, IgnoreMessage = "Windows writes CRLF line endings.")]
    public void Writes_unix_line_endings()
    {
        Assert.AreEqual("\n", Environment.NewLine);
    }
    #endregion

    #region migrate-from-mstest-inconclusive-before
    [TestMethod]
    public void Refunds_through_the_sandbox()
    {
        var url = Sandbox.Url;
        if (url is null)
        {
            Assert.Inconclusive("Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
        }

        Assert.StartsWith("https://", url);
    }
    #endregion
}

#region migrate-from-mstest-context-before
[TestClass]
public class ReceiptOutputTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task Prints_the_receipt()
    {
        var receipt = await new Receipts().PrintAsync(20, TestContext.CancellationToken);

        TestContext.WriteLine($"{TestContext.TestName}: {receipt}");
        Assert.AreEqual("Total: 20", receipt);
    }
}
#endregion
