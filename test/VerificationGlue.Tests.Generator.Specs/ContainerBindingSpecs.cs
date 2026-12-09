using VerificationGlue.Mocks.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// The generated <c>TestContainerBinding</c> builds each test's container, and the runner sets
/// <c>TestContext.Current</c> and <c>TestContainerContext.Test</c> for the container and its services.
/// </summary>
public class ContainerBindingSpecs
{
    private const string Tests = """
        using System.Runtime.CompilerServices;
        using VerificationGlue.Fluent;
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;

        namespace Shop
        {
            /// <summary>A service that reads the current test when the container creates it and when it is asked.</summary>
            public sealed class Probe
            {
                public TestContext? AtConstruction { get; } = TestContext.Current;

                public TestContext? Read() => TestContext.Current;
            }

            /// <summary>The test that the container was built for, from <c>TestContainerContext.Test</c>.</summary>
            public sealed class BuiltFor(TestContext? test)
            {
                public TestContext? Test { get; } = test;
            }

            public sealed class Marker;

            public interface IClock { DateTime Now { get; } }

            public sealed class Container(TestContainerContext context, bool marker = false) : ITestContainer, IServiceProvider
            {
                private readonly BuiltFor _builtFor = new(context.Test);

                public IServiceProvider Services => this;

                public object? GetService(Type type) =>
                    type == typeof(Probe) ? new Probe()
                    : type == typeof(BuiltFor) ? _builtFor
                    : type == typeof(Marker) && marker ? new Marker()
                    : context.Overrides.LastOrDefault(entry => entry.ServiceType == type)?.Instance;

                public bool TryResolve(TestParameter parameter, out object? value)
                {
                    value = GetService(parameter.Type);
                    return value is not null;
                }

                public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext child) => new(new Container(child, marker));

                public ValueTask DisposeAsync() => default;
            }

            public sealed class TestBootstrap : ITestContainerBootstrap
            {
                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => new(new Container(context));
            }

            public sealed class MarkerBootstrap : ITestContainerBootstrap
            {
                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => new(new Container(context, marker: true));
            }

            public sealed class SharedBootstrap : ITestContainerBootstrap, ISupportsChildOverrides
            {
                public static int Builds { get; private set; }

                public static TestContext? BuiltFor { get; private set; }

                public static TestContext? CurrentDuringBuild { get; private set; }

                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
                {
                    Builds++;
                    BuiltFor = context.Test;
                    CurrentDuringBuild = TestContext.Current;
                    return new(new Container(context));
                }
            }

            public sealed class ExplicitBootstrap : ITestContainerBootstrap
            {
                static ValueTask<ITestContainer> ITestContainerBootstrap.BuildAsync(TestContainerContext context) => new(new Container(context, marker: true));
            }

            public sealed class NotABootstrap;

            public sealed class ShopContainerAttribute : ContainerAttribute<MarkerBootstrap>;

            [Container<TestBootstrap>]
            public partial class CurrentTests
            {
                public static Task<bool>? CurrentWasNullAfterTheTestEnded { get; private set; }

                [VerifyTest]
                public async Task Current_is_the_test_on_its_thread_and_after_an_await(Probe probe, TestContext context)
                {
                    probe.AtConstruction.Should().BeSameAs(context);
                    probe.Read().Should().BeSameAs(context);
                    await Task.Yield();
                    probe.Read().Should().BeSameAs(context);
                    await Task.Delay(1).ConfigureAwait(false);
                    probe.Read().Should().BeSameAs(context);
                    (await Task.Run(() => probe.Read())).Should().BeSameAs(context);

                    // Task.Run copies this flow, so only IsRunning can make Current null here.
                    CurrentWasNullAfterTheTestEnded = Task.Run(async () =>
                    {
                        while (context.IsRunning)
                        {
                            await Task.Delay(1);
                        }

                        return probe.Read() is null;
                    });
                }

                [VerifyTest]
                public async Task Current_is_null_after_the_test_ends(Probe probe, TestContext context)
                {
                    (await CurrentWasNullAfterTheTestEnded!).Should().BeTrue();
                    probe.Read().Should().BeSameAs(context);
                }
            }

            [Container<TestBootstrap>]
            public partial class TestScopedTests
            {
                [VerifyTest]
                public void A_test_container_is_built_for_the_test(BuiltFor builtFor, TestContext context)
                {
                    builtFor.Test.Should().BeSameAs(context);
                    context.TestClass.Should().Be(typeof(TestScopedTests));
                    context.Method.Should().BeNull();
                    context.IsRunning.Should().BeTrue();
                }
            }

            [Container<SharedBootstrap>(Scope = ContainerScope.Class)]
            public partial class ClassScopedTests
            {
                [VerifyTest]
                public void A_class_container_is_built_for_no_test([Mock] IClock clock, BuiltFor builtFor, TestContext context)
                {
                    SharedBootstrap.Builds.Should().Be(1);
                    SharedBootstrap.BuiltFor.Should().BeNull();
                    SharedBootstrap.CurrentDuringBuild.Should().BeNull();
                    builtFor.Test.Should().BeSameAs(context);
                }
            }

            [Container<TestBootstrap>]
            public partial class NarrowestTests
            {
                [VerifyTest]
                [Container<MarkerBootstrap>]
                public void The_method_container_wins(Marker marker) => marker.Should().NotBeNull();
            }

            [ShopContainer]
            public partial class DerivedAttributeTests
            {
                [VerifyTest]
                public void A_derived_attribute_builds_with_its_bootstrap(Marker marker) => marker.Should().NotBeNull();
            }

            [Container<ExplicitBootstrap>]
            public partial class ExplicitTests
            {
                [VerifyTest]
                public void An_explicit_build_method_is_called(Marker marker) => marker.Should().NotBeNull();
            }

            [Container<NotABootstrap>]
            public partial class NotABootstrapTests
            {
                [VerifyTest]
                public void Fails_before_it_runs(Marker marker) => false.Should().BeTrue("the test must not run");
            }

            [Container<TestBootstrap>]
            public partial class TakesNothingTests
            {
                [VerifyTest]
                public void Built_in_values_build_no_container(TestContext context, CancellationToken token, ITestOutput output)
                {
                    context.Container.Should().BeNull();
                    context.Services.Should().BeNull();
                    context.Method.Should().BeNull();
                }

                [VerifyTest]
                [Row(3)]
                public void A_row_value_builds_no_container(int count, TestContext context) => context.Services.Should().BeNull();

                [VerifyTest]
                public static void A_static_test_without_parameters_builds_no_container() => TestContext.Current!.Services.Should().BeNull();

                [VerifyTest]
                public void A_service_builds_the_container(BuiltFor builtFor, TestContext context) => context.Services.Should().NotBeNull();

                [VerifyTest]
                public void A_mock_builds_the_container([Mock] IClock clock, TestContext context) => context.Services.Should().NotBeNull();

                [VerifyTest]
                public void A_parameter_with_a_default_value_builds_the_container(TestContext context, string name = "x") => context.Services.Should().NotBeNull();

                [VerifyTest]
                [Container<MarkerBootstrap>]
                public void A_container_on_the_method_builds_it(TestContext context) => (context.Services?.GetService(typeof(Marker))).Should().NotBeNull();
            }

            [Container<TestBootstrap>]
            public partial class ConstructorServiceTests(BuiltFor builtFor)
            {
                [VerifyTest]
                public void A_constructor_service_builds_the_container(TestContext context) => builtFor.Test.Should().BeSameAs(context);
            }

            [Container<TestBootstrap>]
            public partial class ConstructorBuiltInTests(TestContext context)
            {
                [VerifyTest]
                public void A_constructor_built_in_value_builds_no_container() => context.Services.Should().BeNull();
            }

            public sealed class ClassCountingBootstrap : ITestContainerBootstrap, ISupportsChildOverrides
            {
                public static int Builds;

                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
                {
                    Interlocked.Increment(ref Builds);
                    return new(new Container(context));
                }
            }

            [Container<ClassCountingBootstrap>(Scope = ContainerScope.Class)]
            public partial class ClassScopeTakesNothingTests
            {
                [VerifyTest]
                public void First_takes_nothing(TestContext context)
                {
                    context.Services.Should().BeNull();
                    ClassCountingBootstrap.Builds.Should().Be(0);
                }

                [VerifyTest]
                public void Then_a_service_builds_the_class_container(BuiltFor builtFor, TestContext context)
                {
                    builtFor.Test.Should().BeSameAs(context);
                    ClassCountingBootstrap.Builds.Should().Be(1);
                }
            }

            public static class ManualTests
            {
                public static void Run(TestContext context)
                {
                    if (context.Method?.Name != nameof(Run) || context.TestClass != typeof(ManualTests) ||
                        context.Container is null || TestContext.Current != context)
                    {
                        throw new InvalidOperationException("The manual registration's binding or method lookup was not used.");
                    }
                }

                [ModuleInitializer]
                internal static void Register() =>
                    TestRegistry.AddClass(
                        new TestClassInfo(
                            typeof(ManualTests),
                            "Shop",
                            "ManualTests",
                            "",
                            [
                                new(
                                    "Run",
                                    "Shop.ManualTests.Run(VerificationGlue.Tests.TestContext)",
                                    TestReturn.Void,
                                    1,
                                    [],
                                    new TestSettings(container: new TestContainerBinding(static context => TestBootstrap.BuildAsync(context), supportsChildOverrides: false)),
                                    isStatic: true),
                            ]),
                        new Hooks());

                private sealed class Hooks : TestClassHooks
                {
                    public override ValueTask Invoke(int method, TestContext context, object? instance)
                    {
                        Run(context);
                        return default;
                    }

                    public override System.Reflection.MethodInfo? Method(int method) => typeof(ManualTests).GetMethod(
                        "Run",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly,
                        new Type[] { typeof(TestContext) });
                }
            }
        }
        """;

    private static readonly Lazy<Dictionary<string, Func<Task<IReadOnlyList<Exception>>>>> Loaded =
        new(() => Registrations.Load(Tests, new MockGenerator(), new TestGenerator()));

    [VerifyTest]
    public async Task A_service_reads_the_current_test_on_its_thread_and_after_an_await_and_null_after_it_ends()
    {
        // The tests share static state, so they run in this order on one load.
        var tests = Registrations.Load(Tests, new MockGenerator(), new TestGenerator());

        Assert.Empty(await Run(tests, "Current_is_the_test_on_its_thread_and_after_an_await"));
        Assert.Empty(await Run(tests, "Current_is_null_after_the_test_ends"));
    }

    [VerifyTest]
    public async Task A_bootstrap_gets_the_test_for_a_test_container_and_null_for_a_class_container()
    {
        Assert.Empty(await Run(Loaded.Value, "A_test_container_is_built_for_the_test"));
        Assert.Empty(await Run(Loaded.Value, "A_class_container_is_built_for_no_test"));
    }

    [VerifyTest]
    public async Task The_narrowest_container_attribute_names_the_bootstrap()
    {
        Assert.Empty(await Run(Loaded.Value, "The_method_container_wins"));
        Assert.Empty(await Run(Loaded.Value, "A_derived_attribute_builds_with_its_bootstrap"));
    }

    [VerifyTest]
    public async Task A_bootstrap_that_implements_BuildAsync_explicitly_still_builds()
    {
        Assert.Empty(await Run(Loaded.Value, "An_explicit_build_method_is_called"));
    }

    [VerifyTest]
    public async Task A_container_type_that_is_not_a_bootstrap_fails_the_test_before_it_runs()
    {
        var failure = Assert.Single(await Run(Loaded.Value, "Fails_before_it_runs"));

        Assert.IsType<InvalidOperationException>(failure);
        Assert.StartsWith("VGT0009: The test's container NotABootstrap cannot be built", failure.Message);
    }

    [VerifyTest]
    public async Task A_registered_binding_without_a_container_attribute_builds_a_test_container_and_its_method_lookup_is_the_method()
    {
        Assert.Empty(await Run(Loaded.Value, "ManualTests.Run"));
    }

    [VerifyTest]
    [Row("Built_in_values_build_no_container")]
    [Row("A_row_value_builds_no_container")]
    [Row("A_static_test_without_parameters_builds_no_container")]
    [Row("A_constructor_built_in_value_builds_no_container")]
    public async Task A_test_that_takes_only_row_and_built_in_values_builds_no_container(string test)
    {
        Assert.Empty(await Run(Loaded.Value, test));
    }

    [VerifyTest]
    [Row("A_service_builds_the_container")]
    [Row("A_mock_builds_the_container")]
    [Row("A_parameter_with_a_default_value_builds_the_container")]
    [Row("A_constructor_service_builds_the_container")]
    [Row("A_container_on_the_method_builds_it")]
    public async Task A_test_that_takes_a_service_or_a_mock_or_names_its_container_builds_it(string test)
    {
        Assert.Empty(await Run(Loaded.Value, test));
    }

    [VerifyTest]
    public async Task A_class_container_is_built_when_the_first_test_that_takes_from_it_starts()
    {
        // The input tests read a build count, so they run in this order on a load of their own.
        var tests = Registrations.Load(Tests, new MockGenerator(), new TestGenerator());

        Assert.Empty(await Run(tests, "First_takes_nothing"));
        Assert.Empty(await Run(tests, "Then_a_service_builds_the_class_container"));
    }

    private const string AssemblyTests = """
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        [assembly: Container<Shop.CountingBootstrap>(Scope = ContainerScope.Assembly)]

        namespace Shop
        {
            public sealed class Service;

            public sealed class Container : ITestContainer, IServiceProvider
            {
                public IServiceProvider Services => this;

                public object? GetService(Type type) => type == typeof(Service) ? new Service() : null;

                public bool TryResolve(TestParameter parameter, out object? value)
                {
                    value = GetService(parameter.Type);
                    return value is not null;
                }

                public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext child) => new(new Container());

                public ValueTask DisposeAsync() => default;
            }

            public sealed class CountingBootstrap : ITestContainerBootstrap, ISupportsChildOverrides
            {
                public static int Builds;

                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
                {
                    Interlocked.Increment(ref Builds);
                    return new(new Container());
                }
            }

            public partial class FirstTests
            {
                [VerifyTest]
                public void Takes_nothing(TestContext context)
                {
                    context.Services.Should().BeNull();
                    CountingBootstrap.Builds.Should().Be(0);
                }
            }

            public partial class SecondTests
            {
                [VerifyTest]
                public void Takes_nothing_either(TestContext context)
                {
                    context.Services.Should().BeNull();
                    CountingBootstrap.Builds.Should().Be(0);
                }

                [VerifyTest]
                public void Takes_a_service(Service service, TestContext context)
                {
                    context.Services.Should().NotBeNull();
                    CountingBootstrap.Builds.Should().Be(1);
                }
            }
        }
        """;

    [VerifyTest]
    public async Task An_assembly_container_is_built_for_no_test_until_one_takes_from_it()
    {
        var tests = Registrations.Load(AssemblyTests, new TestGenerator());

        Assert.Empty(await Run(tests, "Takes_nothing"));
        Assert.Empty(await Run(tests, "Takes_nothing_either"));
        Assert.Empty(await Run(tests, "Takes_a_service"));
    }

    private static Task<IReadOnlyList<Exception>> Run(Dictionary<string, Func<Task<IReadOnlyList<Exception>>>> tests, string name) =>
        tests.Single(test => test.Key.Contains(name + "(", StringComparison.Ordinal)).Value();
}
