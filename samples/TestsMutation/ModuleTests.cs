using MutationShop;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsMutation;

[ShopModule]
public partial class ModuleTests
{
    [VerifyTest]
    public void The_module_gives_the_clock_to_the_service([Mock] IClock clock, OrderService sut)
    {
        clock.Now.Returns(new DateTime(2026, 12, 1));

        Verify(sut.Create(quantity: 3, price: 4).Created == new DateTime(2026, 12, 1));
    }

    [VerifyTest]
    public void The_module_registers_the_system_clock(IClock clock)
    {
        Verify(clock is SystemClock);
    }
}
