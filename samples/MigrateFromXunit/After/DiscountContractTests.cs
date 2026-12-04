using Checkout;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace MigrateFromXunit;

#region migrate-from-xunit-base-class-after
public abstract partial class DiscountContract
{
    protected abstract string Code { get; }

    protected abstract int Expected { get; }

    [VerifyTest]
    public void Discounts_a_total_of_100()
    {
        Verify(Pricing.Discounted(100, Code) == Expected);
    }
}

public partial class Save10Tests : DiscountContract
{
    protected override string Code => "SAVE10";

    protected override int Expected => 90;
}

public partial class HalfTests : DiscountContract
{
    protected override string Code => "HALF";

    protected override int Expected => 50;
}
#endregion
