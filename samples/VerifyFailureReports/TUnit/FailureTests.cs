using Shop;
using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace VerifyFailureReports.TUnit;

public class FailureTests
{
    #region failed-verify-in-tunit
    [Test]
    public void A_failed_Verify()
    {
        var order = new Order(Id: 7, Total: 40);

        Verify(() => order.Total == 30);
    }

    [Test]
    public async Task A_failed_Verify_in_Assert_Multiple()
    {
        var order = new Order(Id: 7, Total: 40);

        using (Assert.Multiple())
        {
            await Assert.That(order.Id).IsEqualTo(8);
            Verify(() => order.Total == 30);
            await Assert.That(order.Total).IsEqualTo(30);
        }
    }
    #endregion

    #region check-in-tunit
    [Test]
    public void Failed_checks_in_a_VerifyScope()
    {
        var order = new Order(Id: 7, Total: 40);

        using (VerifyScope.Begin())
        {
            Check(() => order.Id == 8);
            Check(() => order.Total == 30);
        }
    }
    #endregion
}
