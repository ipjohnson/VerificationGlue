using Checkout;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace MigrateFromNUnit;

#region migrate-from-nunit-test-after
public partial class TotalTests
{
    [VerifyTest]
    public void Total_multiplies_quantity_and_price()
    {
        Pricing.Total(2, 10).Should().Be(20);
    }
}
#endregion

public partial class PricingTests
{
    #region migrate-from-nunit-test-case-after
    [VerifyTest]
    [Row("SAVE10", 90)]
    [Row("HALF", 50)]
    public void Discounts(string code, int expected)
    {
        Pricing.Discounted(100, code).Should().Be(expected);
    }
    #endregion

    #region migrate-from-nunit-test-case-properties-after
    [VerifyTest]
    [Row(2, 10, DisplayName = "A small order")]
    [Row(0, 10, Skip = "Zero quantity is not decided yet.")]
    [Row(500, 10, Traits = new[] { "Category=Bulk" })]
    public void Charges(int qty, int price)
    {
        Pricing.Total(qty, price).Should().BeGreaterThan(0);
    }
    #endregion

    #region migrate-from-nunit-expected-result-after
    [VerifyTest]
    [Row(2, 10, 20)]
    [Row(3, 5, 15)]
    public void Totals(int qty, int price, int expected) => Pricing.Total(qty, price).Should().Be(expected);
    #endregion

    #region migrate-from-nunit-test-case-source-after
    public static IEnumerable<(int Qty, int Price, int Expected)> Orders =>
    [
        (2, 10, 20),
        (3, 5, 15),
    ];

    [VerifyTest]
    [RowSource(nameof(Orders))]
    public void Order_totals(int qty, int price, int expected)
    {
        Pricing.Total(qty, price).Should().Be(expected);
    }
    #endregion

    #region migrate-from-nunit-values-after
    [VerifyTest]
    public void Discounts_lower_the_total([Values(10, 100)] int total, [Values("SAVE10", "HALF")] string code)
    {
        Pricing.Discounted(total, code).Should().BeLessThan(total);
    }
    #endregion

    #region migrate-from-nunit-category-after
    [VerifyTest]
    [Trait("Category", "Fast")]
    public void Unknown_code_keeps_the_total()
    {
        Pricing.Discounted(100, "NONE").Should().Be(100);
    }
    #endregion
}

public partial class PaymentTests
{
    #region migrate-from-nunit-ignore-after
    [VerifyTest]
    [Skip("Store credit is not supported yet.")]
    public void Pays_with_store_credit()
    {
    }
    #endregion

    #region migrate-from-nunit-assert-ignore-after
    [VerifyTest]
    public void Pays_with_a_gift_card()
    {
        Skip.Test("Gift cards are not supported yet.");
    }
    #endregion

    #region migrate-from-nunit-assume-after
    [VerifyTest]
    public void Refunds_through_the_sandbox()
    {
        var url = Sandbox.Url;
        Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
        url.Should().StartWith("https://");
    }
    #endregion
}
