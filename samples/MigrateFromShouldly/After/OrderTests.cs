using Store;
using VerificationGlue.Fluent;
using Xunit;
using static VerificationGlue.VerifySyntax;

namespace MigrateFromShouldly;

public class OrderTests
{
    private readonly Order _order = new(7, 40, [10, 30], "express") { IsPaid = true };

    [Fact]
    public void Values()
    {
        #region shouldly-values-after
        _order.Total.Should().Be(40, "the lines are 10 and 30");
        _order.Id.Should().NotBe(0);
        _order.Coupon.Should().BeNull();
        _order.Shipping.Should().NotBeNull();
        _order.IsPaid.Should().BeTrue();
        #endregion
    }

    [Fact]
    public void Numbers()
    {
        #region shouldly-numbers-after
        _order.Total.Should().BeGreaterThan(10);
        _order.Total.Should().BeInRange(1, 100);
        _order.Tax.Should().BeApproximately(4.0, 0.001);
        _order.Discount.Should().BePositive();
        #endregion
    }

    [Fact]
    public void Strings()
    {
        #region shouldly-strings-after
        _order.Shipping.Should().Be("express");
        _order.Shipping.Should().StartWith("exp");
        _order.Shipping.Should().EndWith("press");
        _order.Shipping.Should().Contain("pre");
        _order.Coupon.Should().BeNullOrEmpty();
        #endregion
    }

    [Fact]
    public void Collections()
    {
        #region shouldly-collections-after
        var cart = new Cart();
        cart.Items.Should().BeEmpty();
        cart.Items.Add(10);

        cart.Items.Should().Contain(10);
        _order.Lines.Should().Equal(new[] { 10, 30 });
        _order.Lines.Should().NotBeEmpty();
        var line = _order.Lines.Where(amount => amount > 20).Should().ContainSingle().Which;
        line.Should().Be(30);
        #endregion
    }

    [Fact]
    public void Dictionaries()
    {
        #region shouldly-dictionaries-after
        var stock = new Dictionary<string, int> { ["A-1"] = 3, ["B-2"] = 0 };

        stock.Should().ContainKey("A-1");
        stock.Should().NotContainKey("C-3");
        #endregion
    }

    [Fact]
    public void Types()
    {
        #region shouldly-types-after
        Order order = new PaidOrder(8, 40, [40], "standard");

        var paid = order.Should().BeOfType<PaidOrder>().Which;
        paid.Id.Should().Be(8);
        order.Should().BeAssignableTo<Order>();
        #endregion
    }

    [Fact]
    public void Exceptions()
    {
        #region shouldly-exceptions-after
        var cart = new Cart();

        var error = Throws<InvalidOperationException>(() => cart.Checkout());
        error.Message.Should().Be("The cart is empty.");
        #endregion
    }

    [Fact]
    public async Task Async_exceptions()
    {
        #region shouldly-async-exceptions-after
        var client = new Client();

        var timeout = await ThrowsAsync<TimeoutException>(() => client.GetAsync("/orders/7"));
        timeout.Message.Should().StartWith("/orders/7");
        #endregion
    }
}
