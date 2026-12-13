using Checkout;
using NUnit.Framework;
using VerificationGlue.Tests;

namespace MigrateFromNUnit;

#region migrate-from-nunit-keep-assert
public partial class KeptAssertTests
{
    [VerifyTest]
    public void Total_multiplies_quantity_and_price()
    {
        Assert.That(Pricing.Total(2, 10), Is.EqualTo(20));
    }
}
#endregion
