using Messages;
using RewriteOff;
using VerificationGlue;

namespace Docs.Specs;

/// <summary>
/// <c>docs/guide/tiers.md</c> says tier 3 is on by default and shows the <c>turn-off-tier-3</c>
/// snippet from <c>samples/RewriteOff</c>. These specs check both against the built samples:
/// <c>samples/Messages</c> does not set <c>VerificationGlueRewrite</c>, and <c>samples/RewriteOff</c>
/// sets it to false.
/// </summary>
public class TierSettingSpecs
{
    [VerifyTest]
    public void A_project_that_sets_nothing_gets_a_copy_that_lists_values()
    {
        Assert.NotNull(typeof(Tier3Messages).GetMethod(nameof(Tier3Messages.VerifyShipping) + "__Verified"));

        var failure = Assert.Throws<VerifyException>(Tier3Messages.Values);

        Assert.Contains("order.Shipping.StartsWith(\"express\") → false", failure.Message);
    }

    [VerifyTest]
    public void A_project_that_sets_false_gets_no_copy_and_the_tier_2_message()
    {
        Assert.Null(typeof(OrderChecks).GetMethod(nameof(OrderChecks.VerifyTotal) + "__Verified"));

        var failure = Assert.Throws<VerifyException>(() => OrderChecks.VerifyTotal(new RewriteOff.Order(7, 30)));

        Assert.StartsWith("Verify failed: order.Total == 40\n  expected order.Total to equal 40\n", failure.Message);
    }
}
