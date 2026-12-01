using VerificationGlue.Mocks.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A test parameter whose concrete class no other source supplies is constructed by the generated factory,
/// with the test's mocks, its container's services, the built-in values and default values.
/// </summary>
public class ConstructedParameterSpecs
{
    private const string Tests = """
        using Microsoft.Extensions.DependencyInjection;
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;
        using static VerificationGlue.VerifySyntax;

        namespace Microsoft.Extensions.DependencyInjection
        {
            [AttributeUsage(AttributeTargets.Parameter)]
            public sealed class FromKeyedServicesAttribute(object key) : Attribute
            {
                public object Key { get; } = key;
            }
        }

        namespace Shop
        {
            public interface IClock { DateTime Now { get; } }

            public sealed class SystemClock : IClock
            {
                public DateTime Now => DateTime.UtcNow;
            }

            public sealed class OrderService(IClock clock, int retries = 3)
            {
                public IClock Clock { get; } = clock;

                public int Retries { get; } = retries;
            }

            public sealed class KeyedService([FromKeyedServices("backup")] IClock clock)
            {
                public IClock Clock { get; } = clock;
            }

            public sealed class Reporter(TestContext context, ITestOutput output, CancellationToken token)
            {
                public TestContext Context { get; } = context;

                public ITestOutput Output { get; } = output;

                public CancellationToken Token { get; } = token;
            }

            public sealed class Ledger : IDisposable
            {
                public static Ledger? Last { get; private set; }

                public Ledger() => Last = this;

                public bool Disposed { get; private set; }

                public void Dispose() => Disposed = true;
            }

            public sealed class Broken
            {
                public Broken() => throw new InvalidOperationException("Broken cannot be built.");
            }

            public sealed class NeedsBroken(BrokenDependency dependency)
            {
                public BrokenDependency Dependency { get; } = dependency;
            }

            public sealed class BrokenDependency;

            public sealed class WithRequired
            {
                public required string Name { get; init; }
            }

            /// <summary>Returns <see cref="Registered"/> for OrderService, a SystemClock for IClock, and throws for BrokenDependency.</summary>
            public sealed class ServiceBootstrap : ITestContainerBootstrap
            {
                public static OrderService Registered { get; } = new(new SystemClock(), retries: 9);

                public static SystemClock Clock { get; } = new();

                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => new(new ShopContainer(false, context.Overrides));

                internal sealed class ShopContainer(bool registersOrders, IReadOnlyList<TestOverride> overrides) : ITestContainer, IServiceProvider
                {
                    public IServiceProvider Services => this;

                    public object? GetService(Type serviceType) =>
                        overrides.LastOrDefault(entry => entry.ServiceType == serviceType)?.Instance ??
                        (serviceType == typeof(IClock) ? Clock :
                        serviceType == typeof(OrderService) && registersOrders ? Registered :
                        serviceType == typeof(BrokenDependency) ? throw new InvalidOperationException("The container failed to create BrokenDependency.") :
                        null);

                    public bool TryResolve(TestParameter parameter, out object? value)
                    {
                        value = GetService(parameter.Type);
                        return value is not null;
                    }

                    public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context) => new(this);

                    public ValueTask DisposeAsync() => default;
                }
            }

            public sealed class OrdersBootstrap : ITestContainerBootstrap
            {
                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => new(new ServiceBootstrap.ShopContainer(true, context.Overrides));
            }

            public partial class NoContainerTests
            {
                [VerifyTest]
                public void Constructs_with_the_mock([Mock] IClock clock, OrderService sut, TestContext context)
                {
                    Verify(ReferenceEquals(sut.Clock, clock));
                    Verify(sut.Retries == 3);
                    Verify(context.Parameters[1].CanConstruct);
                    Verify(!context.Parameters[0].CanConstruct);
                }

                [VerifyTest]
                public void Misses_a_dependency(OrderService sut) => Verify(sut is not null);

                [VerifyTest]
                public void Constructs_with_a_keyed_mock([Mock][FromKeyedServices("backup")] IClock clock, KeyedService sut) =>
                    Verify(ReferenceEquals(sut.Clock, clock));

                [VerifyTest]
                public void Constructs_with_built_in_values(Reporter sut, TestContext context, CancellationToken token)
                {
                    Verify(ReferenceEquals(sut.Context, context));
                    Verify(ReferenceEquals(sut.Output, context.Output));
                    Verify(sut.Token == token);
                }

                [VerifyTest]
                public void Shares_one_instance_per_type([Mock] IClock clock, OrderService first, OrderService second) =>
                    Verify(ReferenceEquals(first, second));

                [VerifyTest]
                public void Uses_the_default_value(OrderService? sut = null) => Verify(sut is null);

                [VerifyTest]
                public void Constructor_throws(Broken sut) => Verify(sut is not null);

                [VerifyTest]
                public void Uses_a_ledger(Ledger ledger) => Verify(!ledger.Disposed);

                [VerifyTest]
                public void The_last_ledger_is_disposed() => Verify(Ledger.Last is { Disposed: true });

                [VerifyTest]
                public void Does_not_construct_a_class_with_a_required_member(WithRequired sut) => Verify(sut is not null);

                [VerifyTest]
                public void Does_not_construct_a_framework_class(System.Text.StringBuilder builder) => Verify(builder is not null);
            }

            public sealed partial class ConstructorTests([Mock] IClock clock, OrderService sut)
            {
                [VerifyTest]
                public void Constructor_and_method_share_the_instance(OrderService same)
                {
                    Verify(ReferenceEquals(sut, same));
                    Verify(ReferenceEquals(sut.Clock, clock));
                }
            }

            [Container<ServiceBootstrap>]
            public partial class ContainerTests
            {
                [VerifyTest]
                public void Takes_a_dependency_from_the_container(OrderService sut) =>
                    Verify(ReferenceEquals(sut.Clock, ServiceBootstrap.Clock));

                [VerifyTest]
                public void Takes_the_mock_before_the_container([Mock] IClock clock, OrderService sut) =>
                    Verify(ReferenceEquals(sut.Clock, clock));

                [VerifyTest]
                public void Container_throws_for_a_dependency(NeedsBroken sut) => Verify(sut is not null);
            }

            [Container<OrdersBootstrap>]
            public partial class RegisteredTests
            {
                [VerifyTest]
                public void Uses_the_container_instance([Mock] IClock clock, OrderService sut)
                {
                    Verify(ReferenceEquals(sut, ServiceBootstrap.Registered));
                    Verify(sut.Retries == 9);
                }
            }
        }
        """;

    private static readonly Lazy<Dictionary<string, Func<Task<IReadOnlyList<Exception>>>>> Loaded =
        new(() => Registrations.Load(Tests, rewrite: false, new MockGenerator(), new TestGenerator()));

    [VerifyTest]
    [Row("Constructs_with_the_mock")]
    [Row("Constructs_with_a_keyed_mock")]
    [Row("Constructs_with_built_in_values")]
    [Row("Shares_one_instance_per_type")]
    [Row("Uses_the_default_value")]
    [Row("Constructor_and_method_share_the_instance")]
    [Row("Takes_a_dependency_from_the_container")]
    [Row("Takes_the_mock_before_the_container")]
    [Row("Uses_the_container_instance")]
    public async Task The_test_passes(string name) => Assert.Empty(await Run(name));

    [VerifyTest]
    public async Task A_missing_dependency_names_the_parameter_and_the_dependency()
    {
        var failure = Assert.Single(await Run("Misses_a_dependency"));

        Assert.Equal(
            "Test parameter 'sut' of type Shop.OrderService has no value. The runner constructs Shop.OrderService, and its constructor parameter " +
            "'clock' of type Shop.IClock has no value. The providers tried were: the test's [Mock] parameters and overrides, " +
            "the container (none, because no [Container<T>] applies), built-in values (CancellationToken, TestContext, ITestOutput). " +
            "It has no default value. Add a [Mock] parameter of type Shop.IClock to the test, or register Shop.IClock in the test's container.",
            failure.Message);
    }

    [VerifyTest]
    public async Task A_constructor_that_throws_fails_the_test_with_its_exception()
    {
        var failure = Assert.Single(await Run("Constructor_throws"));

        Assert.Equal(
            "Test parameter 'sut' of type Shop.Broken has no value, because the constructor of Shop.Broken threw InvalidOperationException: Broken cannot be built.",
            failure.Message);
        Assert.Equal("Broken cannot be built.", failure.InnerException?.Message);
    }

    [VerifyTest]
    public async Task A_container_that_throws_for_a_dependency_fails_the_test_with_its_exception()
    {
        var failure = Assert.Single(await Run("Container_throws_for_a_dependency"));

        Assert.Equal(
            "Test parameter 'sut' of type Shop.NeedsBroken has no value. The runner constructs Shop.NeedsBroken, and the container (ShopContainer) threw " +
            "InvalidOperationException for its constructor parameter 'dependency' of type Shop.BrokenDependency: The container failed to create BrokenDependency.",
            failure.Message);
        Assert.Equal("The container failed to create BrokenDependency.", failure.InnerException?.Message);
    }

    [VerifyTest]
    public async Task The_runner_disposes_an_instance_it_constructed_after_the_test()
    {
        Assert.Empty(await Run("Uses_a_ledger"));
        Assert.Empty(await Run("The_last_ledger_is_disposed"));
    }

    [VerifyTest]
    [Row("Does_not_construct_a_class_with_a_required_member", "WithRequired")]
    [Row("Does_not_construct_a_framework_class", "System.Text.StringBuilder")]
    public async Task A_class_the_runner_cannot_construct_has_no_value(string name, string type)
    {
        var failure = Assert.Single(await Run(name));

        Assert.StartsWith("Test parameter '", failure.Message);
        Assert.Contains(type + " has no value. The providers tried were: ", failure.Message);
    }

    private static Task<IReadOnlyList<Exception>> Run(string name) =>
        Loaded.Value.Single(test => test.Key.Contains("." + name + "(", StringComparison.Ordinal)).Value();
}
