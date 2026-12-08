using System.Collections.Immutable;
using System.Reflection;
using VerificationGlue.Generators.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using VerificationGlue.Mocks.Generator;
using VerificationGlue.Tests.DependencyInjection.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A test whose container comes from a DependencyModules module attribute alone, or from
/// <c>[Container&lt;T&gt;]</c> naming a module. Each spec runs DependencyModules' generator beside
/// VerificationGlue's, as a test project does. The referenced <c>Shop</c> library is compiled with
/// DependencyModules' generator first.
/// </summary>
public class DependencyModulesSpecs
{
    internal const string ShopSource = """
        using System;
        using System.Collections.Generic;
        using DependencyModules.Runtime.Attributes;
        using DependencyModules.Runtime.Interfaces;

        namespace Shop;

        [DependencyModule]
        public partial class SutModule;

        public interface IClock { DateTime Now { get; } }

        [SingletonService]
        public sealed class SystemClock : IClock { public DateTime Now => DateTime.UtcNow; }

        public interface IOrderStore { int Count { get; } void Save(DateTime created); }

        [SingletonService]
        public sealed class InMemoryOrderStore : IOrderStore
        {
            private readonly List<DateTime> _orders = new();
            public int Count => _orders.Count;
            public void Save(DateTime created) => _orders.Add(created);
        }

        [TransientService]
        public sealed class OrderService(IClock clock, IOrderStore store)
        {
            public int Orders => store.Count;

            public DateTime Create()
            {
                var now = clock.Now;
                store.Save(now);
                return now;
            }
        }

        public interface IAudit { }

        [SingletonService]
        [IfEnvironment("Staging")]
        public sealed class StagingAudit : IAudit { }

        [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
        public sealed class EnvironmentAttribute(string name) : Attribute, IModuleEnvironmentProvider
        {
            public IModuleEnvironment? ProvideEnvironment(System.Reflection.MethodInfo testMethod) => new DependencyModules.Runtime.ModuleEnvironment(false, name);
        }
        """;

    internal const string Declarations = """
        using DependencyModules.Runtime.Attributes;
        using DependencyModules.Runtime.Interfaces;
        using Microsoft.Extensions.DependencyInjection;
        using Shop;
        using VerificationGlue.Tests;
        using VerificationGlue.Tests.DependencyInjection;

        namespace Shop.Tests
        {
            public sealed class ReceiptPrinter(IClock clock)
            {
                public string Print(int total) => $"{total} at {clock.Now:HH:mm}";
            }

            [DependencyModule(OnlyRealm = true)]
            public partial class ReceiptModule : IServiceCollectionConfiguration
            {
                public void ConfigureServices(IServiceCollection services) => services.AddTransient<ReceiptPrinter>();
            }

            public sealed record Greeting(string Text);

            [DependencyModule(OnlyRealm = true)]
            public partial class GreetingModule(string word) : IServiceCollectionConfiguration
            {
                public void ConfigureServices(IServiceCollection services) => services.AddSingleton(new Greeting(word));
            }

            public sealed class Marker(bool sawModule)
            {
                public bool SawModule { get; } = sawModule;
            }

            public sealed class ShopBootstrap : ITestContainerBootstrap
            {
                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
                {
                    var services = new ServiceCollection();
                    services.AddSingleton(new Marker(context.Attributes.Any(attribute => attribute is SutModuleAttribute)));
                    return new(new ServiceProviderContainer(services.BuildServiceProvider()));
                }
            }

            public static class Services
            {
                public const string Expected = "the mock clock, InMemoryOrderStore, an order service, a printer, StagingAudit, Staging";

                public static string Describe(IServiceProvider services, IClock clock) => string.Join(", ",
                    ReferenceEquals(services.GetService<IClock>(), clock) ? "the mock clock" : "another clock",
                    services.GetService<IOrderStore>()?.GetType().Name ?? "no store",
                    services.GetService<OrderService>() is null ? "no order service" : "an order service",
                    services.GetService<ReceiptPrinter>() is null ? "no printer" : "a printer",
                    services.GetService<IAudit>()?.GetType().Name ?? "no audit",
                    services.GetService<IModuleEnvironment>()?.EnvironmentName ?? "no environment");
            }
        }
        """;

    internal const string Tests = """
        using DependencyModules.Runtime.Interfaces;
        using Microsoft.Extensions.DependencyInjection;
        using Shop;
        using VerificationGlue.Fluent;
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;
        using VerificationGlue.Tests.DependencyInjection;

        namespace Shop.Tests
        {
            [SutModule]
            public partial class ReferencedModuleTests
            {
                [VerifyTest]
                public void A_service_of_the_module_receives_the_mock(OrderService sut, [Mock] IClock clock, IOrderStore store)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 17));

                    sut.Create().Should().Be(new DateTime(2026, 11, 17));
                    store.Count.Should().Be(1);
                }

                [VerifyTest]
                public void A_DependencyModules_mock_is_a_VerificationGlue_mock(OrderService sut, [DependencyModules.Testing.Attributes.Mock] IOrderStore store)
                {
                    store.Count.Returns(7);

                    sut.Orders.Should().Be(7);
                }

                [VerifyTest]
                public void Without_an_environment_provider_the_gated_service_is_absent(IServiceProvider services)
                {
                    services.GetService<IAudit>().Should().BeNull();
                }

                [VerifyTest]
                [Environment("Staging")]
                public void An_environment_provider_registers_the_gated_service(IAudit audit, IModuleEnvironment environment, TestContext context)
                {
                    audit.Should().BeOfType<StagingAudit>();
                    environment.EnvironmentName.Should().Be("Staging");
                    (context.Method?.Name).Should().Be(nameof(An_environment_provider_registers_the_gated_service));
                }

                [VerifyTest]
                [Environment("Staging")]
                [Row(3)]
                [Row("three")]
                public void A_generic_test_gets_its_method_and_the_environment<T>(T value, IAudit audit, TestContext context)
                {
                    audit.Should().BeOfType<StagingAudit>();
                    (context.Method?.Name).Should().Be(nameof(A_generic_test_gets_its_method_and_the_environment));
                    (context.Method?.IsGenericMethodDefinition).Should().BeTrue();
                }

                public void A_generic_test_gets_its_method_and_the_environment<T>(T value, IAudit audit, string other)
                {
                }
            }

            [Environment("Production")]
            public partial class NarrowestEnvironmentTests
            {
                [VerifyTest]
                [SutModule]
                [Environment("Staging")]
                public void The_method_environment_wins(IAudit audit)
                {
                    audit.Should().BeOfType<StagingAudit>();
                }
            }

            [ReceiptModule]
            public partial class TestProjectModuleTests
            {
                [VerifyTest]
                public void A_service_of_the_module_receives_the_mock([Mock] IClock clock, ReceiptPrinter printer)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 17, 9, 30, 0));

                    printer.Print(12).Should().Be("12 at 09:30");
                }

                [VerifyTest]
                [GreetingModule("hello")]
                public void A_module_attribute_gets_its_arguments(Greeting greeting)
                {
                    greeting.Text.Should().Be("hello");
                }
            }

            [Container<SutModule>]
            public partial class ContainerModuleTests
            {
                [VerifyTest]
                public void The_module_gives_its_services(OrderService sut, IOrderStore store)
                {
                    sut.Create();

                    store.Count.Should().Be(1);
                }

                [VerifyTest]
                [ReceiptModule]
                public void The_module_attributes_in_scope_load_with_it([Mock] IClock clock, ReceiptPrinter printer, OrderService sut)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 17, 18, 5, 0));

                    printer.Print(3).Should().Be("3 at 18:05");
                    sut.Create().Should().Be(new DateTime(2026, 11, 17, 18, 5, 0));
                }
            }

            [Container<ReceiptModule>]
            public partial class ContainerTestProjectModuleTests
            {
                [VerifyTest]
                public void A_test_project_module_is_created([Mock] IClock clock, ReceiptPrinter printer)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 17, 7, 0, 0));

                    printer.Print(1).Should().Be("1 at 07:00");
                }
            }

            [Container<GreetingModule>]
            [GreetingModule("hi")]
            public partial class ContainerModuleWithArgumentsTests
            {
                [VerifyTest]
                public void The_module_attribute_supplies_the_module(Greeting greeting)
                {
                    greeting.Text.Should().Be("hi");
                }
            }

            [Container<ShopBootstrap>]
            [SutModule]
            public partial class BootstrapTests
            {
                [VerifyTest]
                public void The_bootstrap_builds_the_container_and_sees_the_module_attribute(Marker marker, IServiceProvider services, TestContext context)
                {
                    marker.SawModule.Should().BeTrue();
                    services.GetService<OrderService>().Should().BeNull();
                    context.Method.Should().BeNull();
                }
            }

            [SutModule]
            [ReceiptModule]
            [Environment("Staging")]
            public partial class ModuleAttributeAloneTests
            {
                [VerifyTest]
                public void Gets_the_services(IServiceProvider services, [Mock] IClock clock)
                {
                    Services.Describe(services, clock).Should().Be(Services.Expected);
                }
            }

            [ServiceCollection]
            [SutModule]
            [ReceiptModule]
            [Environment("Staging")]
            public partial class ServiceCollectionTests
            {
                [VerifyTest]
                public void Gets_the_services(IServiceProvider services, [Mock] IClock clock)
                {
                    Services.Describe(services, clock).Should().Be(Services.Expected);
                }
            }
        }
        """;

    /// <summary>The references of the Testing mode, in which DependencyModules.Testing's <c>ModuleTestComposition</c> builds the container.</summary>
    internal static readonly MetadataReference[] References =
    [
        MetadataReference.CreateFromFile(typeof(DependencyModules.Runtime.Interfaces.IDependencyModule).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(DependencyModules.Testing.Attributes.MockAttribute).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(ServiceProvider).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(Microsoft.Extensions.Logging.ILogger).Assembly.Location),
    ];

    /// <summary>The references of the Runtime mode, without DependencyModules.Testing.</summary>
    internal static readonly MetadataReference[] RuntimeReferences = [References[0], References[2], References[3]];

    /// <summary>The files of src/VerificationGlue.Tests.DependencyInjection, which <c>[ServiceCollection]</c> and <c>ServiceProviderContainer</c> need.</summary>
    private static readonly string[] PackageFiles =
    [
        "ServiceCollectionAttribute.cs", "ServiceCollectionBootstrap.cs", "ServiceCollectionSource.cs", "ServiceProviderContainer.cs",
    ];

    internal static readonly Lazy<IIncrementalGenerator[]> DependencyModulesGenerators = new(LoadDependencyModulesGenerators);

    internal static readonly Lazy<Library> Shop = new(() => CompileWithDependencyModules("Shop", ShopSource));

    private static readonly Lazy<Dictionary<string, Func<Task<IReadOnlyList<Exception>>>>> Loaded = new(() =>
        Registrations.Load(Sources(Tests), [Shop.Value], References, Generators()));

    [VerifyTest]
    [Row("A_service_of_the_module_receives_the_mock(Shop.OrderService")]
    [Row("A_DependencyModules_mock_is_a_VerificationGlue_mock")]
    public async Task A_module_attribute_alone_gives_a_referenced_module_and_its_mocks(string test)
    {
        Assert.Empty(await Run(test));
    }

    [VerifyTest]
    [Row("A_service_of_the_module_receives_the_mock(Shop.IClock")]
    [Row("A_module_attribute_gets_its_arguments")]
    public async Task A_module_attribute_alone_gives_a_test_project_module_and_its_mocks(string test)
    {
        Assert.Empty(await Run(test));
    }

    [VerifyTest]
    [Row("Without_an_environment_provider_the_gated_service_is_absent")]
    [Row("An_environment_provider_registers_the_gated_service")]
    [Row("The_method_environment_wins")]
    [Row("A_generic_test_gets_its_method_and_the_environment<System.Int32>")]
    [Row("A_generic_test_gets_its_method_and_the_environment<System.String>")]
    public async Task The_narrowest_environment_provider_decides_the_IfEnvironment_services(string test)
    {
        Assert.Empty(await Run(test));
    }

    [VerifyTest]
    [Row("The_module_gives_its_services")]
    [Row("The_module_attributes_in_scope_load_with_it")]
    [Row("A_test_project_module_is_created")]
    [Row("The_module_attribute_supplies_the_module")]
    public async Task Container_of_a_module_gives_a_module_container(string test)
    {
        Assert.Empty(await Run(test));
    }

    [VerifyTest]
    public async Task Container_of_a_bootstrap_wins_over_a_module_attribute()
    {
        Assert.Empty(await Run("The_bootstrap_builds_the_container_and_sees_the_module_attribute"));
    }

    [VerifyTest]
    public async Task ServiceCollection_and_the_module_attribute_alone_give_the_same_services()
    {
        Assert.Empty(await Run("ModuleAttributeAloneTests.Gets_the_services"));
        Assert.Empty(await Run("ServiceCollectionTests.Gets_the_services"));
    }

    [VerifyTest]
    public void The_registration_writes_the_module_container_and_the_method_lookup()
    {
        var output = Generate(Sources(Tests), [Shop.Value.Reference, .. References]);

        var referenced = Tree(output, "Shop.Tests.ReferencedModuleTests.Tests.g.cs");
        Assert.Contains(
            """ => typeof(global::Shop.Tests.ReferencedModuleTests).GetMethod("An_environment_provider_registers_the_gated_service", global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.DeclaredOnly, new global::System.Type[] { typeof(global::Shop.IAudit), typeof(global::DependencyModules.Runtime.Interfaces.IModuleEnvironment), typeof(global::VerificationGlue.Tests.TestContext) })!,""",
            referenced);
        Assert.Contains(
            """
                        container: new global::VerificationGlue.Tests.TestContainerBinding(
                            static context => global::VerificationGlue.Tests.Generated.DependencyModulesContainer.BuildAsync(context, null),
                            supportsChildOverrides: true)
            """.ReplaceLineEndings("\n"),
            referenced);
        Assert.Contains("ClassAttributes() => [new global::Shop.Tests.ReceiptModuleAttribute()]", Tree(output, "Shop.Tests.TestProjectModuleTests.Tests.g.cs"));
        Assert.Contains("new global::Shop.Tests.GreetingModuleAttribute(\"hello\")", Tree(output, "Shop.Tests.TestProjectModuleTests.Tests.g.cs"));
        Assert.Contains("DependencyModulesContainer.BuildAsync(context, static () => new global::Shop.SutModule())", Tree(output, "Shop.Tests.ContainerModuleTests.Tests.g.cs"));
        Assert.Contains("DependencyModulesContainer.BuildAsync(context, static () => new global::Shop.Tests.ReceiptModule())", Tree(output, "Shop.Tests.ContainerTestProjectModuleTests.Tests.g.cs"));
        Assert.Contains("DependencyModulesContainer.BuildAsync(context, null)", Tree(output, "Shop.Tests.ContainerModuleWithArgumentsTests.Tests.g.cs"));

        var bootstrap = Tree(output, "Shop.Tests.BootstrapTests.Tests.g.cs");
        Assert.Contains("static context => global::Shop.Tests.ShopBootstrap.BuildAsync(context)", bootstrap);
        Assert.DoesNotContain(" Method(int method)", bootstrap);
        Assert.Contains(" => typeof(global::Shop.Tests.ServiceCollectionTests).GetMethod(", Tree(output, "Shop.Tests.ServiceCollectionTests.Tests.g.cs"));
        var assembly = Assert.Single(output.SyntaxTrees, tree => tree.FilePath.EndsWith("VerificationGlue.Tests.DependencyModules.g.cs", StringComparison.Ordinal)).ToString();
        Assert.Contains("global::DependencyModules.Testing.Impl.ModuleTestComposition.BuildAsync(", assembly);
        Assert.Contains("global::DependencyModules.Testing.Impl.CurrentTest.Provider ??= new global::VerificationGlue.Tests.Generated.DependencyModulesCurrentTest(null);", assembly);
    }

    [VerifyTest]
    public void Without_DependencyModules_Testing_the_registration_writes_the_Runtime_mode_container()
    {
        var source = """
            using Shop;
            using VerificationGlue.Tests;

            namespace Shop.Tests
            {
                [SutModule]
                public partial class OrderTests
                {
                    [VerifyTest]
                    public void Pays(OrderService sut) { }
                }
            }
            """;
        var output = Generate(Sources(source), [Shop.Value.Reference, .. RuntimeReferences]);

        Assert.Contains("supportsChildOverrides: false", Tree(output, "Shop.Tests.OrderTests.Tests.g.cs"));
        var assembly = Tree(output, "VerificationGlue.Tests.DependencyModules.g.cs");
        Assert.Contains("global::DependencyModules.Runtime.ServiceCollectionExtensions.AddModules(services, environment, modules.ToArray());", assembly);
        Assert.DoesNotContain("global::DependencyModules.Testing", assembly);
    }

    [VerifyTest]
    public async Task The_analyzer_and_the_generator_decide_the_same_container_and_report_nothing()
    {
        var input = Input(Sources(Tests), [Shop.Value.Reference, .. References]);
        var analyzed = RunDependencyModules(input);

        Assert.Equal(Decisions(input), Decisions(analyzed));
        Assert.Contains(Decisions(input), decision => decision.EndsWith("Modules Shop.Tests.ReceiptModule", StringComparison.Ordinal));
        Assert.Empty((await Analyze(analyzed)).Where(diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal)));
    }

    [VerifyTest]
    [Row("[Container<string>]", "VGT0009", "string is neither an ITestContainerBootstrap nor a DependencyModules module", "", true)]
    [Row("[Container<GreetingModule>]", "VGT0009",
        "the module Shop.Tests.GreetingModule has no public parameterless constructor, and no [GreetingModule(...)] on the method, the class or the assembly supplies its arguments",
        "", true)]
    [Row("[Container<GreetingModule>(Scope = ContainerScope.Class)]", "VGT0009",
        "the module Shop.Tests.GreetingModule has no public parameterless constructor, and no [GreetingModule(...)] on the class or the assembly supplies its arguments",
        "[GreetingModule(\"hi\")]", true)]
    [Row("[Container<GreetingModule>(Scope = ContainerScope.Assembly)][GreetingModule(\"hi\")]", "VGT0009",
        "the module Shop.Tests.GreetingModule has no public parameterless constructor, and no [GreetingModule(...)] on the assembly supplies its arguments",
        "", true)]
    [Row("[Container<SutModule>(Scope = ContainerScope.Class)]", "VGT0009",
        "Shop.SutModule is a DependencyModules module shared with Scope = Class, and without DependencyModules.Testing a module container is built for each test. Remove Scope",
        "", false)]
    [Row("[Container<BothModule>]", "VGT0010",
        "Shop.Tests.BothModule is both an ITestContainerBootstrap and a DependencyModules module. Name a type that is one of them in [Container<T>]",
        "", true)]
    public async Task A_container_that_cannot_be_wired_one_way_is_reported(string container, string id, string reason, string methodAttribute, bool testing)
    {
        var references = testing ? References : RuntimeReferences;
        var source = $$"""
            using Shop;
            using VerificationGlue.Mocks;
            using VerificationGlue.Tests;

            namespace Shop.Tests
            {
                [DependencyModules.Runtime.Attributes.DependencyModule]
                public partial class BothModule : ITestContainerBootstrap
                {
                    public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => throw new NotSupportedException();
                }

                {{container}}
                public partial class OrderTests
                {
                    [VerifyTest]
                    {{methodAttribute}}
                    public void Pays([VerificationGlue.Mocks.Mock] IClock clock) { }
                }
            }
            """;
        var input = Input(Sources(source), [Shop.Value.Reference, .. references]);

        var diagnostics = (await Analyze(RunDependencyModules(input))).Where(diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal)).ToList();

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.EndsWith("'Pays' " + (id == "VGT0009" ? "cannot be wired" : "can be wired more than one way") + ", because " + reason, diagnostic.GetMessage());
        Assert.DoesNotContain("container:", Tree(Generate(Sources(source), [Shop.Value.Reference, .. references]), "Shop.Tests.OrderTests.Tests.g.cs"));
    }

    /// <summary>
    /// VGT0009 and VGT0010 report only a test that builds a container. A test that takes only row values and
    /// built-in values builds none, so a class container that cannot be wired does not affect it.
    /// </summary>
    [VerifyTest]
    [Row("[Container<string>]", "", "TestContext context, CancellationToken token, ITestOutput output", "")]
    [Row("[Container<GreetingModule>]", "", "", "")]
    [Row("[Container<BothModule>]", "", "", "")]
    [Row("[Container<string>]", "[Row(3)]", "int count", "")]
    [Row("[Container<string>]", "", "[VerificationGlue.Mocks.Mock] IClock clock", "VGT0009")]
    [Row("[Container<string>]", "", "OrderService sut", "VGT0009")]
    [Row("[Container<string>]", "[Row(3)]", "int count, OrderService sut", "VGT0009")]
    [Row("[Container<BothModule>]", "", "OrderService sut", "VGT0010")]
    [Row("", "[Container<string>]", "", "VGT0009")]
    [Row("", "[Container<BothModule>]", "", "VGT0010")]
    public async Task A_container_that_cannot_be_wired_is_reported_only_for_a_test_that_builds_it(
        string classAttribute, string methodAttribute, string parameters, string id)
    {
        var source = $$"""
            using Shop;
            using VerificationGlue.Tests;

            namespace Shop.Tests
            {
                [DependencyModules.Runtime.Attributes.DependencyModule]
                public partial class BothModule : ITestContainerBootstrap
                {
                    public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => throw new NotSupportedException();
                }

                {{classAttribute}}
                public partial class OrderTests
                {
                    [VerifyTest]
                    {{methodAttribute}}
                    public void Pays({{parameters}}) { }
                }
            }
            """;
        var input = Input(Sources(source), [Shop.Value.Reference, .. References]);

        var diagnostics = (await Analyze(RunDependencyModules(input))).Where(diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal)).ToList();

        var tree = Tree(Generate(Sources(source), [Shop.Value.Reference, .. References]), "Shop.Tests.OrderTests.Tests.g.cs");
        Assert.DoesNotContain("container:", tree);
        if (id.Length == 0)
        {
            Assert.Empty(diagnostics);
            Assert.Contains("takesNoContainer: true", tree);
        }
        else
        {
            Assert.Equal(id, Assert.Single(diagnostics).Id);
            Assert.DoesNotContain("takesNoContainer", tree);
        }
    }

    [VerifyTest]
    public async Task A_module_attribute_without_Microsoft_Extensions_DependencyInjection_reports_VGT0009()
    {
        var source = """
            using Shop;
            using VerificationGlue.Tests;

            [SutModule]
            public partial class OrderTests
            {
                [VerifyTest]
                public void Pays(OrderService sut) { }
            }
            """;
        var input = Input([("/repo/Tests/OrderTests.cs", source)], [Shop.Value.Reference, References[0], References[2]]);

        var diagnostic = Assert.Single(await Analyze(RunDependencyModules(input)), diagnostic => diagnostic.Id.StartsWith("VGT", StringComparison.Ordinal));

        Assert.Equal("VGT0009", diagnostic.Id);
        Assert.EndsWith(
            "because a DependencyModules container calls BuildServiceProvider(), and the project does not reference Microsoft.Extensions.DependencyInjection",
            diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task Without_DependencyModules_Testing_a_shared_module_container_fails_the_test_with_VGT0009()
    {
        var tests = Registrations.Load(
            Sources("""
                using Shop;
                using VerificationGlue.Tests;

                namespace Shop.Tests
                {
                    public sealed class SharedModuleAttribute : ContainerAttribute<SutModule>
                    {
                        public SharedModuleAttribute() => Scope = ContainerScope.Class;
                    }

                    [SharedModule]
                    public partial class OrderTests
                    {
                        [VerifyTest]
                        public void Pays(OrderService sut) { }
                    }
                }
                """),
            [Shop.Value],
            RuntimeReferences,
            Generators());

        var failure = Assert.Single(await Assert.Single(tests).Value());

        Assert.Contains("VGT0009: The DependencyModules container of", failure.ToString());
    }

    private static Task<IReadOnlyList<Exception>> Run(string name) =>
        Loaded.Value.Single(test => test.Key.Contains(name, StringComparison.Ordinal)).Value();

    internal static IIncrementalGenerator[] Generators() =>
        [.. DependencyModulesGenerators.Value, new MockGenerator(), new TestGenerator(), new ConfigureGenerator()];

    internal static IEnumerable<(string Path, string Text)> Sources(string tests) =>
        new[] { ("/repo/Tests/OrderTests.cs", tests), ("/repo/Tests/Declarations.cs", Declarations) }
            .Concat(PackageFiles.Select(file => (file, File.ReadAllText(Path.Combine(GeneratorHarness.RepositoryRoot, "src", "VerificationGlue.Tests.DependencyInjection", file)))));

    internal static CSharpCompilation Input(IEnumerable<(string Path, string Text)> sources, IReadOnlyList<MetadataReference> references) =>
        GeneratorHarness.Compilation(sources, [.. references]);

    /// <summary>The compilation the analyzer sees: the input with DependencyModules' output and without VerificationGlue's.</summary>
    internal static Compilation RunDependencyModules(Compilation input)
    {
        GeneratorHarness.Driver(DependencyModulesGenerators.Value)
            .RunGeneratorsAndUpdateCompilation(input, out var output, out _, CancellationToken.None);
        return output;
    }

    internal static Compilation Generate(IEnumerable<(string Path, string Text)> sources, IReadOnlyList<MetadataReference> references)
    {
        GeneratorHarness.Driver(Generators())
            .RunGeneratorsAndUpdateCompilation(Input(sources, references), out var output, out _, CancellationToken.None);
        return output;
    }

    internal static Task<ImmutableArray<Diagnostic>> Analyze(Compilation compilation) =>
        compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(CancellationToken.None);

    /// <summary>The container each <c>[VerifyTest]</c> method gets, as the test ID, its kind and its type.</summary>
    private static string[] Decisions(Compilation compilation) =>
        compilation.SyntaxTrees
            .Where(tree => tree.FilePath == "/repo/Tests/OrderTests.cs")
            .SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax>()
                .Select(syntax => compilation.GetSemanticModel(tree).GetDeclaredSymbol(syntax)!))
            .Where(method => method.GetAttributes().Any(attribute => attribute.AttributeClass?.Name == "VerifyTestAttribute"))
            .Select(method => TestDiscovery.Container(method, method.ContainingType, compilation) is var decision
                ? $"{TestDiscovery.Uid(method)} {decision.Kind?.ToString() ?? decision.Problem?.Id ?? "none"} {decision.Type?.ToDisplayString()}"
                : "")
            .ToArray();

    internal static string Tree(Compilation output, string hintName) =>
        output.SyntaxTrees.Single(tree => tree.FilePath.EndsWith(hintName, StringComparison.Ordinal)).ToString();

    private static Library CompileWithDependencyModules(string name, string source)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source, GeneratorHarness.ParseOptions)],
            [.. PlatformReferences.All, References[0], References[2]],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorHarness.Driver(DependencyModulesGenerators.Value)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, CancellationToken.None);

        using var stream = new MemoryStream();
        var emitted = output.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        return new Library(name, stream.ToArray(), null);
    }

    /// <summary>The generators of the DependencyModules.SourceGenerator package that this project restores.</summary>
    private static IIncrementalGenerator[] LoadDependencyModulesGenerators()
    {
        var path = typeof(DependencyModulesSpecs).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "DependencyModules.SourceGenerator").Value!;
        Type?[] types;
        try
        {
            types = Assembly.LoadFrom(path).GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            types = exception.Types;
        }

        var generators = types
            .Where(type => type is { IsAbstract: false } && typeof(IIncrementalGenerator).IsAssignableFrom(type) && type.GetCustomAttributes(typeof(GeneratorAttribute), false).Length > 0)
            .Select(type => (IIncrementalGenerator)Activator.CreateInstance(type!)!)
            .ToArray();
        Assert.NotEmpty(generators);
        return generators;
    }
}
