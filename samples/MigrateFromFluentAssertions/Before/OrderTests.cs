#region fluentassertions-using-before
using FluentAssertions;
#endregion
using Store;
using Xunit;

namespace MigrateFromFluentAssertions;

public class OrderTests
{
    private readonly Order _order = new(7, 40, [10, 30], "express") { IsPaid = true };

    [Fact]
    public void Values()
    {
        _order.Total.Should().Be(40, "the lines are {0} and {1}", 10, 30);
        _order.Id.Should().NotBe(0);
        _order.Coupon.Should().BeNull();
        _order.Shipping.Should().NotBeNull();
        _order.IsPaid.Should().BeTrue();
    }

    [Fact]
    public void Numbers()
    {
        _order.Total.Should().BeGreaterThan(10).And.BeLessThanOrEqualTo(100);
        _order.Total.Should().BeInRange(1, 100);
        _order.Tax.Should().BeApproximately(4.0, 0.001);
        _order.Discount.Should().BePositive();
    }

    [Fact]
    public void Strings()
    {
        _order.Shipping.Should().Be("express");
        _order.Shipping.Should().StartWith("exp").And.EndWith("press");
        _order.Shipping.Should().Contain("pre").And.HaveLength(7);
        _order.Coupon.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Collections()
    {
        _order.Lines.Should().HaveCount(2);
        _order.Lines.Should().Contain(10).And.NotContain(99);
        _order.Lines.Should().Equal([10, 30]);
        _order.Lines.Where(line => line > 20).Should().ContainSingle().Which.Should().Be(30);
        _order.Lines.Should().OnlyContain(line => line > 0).And.Contain(line => line > 20);
        new Cart().Items.Should().BeEmpty();
    }

    [Fact]
    public void Dictionaries()
    {
        var stock = new Dictionary<string, int> { ["A-1"] = 3, ["B-2"] = 0 };

        stock.Should().ContainKey("A-1").And.NotContainKey("C-3");
        stock.Should().HaveCount(2);
    }

    [Fact]
    public void Types()
    {
        Order order = new PaidOrder(8, 40, [40], "standard");

        order.Should().BeOfType<PaidOrder>().Which.Id.Should().Be(8);
        order.Should().BeAssignableTo<Order>();
    }

    [Fact]
    public void Exceptions()
    {
        var cart = new Cart();
        Action checkout = () => cart.Checkout();

        checkout.Should().Throw<InvalidOperationException>().WithMessage("*empty*");
    }

    [Fact]
    public async Task Async_exceptions()
    {
        var client = new Client();
        Func<Task> get = () => client.GetAsync("/orders/7");

        await get.Should().ThrowAsync<TimeoutException>().WithMessage("/orders/7*");
    }
}
