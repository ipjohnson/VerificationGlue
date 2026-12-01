using Checkout;
using Xunit;

namespace MigrateFromXunit;

#region migrate-from-xunit-class-schedule-before
public class CartTests
{
    [Fact]
    public async Task Adds_a_pen() => Assert.Equal(1, await Cart.UseAsync());

    [Fact]
    public async Task Adds_ink() => Assert.Equal(1, await Cart.UseAsync());

    [Fact]
    public async Task Empties_the_cart() => Assert.Equal(1, await Cart.UseAsync());
}
#endregion

public class ShippingTests
{
    [Fact]
    public async Task Runs_beside_the_billing_tests() => Assert.True(await Meeting.FirstArrivesAsync());
}

public class BillingTests
{
    [Fact]
    public async Task Runs_beside_the_shipping_tests() => Assert.True(await Meeting.SecondArrivesAsync());
}
