using Checkout;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

#region migrate-from-xunit-class-schedule-after
[assembly: RunClassTestsOneAtATime]
#endregion

namespace MigrateFromXunit;

public partial class CartTests
{
    [VerifyTest]
    public async Task Adds_a_pen() => (await Cart.UseAsync()).Should().Be(1);

    [VerifyTest]
    public async Task Adds_ink() => (await Cart.UseAsync()).Should().Be(1);

    [VerifyTest]
    public async Task Empties_the_cart() => (await Cart.UseAsync()).Should().Be(1);
}

public partial class ShippingTests
{
    [VerifyTest]
    public async Task Runs_beside_the_billing_tests() => (await Meeting.FirstArrivesAsync()).Should().BeTrue();
}

public partial class BillingTests
{
    [VerifyTest]
    public async Task Runs_beside_the_shipping_tests() => (await Meeting.SecondArrivesAsync()).Should().BeTrue();
}
