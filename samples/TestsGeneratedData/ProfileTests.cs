using VerificationGlue.Data;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace GeneratedData;

public class ProfileTests
{
    #region generate-profile
    [VerifyTest]
    public void A_merged_order_keeps_every_line_at_the_edges(
        [Generate(Profile = Profiles.Boundary)] Order order,
        [Generate(Profile = Profiles.Boundary)] Order other)
    {
        var merged = OrderBook.Merge(order, other);

        merged.Lines.Should().HaveCount(order.Lines.Count + other.Lines.Count);
    }
    #endregion
}
