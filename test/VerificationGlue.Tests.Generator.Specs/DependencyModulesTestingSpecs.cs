using VerificationGlue.Generators.Testing;
using Microsoft.CodeAnalysis;
using VerificationGlue.Mocks.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// The Testing mode: with DependencyModules.Testing 1.8.0 referenced, <c>ModuleTestComposition</c> builds a
/// module container, so DependencyModules.Testing's attributes apply as they do under DependencyModules.xUnit.
/// Each test of the input names the DependencyModules.xUnit or DependencyModules.NUnit test of
/// ipjohnson/DependencyModules v1.8.0 that it repeats, and expects the same result.
/// </summary>
public class DependencyModulesTestingSpecs
{
    internal const string Tests = """
        using System.Reflection;
        using DependencyModules.Runtime.Attributes;
        using DependencyModules.Runtime.Interfaces;
        using DependencyModules.Testing.Attributes;
        using DependencyModules.Testing.Attributes.Interfaces;
        using DependencyModules.Testing.Impl;
        using Microsoft.Extensions.DependencyInjection;
        using Microsoft.Extensions.Logging;
        using Shop;
        using VerificationGlue.Fluent;
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;
        using MockAttribute = VerificationGlue.Mocks.MockAttribute;

        namespace Shop.Tests
        {
            public sealed class FixedClock : IClock
            {
                public DateTime Now => new(2030, 1, 1);
            }

            // integ-tests/SutProject.NUnitTests/TestExportTests.cs
            [SutModule]
            public partial class TestExportTests
            {
                [VerifyTest]
                [TestExport(typeof(IClock), Implementation = typeof(FixedClock))]
                public void Overrides_a_registration_for_one_test(IClock clock)
                {
                    clock.Should().BeOfType<FixedClock>();
                }

                [VerifyTest]
                public void The_override_does_not_leak_into_the_next_test(IClock clock)
                {
                    clock.Should().BeOfType<SystemClock>();
                }

                [VerifyTest]
                [TestExport(typeof(IClock), Implementation = typeof(FixedClock), Lifetime = ServiceLifetime.Singleton)]
                public void Honours_the_lifetime_it_is_given(IClock first, IServiceProvider services)
                {
                    services.GetRequiredService<IClock>().Should().BeSameAs(first);
                }
            }

            // A [Mock] is an override, which ModuleTestComposition registers after the setup attributes.
            [SutModule]
            [TestExport(typeof(IClock), Implementation = typeof(FixedClock))]
            public partial class TestExportAndMockTests
            {
                [VerifyTest]
                public void The_module_service_receives_the_export(OrderService sut)
                {
                    sut.Create().Should().Be(new DateTime(2030, 1, 1));
                }

                [VerifyTest]
                public void A_mock_beats_the_export([Mock] IClock clock, OrderService sut)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 28));

                    sut.Create().Should().Be(new DateTime(2026, 11, 28));
                }
            }

            public sealed record InjectModel(IClock Clock, string StringValue);

            // integ-tests/SutProject.Tests/TestFramework/InjectValueTests.cs
            [SutModule]
            public partial class InjectValueTests
            {
                [VerifyTest]
                public void Inject_test_value([InjectValues("Hello World!")] InjectModel injectModel)
                {
                    injectModel.Should().NotBeNull();
                    injectModel!.Clock.Should().BeOfType<SystemClock>();
                    injectModel.StringValue.Should().Be("Hello World!");
                }
            }

            // integ-tests/SutProject.Tests/EnvironmentTests/EnvironmentSeedingTests.cs
            [SutModule]
            public partial class EnvironmentSeedingTests
            {
                [VerifyTest]
                [Environment("Staging")]
                public void A_gated_registration_applies_under_the_seeded_environment(IServiceProvider provider)
                {
                    provider.GetService<IAudit>().Should().BeOfType<StagingAudit>();
                }

                [VerifyTest]
                public void The_same_registration_is_absent_without_a_seed(IServiceProvider provider)
                {
                    provider.GetService<IAudit>().Should().BeNull();
                }
            }

            [SutModule]
            [Environment("outer-environment")]
            public partial class EnvironmentSeedingPrecedenceTests
            {
                [VerifyTest]
                public void A_class_level_seed_applies(IModuleEnvironment environment)
                {
                    environment.EnvironmentName.Should().Be("outer-environment");
                }

                [VerifyTest]
                [Environment("inner-environment")]
                public void The_methods_seed_beats_the_classes(IModuleEnvironment environment)
                {
                    environment.EnvironmentName.Should().Be("inner-environment");
                }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public sealed class SeedOrdersAttribute(int count) : Attribute, ITestStartupAttribute
            {
                public Task StartupAsync(ITestMethodContext testMethod, IServiceProvider serviceProvider)
                {
                    var store = serviceProvider.GetRequiredService<IOrderStore>();
                    for (var i = 0; i < count; i++)
                    {
                        store.Save(DateTime.MinValue);
                    }

                    return Task.CompletedTask;
                }
            }

            // integ-tests/SutProject.Tests/TestFramework/CurrentTestTests.cs, RecordCurrentTestAtStartupAttribute
            [AttributeUsage(AttributeTargets.Method)]
            public sealed class RecordCurrentTestAtStartupAttribute : Attribute, ITestStartupAttribute
            {
                public static bool Recorded { get; private set; }

                public static object? Key { get; private set; }

                public static Assembly? Assembly { get; private set; }

                public static string? Method { get; private set; }

                public Task StartupAsync(ITestMethodContext testMethod, IServiceProvider serviceProvider)
                {
                    Key = CurrentTest.Key;
                    Assembly = CurrentTest.Assembly;
                    Method = testMethod.Method.Name;
                    Recorded = true;
                    return Task.CompletedTask;
                }
            }

            [SutModule]
            public partial class StartupTests
            {
                [VerifyTest]
                [SeedOrders(3)]
                public void The_startup_attribute_runs_against_the_built_container(IOrderStore store, OrderService sut)
                {
                    store.Count.Should().Be(3);
                    sut.Orders.Should().Be(3);
                }

                // DependencyModules.xUnit builds a container before xUnit runs its test, so CurrentTest.Key is null
                // there. VerificationGlue builds it inside the test, so the hook sees the running test.
                [VerifyTest]
                [RecordCurrentTestAtStartup]
                public void The_startup_attribute_sees_the_test_method(TestContext context)
                {
                    RecordCurrentTestAtStartupAttribute.Recorded.Should().BeTrue();
                    RecordCurrentTestAtStartupAttribute.Method.Should().Be(nameof(The_startup_attribute_sees_the_test_method));
                    RecordCurrentTestAtStartupAttribute.Key.Should().BeSameAs(context);
                    RecordCurrentTestAtStartupAttribute.Assembly.Should().Be(typeof(StartupTests).Assembly);
                }
            }

            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public sealed class CountStartupAttribute : Attribute, ITestStartupAttribute
            {
                public static readonly List<string> Ran = new();

                public Task StartupAsync(ITestMethodContext testMethod, IServiceProvider serviceProvider)
                {
                    lock (Ran)
                    {
                        Ran.Add(testMethod.Method.Name);
                    }

                    return Task.CompletedTask;
                }
            }

            // DependencyModules.xUnit builds a container only for a [ModuleTest]. VerificationGlue builds one
            // for a test that takes a service or a [Mock], or names a module, a container or a testing attribute.
            [SutModule]
            [CountStartup]
            public partial class TakesNothingTests
            {
                [VerifyTest]
                public void Takes_nothing_and_runs_no_startup(TestContext context)
                {
                    context.Services.Should().BeNull();
                    CountStartupAttribute.Ran.Should().NotContain(nameof(Takes_nothing_and_runs_no_startup));
                }

                [VerifyTest]
                public void A_service_provider_keeps_the_container(IServiceProvider services, TestContext context)
                {
                    context.Services.Should().NotBeNull();
                    CountStartupAttribute.Ran.Should().Contain(nameof(A_service_provider_keeps_the_container));
                }

                [VerifyTest]
                [SutModule]
                public void A_module_attribute_on_the_method_keeps_the_container(TestContext context)
                {
                    context.Services.Should().NotBeNull();
                    CountStartupAttribute.Ran.Should().Contain(nameof(A_module_attribute_on_the_method_keeps_the_container));
                }

                [VerifyTest]
                [Container<SutModule>]
                public void A_container_on_the_method_keeps_the_container(TestContext context) => context.Services.Should().NotBeNull();

                [VerifyTest]
                [CountStartup]
                public void A_testing_attribute_on_the_method_keeps_the_container(TestContext context) => context.Services.Should().NotBeNull();
            }

            [Container<SutModule>(Scope = ContainerScope.Class)]
            [CountStartup]
            public partial class ClassScopeTakesNothingTests
            {
                [VerifyTest]
                public void Takes_nothing_under_a_class_scope(TestContext context) => context.Services.Should().BeNull();

                [VerifyTest]
                public void A_mock_keeps_the_class_container([Mock] IClock clock, TestContext context) => context.Services.Should().NotBeNull();
            }

            public sealed class DisposalProbe : IDisposable
            {
                public static int Disposed;

                public void Dispose() => Interlocked.Increment(ref Disposed);
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class FailingStartupAttribute : Attribute, ITestStartupAttribute
            {
                public Task StartupAsync(ITestMethodContext testMethod, IServiceProvider serviceProvider)
                {
                    serviceProvider.GetRequiredService<DisposalProbe>();
                    throw new InvalidOperationException("The startup failed.");
                }
            }

            [SutModule]
            [TestExport(typeof(DisposalProbe), Lifetime = ServiceLifetime.Singleton)]
            public partial class FailureTests
            {
                [VerifyTest]
                [FailingStartup]
                public void A_failed_startup_fails_the_test_and_disposes_the_container()
                {
                }

                [VerifyTest]
                public void The_container_is_disposed_after_the_test(DisposalProbe probe)
                {
                }
            }

            public sealed record ProviderBuiltBy(string Scope);

            // integ-tests/SutProject.Tests/Customization/ServiceProviderBuilderPrecedenceTests.cs
            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
            public sealed class ScopeStampingProviderAttribute(string scope) : Attribute, IServiceProviderBuilderAttribute
            {
                public IServiceProvider BuildServiceProvider(ITestMethodContext testMethod, IServiceCollection serviceCollection)
                {
                    serviceCollection.AddSingleton(new ProviderBuiltBy(scope));
                    return serviceCollection.BuildServiceProvider();
                }
            }

            [SutModule]
            [ScopeStampingProvider("class")]
            public partial class ServiceProviderBuilderPrecedenceTests
            {
                [VerifyTest]
                [ScopeStampingProvider("method")]
                public void Method_beats_class(ProviderBuiltBy builtBy)
                {
                    builtBy.Scope.Should().Be("method");
                }

                [VerifyTest]
                public void Class_applies_when_the_method_declares_none(ProviderBuiltBy builtBy)
                {
                    builtBy.Scope.Should().Be("class");
                }
            }

            // integ-tests/SutProject.Tests/TestFramework/CurrentTestTests.cs
            [SutModule]
            public partial class CurrentTestTests
            {
                private static readonly List<object> RowKeys = new();

                [VerifyTest]
                public void Key_is_the_running_test(TestContext context)
                {
                    CurrentTest.Key.Should().BeSameAs(context);
                }

                [VerifyTest]
                public void Display_name_is_the_display_name(TestContext context)
                {
                    CurrentTest.DisplayName.Should().Be(context.DisplayName);
                }

                [VerifyTest]
                public void Assembly_is_the_assembly_of_the_test_class()
                {
                    CurrentTest.Assembly.Should().Be(typeof(CurrentTestTests).Assembly);
                }

                [VerifyTest]
                public void A_line_is_written_to_the_output_of_the_test()
                {
                    CurrentTest.TryWriteLine("written through CurrentTest").Should().BeTrue();
                }

                [VerifyTest]
                public void The_logger_provider_writes_to_the_output_of_the_test()
                {
                    new TestOutputLoggerProvider().CreateLogger("Shop.OrderService").LogInformation("Order {Id} accepted", 42);
                }

                [VerifyTest]
                [Row(1)]
                [Row(2)]
                public void Each_data_row_has_a_key_of_its_own(int row)
                {
                    var key = CurrentTest.Key;
                    key.Should().NotBeNull();
                    lock (RowKeys)
                    {
                        RowKeys.Any(earlier => ReferenceEquals(earlier, key)).Should().BeFalse();
                        RowKeys.Add(key!);
                    }
                }

                // The spec opens the gate after the test has finished.
                [VerifyTest]
                public void A_line_written_after_its_test_has_finished_is_dropped(ICurrentTestProvider provider)
                {
                    var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    var written = Task.Run(async () =>
                    {
                        await gate.Task;
                        return new[] { CurrentTest.TryWriteLine("written after the test finished"), provider.TryWriteLine("written after the test finished") };
                    });
                    AppContext.SetData("VG195.LateWrite", (gate, written));
                }

                // The container's provider is bound to its test, so it answers on a flow that did not inherit the test.
                [VerifyTest]
                public async Task The_container_provider_answers_on_a_flow_without_the_test(ICurrentTestProvider provider, TestContext context)
                {
                    Task<(object? Bound, object? Ambient)> read;
                    using (ExecutionContext.SuppressFlow())
                    {
                        read = Task.Run(() => (provider.Key, CurrentTest.Key));
                    }

                    var (bound, ambient) = await read;
                    bound.Should().BeSameAs(context);
                    ambient.Should().BeNull();
                }
            }

            public sealed class KeyedClockReader([FromKeyedServices("eu")] IClock clock)
            {
                public DateTime Now => clock.Now;
            }

            [DependencyModule(OnlyRealm = true)]
            public partial class KeyedClockModule : IServiceCollectionConfiguration
            {
                public void ConfigureServices(IServiceCollection services)
                {
                    services.AddKeyedSingleton<IClock, SystemClock>("eu");
                    services.AddTransient<KeyedClockReader>();
                }
            }

            [KeyedClockModule]
            public partial class KeyedMockTests
            {
                [VerifyTest]
                public void A_keyed_mock_reaches_the_service([Mock][FromKeyedServices("eu")] IClock clock, KeyedClockReader reader)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 28));

                    reader.Now.Should().Be(new DateTime(2026, 11, 28));
                }
            }

            public static class Seen
            {
                public static readonly List<IOrderStore> Stores = new();
                public static readonly List<IClock> Clocks = new();
                public static readonly List<IOrderStore> AssemblyStores = new();
                public static readonly List<IClock> Exports = new();
                public static readonly List<Greeting> Greetings = new();
            }

            [Container<SutModule>(Scope = ContainerScope.Class)]
            public partial class SharedStoreTests
            {
                [VerifyTest]
                public void First_saves_an_order([Mock] IClock clock, OrderService sut, [Shared] IOrderStore store)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 1));
                    sut.Create().Should().Be(new DateTime(2026, 11, 1));
                    Seen.Stores.Add(store);
                    Seen.Clocks.Add(clock);
                }

                [VerifyTest]
                public void Second_saves_an_order([Mock] IClock clock, OrderService sut, [Shared] IOrderStore store)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 2));
                    sut.Create().Should().Be(new DateTime(2026, 11, 2));
                    Seen.Stores.Add(store);
                    Seen.Clocks.Add(clock);
                }

                [VerifyTest]
                public void Without_Shared_a_test_gets_its_own_store(IOrderStore store)
                {
                    store.Count.Should().Be(0);
                    Seen.Stores.Should().NotContain(store);
                }
            }

            [Container<SutModule>(Scope = ContainerScope.Assembly)]
            public partial class FirstAssemblySharedTests
            {
                [VerifyTest]
                public void Records_the_store([Shared] IOrderStore store) => Seen.AssemblyStores.Add(store);
            }

            [Container<SutModule>(Scope = ContainerScope.Assembly)]
            public partial class SecondAssemblySharedTests
            {
                [VerifyTest]
                public void Records_the_store([Shared] IOrderStore store) => Seen.AssemblyStores.Add(store);
            }

            [Container<SutModule>(Scope = ContainerScope.Class)]
            [TestExport(typeof(IClock), Implementation = typeof(FixedClock), Shared = true)]
            public partial class SharedExportTests
            {
                [VerifyTest]
                public void First_records_the_clock(IClock clock) => Seen.Exports.Add(clock);

                [VerifyTest]
                public void Second_records_the_clock(IClock clock) => Seen.Exports.Add(clock);
            }

            [Container<GreetingModule>(Scope = ContainerScope.Class)]
            [GreetingModule("shared")]
            public partial class SharedModuleWithArgumentsTests
            {
                [VerifyTest]
                public void First_records_the_greeting([Shared] Greeting greeting) => Seen.Greetings.Add(greeting);

                [VerifyTest]
                public void Second_records_the_greeting([Shared] Greeting greeting) => Seen.Greetings.Add(greeting);
            }
        }
        """;

    private static System.Reflection.Assembly? s_input;

    private static readonly Lazy<Dictionary<string, Func<Task<(IReadOnlyList<Exception> Failures, string Output)>>>> Loaded = new(Load);

    /// <summary>
    /// Loads the input and installs its provider in <c>CurrentTest.Provider</c>. Every spec input that loads
    /// shares DependencyModules.Testing, so the generated <c>??=</c> keeps the provider of the first.
    /// </summary>
    private static Dictionary<string, Func<Task<(IReadOnlyList<Exception> Failures, string Output)>>> Load()
    {
        s_input = Registrations.Assembly(
            DependencyModulesSpecs.Sources(Tests),
            new Dictionary<string, string>(),
            [DependencyModulesSpecs.Shop.Value],
            DependencyModulesSpecs.References,
            DependencyModulesSpecs.Generators());
        var tests = Registrations.LoadOutcomes(s_input);
        var provider = Input().GetType("VerificationGlue.Tests.Generated.DependencyModulesCurrentTest", throwOnError: true)!;
        DependencyModules.Testing.Impl.CurrentTest.Provider =
            (DependencyModules.Testing.Attributes.Interfaces.ICurrentTestProvider)Activator.CreateInstance(provider, [null])!;
        return tests;
    }

    [VerifyTest]
    [Row("Overrides_a_registration_for_one_test")]
    [Row("The_override_does_not_leak_into_the_next_test")]
    [Row("Honours_the_lifetime_it_is_given")]
    [Row("The_module_service_receives_the_export")]
    [Row("A_mock_beats_the_export")]
    public async Task TestExport_registers_its_service_for_the_test(string test)
    {
        Assert.Empty((await Run(test)).Failures);
    }

    [VerifyTest]
    public async Task InjectValues_supplies_the_constructor_arguments_of_an_unregistered_class()
    {
        Assert.Empty((await Run("Inject_test_value")).Failures);
    }

    [VerifyTest]
    [Row("A_gated_registration_applies_under_the_seeded_environment")]
    [Row("The_same_registration_is_absent_without_a_seed")]
    [Row("A_class_level_seed_applies")]
    [Row("The_methods_seed_beats_the_classes")]
    public async Task The_narrowest_module_environment_decides(string test)
    {
        Assert.Empty((await Run(test)).Failures);
    }

    [VerifyTest]
    [Row("The_startup_attribute_runs_against_the_built_container")]
    [Row("The_startup_attribute_sees_the_test_method")]
    public async Task An_ITestStartupAttribute_runs_after_the_container_is_built(string test)
    {
        Assert.Empty((await Run(test)).Failures);
    }

    [VerifyTest]
    [Row("Takes_nothing_and_runs_no_startup")]
    [Row("A_service_provider_keeps_the_container")]
    [Row("A_module_attribute_on_the_method_keeps_the_container")]
    [Row("A_container_on_the_method_keeps_the_container")]
    [Row("A_testing_attribute_on_the_method_keeps_the_container")]
    [Row("Takes_nothing_under_a_class_scope")]
    [Row("A_mock_keeps_the_class_container")]
    public async Task A_test_that_takes_nothing_from_its_container_builds_none_and_runs_no_startup(string test)
    {
        Assert.Empty((await Run(test)).Failures);
    }

    [VerifyTest]
    [Row("Method_beats_class")]
    [Row("Class_applies_when_the_method_declares_none")]
    public async Task The_narrowest_IServiceProviderBuilderAttribute_builds_the_container(string test)
    {
        Assert.Empty((await Run(test)).Failures);
    }

    [VerifyTest]
    public async Task A_failed_startup_fails_the_test_and_disposes_its_container()
    {
        var before = Disposed();

        var failure = Assert.Single((await Run("A_failed_startup_fails_the_test_and_disposes_the_container")).Failures);

        Assert.Equal("The startup failed.", failure.Message);
        Assert.Equal(before + 1, Disposed());

        Assert.Empty((await Run("The_container_is_disposed_after_the_test")).Failures);
        Assert.Equal(before + 2, Disposed());
    }

    [VerifyTest]
    [Row("Key_is_the_running_test")]
    [Row("Display_name_is_the_display_name")]
    [Row("Assembly_is_the_assembly_of_the_test_class")]
    [Row("The_container_provider_answers_on_a_flow_without_the_test")]
    public async Task CurrentTest_answers_for_the_running_test(string test)
    {
        Assert.Empty((await Run(test)).Failures);
    }

    [VerifyTest]
    public async Task CurrentTest_writes_to_the_output_of_the_test()
    {
        var written = await Run("A_line_is_written_to_the_output_of_the_test");
        var logged = await Run("The_logger_provider_writes_to_the_output_of_the_test");

        Assert.Empty(written.Failures);
        Assert.Contains("written through CurrentTest", written.Output);
        Assert.Empty(logged.Failures);
        Assert.Contains("info: Shop.OrderService[0] Order 42 accepted", logged.Output);
    }

    [VerifyTest]
    public async Task Each_data_row_has_a_CurrentTest_key_of_its_own()
    {
        var rows = Loaded.Value.Where(test => test.Key.Contains("Each_data_row_has_a_key_of_its_own", StringComparison.Ordinal)).ToList();

        Assert.Equal(2, rows.Count);
        foreach (var row in rows)
        {
            Assert.Empty((await row.Value()).Failures);
        }
    }

    [VerifyTest]
    public async Task A_line_written_after_its_test_has_finished_is_dropped()
    {
        Assert.Empty((await Run("A_line_written_after_its_test_has_finished_is_dropped")).Failures);

        var (gate, written) = ((TaskCompletionSource, Task<bool[]>))AppContext.GetData("VG195.LateWrite")!;
        gate.SetResult();

        var results = await written.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { false, false }, results);
    }

    [VerifyTest]
    public async Task A_keyed_mock_reaches_the_system_under_test()
    {
        Assert.Empty((await Run("A_keyed_mock_reaches_the_service")).Failures);
    }

    [VerifyTest]
    public async Task A_Shared_service_is_one_instance_across_a_class_and_each_test_gets_its_own_mock()
    {
        Assert.Empty((await Run("First_saves_an_order")).Failures);
        Assert.Empty((await Run("Second_saves_an_order")).Failures);
        Assert.Empty((await Run("Without_Shared_a_test_gets_its_own_store")).Failures);

        var stores = Seen("Stores");
        var clocks = Seen("Clocks");
        Assert.Equal(2, stores.Count);
        Assert.Same(stores[0], stores[1]);
        Assert.Equal(2, (int)stores[0].GetType().GetProperty("Count")!.GetValue(stores[0])!);
        Assert.Equal(2, clocks.Count);
        Assert.NotSame(clocks[0], clocks[1]);
    }

    [VerifyTest]
    public async Task A_Shared_service_is_one_instance_across_the_assembly()
    {
        Assert.Empty((await Run("FirstAssemblySharedTests.Records_the_store")).Failures);
        Assert.Empty((await Run("SecondAssemblySharedTests.Records_the_store")).Failures);

        var stores = Seen("AssemblyStores");
        Assert.Equal(2, stores.Count);
        Assert.Same(stores[0], stores[1]);
    }

    [VerifyTest]
    public async Task A_shared_TestExport_is_one_instance_across_a_class()
    {
        Assert.Empty((await Run("First_records_the_clock")).Failures);
        Assert.Empty((await Run("Second_records_the_clock")).Failures);

        var clocks = Seen("Exports");
        Assert.Equal(2, clocks.Count);
        Assert.Same(clocks[0], clocks[1]);
        Assert.Equal("FixedClock", clocks[0].GetType().Name);
    }

    [VerifyTest]
    public async Task A_shared_module_with_arguments_takes_them_from_the_class_attribute()
    {
        Assert.Empty((await Run("First_records_the_greeting")).Failures);
        Assert.Empty((await Run("Second_records_the_greeting")).Failures);

        var greetings = Seen("Greetings");
        Assert.Equal(2, greetings.Count);
        Assert.Same(greetings[0], greetings[1]);
        Assert.Equal("shared", (string)greetings[0].GetType().GetProperty("Text")!.GetValue(greetings[0])!);
    }

    [VerifyTest]
    public async Task The_analyzer_reports_nothing_for_the_Testing_mode_tests()
    {
        var input = DependencyModulesSpecs.Input(DependencyModulesSpecs.Sources(Tests), [DependencyModulesSpecs.Shop.Value.Reference, .. DependencyModulesSpecs.References]);

        var diagnostics = await DependencyModulesSpecs.Analyze(DependencyModulesSpecs.RunDependencyModules(input));

        Assert.Empty(diagnostics.Where(diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal)));
    }

    [VerifyTest]
    public void The_shared_scope_registration_takes_child_overrides()
    {
        var output = DependencyModulesSpecs.Generate(DependencyModulesSpecs.Sources(Tests), [DependencyModulesSpecs.Shop.Value.Reference, .. DependencyModulesSpecs.References]);

        var shared = DependencyModulesSpecs.Tree(output, "Shop.Tests.SharedStoreTests.Tests.g.cs");
        Assert.Contains("new global::VerificationGlue.Tests.ContainerAttribute<global::Shop.SutModule>() { Scope = (global::VerificationGlue.Tests.ContainerScope)(1) }", shared);
        Assert.Contains("new global::DependencyModules.Testing.Attributes.SharedAttribute()", shared);
        Assert.Contains("supportsChildOverrides: true", shared);
        Assert.Contains("DependencyModulesContainer.BuildAsync(context, null)", DependencyModulesSpecs.Tree(output, "Shop.Tests.SharedModuleWithArgumentsTests.Tests.g.cs"));
    }

    private const string ExportTest = """
        using DependencyModules.Testing.Attributes;
        using Shop;
        using VerificationGlue.Tests;

        namespace Shop.Tests
        {
            public sealed class FixedClock : IClock
            {
                public System.DateTime Now => new(2030, 1, 1);
            }

            [SutModule]
            public partial class OrderTests
            {
                [VerifyTest]
                [TestExport(typeof(IClock), Implementation = typeof(FixedClock))]
                public void Pays(IClock clock) { }
            }
        }
        """;

    /// <summary>A DependencyModules.Testing as old as 1.7.0: its attributes, and no <c>ModuleTestComposition</c>.</summary>
    private const string OldTesting = """
        namespace DependencyModules.Testing.Attributes.Interfaces
        {
            public interface ITestServiceSetupAttribute { }
        }

        namespace DependencyModules.Testing.Attributes
        {
            [System.AttributeUsage(System.AttributeTargets.All, AllowMultiple = true)]
            public class TestExportAttribute(System.Type service) : System.Attribute, Interfaces.ITestServiceSetupAttribute
            {
                public System.Type Service { get; } = service;
                public System.Type? Implementation { get; set; }
            }
        }
        """;

    [VerifyTest]
    public async Task An_old_DependencyModules_Testing_reports_VGT0011_for_each_testing_attribute()
    {
        var old = Library.Compile("DependencyModules.Testing", OldTesting);
        var input = DependencyModulesSpecs.Input(
            DependencyModulesSpecs.Sources(ExportTest), [DependencyModulesSpecs.Shop.Value.Reference, old.Reference, .. DependencyModulesSpecs.RuntimeReferences]);

        var diagnostic = Assert.Single(
            await DependencyModulesSpecs.Analyze(DependencyModulesSpecs.RunDependencyModules(input)),
            diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal));

        Assert.Equal("VGT0011", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(
            "The attribute 'DependencyModules.Testing.Attributes.TestExportAttribute' of the test 'Pays' is not applied, because the project references " +
            "a DependencyModules.Testing older than 1.8.0, which has no ModuleTestComposition. Update DependencyModules.Testing to 1.8.0 or later",
            diagnostic.GetMessage());
        Assert.StartsWith("TestExport(", diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan), StringComparison.Ordinal);
    }

    /// <summary>
    /// A class-level testing attribute applies only through a container, so a test that builds none
    /// reports no VGT0011 for it. A test of the class that takes a service still reports it.
    /// </summary>
    [VerifyTest]
    [Row("public void Pays(TestContext context) { }", 0)]
    [Row("public void Pays(IClock clock) { }", 1)]
    public async Task VGT0011_reports_a_class_testing_attribute_only_for_a_test_that_builds_a_container(string test, int count)
    {
        var source = $$"""
            using DependencyModules.Testing.Attributes;
            using Shop;
            using VerificationGlue.Tests;

            namespace Shop.Tests
            {
                [SutModule]
                [TestExport(typeof(IClock))]
                public partial class OrderTests
                {
                    [VerifyTest]
                    {{test}}
                }
            }
            """;
        var old = Library.Compile("DependencyModules.Testing", OldTesting);
        var input = DependencyModulesSpecs.Input(
            DependencyModulesSpecs.Sources(source), [DependencyModulesSpecs.Shop.Value.Reference, old.Reference, .. DependencyModulesSpecs.RuntimeReferences]);

        var diagnostics = (await DependencyModulesSpecs.Analyze(DependencyModulesSpecs.RunDependencyModules(input)))
            .Where(diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal));

        Assert.Equal(Enumerable.Repeat("VGT0011", count), diagnostics.Select(diagnostic => diagnostic.Id));
    }

    [VerifyTest]
    public async Task A_testing_attribute_under_ServiceCollection_reports_VGT0011()
    {
        var input = DependencyModulesSpecs.Input(
            DependencyModulesSpecs.Sources(ExportTest.Replace(
                "namespace Shop.Tests", "[assembly: VerificationGlue.Tests.DependencyInjection.ServiceCollection]\n\nnamespace Shop.Tests", StringComparison.Ordinal)),
            [DependencyModulesSpecs.Shop.Value.Reference, .. DependencyModulesSpecs.References]);

        var diagnostic = Assert.Single(
            await DependencyModulesSpecs.Analyze(DependencyModulesSpecs.RunDependencyModules(input)),
            diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal));

        Assert.Equal("VGT0011", diagnostic.Id);
        Assert.EndsWith(
            "because [ServiceCollection] does not apply DependencyModules.Testing attributes. " +
            "Remove [ServiceCollection] so that the module attribute gives the test its container, or use [Container<TModule>]",
            diagnostic.GetMessage());
    }

    // A [VerifyTest] supplies its own mocks, so the generated IMockSupportAttribute is never left unapplied.
    [VerifyTest]
    public async Task The_generated_mock_support_attribute_under_ServiceCollection_reports_no_VGT0011()
    {
        var input = DependencyModulesSpecs.Input(
            DependencyModulesSpecs.Sources(ExportTest.Replace(
                "namespace Shop.Tests",
                "[assembly: VerificationGlue.Tests.DependencyInjection.ServiceCollection]\n[assembly: VerificationGlue.Mocks.VerificationGlueMockSupport]\n\nnamespace Shop.Tests",
                StringComparison.Ordinal)),
            [DependencyModulesSpecs.Shop.Value.Reference, .. DependencyModulesSpecs.References]);
        GeneratorHarness.Driver([new MockGenerator()])
            .RunGeneratorsAndUpdateCompilation(input, out var withMockSupport, out _, CancellationToken.None);

        var diagnostics = (await DependencyModulesSpecs.Analyze(DependencyModulesSpecs.RunDependencyModules(withMockSupport)))
            .Where(diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal))
            .ToList();

        var diagnostic = Assert.Single(diagnostics);
        Assert.StartsWith("The attribute 'DependencyModules.Testing.Attributes.TestExportAttribute'", diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    [VerifyTest]
    public async Task The_Testing_mode_reports_no_VGT0011()
    {
        var input = DependencyModulesSpecs.Input(DependencyModulesSpecs.Sources(ExportTest), [DependencyModulesSpecs.Shop.Value.Reference, .. DependencyModulesSpecs.References]);

        var diagnostics = await DependencyModulesSpecs.Analyze(DependencyModulesSpecs.RunDependencyModules(input));

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal));
    }

    private static Task<(IReadOnlyList<Exception> Failures, string Output)> Run(string name) =>
        Loaded.Value.Single(test => test.Key.Contains(name, StringComparison.Ordinal)).Value();

    /// <summary>
    /// The input that <see cref="Load"/> compiled. <see cref="CompactEmitterSpecs"/> loads the same source in other
    /// assemblies, so it is not found by the types it declares.
    /// </summary>
    private static System.Reflection.Assembly Input() => s_input ?? throw new InvalidOperationException("The input is not loaded.");

    /// <summary>A list of the input's <c>Seen</c> class.</summary>
    private static List<object> Seen(string field)
    {
        _ = Loaded.Value;
        var list = (System.Collections.IEnumerable)Input().GetType("Shop.Tests.Seen")!.GetField(field)!.GetValue(null)!;
        return list.Cast<object>().ToList();
    }

    private static int Disposed()
    {
        _ = Loaded.Value;
        return (int)Input().GetType("Shop.Tests.DisposalProbe")!.GetField("Disposed")!.GetValue(null)!;
    }
}
