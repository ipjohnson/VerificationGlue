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
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;
        using static VerificationGlue.VerifySyntax;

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
                    Verify(probe.AtConstruction == context);
                    Verify(probe.Read() == context);
                    await Task.Yield();
                    Verify(probe.Read() == context);
                    await Task.Delay(1).ConfigureAwait(false);
                    Verify(probe.Read() == context);
                    Verify(await Task.Run(() => probe.Read()) == context);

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
                    Verify(await CurrentWasNullAfterTheTestEnded!);
                    Verify(probe.Read() == context);
                }
            }

            [Container<TestBootstrap>]
            public partial class TestScopedTests
            {
                [VerifyTest]
                public void A_test_container_is_built_for_the_test(BuiltFor builtFor, TestContext context)
                {
                    Verify(builtFor.Test == context);
                    Verify(context.TestClass == typeof(TestScopedTests));
                    Verify(context.Method is null);
                    Verify(context.IsRunning);
                }
            }

            [Container<SharedBootstrap>(Scope = ContainerScope.Class)]
            public partial class ClassScopedTests
            {
                [VerifyTest]
                public void A_class_container_is_built_for_no_test([Mock] IClock clock, BuiltFor builtFor, TestContext context)
                {
                    Verify(SharedBootstrap.Builds == 1);
                    Verify(SharedBootstrap.BuiltFor is null);
                    Verify(SharedBootstrap.CurrentDuringBuild is null);
                    Verify(builtFor.Test == context);
                }
            }

            [Container<TestBootstrap>]
            public partial class NarrowestTests
            {
                [VerifyTest]
                [Container<MarkerBootstrap>]
                public void The_method_container_wins(Marker marker) => Verify(marker is not null);
            }

            [ShopContainer]
            public partial class DerivedAttributeTests
            {
                [VerifyTest]
                public void A_derived_attribute_builds_with_its_bootstrap(Marker marker) => Verify(marker is not null);
            }

            [Container<ExplicitBootstrap>]
            public partial class ExplicitTests
            {
                [VerifyTest]
                public void An_explicit_build_method_is_called(Marker marker) => Verify(marker is not null);
            }

            [Container<NotABootstrap>]
            public partial class NotABootstrapTests
            {
                [VerifyTest]
                public void Fails_before_it_runs(Marker marker) => Verify(false);
            }

            [Container<TestBootstrap>]
            public partial class TakesNothingTests
            {
                [VerifyTest]
                public void Built_in_values_build_no_container(TestContext context, CancellationToken token, ITestOutput output)
                {
                    Verify(context.Container is null);
                    Verify(context.Services is null);
                    Verify(context.Method is null);
                }

                [VerifyTest]
                [Row(3)]
                public void A_row_value_builds_no_container(int count, TestContext context) => Verify(context.Services is null);

                [VerifyTest]
                public static void A_static_test_without_parameters_builds_no_container() => Verify(TestContext.Current!.Services is null);

                [VerifyTest]
                public void A_service_builds_the_container(BuiltFor builtFor, TestContext context) => Verify(context.Services is not null);

                [VerifyTest]
                public void A_mock_builds_the_container([Mock] IClock clock, TestContext context) => Verify(context.Services is not null);

                [VerifyTest]
                public void A_parameter_with_a_default_value_builds_the_container(TestContext context, string name = "x") => Verify(context.Services is not null);

                [VerifyTest]
                [Container<MarkerBootstrap>]
                public void A_container_on_the_method_builds_it(TestContext context) => Verify(context.Services?.GetService(typeof(Marker)) is not null);
            }

            [Container<TestBootstrap>]
            public partial class ConstructorServiceTests(BuiltFor builtFor)
            {
                [VerifyTest]
                public void A_constructor_service_builds_the_container(TestContext context) => Verify(builtFor.Test == context);
            }

            [Container<TestBootstrap>]
            public partial class ConstructorBuiltInTests(TestContext context)
            {
                [VerifyTest]
                public void A_constructor_built_in_value_builds_no_container() => Verify(context.Services is null);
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
                    Verify(context.Services is null);
                    Verify(ClassCountingBootstrap.Builds == 0);
                }

                [VerifyTest]
                public void Then_a_service_builds_the_class_container(BuiltFor builtFor, TestContext context)
                {
                    Verify(builtFor.Test == context);
                    Verify(ClassCountingBootstrap.Builds == 1);
                }
            }

            public static class ManualTests
            {
                public static void Run(TestContext context)
                {
                    if (context.Method?.Name != nameof(Run) || context.TestClass != typeof(ManualTests) ||
                        context.Container is null || TestContext.Current != context)
                    {
                        throw new InvalidOperationException("The manual descriptor's binding or method lookup was not used.");
                    }
                }

                [ModuleInitializer]
                internal static void Register() =>
                    TestRegistry.Add(new TestDescriptor(
                        "Shop.ManualTests.Run(VerificationGlue.Tests.TestContext)",
                        static _ => "Run",
                        [],
                        typeof(ManualTests),
                        "Shop",
                        "ManualTests",
                        "Run",
                        "System.Void",
                        "",
                        1,
                        static () => [],
                        static () => [],
                        [],
                        [],
                        null,
                        static (context, _) =>
                        {
                            Run(context);
                            return default;
                        },
                        method: static () => typeof(ManualTests).GetMethod(
                            "Run",
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly,
                            new Type[] { typeof(TestContext) })!,
                        container: new TestContainerBinding(static context => TestBootstrap.BuildAsync(context), supportsChildOverrides: false)));
            }
        }
        """;

    private static readonly Lazy<Dictionary<string, Func<Task<IReadOnlyList<Exception>>>>> Loaded =
        new(() => Registrations.Load(Tests, rewrite: false, new MockGenerator(), new TestGenerator()));

    [VerifyTest]
    public async Task A_service_reads_the_current_test_on_its_thread_and_after_an_await_and_null_after_it_ends()
    {
        // The tests share static state, so they run in this order on one load.
        var tests = Registrations.Load(Tests, rewrite: false, new MockGenerator(), new TestGenerator());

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
    public async Task A_descriptor_binding_without_a_container_attribute_builds_a_test_container_and_its_method_lookup_is_the_method()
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
        var tests = Registrations.Load(Tests, rewrite: false, new MockGenerator(), new TestGenerator());

        Assert.Empty(await Run(tests, "First_takes_nothing"));
        Assert.Empty(await Run(tests, "Then_a_service_builds_the_class_container"));
    }

    private const string AssemblyTests = """
        using VerificationGlue.Tests;
        using static VerificationGlue.VerifySyntax;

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
                    Verify(context.Services is null);
                    Verify(CountingBootstrap.Builds == 0);
                }
            }

            public partial class SecondTests
            {
                [VerifyTest]
                public void Takes_nothing_either(TestContext context)
                {
                    Verify(context.Services is null);
                    Verify(CountingBootstrap.Builds == 0);
                }

                [VerifyTest]
                public void Takes_a_service(Service service, TestContext context)
                {
                    Verify(context.Services is not null);
                    Verify(CountingBootstrap.Builds == 1);
                }
            }
        }
        """;

    [VerifyTest]
    public async Task An_assembly_container_is_built_for_no_test_until_one_takes_from_it()
    {
        var tests = Registrations.Load(AssemblyTests, rewrite: false, new TestGenerator());

        Assert.Empty(await Run(tests, "Takes_nothing"));
        Assert.Empty(await Run(tests, "Takes_nothing_either"));
        Assert.Empty(await Run(tests, "Takes_a_service"));
    }

    private static Task<IReadOnlyList<Exception>> Run(Dictionary<string, Func<Task<IReadOnlyList<Exception>>>> tests, string name) =>
        tests.Single(test => test.Key.Contains(name + "(", StringComparison.Ordinal)).Value();
}
