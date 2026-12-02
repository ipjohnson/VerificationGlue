using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsContainers;

#region tests-hand-written-fake
/// <summary>A clock whose time the test sets.</summary>
public sealed class FixedClock : IClock
{
    public DateTime Now { get; set; } = new(2026, 1, 1);
}
#endregion

#region tests-fake-parameter
[Container<ShopBootstrap>]
public partial class FixedClockTests
{
    [VerifyTest]
    public void Create_stamps_the_order_with_the_fake([Fake<IClock>] FixedClock clock, OrderService sut, IClock resolved)
    {
        clock.Now = new DateTime(2026, 11, 17);

        var order = sut.Create(quantity: 2, price: 10);

        Verify(order.Created == new DateTime(2026, 11, 17));
        Verify(ReferenceEquals(resolved, clock));
    }
}
#endregion
