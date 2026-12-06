using System.Text.RegularExpressions;
using Store;
using VerificationGlue;
using VerificationGlue.Fluent;
using Xunit;
using static VerificationGlue.VerifySyntax;

namespace MigrateFromXunitAssert.After;

public class OrderTests
{
    private static readonly DateTime Placed = new(2026, 12, 1, 9, 0, 0);

    private readonly Order _order = new(7, 40, [10, 30], "express")
    {
        IsPaid = true,
        PlacedAt = Placed.AddMilliseconds(400),
        PaidAt = new DateTimeOffset(Placed.AddMinutes(1), TimeSpan.Zero),
    };

    [Fact]
    public void Equality()
    {
        #region xunit-assert-equal-after
        _order.Total.Should().Be(40);
        _order.Id.Should().NotBe(0);
        #endregion
    }

    [Fact]
    public void Booleans()
    {
        #region xunit-assert-bool-after
        _order.IsPaid.Should().BeTrue();
        _order.Lines.Should().NotBeEmpty();
        #endregion
    }

    [Fact]
    public void Nulls()
    {
        #region xunit-assert-null-after
        _order.Coupon.Should().BeNull();
        _order.Shipping.Should().NotBeNull();
        #endregion
    }

    [Fact]
    public void Collections()
    {
        var cart = new Cart();

        #region xunit-assert-collections-after
        _order.Lines.Should().Contain(10);
        _order.Lines.Should().NotContain(99);
        cart.Items.Should().BeEmpty();
        _order.Lines.Should().HaveCount(2);
        #endregion
    }

    [Fact]
    public void Every_item()
    {
        #region xunit-assert-all-after
        foreach (var line in _order.Lines)
        {
            line.Should().BeGreaterThan(0);
        }
        #endregion
    }

    [Fact]
    public void Several_checks_for_every_item()
    {
        #region xunit-assert-all-checks-after
        foreach (var line in _order.Lines)
        {
            line.Should().BeGreaterThan(0);
            (line % 10).Should().Be(0);
        }
        #endregion
    }

    [Fact]
    public void Several_checks_for_every_item_in_a_scope()
    {
        #region xunit-assert-all-scope-after
        using (VerifyScope.Begin())
        {
            foreach (var line in _order.Lines)
            {
                line.Should().BeGreaterThan(0);
                (line % 10).Should().Be(0);
            }
        }
        #endregion
    }

    [Fact]
    public void Each_item_by_index()
    {
        #region xunit-assert-collection-after
        _order.Lines.Should().HaveCount(2);
        _order.Lines[0].Should().Be(10);
        _order.Lines[1].Should().Be(30);
        #endregion
    }

    [Fact]
    public void Strings()
    {
        #region xunit-assert-strings-after
        _order.Shipping.Should().StartWith("exp");
        _order.Shipping.Should().Contain("press");
        #endregion
    }

    [Fact]
    public void StringsIgnoringDifferences()
    {
        #region xunit-assert-strings-ignore-after
        string.Equals(_order.Receipt, "order 7\r\nshipping:  EXPRESS", StringComparison.OrdinalIgnoreCase).Should().BeTrue();
        _order.Receipt.ReplaceLineEndings("\n").Should().Be("Order 7\nShipping:  express");
        Regex.Replace(_order.Receipt, "[ \t]+", " ").Should().Be("Order 7\r\nShipping: express");
        Regex.Replace(_order.Receipt, "[ \t]+", "").Should().Be("Order7\r\nShipping:express");
        #endregion
    }

    [Fact]
    public void Types()
    {
        Order order = new PaidOrder(8, 10, [10], "standard");

        #region xunit-assert-types-after
        Is<Order>(order);
        var paid = IsExactly<PaidOrder>(order);
        paid.Id.Should().Be(8);
        #endregion
    }

    [Fact]
    public void Ranges()
    {
        #region xunit-assert-range-after
        _order.Total.Should().BeInRange(1, 100);
        _order.Total.Should().BeGreaterThan(10);
        #endregion
    }

    [Fact]
    public void Floating_point()
    {
        #region xunit-assert-precision-after
        _order.Tax.Should().BeApproximately(4.0, 0.0000005);
        _order.Discount.Should().BeApproximately(2m, 0.005m);
        #endregion

        #region xunit-assert-tolerance-after
        _order.Tax.Should().BeApproximately(4.0, 0.01);
        #endregion
    }

    [Fact]
    public void Dates()
    {
        #region xunit-assert-dates-after
        ((_order.PlacedAt - Placed).Duration() <= TimeSpan.FromSeconds(1)).Should().BeTrue();
        ((_order.PaidAt - new DateTimeOffset(Placed, TimeSpan.Zero)).Duration() <= TimeSpan.FromMinutes(5)).Should().BeTrue();
        #endregion
    }

    [Fact]
    public void Messages()
    {
        #region xunit-assert-message-after
        _order.Total.Should().BeGreaterThan(10, $"order {_order.Id} is too small");
        #endregion
    }

    [Fact]
    public void Exceptions()
    {
        var cart = new Cart();

        #region xunit-assert-throws-after
        var error = Throws<InvalidOperationException>(() => cart.Checkout());
        error.Message.Should().Be("The cart is empty.");
        #endregion
    }

    [Fact]
    public async Task Async_exceptions()
    {
        var client = new Client();

        #region xunit-assert-throws-async-after
        var timeout = await ThrowsAsync<TimeoutException>(() => client.GetAsync("/orders/7"));
        timeout.Message.Should().Contain("/orders/7");
        #endregion
    }

    [Fact]
    public void Several_checks()
    {
        #region xunit-assert-multiple-after
        using (VerifyScope.Begin())
        {
            _order.Total.Should().Be(40);
            _order.Shipping.Should().Be("express");
            _order.Lines.Should().HaveCount(2);
        }
        #endregion
    }

    [Fact]
    public void Explicit_failure()
    {
        ShippingDays(_order.Shipping).Should().Be(1);
    }

    private static int ShippingDays(string shipping)
    {
        #region xunit-assert-fail-after
        switch (shipping)
        {
            case "express":
                return 1;
            case "standard":
                return 5;
        }

        throw Fail($"no shipping option named {shipping}");
        #endregion
    }
}
