using Shouldly;
using Store;
using Xunit;

namespace MigrateFromShouldly;

public class OrderTests
{
    private readonly Order _order = new(7, 40, [10, 30], "express") { IsPaid = true };

    [Fact]
    public void Values()
    {
        #region shouldly-values-before
        _order.Total.ShouldBe(40, "the lines are 10 and 30");
        _order.Id.ShouldNotBe(0);
        _order.Coupon.ShouldBeNull();
        _order.Shipping.ShouldNotBeNull();
        _order.IsPaid.ShouldBeTrue();
        #endregion
    }

    [Fact]
    public void Numbers()
    {
        #region shouldly-numbers-before
        _order.Total.ShouldBeGreaterThan(10);
        _order.Total.ShouldBeInRange(1, 100);
        _order.Tax.ShouldBe(4.0, 0.001);
        _order.Discount.ShouldBePositive();
        #endregion
    }

    [Fact]
    public void Strings()
    {
        #region shouldly-strings-before
        _order.Shipping.ShouldBe("express");
        _order.Shipping.ShouldStartWith("exp");
        _order.Shipping.ShouldEndWith("press");
        _order.Shipping.ShouldContain("pre");
        _order.Coupon.ShouldBeNullOrEmpty();
        #endregion
    }

    [Fact]
    public void Collections()
    {
        #region shouldly-collections-before
        var cart = new Cart();
        cart.Items.ShouldBeEmpty();
        cart.Items.Add(10);

        cart.Items.ShouldContain(10);
        _order.Lines.ShouldBe(new[] { 10, 30 });
        _order.Lines.ShouldNotBeEmpty();
        var line = _order.Lines.Where(amount => amount > 20).ShouldHaveSingleItem();
        line.ShouldBe(30);
        #endregion
    }

    [Fact]
    public void Dictionaries()
    {
        #region shouldly-dictionaries-before
        var stock = new Dictionary<string, int> { ["A-1"] = 3, ["B-2"] = 0 };

        stock.ShouldContainKey("A-1");
        stock.ShouldNotContainKey("C-3");
        #endregion
    }

    [Fact]
    public void Types()
    {
        #region shouldly-types-before
        Order order = new PaidOrder(8, 40, [40], "standard");

        var paid = order.ShouldBeOfType<PaidOrder>();
        paid.Id.ShouldBe(8);
        order.ShouldBeAssignableTo<Order>();
        #endregion
    }

    [Fact]
    public void Exceptions()
    {
        #region shouldly-exceptions-before
        var cart = new Cart();

        var error = Should.Throw<InvalidOperationException>(() => cart.Checkout());
        error.Message.ShouldBe("The cart is empty.");
        #endregion
    }

    [Fact]
    public async Task Async_exceptions()
    {
        #region shouldly-async-exceptions-before
        var client = new Client();

        var timeout = await Should.ThrowAsync<TimeoutException>(() => client.GetAsync("/orders/7"));
        timeout.Message.ShouldStartWith("/orders/7");
        #endregion
    }
}
