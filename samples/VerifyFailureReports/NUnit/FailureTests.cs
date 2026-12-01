using NUnit.Framework;
using NUnit.Framework.Legacy;
using Shop;
using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace VerifyFailureReports.NUnit;

public class FailureTests
{
    #region failed-verify-in-nunit
    [Test]
    public void A_failed_Verify()
    {
        var order = new Order(Id: 7, Total: 40);

        Verify(() => order.Total == 30);
    }

    [Test]
    public void A_failed_Verify_in_EnterMultipleScope()
    {
        var order = new Order(Id: 7, Total: 40);

        using (Assert.EnterMultipleScope())
        {
            ClassicAssert.AreEqual(8, order.Id);
            Verify(() => order.Total == 30);
            ClassicAssert.AreEqual(30, order.Total);
        }
    }
    #endregion

    #region check-in-nunit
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
