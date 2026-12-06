using ModulesShop;
#region dependency-modules-mock
using DependencyModules.Testing.Attributes;
using VerificationGlue.Mocks;
#endregion
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsDependencyModules;

// This file imports both namespaces that declare MockAttribute. It compiles because
// VerificationGlue.Tests.targets adds a global MockAttribute alias.
[SutModule]
public partial class DependencyModulesMockTests
{
    [VerifyTest]
    public void Mock_binds_through_the_alias(OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28));

        sut.Create(quantity: 1, price: 4).Created.Should().Be(new DateTime(2026, 11, 28));
    }

    #region dependency-modules-mock-parameter
    [VerifyTest]
    public void A_module_service_receives_the_mock(
        OrderService sut,
        [DependencyModules.Testing.Attributes.Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28, 8, 0, 0));

        sut.Create(quantity: 2, price: 5).Created.Should().Be(new DateTime(2026, 11, 28, 8, 0, 0));
    }
    #endregion

    [VerifyTest]
    public void The_parameter_is_a_generated_mock(
        IClock resolved,
        [DependencyModules.Testing.Attributes.Mock] IClock clock)
    {
        resolved.Should().BeSameAs(clock);
        (clock is not SystemClock).Should().BeTrue();
    }
}
