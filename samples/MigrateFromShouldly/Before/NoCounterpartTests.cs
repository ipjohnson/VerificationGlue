using Shouldly;
using Store;
using Xunit;

namespace MigrateFromShouldly;

public class NoCounterpartTests
{
    private static readonly DateTime Placed = new(2026, 12, 1, 9, 0, 0);

    private readonly Order _order = new(7, 40, [10, 30], "express") { PlacedAt = Placed.AddMilliseconds(400) };

    [Fact]
    public void Ignoring_case()
    {
        #region shouldly-case-before
        _order.Shipping.ShouldBe("EXPRESS", StringCompareShould.IgnoreCase);
        _order.Shipping.ShouldNotContain("X1");
        #endregion
    }

    [Fact]
    public void Ignoring_order()
    {
        #region shouldly-order-before
        _order.Lines.ShouldBe(new[] { 30, 10 }, ignoreOrder: true);
        #endregion
    }

    [Fact]
    public void Collection_interfaces()
    {
        #region shouldly-interfaces-before
        _order.Lines.ShouldContain(10);
        _order.Lines.ShouldNotContain(99);
        #endregion
    }

    [Fact]
    public void Predicates()
    {
        #region shouldly-predicates-before
        _order.Lines.ShouldAllBe(line => line > 0);
        _order.Lines.ShouldContain(line => line > 20);
        _order.Total.ShouldBeOneOf(40, 50);
        _order.Shipping.ShouldMatch("^ex");
        #endregion
    }

    [Fact]
    public void Several_at_once()
    {
        #region shouldly-all-conditions-before
        _order.ShouldSatisfyAllConditions(
            () => _order.Total.ShouldBe(40),
            () => _order.Shipping.ShouldBe("express"));
        #endregion
    }

    [Fact]
    public void Dates()
    {
        #region shouldly-dates-before
        _order.PlacedAt.ShouldBe(Placed, TimeSpan.FromSeconds(1));
        #endregion
    }

    [Fact]
    public void Nothing_thrown()
    {
        #region shouldly-not-throw-before
        var cart = new Cart();
        cart.Items.Add(10);

        Should.NotThrow(() => cart.Checkout());
        #endregion
    }
}
