using NUnit.Framework;
using NUnit.Framework.Legacy;
using Shop;
using VerificationGlue;
using VerificationGlue.Fluent;

namespace VerifyFailureReports.NUnit;

public class FailureTests
{
    #region failed-verify-in-nunit
    [Test]
    public void A_failed_check()
    {
        var order = new Order(Id: 7, Total: 40);

        order.Total.Should().Be(30);
    }

    [Test]
    public void A_failed_check_in_EnterMultipleScope()
    {
        var order = new Order(Id: 7, Total: 40);

        using (Assert.EnterMultipleScope())
        {
            ClassicAssert.AreEqual(8, order.Id);
            order.Total.Should().Be(30);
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
            order.Id.Should().Be(8);
            order.Total.Should().Be(35);
        }
    }
    #endregion
}
