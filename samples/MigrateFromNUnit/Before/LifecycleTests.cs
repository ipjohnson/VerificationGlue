using Checkout;
using NUnit.Framework;

namespace MigrateFromNUnit;

#region migrate-from-nunit-setup-before
public class ReceiptTests
{
    private Receipts _receipts = null!;

    [SetUp]
    public void CreateReceipts() => _receipts = new Receipts();

    [Test]
    public async Task Prints_the_total()
    {
        var receipt = await _receipts.PrintAsync(20, TestContext.CurrentContext.CancellationToken);

        TestContext.Out.WriteLine(receipt);
        Assert.That(receipt, Is.EqualTo("Total: 20"));
    }
}
#endregion

#region migrate-from-nunit-async-setup-before
public class PriceListTests
{
    private PriceList _prices = null!;

    [SetUp]
    public async Task LoadPrices() => _prices = await PriceList.LoadAsync();

    [TearDown]
    public async Task ReleasePrices() => await _prices.DisposeAsync();

    [Test]
    public void Pen_costs_two()
    {
        Assert.That(_prices["pen"], Is.EqualTo(2));
    }
}
#endregion

#region migrate-from-nunit-one-time-setup-before
public class CatalogTests
{
    private PriceList _prices = null!;

    [OneTimeSetUp]
    public async Task LoadPrices() => _prices = await PriceList.LoadAsync();

    [OneTimeTearDown]
    public async Task ReleasePrices() => await _prices.DisposeAsync();

    [Test]
    public void Pen_costs_two()
    {
        Assert.That(_prices["pen"], Is.EqualTo(2));
    }

    [Test]
    public void Ink_costs_five()
    {
        Assert.That(_prices["ink"], Is.EqualTo(5));
    }
}
#endregion
