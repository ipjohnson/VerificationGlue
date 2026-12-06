using MutationShop;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsMutation;

public partial class PricingTests
{
    [VerifyTest]
    [Row(2, 10, 20)]
    [Row(3, 5, 15)]
    public void Totals(int quantity, int price, int expected) => Pricing.Total(quantity, price).Should().Be(expected);

    [VerifyTest]
    [Row("SAVE10", 90)]
    [Row("HALF", 50)]
    [Row("NONE", 100)]
    public void Discounts(string code, int expected) => Pricing.Discounted(100, code).Should().Be(expected);
}
