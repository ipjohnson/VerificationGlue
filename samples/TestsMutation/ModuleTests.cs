using MutationShop;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace TestsMutation;

[ShopModule]
public partial class ModuleTests
{
    [VerifyTest]
    public void The_module_gives_the_clock_to_the_service([Mock] IClock clock, OrderService sut)
    {
        clock.Now.Returns(new DateTime(2026, 12, 1));

        sut.Create(quantity: 3, price: 4).Created.Should().Be(new DateTime(2026, 12, 1));
    }

    [VerifyTest]
    public void The_module_registers_the_system_clock(IClock clock)
    {
        clock.Should().BeOfType<SystemClock>();
    }
}
