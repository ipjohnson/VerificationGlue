using DependencyModules.Runtime;
using DependencyModules.Testing.Impl;
using Microsoft.Extensions.DependencyInjection;
using ModulesShop;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using DependencyModulesMock = DependencyModules.Testing.Attributes.MockAttribute;

namespace TestsDependencyModules;

#region dependency-modules-mock-support
[VerificationGlueMockSupport]
public sealed class StampFixture
{
    public void Stamp([DependencyModulesMock] IClock clock, OrderService sut)
    {
    }
}

public partial class MockSupportTests
{
    [VerifyTest]
    public async Task TestParameterResolver_gets_a_VerificationGlue_mock()
    {
        var method = typeof(StampFixture).GetMethod(nameof(StampFixture.Stamp))!;
        var resolver = new TestParameterResolver(new TestMethodContext(method, AttributeUtility.GetTestAttributes<Attribute>(method).ToArray()));
        var services = new ServiceCollection().AddModule<SutModule>();
        resolver.SetupServiceCollection(services);
        await using var provider = services.BuildServiceProvider();

        var arguments = await resolver.ResolveArgumentsAsync(provider, []);

        var clock = (IClock)arguments[0]!;
        clock.Now.Returns(new DateTime(2026, 11, 30));
        clock.Should().BeAssignableTo<IMock>();
        ((OrderService)arguments[1]!).Create(quantity: 1, price: 2).Created.Should().Be(new DateTime(2026, 11, 30));
    }
}
#endregion
