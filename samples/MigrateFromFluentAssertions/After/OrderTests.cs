#region fluentassertions-using-after
using VerificationGlue.Fluent;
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
        #region fluentassertions-values
        _order.Total.Should().Be(40, "the lines are {0} and {1}", 10, 30);
        _order.Id.Should().NotBe(0);
        _order.Coupon.Should().BeNull();
        _order.Shipping.Should().NotBeNull();
        _order.IsPaid.Should().BeTrue();
        #endregion
    }

    [Fact]
    public void Numbers()
    {
        #region fluentassertions-numbers
        _order.Total.Should().BeGreaterThan(10).And.BeLessThanOrEqualTo(100);
        _order.Total.Should().BeInRange(1, 100);
        _order.Tax.Should().BeApproximately(4.0, 0.001);
        _order.Discount.Should().BePositive();
        #endregion
    }

    [Fact]
    public void Strings()
    {
        #region fluentassertions-strings
        _order.Shipping.Should().Be("express");
        _order.Shipping.Should().StartWith("exp").And.EndWith("press");
        _order.Shipping.Should().Contain("pre").And.HaveLength(7);
        _order.Coupon.Should().BeNullOrEmpty();
        #endregion
    }

    [Fact]
    public void Collections()
    {
        #region fluentassertions-collections
        _order.Lines.Should().HaveCount(2);
        _order.Lines.Should().Contain(10).And.NotContain(99);
        _order.Lines.Should().Equal([10, 30]);
        _order.Lines.Where(line => line > 20).Should().ContainSingle().Which.Should().Be(30);
        _order.Lines.Should().OnlyContain(line => line > 0).And.Contain(line => line > 20);
        new Cart().Items.Should().BeEmpty();
        #endregion
    }

    [Fact]
    public void Dictionaries()
    {
        #region fluentassertions-dictionaries
        var stock = new Dictionary<string, int> { ["A-1"] = 3, ["B-2"] = 0 };

        stock.Should().ContainKey("A-1").And.NotContainKey("C-3");
        stock.Should().HaveCount(2);
        #endregion
    }

    [Fact]
    public void Types()
    {
        #region fluentassertions-types
        Order order = new PaidOrder(8, 40, [40], "standard");

        order.Should().BeOfType<PaidOrder>().Which.Id.Should().Be(8);
        order.Should().BeAssignableTo<Order>();
        #endregion
    }

    [Fact]
    public void Exceptions()
    {
        #region fluentassertions-exceptions
        var cart = new Cart();
        Action checkout = () => cart.Checkout();

        checkout.Should().Throw<InvalidOperationException>().WithMessage("*empty*");
        #endregion
    }

    [Fact]
    public async Task Async_exceptions()
    {
        #region fluentassertions-async-exceptions
        var client = new Client();
        Func<Task> get = () => client.GetAsync("/orders/7");

        await get.Should().ThrowAsync<TimeoutException>().WithMessage("/orders/7*");
        #endregion
    }
}
