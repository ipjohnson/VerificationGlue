using MutationShop;
using VerificationGlue;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsMutation;

public partial class OrderRulesTests
{
    #region mutation-rule-test
    [VerifyTest]
    public void A_failed_rule_reports_the_values()
    {
        var failure = Throws<VerifyException>(() => OrderRules.Valid(new Order(Quantity: 0, Price: 5, default)));

        failure.Message.Should().Contain("actual    order.Total = 0");
        failure.Message.Should().Contain("expected  greater than or equal to 5");
    }
    #endregion
}
