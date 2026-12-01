using Shop;
using Xunit;
using static VerificationGlue.VerifySyntax;

namespace VerifyFailureReports.Xunit;

public class FailureTests
{
    #region failed-verify-in-xunit
    [Fact]
    public void A_failed_Verify()
    {
        var order = new Order(Id: 7, Total: 40);

        Verify(() => order.Total == 30);
    }

    [Fact]
    public void A_failed_Verify_in_Assert_Multiple()
    {
        var order = new Order(Id: 7, Total: 40);

        Assert.Multiple(
            () => Assert.Equal(8, order.Id),
            () => Verify(() => order.Total == 30),
            () => Assert.Equal(30, order.Total));
    }
    #endregion
}
