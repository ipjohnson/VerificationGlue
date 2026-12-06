using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shop;
using VerificationGlue;
using VerificationGlue.Fluent;

namespace VerifyFailureReports.MSTest;

[TestClass]
public class FailureTests
{
    #region failed-verify-in-mstest
    [TestMethod]
    public void A_failed_check()
    {
        var order = new Order(Id: 7, Total: 40);

        order.Total.Should().Be(30);
    }

    [TestMethod]
    public void A_failed_check_in_Assert_Scope()
    {
        var order = new Order(Id: 7, Total: 40);

        using (Assert.Scope())
        {
            Assert.AreEqual(8, order.Id);
            order.Total.Should().Be(30);
            Assert.AreEqual(30, order.Total);
        }
    }
    #endregion

    #region check-in-mstest
    [TestMethod]
    public void Failed_checks_in_a_VerifyScope()
    {
        var order = new Order(Id: 7, Total: 40);

        using (VerifyScope.Begin())
        {
            order.Id.Should().Be(8);
            order.Total.Should().Be(35);
        }
    }
    #endregion
}
