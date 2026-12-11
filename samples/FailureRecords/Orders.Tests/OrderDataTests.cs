using System.ComponentModel.DataAnnotations;
using Orders;
using VerificationGlue.Data;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace Orders.Tests;

public sealed class Item
{
    public string Sku { get; set; } = "";

    [Range(1, 100)]
    public int Price { get; set; }
}

public partial class OrderDataTests
{
    #region record-generated
    [VerifyTest]
    public void A_refund_restores_the_total_of_any_items(OrderService orders, [Mock] IClock clock, [Generate] Item item)
    {
        var other = Generate.A<Item>();
        var cart = new Cart();
        cart.Prices.AddRange([item.Price, other.Price]);

        var order = orders.Create(cart);
        orders.ApplyDiscount(order, 0.1m);
        orders.RefundDiscount(order);

        order.Total.Should().Be(item.Price + other.Price, "a refund restores the total");
    }
    #endregion
}
