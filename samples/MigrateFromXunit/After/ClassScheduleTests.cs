using Checkout;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

#region migrate-from-xunit-class-schedule-after
[assembly: RunClassTestsOneAtATime]
#endregion

namespace MigrateFromXunit;

public partial class CartTests
{
    [VerifyTest]
    public async Task Adds_a_pen() => Verify(await Cart.UseAsync() == 1);

    [VerifyTest]
    public async Task Adds_ink() => Verify(await Cart.UseAsync() == 1);

    [VerifyTest]
    public async Task Empties_the_cart() => Verify(await Cart.UseAsync() == 1);
}

public partial class ShippingTests
{
    [VerifyTest]
    public async Task Runs_beside_the_billing_tests() => Verify(await Meeting.FirstArrivesAsync());
}

public partial class BillingTests
{
    [VerifyTest]
    public async Task Runs_beside_the_shipping_tests() => Verify(await Meeting.SecondArrivesAsync());
}
