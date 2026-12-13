using Checkout;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

#region migrate-from-mstest-assembly-initialize-after
[assembly: Fixture<MigrateFromMSTest.TwentyPercentTax>]

namespace MigrateFromMSTest;

public sealed class TwentyPercentTax : ITestFixture<TwentyPercentTax>
{
    public static ValueTask<TwentyPercentTax> StartAsync(TestFixtureContext context)
    {
        TaxRate.Percent = 20;
        return new(new TwentyPercentTax());
    }

    public ValueTask DisposeAsync()
    {
        TaxRate.Percent = 0;
        return default;
    }
}

public partial class TaxTests
{
    [VerifyTest]
    public void Adds_the_tax_rate()
    {
        TaxRate.WithTax(100).Should().Be(120);
    }
}
#endregion
