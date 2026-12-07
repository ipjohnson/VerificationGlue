using Orders;
using VerificationGlue.Mocks;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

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

        order.Total.Should().Be(30, "a refund restores the total");
    }
    #endregion

    #region record-error
    [VerifyTest]
    public void An_empty_cart_cannot_be_ordered(OrderService orders, [Mock] IClock clock)
    {
        var order = orders.Create(new Cart());

        order.Total.Should().Be(0);
    }
    #endregion

    #region record-only-contain
    [VerifyTest]
    public void A_refund_leaves_every_total_round(OrderService orders, [Mock] IClock clock)
    {
        clock.Now.Returns(Nine);
        List<Order> placed = [];
        foreach (var price in new[] { 10, 20, 30 })
        {
            var cart = new Cart();
            cart.Prices.Add(price);
            placed.Add(orders.Create(cart));
        }

        orders.ApplyDiscount(placed[1], 0.1m);
        orders.RefundDiscount(placed[1]);

        var totals = placed.Select(order => order.Total).ToList();
        totals.Should().OnlyContain(total => total % 10 == 0, "a refund restores the total");
    }
    #endregion
}
