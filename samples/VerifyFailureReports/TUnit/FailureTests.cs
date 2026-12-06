using Shop;
using VerificationGlue;
using VerificationGlue.Fluent;

namespace VerifyFailureReports.TUnit;

public class FailureTests
{
    #region failed-verify-in-tunit
    [Test]
    public void A_failed_check()
    {
        var order = new Order(Id: 7, Total: 40);

        order.Total.Should().Be(30);
    }

    [Test]
    public async Task A_failed_check_in_Assert_Multiple()
    {
        var order = new Order(Id: 7, Total: 40);

        using (Assert.Multiple())
        {
            await Assert.That(order.Id).IsEqualTo(8);
            order.Total.Should().Be(30);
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
            order.Id.Should().Be(8);
            order.Total.Should().Be(35);
        }
    }
    #endregion
}
