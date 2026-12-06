# Test a DependencyModules application

At the end of this page you can give `[VerifyTest]` tests the services of your DependencyModules modules, replace a service with a `[Mock]` parameter, and use DependencyModules.Testing's `[TestExport]`, `[InjectValues]`, `[Shared]`, environments and `CurrentTest`.

No VerificationGlue package references DependencyModules, and no adapter package exists. The Tests generator reads the module attributes that you already write. Each example on this page comes from a sample that CI builds and runs: [`samples/TestsModuleContainers`](../../samples/TestsModuleContainers), [`samples/TestsModuleContainersRuntime`](../../samples/TestsModuleContainersRuntime) and [`samples/TestsDependencyModules`](../../samples/TestsDependencyModules). The modules come from [`samples/ModulesShop`](../../samples/ModulesShop).

To move tests from `DependencyModules.xUnit`'s `[ModuleTest]`, read [Migrate from DependencyModules.xUnit](migrate-from-dependencymodules-xunit.md).

## Reference DependencyModules

The test project references `VerificationGlue.Tests`, the project that declares the modules, and DependencyModules. Add `DependencyModules.Testing` 1.8.0 or later to get its testing attributes:

<!-- snippet: reference-dependency-modules-testing -->
<a id='snippet-reference-dependency-modules-testing'></a>
```csproj
<ItemGroup>
  <ProjectReference Include="../ModulesShop/ModulesShop.csproj" />
  <PackageReference Include="DependencyModules.Runtime" />
  <PackageReference Include="DependencyModules.SourceGenerator" PrivateAssets="all" />
  <PackageReference Include="DependencyModules.Testing" />
</ItemGroup>
```
<sup><a href='/samples/TestsModuleContainers/TestsModuleContainers.csproj#L18-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-dependency-modules-testing' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`DependencyModules.SourceGenerator` writes the attribute of each module that the test project declares. A test project that declares no module does not need it.

## Give a test the services of a module

`SutModule` is the module of the referenced `ModulesShop` project. `DependencyModules.SourceGenerator` writes its `[SutModule]` attribute:

<!-- snippet: sut-module -->
<a id='snippet-sut-module'></a>
```cs
[DependencyModule]
public partial class SutModule;
```
<sup><a href='/samples/ModulesShop/Shop.cs#L7-L10' title='Snippet source file'>snippet source</a> | <a href='#snippet-sut-module' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Put `[SutModule]` on a test class. Each test that takes a service or a `[Mock]` then gets a container with the module's services, and its parameters come from that container. A `[Mock]` parameter replaces the registration of its type, so `OrderService` receives the mock:

<!-- snippet: module-attribute-alone -->
<a id='snippet-module-attribute-alone'></a>
```cs
[SutModule]
public partial class CheckoutTests
{
    [VerifyTest]
    public void Saves_the_order_with_the_time_of_the_clock(OrderService sut, IOrderStore store, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 12, 1, 10, 0, 0));

        var order = sut.Create(quantity: 3, price: 4);

        order.Created.Should().Be(new DateTime(2026, 12, 1, 10, 0, 0));
        store.Orders.Should().Contain(order);
    }
}
```
<sup><a href='/samples/TestsModuleContainers/ModuleTests.cs#L8-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-module-attribute-alone' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test needs no `[ServiceCollection]` and no `[Container<T>]`. The container is built for each test and disposed when the test ends.

A module attribute goes on the assembly, a class or a method. The modules are applied from the assembly to the class to the method, so the method's registration wins when two modules register the same service. `AddModules` loads a module once when two attributes name it. A module declared in the test project works the same way. `NotifierModule` under [Environments](#environments) is one.

A module with constructor parameters and settable properties gets an attribute with the same parameters and properties. `MailModule` is one:

<!-- snippet: mail-module -->
<a id='snippet-mail-module'></a>
```cs
[DependencyModule(OnlyRealm = true)]
public partial class MailModule(string host, int port) : IServiceCollectionConfiguration
{
    public string? Sender { get; set; }

    public void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton(new MailSettings(host, port, Sender));

    public override bool Equals(object? obj) =>
        obj is MailModule other && other.Settings == Settings;

    public override int GetHashCode() => Settings.GetHashCode();

    private MailSettings Settings => new(host, port, Sender);
}
```
<sup><a href='/samples/ModulesShop/Shop.cs#L73-L89' title='Snippet source file'>snippet source</a> | <a href='#snippet-mail-module' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[MailModule("smtp.example.com", 587, Sender = "orders@example.com")]` passes those values to the module. [Runtime mode](#the-runtime-mode-and-the-testing-mode) below shows it on a method.

## A test that takes nothing from the container

A test builds no container when both of these hold:

- Its method and its class's constructor take no service and no `[Mock]`. A row value and the built-in values `CancellationToken`, `TestContext` and `ITestOutput` do not count.
- Its method has no `[Container<T>]`, no module attribute, no `[ServiceCollection]` and no DependencyModules.Testing attribute.

Then `TestContext.Container` and `TestContext.Services` are null. The startup attributes of the class and the assembly do not run for the test, because they run against a container. A container shared with `Scope = ContainerScope.Class` or `Scope = ContainerScope.Assembly` is built when the first test that takes from it starts, and never when no selected test does.

A test keeps its container when it takes a parameter such as `IServiceProvider`, or when the module attribute is on its method:

<!-- snippet: test-that-takes-nothing -->
<a id='snippet-test-that-takes-nothing'></a>
```cs
[SutModule]
public partial class TakesNothingTests
{
    [VerifyTest]
    public void Builds_no_container(TestContext context)
    {
        context.Services.Should().BeNull();
    }

    [VerifyTest]
    public void A_service_parameter_keeps_the_container(IServiceProvider services)
    {
        services.GetService(typeof(IOrderStore)).Should().NotBeNull();
    }

    [VerifyTest]
    [SutModule]
    public void A_module_attribute_on_the_method_keeps_the_container(TestContext context)
    {
        (context.Services?.GetService(typeof(IOrderStore))).Should().NotBeNull();
    }
}
```
<sup><a href='/samples/TestsModuleContainers/ModuleTests.cs#L45-L68' title='Snippet source file'>snippet source</a> | <a href='#snippet-test-that-takes-nothing' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A parameter that is not a row value or a built-in value counts as a service, even when it has a default value or an attribute supplies it. When the generator cannot tell whether a row gives a parameter its value, the parameter counts as a service too. A method with `[RowSource]` or an `ITestDataSource` gets its rows when the tests are discovered, so each of its parameters that is not a built-in value keeps the container.

## Name a module with `[Container<T>]`

`[Container<T>]` takes a module as well as a bootstrap. The container adds `new T()` first, and then the module attributes in scope:

<!-- snippet: container-of-module -->
<a id='snippet-container-of-module'></a>
```cs
[Container<SutModule>]
public partial class OrderTotalTests
{
    [VerifyTest]
    public void Multiplies_the_price_by_the_quantity(OrderService sut)
    {
        sut.Create(quantity: 3, price: 7).Total.Should().Be(21);
    }

    [VerifyTest]
    [MailModule("smtp.example.com", 25)]
    public void Loads_the_module_attributes_in_scope_with_it(OrderService sut, MailSettings settings)
    {
        sut.Create(quantity: 1, price: 1).Total.Should().Be(1);
        settings.Host.Should().Be("smtp.example.com");
    }
}
```
<sup><a href='/samples/TestsModuleContainers/ModuleTests.cs#L25-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-container-of-module' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[Container<T>]` wins over a module attribute alone, and the narrowest one decides: the method's, then the class's, then the assembly's. When `T` is a bootstrap, the bootstrap builds the container, and the module attributes reach it in `context.Attributes`. When `T` is a module, the module attributes in scope load with it.

`T` is a module when it implements `IDependencyModule` or is a class marked `[DependencyModule]`. A module whose constructor needs arguments takes them from its attribute in scope, such as `[Container<MailModule>]` with `[MailModule("smtp.example.com", 25)]`. These cases fail the build:

- `T` is neither a bootstrap nor a module, or no attribute supplies the arguments of its constructor: [VGT0009](../diagnostics/VGT0009.md).
- `T` is both a bootstrap and a module: [VGT0010](../diagnostics/VGT0010.md).

Use `[Container<T>]` with `Scope` to share a module container across a class or the assembly. [Share a service with `[Shared]`](#share-a-service-with-shared) shows it.

## Use `[ServiceCollection]` with modules

`VerificationGlue.Tests.DependencyInjection`'s `[ServiceCollection]` loads the module attributes in scope too, and `[ServiceCollection<T>]` can name a module:

<!-- snippet: service-collection-module -->
<a id='snippet-service-collection-module'></a>
```cs
[ServiceCollection<SutModule>]
public partial class NamedModuleTests
{
    [VerifyTest]
    public void Gets_the_services_of_the_module(OrderService sut, IOrderStore store)
    {
        sut.Create(quantity: 1, price: 2);

        store.Orders.Should().HaveCount(1);
    }

    [VerifyTest]
    [ServiceCollection<ReceiptModule>]
    public void Names_a_module_of_the_test_project([Mock] IClock clock, ReceiptPrinter printer)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17, 18, 5, 0));

        printer.Print(3).Should().Be("3 at 18:05");
    }
}
```
<sup><a href='/samples/TestsDependencyModules/ModuleTests.cs#L103-L124' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-module' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test gets the same services from `[ServiceCollection]` as from the module attribute alone. `[ServiceCollection]` adds two things: a `Configure` method through `[ServiceCollection<T>]`, which is called after every module, and `Scope = ContainerScope.Class` or `Scope = ContainerScope.Assembly` without DependencyModules.Testing. It does not apply DependencyModules.Testing's attributes other than `[Mock]`, and it reports [VGT0011](../diagnostics/VGT0011.md) for each one. [Add DependencyModules modules](service-collection.md#add-dependencymodules-modules) covers `[ServiceCollection]` with modules.

## The Runtime mode and the Testing mode

A module container has two modes. What the test project references decides which one applies:

| The project references | Mode | The container |
|---|---|---|
| `DependencyModules.Runtime` and `Microsoft.Extensions.DependencyInjection` | Runtime | `AddModules` with the test's environment, the overrides such as `[Mock]` parameters, and `BuildServiceProvider()`. One container for each test. |
| The above and `DependencyModules.Testing` 1.8.0 or later | Testing | DependencyModules.Testing's `ModuleTestComposition`, the entry point that DependencyModules' xUnit and NUnit runners call. The testing attributes apply, and a container can be shared with `Scope`. |

A project in the Runtime mode references `Microsoft.Extensions.DependencyInjection` itself. `DependencyModules.Testing` brings it in the Testing mode. Without it the build reports [VGT0009](../diagnostics/VGT0009.md):

<!-- snippet: reference-dependency-modules-runtime -->
<a id='snippet-reference-dependency-modules-runtime'></a>
```csproj
<ItemGroup>
  <ProjectReference Include="../ModulesShop/ModulesShop.csproj" />
  <PackageReference Include="DependencyModules.Runtime" />
  <PackageReference Include="DependencyModules.SourceGenerator" PrivateAssets="all" />
  <PackageReference Include="Microsoft.Extensions.DependencyInjection" />
</ItemGroup>
```
<sup><a href='/samples/TestsModuleContainersRuntime/TestsModuleContainersRuntime.csproj#L19-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-dependency-modules-runtime' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: runtime-mode -->
<a id='snippet-runtime-mode'></a>
```cs
[SutModule]
public partial class RuntimeModeTests
{
    [VerifyTest]
    public void The_service_receives_the_mock(OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 12, 2));

        sut.Create(quantity: 1, price: 5).Created.Should().Be(new DateTime(2026, 12, 2));
    }

    [VerifyTest]
    [MailModule("smtp.example.com", 587, Sender = "orders@example.com")]
    public void A_method_module_gets_its_arguments(MailSettings settings)
    {
        settings.Should().Be(new MailSettings("smtp.example.com", 587, "orders@example.com"));
    }
}
```
<sup><a href='/samples/TestsModuleContainersRuntime/RuntimeModeTests.cs#L8-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-runtime-mode' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The Runtime mode supports a module container for each test only. A `[Container<T>]` of a module with `Scope = ContainerScope.Class` or `Scope = ContainerScope.Assembly` reports VGT0009. The Runtime-mode container gives registered services only, so it does not build an unregistered class. A DependencyModules.Testing older than 1.8.0 gives the Runtime mode, and the build reports [VGT0011](../diagnostics/VGT0011.md) for each testing attribute it leaves out.

The rest of this page needs the Testing mode.

## Replace a service with `[TestExport]`

`[TestExport]` registers a service for the tests it applies to. Put it on a method, a class or the assembly. The test's `[Mock]` parameters are registered after it, so a `[Mock]` beats a `[TestExport]` for the same service:

<!-- snippet: testing-attributes -->
<a id='snippet-testing-attributes'></a>
```cs
[Container<SutModule>]
[TestExport(typeof(IClock), Implementation = typeof(FixedClock))]
public partial class TestExportTests
{
    [VerifyTest]
    public void The_export_replaces_the_module_service(OrderService sut)
    {
        sut.Create(quantity: 1, price: 2).Created.Should().Be(new DateTime(2030, 1, 1));
    }

    [VerifyTest]
    public void A_mock_beats_the_export(OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28));

        sut.Create(quantity: 1, price: 2).Created.Should().Be(new DateTime(2026, 11, 28));
    }
}
```
<sup><a href='/samples/TestsDependencyModules/TestingAttributeTests.cs#L16-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-testing-attributes' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

DependencyModules' generator reports DM0021 when a `[Mock]` parameter and a `[TestExport]` on the same method name one service. From DependencyModules 1.8.0 it reads VerificationGlue's `[Mock]` too. VerificationGlue reports nothing of its own for that case.

`[InjectValues]` gives the constructor arguments of an unregistered class, and the container supplies the rest:

<!-- snippet: inject-values -->
<a id='snippet-inject-values'></a>
```cs
[VerifyTest]
public void Builds_an_unregistered_class([InjectValues("wholesale")] Quote quote)
{
    quote.Customer.Should().Be("wholesale");
    quote.Clock.Should().BeOfType<SystemClock>();
}
```
<sup><a href='/samples/TestsDependencyModules/TestingAttributeTests.cs#L42-L49' title='Snippet source file'>snippet source</a> | <a href='#snippet-inject-values' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A keyed `[Mock]` reaches a service that injects that key:

<!-- snippet: keyed-mock -->
<a id='snippet-keyed-mock'></a>
```cs
[VerifyTest]
public void A_keyed_mock_reaches_the_service([Mock][FromKeyedServices("eu")] IClock clock, RegionalClock regional)
{
    clock.Now.Returns(new DateTime(2026, 11, 28, 7, 0, 0));

    regional.Now.Should().Be(new DateTime(2026, 11, 28, 7, 0, 0));
}
```
<sup><a href='/samples/TestsDependencyModules/TestingAttributeTests.cs#L104-L112' title='Snippet source file'>snippet source</a> | <a href='#snippet-keyed-mock' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An `ITestServiceSetupAttribute`, an `ITestStartupAttribute`, an `IServiceProviderBuilderAttribute` and a parameter's `ITestParameterValueProvider` apply as they do under `DependencyModules.xUnit`. A test method parameter that is an unregistered class is built from the container, as it is under `DependencyModules.xUnit`. A test class constructor parameter gets a registered service or a mock only. Its DependencyModules parameter attributes, such as `[InjectValues]`, do not run.

## Share a service with `[Shared]`

`[Container<SutModule>(Scope = ContainerScope.Class)]` builds one module container for the class, and a child container for each test. A `[Shared]` parameter gets the class container's instance, so every test of the class sees one store. Each test's `[Mock]` parameters are registered in its own child, so each test still gets its own mock:

<!-- snippet: shared-module-container -->
<a id='snippet-shared-module-container'></a>
```cs
[Container<SutModule>(Scope = ContainerScope.Class)]
public partial class SharedStoreTests
{
    private static readonly ConcurrentBag<IOrderStore> Stores = [];

    [VerifyTest]
    public void Morning_order([Shared] IOrderStore store, OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28, 9, 0, 0));
        Stores.Add(store);

        sut.Create(quantity: 1, price: 3).Created.Should().Be(new DateTime(2026, 11, 28, 9, 0, 0));
        foreach (var seen in Stores)
        {
            seen.Should().BeSameAs(store);
        }
    }

    [VerifyTest]
    public void Evening_order([Shared] IOrderStore store, OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28, 18, 0, 0));
        Stores.Add(store);

        sut.Create(quantity: 2, price: 3).Created.Should().Be(new DateTime(2026, 11, 28, 18, 0, 0));
        foreach (var seen in Stores)
        {
            seen.Should().BeSameAs(store);
        }
    }
}
```
<sup><a href='/samples/TestsDependencyModules/TestingAttributeTests.cs#L52-L84' title='Snippet source file'>snippet source</a> | <a href='#snippet-shared-module-container' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A parameter without `[Shared]` gets the child's own instance. `Scope = ContainerScope.Assembly` shares one container across the assembly. `[TestExport(Shared = true)]` on the class or the assembly shares the exported service the same way. A module whose constructor needs arguments takes them from its attribute on the scope that owns the container: the class or the assembly for `Scope = ContainerScope.Class`, the assembly for `Scope = ContainerScope.Assembly`.

Under the default `Scope = ContainerScope.Test`, `[Shared]` keeps its DependencyModules meaning. It pins a parameter across the containers that the test's `ITestContainerSource` builds.

## Environments

An attribute that implements DependencyModules' `IModuleEnvironmentProvider` names the environment of a test. The narrowest one that answers decides: the method's, then the class's, then the assembly's. The Runtime mode reads it too. This one sets the environment name:

<!-- snippet: test-environment-attribute -->
<a id='snippet-test-environment-attribute'></a>
```cs
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class TestEnvironmentAttribute(string name) : Attribute, IModuleEnvironmentProvider
{
    public IModuleEnvironment? ProvideEnvironment(MethodInfo testMethod) => new ModuleEnvironment(false, name);
}
```
<sup><a href='/samples/TestsModuleContainers/EnvironmentTests.cs#L25-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-test-environment-attribute' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`NotifierModule` is declared in the test project. It registers `CapturingNotifier` only in the `Mailcatcher` environment:

<!-- snippet: notifier-module -->
<a id='snippet-notifier-module'></a>
```cs
public interface INotifier;

[SingletonService]
public sealed class EmailNotifier : INotifier;

[SingletonService]
[IfEnvironment("Mailcatcher")]
public sealed class CapturingNotifier : INotifier;

[DependencyModule]
public partial class NotifierModule;
```
<sup><a href='/samples/TestsModuleContainers/EnvironmentTests.cs#L11-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-notifier-module' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: module-environment -->
<a id='snippet-module-environment'></a>
```cs
[NotifierModule]
[TestEnvironment("Mailcatcher")]
public partial class NotifierTests
{
    [VerifyTest]
    public void The_class_environment_registers_the_gated_service(INotifier notifier, IModuleEnvironment environment)
    {
        notifier.Should().BeOfType<CapturingNotifier>();
        environment.EnvironmentName.Should().Be("Mailcatcher");
    }

    [VerifyTest]
    [TestEnvironment("Production")]
    public void The_method_environment_wins(INotifier notifier)
    {
        notifier.Should().BeOfType<EmailNotifier>();
    }
}
```
<sup><a href='/samples/TestsModuleContainers/EnvironmentTests.cs#L33-L52' title='Snippet source file'>snippet source</a> | <a href='#snippet-module-environment' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test can take the `IModuleEnvironment` as a parameter, because `AddModules` registers it.

A container shared with `Scope` is built before any of its tests, so no test method names its environment. It uses the default environment, and it runs no `ITestStartupAttribute`. A `[Shared]` service can therefore come from another environment than the test declares. The child of each test still uses the test's environment:

<!-- snippet: shared-default-environment -->
<a id='snippet-shared-default-environment'></a>
```cs
[Container<NotifierModule>(Scope = ContainerScope.Class)]
[TestEnvironment("Mailcatcher")]
public partial class SharedNotifierTests
{
    [VerifyTest]
    public void A_shared_service_comes_from_the_default_environment([Shared] INotifier notifier, IModuleEnvironment environment)
    {
        notifier.Should().BeOfType<EmailNotifier>();
        environment.EnvironmentName.Should().Be("Mailcatcher");
    }
}
```
<sup><a href='/samples/TestsModuleContainers/EnvironmentTests.cs#L54-L66' title='Snippet source file'>snippet source</a> | <a href='#snippet-shared-default-environment' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The default environment comes from `ASPNETCORE_ENVIRONMENT` or `DOTNET_ENVIRONMENT`, and is `Production` when neither is set. A test that needs a shared service from its own environment uses the default `Scope = ContainerScope.Test`.

## `CurrentTest`

`CurrentTest` from DependencyModules.Testing answers for the running `[VerifyTest]` test. `Key` is its `TestContext`, `DisplayName` is its display name, `Assembly` is the assembly of its class, and `TryWriteLine` writes to its output until it ends:

<!-- snippet: current-test -->
<a id='snippet-current-test'></a>
```cs
[SutModule]
public partial class CurrentTestTests
{
    [VerifyTest]
    public void CurrentTest_answers_for_the_running_test(TestContext context)
    {
        CurrentTest.Key.Should().BeSameAs(context);
        CurrentTest.DisplayName.Should().Be(context.DisplayName);
        CurrentTest.TryWriteLine("This line is in the output of the test.").Should().BeTrue();
    }
}
```
<sup><a href='/samples/TestsModuleContainers/CurrentTestTests.cs#L10-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-current-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The generated code installs the provider in `CurrentTest.Provider` when none is set, so `TestOutputLoggerProvider` writes to the output of the running test too. Each test container also registers an `ICurrentTestProvider` bound to its test, which answers on a thread that did not flow the test.

The container is built inside the test. So a setup or startup attribute sees the running test, where under `DependencyModules.xUnit` it sees none:

<!-- snippet: startup-sees-the-test -->
<a id='snippet-startup-sees-the-test'></a>
```cs
public sealed class StartupRecord
{
    public string? DisplayName { get; set; }
}

[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RecordStartupAttribute : Attribute, ITestServiceSetupAttribute, ITestStartupAttribute
{
    public void SetupServiceCollection(ITestMethodContext testMethod, IServiceCollection serviceCollection) =>
        serviceCollection.AddSingleton<StartupRecord>();

    public Task StartupAsync(ITestMethodContext testMethod, IServiceProvider serviceProvider)
    {
        serviceProvider.GetRequiredService<StartupRecord>().DisplayName = CurrentTest.DisplayName;
        return Task.CompletedTask;
    }
}

[SutModule]
public partial class StartupTests
{
    [VerifyTest]
    [RecordStartup]
    public void A_startup_attribute_sees_the_running_test(StartupRecord record, TestContext context)
    {
        record.DisplayName.Should().Be(context.DisplayName);
    }
}
```
<sup><a href='/samples/TestsModuleContainers/CurrentTestTests.cs#L24-L53' title='Snippet source file'>snippet source</a> | <a href='#snippet-startup-sees-the-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## `[Mock]` from either package

A test keeps the `[Mock]` of DependencyModules.Testing. The generators treat `DependencyModules.Testing.Attributes.MockAttribute` the same as `VerificationGlue.Mocks.MockAttribute`. The parameter gets a generated mock, and a service of the module receives it:

<!-- snippet: dependency-modules-mock-parameter -->
<a id='snippet-dependency-modules-mock-parameter'></a>
```cs
[VerifyTest]
public void A_module_service_receives_the_mock(
    OrderService sut,
    [DependencyModules.Testing.Attributes.Mock] IClock clock)
{
    clock.Now.Returns(new DateTime(2026, 11, 28, 8, 0, 0));

    sut.Create(quantity: 2, price: 5).Created.Should().Be(new DateTime(2026, 11, 28, 8, 0, 0));
}
```
<sup><a href='/samples/TestsDependencyModules/DependencyModulesMockTests.cs#L24-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-dependency-modules-mock-parameter' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A file that imports both namespaces writes `[Mock]` as usual:

<!-- snippet: dependency-modules-mock -->
<a id='snippet-dependency-modules-mock'></a>
```cs
using DependencyModules.Testing.Attributes;
using VerificationGlue.Mocks;
```
<sup><a href='/samples/TestsDependencyModules/DependencyModulesMockTests.cs#L2-L5' title='Snippet source file'>snippet source</a> | <a href='#snippet-dependency-modules-mock' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Both namespaces declare `MockAttribute`, so `[Mock]` in that file would be CS0104. VerificationGlue.Tests adds `global using MockAttribute = VerificationGlue.Mocks.MockAttribute;` to the project. A using alias is found before a type that a namespace import brings in, so `[Mock]` binds to VerificationGlue's attribute in every file. A `MockAttribute` declared in the file's own namespace still comes before the alias. Code that reads DependencyModules' attribute by hand, such as a call to `TestParameterResolver`, does not see a bare `[Mock]`, so [VGT0012](../diagnostics/VGT0012.md) warns at a bare `[Mock]` on a parameter that the runner does not supply. Write `using DependencyModulesMock = DependencyModules.Testing.Attributes.MockAttribute;` and `[DependencyModulesMock]` for such a parameter.

A file that declares its own `MockAttribute` alias fails with CS1537 beside the global alias. Set `VerificationGlueMockAlias` to `false` in that project to leave the global alias out:

```xml
<PropertyGroup>
  <VerificationGlueMockAlias>false</VerificationGlueMockAlias>
</PropertyGroup>
```

A `[Mock]` parameter always gets a VerificationGlue mock. Set it up with `Returns` and check it with `Received` from VerificationGlue.Mocks. DependencyModules' NSubstitute, Moq and FakeItEasy support is not used. A `[Mock]` type that cannot be mocked is [VGM0001](../diagnostics/VGM0001.md).

## Call `TestParameterResolver` yourself

Code that calls DependencyModules.Testing's `TestParameterResolver` gets a VerificationGlue mock for a DependencyModules `[Mock]` parameter from `[VerificationGlueMockSupport]`. A `[VerifyTest]` does not need the attribute, because VerificationGlue.Tests creates its own mocks. When the project references DependencyModules.Testing, the VerificationGlue.Mocks generator writes `VerificationGlueMockSupportAttribute` into the project. It is an `IMockSupportAttribute` over `MockRegistry.Create(Type)`, and DependencyModules looks for it on the method, the class and then the assembly:

<!-- snippet: dependency-modules-mock-support -->
<a id='snippet-dependency-modules-mock-support'></a>
```cs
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
```
<sup><a href='/samples/TestsDependencyModules/MockSupportTests.cs#L12-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-dependency-modules-mock-support' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The generator writes a mock for each type named in a `[Mock]` parameter, so `IClock` needs nothing more. Add `[assembly: GenerateMock(typeof(T))]` only for a type that the attribute is asked for and that no `[Mock]` parameter and no `Mock.Of<T>()` names. Without it, `MockRegistry.Create` fails with a message that names `[assembly: GenerateMock]`.

The attribute is internal and is written only in a project that references DependencyModules.Testing. A project that sees the attribute of a referenced project through `InternalsVisibleTo` uses that one, and the generator writes none. The same attribute supplies the mocks under DependencyModules.xUnit and DependencyModules.NUnit, as [Getting started with mocks](getting-started-mocks.md#dependencymodulesxunit-and-dependencymodulesnunit) shows.

## Native AOT

The test method reaches DependencyModules as a `MethodInfo` from a generated `typeof(X).GetMethod(name, flags, types)` call. Native AOT keeps the method, because its name and types are constants. VerificationGlue does no other reflection over the method.

Under Native AOT, DependencyModules.Testing 1.8.0 fails the publish with IL2104 when warnings are errors. Its `[TestExport]` and `[InjectValues]` pass a `Type` without trimming annotations to `Microsoft.Extensions.DependencyInjection`, so in a published binary they cannot find the constructor of a type that only they name. The method lookup, `[Shared]`, `CurrentTest` and `[Mock]` work in a published binary. `eng/pack-and-consume.sh` publishes `samples/ModulesConsumer` with Native AOT in the Runtime mode for that reason.

## Next

- [Migrate from DependencyModules.xUnit](migrate-from-dependencymodules-xunit.md)
- [Give tests a service collection](service-collection.md)
- [Containers and scopes](containers-and-scopes.md)
