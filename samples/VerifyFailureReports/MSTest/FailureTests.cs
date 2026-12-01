using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shop;
using static VerificationGlue.VerifySyntax;

namespace VerifyFailureReports.MSTest;

[TestClass]
public class FailureTests
{
    #region failed-verify-in-mstest
    [TestMethod]
    public void A_failed_Verify()
    {
        var order = new Order(Id: 7, Total: 40);

        Verify(() => order.Total == 30);
    }

    [TestMethod]
    public void A_failed_Verify_in_Assert_Scope()
    {
        var order = new Order(Id: 7, Total: 40);

        using (Assert.Scope())
        {
            Assert.AreEqual(8, order.Id);
            Verify(() => order.Total == 30);
            Assert.AreEqual(30, order.Total);
        }
    }
    #endregion
}
