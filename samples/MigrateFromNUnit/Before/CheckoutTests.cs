using Checkout;
using NUnit.Framework;

namespace MigrateFromNUnit;

#region migrate-from-nunit-test-before
[TestFixture]
public class TotalTests
{
    [Test]
    public void Total_multiplies_quantity_and_price()
    {
        Assert.That(Pricing.Total(2, 10), Is.EqualTo(20));
    }
}
#endregion

public class PricingTests
{
    #region migrate-from-nunit-test-case-before
    [TestCase("SAVE10", 90)]
    [TestCase("HALF", 50)]
    public void Discounts(string code, int expected)
    {
        Assert.That(Pricing.Discounted(100, code), Is.EqualTo(expected));
    }
    #endregion

    #region migrate-from-nunit-test-case-properties-before
    [TestCase(2, 10, TestName = "A small order")]
    [TestCase(0, 10, Ignore = "Zero quantity is not decided yet.")]
    [TestCase(500, 10, Category = "Bulk")]
    public void Charges(int qty, int price)
    {
        Assert.That(Pricing.Total(qty, price), Is.GreaterThan(0));
    }
    #endregion

    #region migrate-from-nunit-expected-result-before
    [TestCase(2, 10, ExpectedResult = 20)]
    [TestCase(3, 5, ExpectedResult = 15)]
    public int Totals(int qty, int price) => Pricing.Total(qty, price);
    #endregion

    #region migrate-from-nunit-test-case-source-before
    private static readonly object[] Orders =
    [
        new object[] { 2, 10, 20 },
        new object[] { 3, 5, 15 },
    ];

    [TestCaseSource(nameof(Orders))]
    public void Order_totals(int qty, int price, int expected)
    {
        Assert.That(Pricing.Total(qty, price), Is.EqualTo(expected));
    }
    #endregion

    #region migrate-from-nunit-values-before
    [Test]
    public void Discounts_lower_the_total([Values(10, 100)] int total, [Values("SAVE10", "HALF")] string code)
    {
        Assert.That(Pricing.Discounted(total, code), Is.LessThan(total));
    }
    #endregion

    #region migrate-from-nunit-category-before
    [Test]
    [Category("Fast")]
    public void Unknown_code_keeps_the_total()
    {
        Assert.That(Pricing.Discounted(100, "NONE"), Is.EqualTo(100));
    }
    #endregion
}

public class PaymentTests
{
    #region migrate-from-nunit-ignore-before
    [Test]
    [Ignore("Store credit is not supported yet.")]
    public void Pays_with_store_credit()
    {
    }
    #endregion

    #region migrate-from-nunit-assert-ignore-before
    [Test]
    public void Pays_with_a_gift_card()
    {
        Assert.Ignore("Gift cards are not supported yet.");
    }
    #endregion

    #region migrate-from-nunit-assume-before
    [Test]
    public void Refunds_through_the_sandbox()
    {
        var url = Sandbox.Url;
        Assume.That(url, Is.Not.Null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
        Assert.That(url, Does.StartWith("https://"));
    }
    #endregion
}
