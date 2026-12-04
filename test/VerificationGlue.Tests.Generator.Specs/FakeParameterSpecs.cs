using VerificationGlue.Mocks.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A <c>[Fake&lt;TService&gt;]</c> parameter: the runner creates the hand-written fake, registers it as an
/// override for <c>TService</c>, and the test, the container and the class under test share the instance.
/// </summary>
public class FakeParameterSpecs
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

        namespace Shop
        {
            public interface IClock { DateTime Now { get; } }

            public sealed class SystemClock : IClock
            {
                public DateTime Now => DateTime.UtcNow;
            }

            /// <summary>A hand-written fake whose time the test sets.</summary>
            public sealed class FixedClock : IClock
            {
                public DateTime Now { get; set; } = new(2000, 1, 1);
            }

            /// <summary>A fake that only one test takes, so <see cref="Last"/> is the instance of that test.</summary>
            public sealed class DisposableClock : IClock, IDisposable
            {
                public static DisposableClock? Last { get; private set; }

                public DisposableClock() => Last = this;

                public DateTime Now => default;

                public bool Disposed { get; private set; }

                public void Dispose() => Disposed = true;
            }

            public sealed class BrokenClock : IClock
            {
                public BrokenClock() => throw new InvalidOperationException("BrokenClock cannot be built.");

                public DateTime Now => default;
            }

            public sealed class OrderService(IClock clock)
            {
                public IClock Clock { get; } = clock;

                public DateTime Stamp() => Clock.Now;
            }

            /// <summary>
            /// Resolves IClock and OrderService like a container: the newest override for the type and key first,
            /// then its own SystemClock, and an OrderService built from the IClock it resolves.
            /// </summary>
            public sealed class ShopBootstrap : ITestContainerBootstrap, ISupportsChildOverrides
            {
                public static SystemClock Clock { get; } = new();

                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => new(new ShopContainer(context.Overrides));

                private sealed class ShopContainer(IReadOnlyList<TestOverride> overrides) : ITestContainer, IServiceProvider
                {
                    public IServiceProvider Services => this;

                    public object? GetService(Type serviceType) => Get(serviceType, null);

                    private object? Get(Type serviceType, object? key) =>
                        overrides.LastOrDefault(entry => entry.ServiceType == serviceType && Equals(entry.Key, key))?.Instance ??
                        (serviceType == typeof(IClock) && key is null ? Clock :
                        serviceType == typeof(OrderService) ? new OrderService((IClock)Get(typeof(IClock), null)!) :
                        null);

                    public bool TryResolve(TestParameter parameter, out object? value)
                    {
                        value = Get(parameter.Type, parameter.ServiceKey);
                        return value is not null;
                    }

                    public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context) => new(new ShopContainer(context.Overrides));

                    public ValueTask DisposeAsync() => default;
                }
            }

            [Container<ShopBootstrap>]
            public partial class ContainerTests
            {
                [VerifyTest]
                public void The_container_returns_the_fake([Fake<IClock>] FixedClock clock, OrderService sut, IClock resolved, TestContext context)
                {
                    clock.Now = new DateTime(2026, 11, 17);

                    sut.Clock.Should().BeSameAs(clock);
                    resolved.Should().BeSameAs(clock);
                    context.Services!.GetService(typeof(IClock)).Should().BeSameAs(clock);
                    sut.Stamp().Should().Be(new DateTime(2026, 11, 17));
                }

                [VerifyTest]
                public void The_parameter_says_it_is_a_fake([Fake<IClock>] FixedClock clock, TestContext context)
                {
                    context.Parameters[0].IsFake.Should().BeTrue();
                    context.Parameters[0].IsMock.Should().BeFalse();
                    context.Parameters[0].FakeService.Should().Be(typeof(IClock));
                    context.Scope.Overrides.Single().ServiceType.Should().Be(typeof(IClock));
                }

                [VerifyTest]
                public void Two_parameters_share_one_fake([Fake<IClock>] FixedClock first, [Fake<IClock>] FixedClock second) =>
                    first.Should().BeSameAs(second);

                [VerifyTest]
                public void A_keyed_fake_is_registered_under_its_key([Fake<IClock>][FromKeyedServices("backup")] FixedClock clock, IClock unkeyed, TestContext context)
                {
                    unkeyed.Should().BeSameAs(ShopBootstrap.Clock);
                    var entry = context.Scope.Overrides.Single();
                    entry.ServiceType.Should().Be(typeof(IClock));
                    entry.Key.Should().Be("backup");
                }

                [VerifyTest]
                public void Uses_a_fake([Fake<IClock>] DisposableClock clock) => clock.Disposed.Should().BeFalse();

                [VerifyTest]
                public void The_last_fake_is_disposed() => (DisposableClock.Last?.Disposed).Should().BeTrue();

                [VerifyTest]
                public void A_fake_constructor_throws([Fake<IClock>] BrokenClock clock) => clock.Should().NotBeNull();

                [VerifyTest]
                public void A_mock_and_a_fake_of_one_service([Mock] IClock mock, [Fake<IClock>] FixedClock fake) => mock.Should().NotBeNull();
            }

            [Container<ShopBootstrap>(Scope = ContainerScope.Class)]
            public partial class SharedContainerTests
            {
                [VerifyTest]
                public void A_child_of_a_shared_container_returns_the_fake([Fake<IClock>] FixedClock clock, OrderService sut) =>
                    sut.Clock.Should().BeSameAs(clock);
            }

            public sealed partial class ConstructorTests([Fake<IClock>] FixedClock clock, OrderService sut)
            {
                [VerifyTest]
                public void The_class_under_test_gets_the_fake_without_a_container([Fake<IClock>] FixedClock same)
                {
                    clock.Should().BeSameAs(same);
                    sut.Clock.Should().BeSameAs(clock);
                }
            }
        }
        """;

    private static readonly Lazy<Dictionary<string, Func<Task<IReadOnlyList<Exception>>>>> Loaded =
        new(() => Registrations.Load(Tests, rewrite: false, new MockGenerator(), new TestGenerator()));

    [VerifyTest]
    [Row("The_container_returns_the_fake")]
    [Row("The_parameter_says_it_is_a_fake")]
    [Row("Two_parameters_share_one_fake")]
    [Row("A_keyed_fake_is_registered_under_its_key")]
    [Row("A_child_of_a_shared_container_returns_the_fake")]
    [Row("The_class_under_test_gets_the_fake_without_a_container")]
    public async Task The_test_passes(string name) => Assert.Empty(await Run(name));

    [VerifyTest]
    public async Task The_runner_disposes_the_fake_after_the_test()
    {
        Assert.Empty(await Run("Uses_a_fake"));
        Assert.Empty(await Run("The_last_fake_is_disposed"));
    }

    [VerifyTest]
    public async Task A_fake_constructor_that_throws_fails_the_test_with_its_exception()
    {
        var failure = Assert.Single(await Run("A_fake_constructor_throws"));

        Assert.Equal(
            "Test parameter 'clock' of type Shop.BrokenClock has no value, because the constructor of Shop.BrokenClock threw InvalidOperationException: BrokenClock cannot be built.",
            failure.Message);
        Assert.Equal("BrokenClock cannot be built.", failure.InnerException?.Message);
    }

    [VerifyTest]
    public async Task A_mock_and_a_fake_of_one_service_fail_the_test()
    {
        var failure = Assert.Single(await Run("A_mock_and_a_fake_of_one_service"));

        Assert.Equal(
            "Test parameter 'fake' of type Shop.FixedClock has no value, because the parameter 'mock' of type Shop.IClock already registers its mock for Shop.IClock. " +
            "Parameters share an instance only when each is a [Mock] of the same type or each is a [Fake<IClock>] of the same class.",
            failure.Message);
    }

    [VerifyTest]
    public async Task A_fake_the_runner_cannot_create_fails_the_test_with_VGT0016()
    {
        var tests = Registrations.Load(
            """
            using VerificationGlue.Tests;

            namespace Shop
            {
                public interface IClock { DateTime Now { get; } }

                public sealed class NeedsTime(DateTime now) : IClock
                {
                    public DateTime Now => now;
                }

                public partial class InvalidTests
                {
                    [VerifyTest]
                    public void Takes_a_fake_without_a_parameterless_constructor([Fake<IClock>] NeedsTime clock) { }
                }
            }
            """,
            rewrite: false,
            new TestGenerator());

        var failure = Assert.Single(await Assert.Single(tests).Value());

        Assert.Equal(
            "VGT0016: The runner cannot create the [Fake<IClock>] parameter 'clock', because Shop.NeedsTime has no accessible constructor that takes no arguments.",
            failure.Message);
    }

    private static Task<IReadOnlyList<Exception>> Run(string name) =>
        Loaded.Value.Single(test => test.Key.Contains("." + name + "(", StringComparison.Ordinal)).Value();
}
