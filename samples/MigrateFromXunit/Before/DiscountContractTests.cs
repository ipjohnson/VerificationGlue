using Checkout;
using Xunit;

namespace MigrateFromXunit;

#region migrate-from-xunit-base-class-before
public abstract class DiscountContract
{
    protected abstract string Code { get; }

    protected abstract int Expected { get; }

    [Fact]
    public void Discounts_a_total_of_100()
    {
        Assert.Equal(Expected, Pricing.Discounted(100, Code));
    }
}

public class Save10Tests : DiscountContract
{
    protected override string Code => "SAVE10";

    protected override int Expected => 90;
}

public class HalfTests : DiscountContract
{
    protected override string Code => "HALF";

    protected override int Expected => 50;
}
#endregion
