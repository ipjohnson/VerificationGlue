using MutationShop;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsMutation;

public partial class PricingTests
{
    [VerifyTest]
    [Row(2, 10, 20)]
    [Row(3, 5, 15)]
    public void Totals(int quantity, int price, int expected) => Verify(Pricing.Total(quantity, price) == expected);

    [VerifyTest]
    [Row("SAVE10", 90)]
    [Row("HALF", 50)]
    [Row("NONE", 100)]
    public void Discounts(string code, int expected) => Verify(Pricing.Discounted(100, code) == expected);
}
