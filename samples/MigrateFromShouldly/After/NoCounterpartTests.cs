using System.Text.RegularExpressions;
using Store;
using VerificationGlue;
using VerificationGlue.Fluent;
using Xunit;
using static VerificationGlue.VerifySyntax;

namespace MigrateFromShouldly;

public class NoCounterpartTests
{
    private static readonly DateTime Placed = new(2026, 12, 1, 9, 0, 0);

    private readonly Order _order = new(7, 40, [10, 30], "express") { PlacedAt = Placed.AddMilliseconds(400) };

    [Fact]
    public void Ignoring_case()
    {
        #region shouldly-case-after
        Verify(string.Equals(_order.Shipping, "EXPRESS", StringComparison.OrdinalIgnoreCase));
        Verify(!_order.Shipping.Contains("X1", StringComparison.OrdinalIgnoreCase));
        #endregion
    }

    [Fact]
    public void Ignoring_order()
    {
        #region shouldly-order-after
        _order.Lines.Order().ToList().Should().Equal(new[] { 30, 10 }.Order());
        #endregion
    }

    [Fact]
    public void Collection_interfaces()
    {
        #region shouldly-interfaces-after
        _order.Lines.Should().Contain(10);
        _order.Lines.Should().NotContain(99);
        #endregion
    }

    [Fact]
    public void Predicates()
    {
        #region shouldly-predicates-after
        Verify(_order.Lines.All(line => line > 0));
        Verify(_order.Lines.Any(line => line > 20));
        Verify(_order.Total is 40 or 50);
        Verify(Regex.IsMatch(_order.Shipping, "^ex"));
        #endregion
    }

    [Fact]
    public void Several_at_once()
    {
        #region shouldly-all-conditions-after
        using (VerifyScope.Begin())
        {
            _order.Total.Should().Be(40);
            _order.Shipping.Should().Be("express");
        }
        #endregion
    }

    [Fact]
    public void Dates()
    {
        #region shouldly-dates-after
        Verify((_order.PlacedAt - Placed).Duration() <= TimeSpan.FromSeconds(1));
        #endregion
    }

    [Fact]
    public void Nothing_thrown()
    {
        #region shouldly-not-throw-after
        var cart = new Cart();
        cart.Items.Add(10);

        Action checkout = () => cart.Checkout();
        checkout.Should().NotThrow();
        #endregion
    }
}
