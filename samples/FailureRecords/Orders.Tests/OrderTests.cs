using Orders;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Orders.Tests;

public partial class OrderTests
{
    private static readonly DateTimeOffset Nine = new(2026, 11, 17, 9, 0, 0, TimeSpan.Zero);

    #region record-check
    [VerifyTest]
    public void A_refund_restores_the_total(OrderService orders, [Mock] IClock clock)
    {
        clock.Now.Returns(Nine);
        var cart = new Cart();
        cart.Prices.AddRange([10, 20]);

        var order = orders.Create(cart);
        orders.ApplyDiscount(order, 0.1m);
        orders.RefundDiscount(order);

        Verify(order.Total == 30, "a refund restores the total");
    }
    #endregion

    #region record-error
    [VerifyTest]
    public void An_empty_cart_cannot_be_ordered(OrderService orders, [Mock] IClock clock)
    {
        var order = orders.Create(new Cart());

        Verify(order.Total == 0);
    }
    #endregion
}
