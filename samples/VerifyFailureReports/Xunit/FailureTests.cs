using Shop;
using VerificationGlue;
using Xunit;
using VerificationGlue.Fluent;

namespace VerifyFailureReports.Xunit;

public class FailureTests
{
    #region failed-verify-in-xunit
    [Fact]
    public void A_failed_check()
    {
        var order = new Order(Id: 7, Total: 40);

        order.Total.Should().Be(30);
    }

    [Fact]
    public void A_failed_check_in_Assert_Multiple()
    {
        var order = new Order(Id: 7, Total: 40);

        Assert.Multiple(
            () => Assert.Equal(8, order.Id),
            () => order.Total.Should().Be(30),
            () => Assert.Equal(30, order.Total));
    }
    #endregion

    #region check-in-xunit
    [Fact]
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
