using ModulesShop;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace TestsModuleContainersRuntime;

#region runtime-mode
[SutModule]
public partial class RuntimeModeTests
{
    [VerifyTest]
    public void The_service_receives_the_mock(OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 12, 2));

        sut.Create(quantity: 1, price: 5).Created.Should().Be(new DateTime(2026, 12, 2));
    }

    [VerifyTest]
    [MailModule("smtp.example.com", 587, Sender = "orders@example.com")]
    public void A_method_module_gets_its_arguments(MailSettings settings)
    {
        settings.Should().Be(new MailSettings("smtp.example.com", 587, "orders@example.com"));
    }
}
#endregion
