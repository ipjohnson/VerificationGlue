using System.Text.RegularExpressions;
using Store;
using VerificationGlue;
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
        Verify(_order.Total == 40);
        Verify(_order.Id != 0);
        #endregion
    }

    [Fact]
    public void Booleans()
    {
        #region xunit-assert-bool-after
        Verify(_order.IsPaid);
        Verify(_order.Lines.Count != 0);
        #endregion
    }

    [Fact]
    public void Nulls()
    {
        #region xunit-assert-null-after
        Verify(_order.Coupon is null);
        Verify(_order.Shipping is not null);
        #endregion
    }

    [Fact]
    public void Collections()
    {
        var cart = new Cart();

        #region xunit-assert-collections-after
        Verify(_order.Lines.Contains(10));
        Verify(!_order.Lines.Contains(99));
        Verify(cart.Items.Count == 0);
        Verify(_order.Lines.Count == 2);
        #endregion
    }

    [Fact]
    public void Every_item()
    {
        #region xunit-assert-all-after
        Verify(() => _order.Lines.All(line => line > 0));
        #endregion
    }

    [Fact]
    public void Several_checks_for_every_item()
    {
        #region xunit-assert-all-checks-after
        Verify(() => _order.Lines.All(line => line > 0 && line % 10 == 0));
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
                Check(() => line > 0);
                Check(() => line % 10 == 0);
            }
        }
        #endregion
    }

    [Fact]
    public void Each_item_by_index()
    {
        #region xunit-assert-collection-after
        Verify(_order.Lines.Count == 2);
        Verify(_order.Lines[0] == 10);
        Verify(_order.Lines[1] == 30);
        #endregion
    }

    [Fact]
    public void Strings()
    {
        #region xunit-assert-strings-after
        Verify(_order.Shipping.StartsWith("exp"));
        Verify(_order.Shipping.Contains("press"));
        #endregion
    }

    [Fact]
    public void StringsIgnoringDifferences()
    {
        #region xunit-assert-strings-ignore-after
        Verify(string.Equals(_order.Receipt, "order 7\r\nshipping:  EXPRESS", StringComparison.OrdinalIgnoreCase));
        Verify(_order.Receipt.ReplaceLineEndings("\n") == "Order 7\nShipping:  express");
        Verify(Regex.Replace(_order.Receipt, "[ \t]+", " ") == "Order 7\r\nShipping: express");
        Verify(Regex.Replace(_order.Receipt, "[ \t]+", "") == "Order7\r\nShipping:express");
        #endregion
    }

    [Fact]
    public void Types()
    {
        Order order = new PaidOrder(8, 10, [10], "standard");

        #region xunit-assert-types-after
        Is<Order>(order);
        var paid = IsExactly<PaidOrder>(order);
        Verify(paid.Id == 8);
        #endregion
    }

    [Fact]
    public void Ranges()
    {
        #region xunit-assert-range-after
        Verify(_order.Total is >= 1 and <= 100);
        Verify(_order.Total > 10);
        #endregion
    }

    [Fact]
    public void Floating_point()
    {
        #region xunit-assert-precision-after
        Verify(Math.Abs(_order.Tax - 4.0) <= 0.0000005);
        Verify(Math.Abs(_order.Discount - 2m) <= 0.005m);
        #endregion

        #region xunit-assert-tolerance-after
        Verify(Math.Abs(_order.Tax - 4.0) <= 0.01);
        #endregion
    }

    [Fact]
    public void Dates()
    {
        #region xunit-assert-dates-after
        Verify((_order.PlacedAt - Placed).Duration() <= TimeSpan.FromSeconds(1));
        Verify((_order.PaidAt - new DateTimeOffset(Placed, TimeSpan.Zero)).Duration() <= TimeSpan.FromMinutes(5));
        #endregion
    }

    [Fact]
    public void Messages()
    {
        #region xunit-assert-message-after
        Verify(_order.Total > 10, $"order {_order.Id} is too small");
        #endregion
    }

    [Fact]
    public void Exceptions()
    {
        var cart = new Cart();

        #region xunit-assert-throws-after
        var error = Throws<InvalidOperationException>(() => cart.Checkout());
        Verify(error.Message == "The cart is empty.");
        #endregion
    }

    [Fact]
    public async Task Async_exceptions()
    {
        var client = new Client();

        #region xunit-assert-throws-async-after
        var timeout = await ThrowsAsync<TimeoutException>(() => client.GetAsync("/orders/7"));
        Verify(timeout.Message.Contains("/orders/7"));
        #endregion
    }

    [Fact]
    public void Several_checks()
    {
        #region xunit-assert-multiple-after
        using (VerifyScope.Begin())
        {
            Check(_order.Total == 40);
            Check(_order.Shipping == "express");
            Check(_order.Lines.Count == 2);
        }
        #endregion
    }

    [Fact]
    public void Explicit_failure()
    {
        Verify(ShippingDays(_order.Shipping) == 1);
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
