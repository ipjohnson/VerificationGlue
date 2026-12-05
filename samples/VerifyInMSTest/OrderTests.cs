using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shop;
using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace VerifyInMSTest;

[TestClass]
public class OrderTests
{
    #region verify-in-mstest
    [TestMethod]
    public async Task Checkout_reports_an_empty_cart()
    {
        var order = new Order(Id: 7, Total: 40);
        order.Total.Should().Be(40);
        order.Id.Should().BeGreaterThan(0, $"order {order.Id} has no id");

        var error = Throws<InvalidOperationException>(() => new Cart().Checkout());
        error.Message.Should().Be("The cart is empty.");

        var exact = ThrowsExactly<InvalidOperationException>(() => new Cart().Checkout());
        exact.Message.Should().Be("The cart is empty.");

        var timeout = await ThrowsAsync<TimeoutException>(() => new Client().GetAsync("/orders/7"));
        timeout.Message.Should().Contain("/orders/7");
    }
    #endregion

    #region failure-in-mstest
    [TestMethod]
    public void A_failure_names_the_text_file_and_line()
    {
        var order = new Order(Id: 7, Total: 40);

        var failure = Throws<VerifyException>(() => order.Total.Should().Be(30));

        failure.Message.Should().Be("""
            check     order.Total.Should().Be(30)
            at        OrderTests.cs:37
            actual    order.Total = 40
            expected  30
            detail    10 more than expected
            """);
    }
    #endregion
}
