// case: mocks-behaviour-0010
// layer: behaviour
// origin: issue 218, DependencyModules' TestParameterResolver with the generated VerificationGlueMockSupportAttribute
// expect: pass

using DependencyModules.Testing.Attributes.Interfaces;
using DependencyModules.Testing.Impl;
using Microsoft.Extensions.DependencyInjection;
using DependencyModulesMock = DependencyModules.Testing.Attributes.MockAttribute;

namespace VerificationGlue.Mocks.Specs.Behaviour;

public class DependencyModulesMockSupport
{
    [VerifyTest]
    public async Task TestParameterResolver_gets_a_VerificationGlue_mock_for_a_DependencyModules_Mock_parameter()
    {
        var arguments = await Resolve(nameof(Fixture.Greets));

        var greeter = Assert.IsAssignableFrom<IGreeter>(Assert.Single(arguments));
        Assert.IsAssignableFrom<IMock>(greeter);
        greeter.Greet("Ada").Returns("Hello, Ada");
        Assert.Equal("Hello, Ada", greeter.Greet("Ada"));
    }

    [VerifyTest]
    public async Task A_service_of_the_container_receives_the_mock()
    {
        var arguments = await Resolve(nameof(Fixture.Welcomes), services => services.AddTransient<Welcome>());

        var greeter = (IGreeter)arguments[0]!;
        var welcome = (Welcome)arguments[1]!;
        greeter.Greet("Ada").Returns("Hello, Ada");
        Assert.Equal("Hello, Ada", welcome.Greeting("Ada"));
    }

    [VerifyTest]
    public void A_type_with_no_generated_mock_fails_with_a_message_that_names_GenerateMock()
    {
        IMockSupportAttribute support = new VerificationGlueMockSupportAttribute();

        var error = Assert.Throws<InvalidOperationException>(() => support.ProvideMock(typeof(IDisposable)));

        Assert.Contains("[assembly: GenerateMock(typeof(IDisposable))]", error.Message);
    }

    public sealed class Welcome(IGreeter greeter)
    {
        public string Greeting(string name) => greeter.Greet(name);
    }

    [VerificationGlueMockSupport]
    private sealed class Fixture
    {
        public void Greets([DependencyModulesMock] IGreeter greeter)
        {
        }

        public void Welcomes([DependencyModulesMock] IGreeter greeter, Welcome welcome)
        {
        }
    }

    /// <summary>Supplies the parameters of a <see cref="Fixture"/> method as a DependencyModules runner does.</summary>
    private static async Task<object?[]> Resolve(string name, Action<IServiceCollection>? register = null)
    {
        var method = typeof(Fixture).GetMethod(name)!;
        var resolver = new TestParameterResolver(new TestMethodContext(method, AttributeUtility.GetTestAttributes<Attribute>(method).ToArray()));
        var services = new ServiceCollection();
        register?.Invoke(services);
        resolver.SetupServiceCollection(services);
        await using var provider = services.BuildServiceProvider();
        return await resolver.ResolveArgumentsAsync(provider, []);
    }
}
