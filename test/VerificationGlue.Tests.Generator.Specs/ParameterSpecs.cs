using VerificationGlue.Mocks.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// The registrations pass a <c>[FromKeyedServices]</c> key with a <c>[Mock]</c> override, and each
/// parameter's default value when nothing else supplies it.
/// </summary>
public class ParameterSpecs
{
    private const string Tests = """
        using Microsoft.Extensions.DependencyInjection;
        using VerificationGlue.Fluent;
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;

        namespace Microsoft.Extensions.DependencyInjection
        {
            [AttributeUsage(AttributeTargets.Parameter)]
            public sealed class FromKeyedServicesAttribute(object key) : Attribute
            {
                public object Key { get; } = key;
            }
        }

        namespace DependencyModules.Testing.Attributes
        {
            [AttributeUsage(AttributeTargets.Parameter)]
            public sealed class MockAttribute : Attribute;
        }

        namespace Shop
        {
            public interface IClock { DateTime Now { get; } }

            public enum Level { Low, High }

            public sealed class RecordingBootstrap : ITestContainerBootstrap
            {
                public static IReadOnlyList<TestOverride> Overrides { get; private set; } = [];

                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
                {
                    Overrides = context.Overrides;
                    return new(new Empty());
                }

                private sealed class Empty : ITestContainer, IServiceProvider
                {
                    public IServiceProvider Services => this;
                    public object? GetService(Type serviceType) => null;
                    public bool TryResolve(TestParameter parameter, out object? value) { value = null; return false; }
                    public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context) => new(this);
                    public ValueTask DisposeAsync() => default;
                }
            }

            [Container<RecordingBootstrap>]
            public partial class OrderTests
            {
                [VerifyTest]
                public void Keyed([Mock][FromKeyedServices("backup")] IClock clock, int count = 7, Level level = Level.High, string? name = null, decimal rate = 1.5m)
                {
                    var entry = RecordingBootstrap.Overrides.Single();
                    entry.Instance.Should().BeSameAs(clock);
                    entry.ServiceType.Should().Be(typeof(IClock));
                    ((string?)entry.Key).Should().Be("backup");
                    count.Should().Be(7);
                    level.Should().Be(Level.High);
                    name.Should().BeNull();
                    rate.Should().Be(1.5m);
                }

                [VerifyTest]
                public void DependencyModulesKeyed([DependencyModules.Testing.Attributes.Mock][FromKeyedServices("backup")] IClock clock)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 28));

                    var entry = RecordingBootstrap.Overrides.Single();
                    entry.Instance.Should().BeSameAs(clock);
                    entry.ServiceType.Should().Be(typeof(IClock));
                    ((string?)entry.Key).Should().Be("backup");
                    clock.Now.Should().Be(new DateTime(2026, 11, 28));
                }
            }
        }
        """;

    [VerifyTest]
    public async Task A_keyed_mock_is_registered_under_its_key_and_defaults_fill_the_rest()
    {
        var tests = Registrations.Load(Tests, rewrite: false, new MockGenerator(), new TestGenerator());

        Assert.Equal(2, tests.Count);
        foreach (var test in tests)
        {
            Assert.Empty(await test.Value());
        }
    }
}
