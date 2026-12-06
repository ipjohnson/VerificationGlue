using Orders;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace Orders.Tests;

public class OrderHistoryTests
{
    #region record-track
    [VerifyTest]
    public void A_refund_restores_the_discounted_total(OrderService orders, [Mock] IClock clock)
    {
        var cart = new Cart();
        cart.Prices.AddRange([10, 20]);
        var order = orders.Create(cart);
        Track(order);
        CaptureValue(order);
        order.Total.Should().Be(30);

        orders.ApplyDiscount(order, 0.1m);
        orders.RefundDiscount(order);
        DiffValue(order);
        order.Total.Should().Be(30, "a refund restores the total");
    }
    #endregion
}
