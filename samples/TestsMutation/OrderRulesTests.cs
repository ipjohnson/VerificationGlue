using MutationShop;
using VerificationGlue;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsMutation;

public partial class OrderRulesTests
{
    // The values in the message come from the tier 3 copy of OrderRules.Valid. Stryker compiles each
    // mutated MutationShop with the generators, so this fails when that compilation loses the copy.
    #region mutation-tier3-test
    [VerifyTest]
    public void A_failed_rule_reports_the_values()
    {
        var failure = Throws<VerifyException>(() => OrderRules.Valid(new Order(Quantity: 0, Price: 5, default)));

        Verify(failure.Message.Contains("order.Total → 0"));
        Verify(failure.Message.Contains("order.Price → 5"));
    }
    #endregion
}
