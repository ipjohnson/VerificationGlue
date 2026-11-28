# Give tests a service collection

At the end of this page you can give tests a Microsoft.Extensions.DependencyInjection container with `[ServiceCollection<T>]` and `[ServiceCollection]`, replace a service with a `[Mock]` parameter, add DependencyModules modules to the container, and share one container across a class.

## Reference the package

The test project references `VerificationGlue.Tests` and `VerificationGlue.Tests.DependencyInjection`. Both have the same version. The package brings Microsoft.Extensions.DependencyInjection and a generator.

## Name the services with `[ServiceCollection<T>]`

`T` is a class with a public static `Configure` method that registers services:

<!-- snippet: service-collection-shop-services -->
<a id='snippet-service-collection-shop-services'></a>
```cs
public sealed class ShopServices
{
    public static void Configure(IServiceCollection services)
    {
        services.AddSingleton<IOrderStore, InMemoryOrderStore>();
        services.AddTransient<OrderService>();
        services.AddScoped<Basket>();
    }
}
```
<sup><a href='/samples/TestsDependencyInjection/Services.cs#L20-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-shop-services' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Put `[ServiceCollection<ShopServices>]` on a test class. Each test then gets a container with those services, and its parameters come from it. A `[Mock]` parameter replaces the registration of its type, so `OrderService` receives the mock:

<!-- snippet: service-collection-mock -->
<a id='snippet-service-collection-mock'></a>
```cs
[ServiceCollection<ShopServices>]
public partial class OrderServiceTests
{
    [VerifyTest]
    public void Create_stamps_the_order_with_the_clock([Mock] IClock clock, OrderService sut, IOrderStore store)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        var order = sut.Create(quantity: 2, price: 10);

        Verify(order.Created == new DateTime(2026, 11, 17));
        Verify(store.Orders.Count == 1);
    }
}
```
<sup><a href='/samples/TestsDependencyInjection/ServiceCollectionTests.cs#L10-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-mock' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The generator writes the call to `Configure`, so the container calls it with no reflection. A `T` with no such method fails the build with [VGD0001](../diagnostics/VGD0001.md). `[ServiceCollection<string>]` is one example.

`Configure` can take a second parameter of `TestContainerContext`. It holds the scope, the attributes of the scope and the test's output:

<!-- snippet: service-collection-payment-services -->
<a id='snippet-service-collection-payment-services'></a>
```cs
public sealed class PaymentServices
{
    public static void Configure(IServiceCollection services, TestContainerContext context)
    {
        context.Output.WriteLine($"Payment services for {context.Uid}");
        services.AddKeyedSingleton<IPaymentGateway, AcceptAll>("card");
        services.AddKeyedSingleton<IPaymentGateway, AcceptAll>("invoice");
        services.AddTransient<CheckoutService>();
    }
}
```
<sup><a href='/samples/TestsDependencyInjection/Services.cs#L32-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-payment-services' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Replace a keyed service

A `[Mock]` parameter with `[FromKeyedServices(key)]` replaces the registration under that key. The other keys keep their registrations:

<!-- snippet: service-collection-keyed-mock -->
<a id='snippet-service-collection-keyed-mock'></a>
```cs
[ServiceCollection<PaymentServices>]
public partial class CheckoutTests
{
    [VerifyTest]
    public void The_card_declines([Mock][FromKeyedServices("card")] IPaymentGateway card, CheckoutService sut)
    {
        card.Charge(10).Returns(false);

        Verify(!sut.Pay(10, byInvoice: false));
        Verify(sut.Pay(10, byInvoice: true));
    }
}
```
<sup><a href='/samples/TestsDependencyInjection/ServiceCollectionTests.cs#L27-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-keyed-mock' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Sources add up

`[ServiceCollection<T>]` goes on the assembly, a class or a method. The container of a test calls the `Configure` method of each one that applies, from the assembly to the class to the method. A source on the class does not replace the one on the assembly. A registration from the method comes last, so it wins when it registers the same service.

This assembly registers the clock for every test:

<!-- snippet: service-collection-assembly -->
<a id='snippet-service-collection-assembly'></a>
```cs
[assembly: ServiceCollection<ClockServices>]
```
<sup><a href='/samples/TestsDependencyInjection/Services.cs#L6-L8' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-assembly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: service-collection-clock-services -->
<a id='snippet-service-collection-clock-services'></a>
```cs
public sealed class ClockServices
{
    public static void Configure(IServiceCollection services) =>
        services.AddSingleton<IClock, SystemClock>();
}
```
<sup><a href='/samples/TestsDependencyInjection/Services.cs#L12-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-clock-services' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The class adds the shop's services, and one method adds a fixed clock:

<!-- snippet: service-collection-add-up -->
<a id='snippet-service-collection-add-up'></a>
```cs
[ServiceCollection<ShopServices>]
public partial class SourceOrderTests
{
    [VerifyTest]
    public void The_assembly_and_the_class_add_up(OrderService sut, IClock clock)
    {
        Verify(clock is SystemClock);
        Verify(sut.Create(quantity: 1, price: 3).Total == 3);
    }

    [VerifyTest]
    [ServiceCollection<FixedClockServices>]
    public void The_method_registers_last(OrderService sut)
    {
        Verify(sut.Create(quantity: 1, price: 3).Created == new DateTime(2030, 1, 1));
    }
}
```
<sup><a href='/samples/TestsDependencyInjection/ServiceCollectionTests.cs#L42-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-add-up' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test's `[Mock]` parameters are registered after every source. The modules of [Add DependencyModules modules](#add-dependencymodules-modules) are applied before every `Configure` method.

## Use `[ServiceCollection]` without a type

`[ServiceCollection]` gives the tests a container from the sources of the wider targets, and adds no source of its own. Here the class gets the clock from the assembly:

<!-- snippet: service-collection-plain -->
<a id='snippet-service-collection-plain'></a>
```cs
[ServiceCollection]
public partial class ClockTests
{
    [VerifyTest]
    public void Gets_the_assembly_clock(IClock clock)
    {
        Verify(clock is SystemClock);
    }
}
```
<sup><a href='/samples/TestsDependencyInjection/ServiceCollectionTests.cs#L62-L72' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-plain' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Add DependencyModules modules

When the test project references DependencyModules, a module attribute adds that module's services to the container. The module can come from a referenced project or from the test project. No VerificationGlue package references DependencyModules, so the test project references it:

<!-- snippet: reference-dependency-modules -->
<a id='snippet-reference-dependency-modules'></a>
```csproj
<ItemGroup>
  <ProjectReference Include="../ModulesShop/ModulesShop.csproj" />
  <PackageReference Include="DependencyModules.Runtime" />
  <PackageReference Include="DependencyModules.SourceGenerator" PrivateAssets="all" />
</ItemGroup>
```
<sup><a href='/samples/TestsDependencyModules/TestsDependencyModules.csproj#L21-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-dependency-modules' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`SutModule` is the module of a referenced project. `DependencyModules.SourceGenerator` writes its `[SutModule]` attribute:

<!-- snippet: sut-module -->
<a id='snippet-sut-module'></a>
```cs
[DependencyModule]
public partial class SutModule;
```
<sup><a href='/samples/ModulesShop/Shop.cs#L7-L10' title='Snippet source file'>snippet source</a> | <a href='#snippet-sut-module' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Give the assembly `[ServiceCollection]`, and put `[SutModule]` on a test class. Each test then gets the module's services, and a `[Mock]` parameter replaces the matching registration, so `OrderService` receives the mock:

<!-- snippet: modules-assembly -->
<a id='snippet-modules-assembly'></a>
```cs
[assembly: ServiceCollection]
[assembly: AuditModule]
```
<sup><a href='/samples/TestsDependencyModules/Modules.cs#L8-L11' title='Snippet source file'>snippet source</a> | <a href='#snippet-modules-assembly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: module-on-class -->
<a id='snippet-module-on-class'></a>
```cs
[SutModule]
public partial class OrderTests
{
    [VerifyTest]
    public void Stamps_the_order(OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        Verify(sut.Create(quantity: 2, price: 10).Created == clock.Now);
    }
}
```
<sup><a href='/samples/TestsDependencyModules/ModuleTests.cs#L9-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-module-on-class' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A module declared in the test project works the same way:

<!-- snippet: receipt-module -->
<a id='snippet-receipt-module'></a>
```cs
[DependencyModule(OnlyRealm = true)]
public partial class ReceiptModule : IServiceCollectionConfiguration
{
    public void ConfigureServices(IServiceCollection services) =>
        services.AddTransient<ReceiptPrinter>();
}
```
<sup><a href='/samples/TestsDependencyModules/Modules.cs#L55-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-receipt-module' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: module-in-test-project -->
<a id='snippet-module-in-test-project'></a>
```cs
[ReceiptModule]
public partial class ReceiptTests
{
    [VerifyTest]
    public void Prints_the_time([Mock] IClock clock, ReceiptPrinter printer)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17, 9, 30, 0));

        Verify(printer.Print(12) == "12 at 09:30");
    }
}
```
<sup><a href='/samples/TestsDependencyModules/ModuleTests.cs#L23-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-module-in-test-project' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Where a module attribute goes

A module attribute goes on the assembly, a class or a method. The modules are applied from the assembly to the class to the method, so the method's registration wins when two modules register the same service. `[assembly: AuditModule]` above reaches every test, and a class module comes after it:

<!-- snippet: module-on-assembly -->
<a id='snippet-module-on-assembly'></a>
```cs
public partial class AuditTests
{
    [VerifyTest]
    public void Every_test_gets_the_assembly_module(IAuditLog log)
    {
        Verify(log is AuditLog);
    }
}

[QuietAuditModule]
public partial class QuietAuditTests
{
    [VerifyTest]
    public void The_class_module_is_applied_after_the_assembly_module(IAuditLog log)
    {
        Verify(log is QuietAuditLog);
    }
}
```
<sup><a href='/samples/TestsDependencyModules/ModuleTests.cs#L37-L56' title='Snippet source file'>snippet source</a> | <a href='#snippet-module-on-assembly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A module on a method reaches only that test. The `Configure` method of a `[ServiceCollection<T>]` is called after every module, so it can replace a module's registration too:

<!-- snippet: module-on-method -->
<a id='snippet-module-on-method'></a>
```cs
[SutModule]
public partial class ClockTests
{
    [VerifyTest]
    public void Gets_the_clock_of_the_class_module(IClock clock)
    {
        Verify(clock is SystemClock);
    }

    [VerifyTest]
    [FixedClockModule]
    public void The_method_module_wins(OrderService sut)
    {
        Verify(sut.Create(quantity: 1, price: 3).Created == new DateTime(2030, 1, 1));
    }

    [VerifyTest]
    [ServiceCollection<FixedClockServices>]
    public void Configure_is_called_after_the_modules(IClock clock)
    {
        Verify(clock is FixedClock);
    }
}
```
<sup><a href='/samples/TestsDependencyModules/ModuleTests.cs#L58-L82' title='Snippet source file'>snippet source</a> | <a href='#snippet-module-on-method' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Modules with arguments

A module with constructor parameters and settable properties gets an attribute with the same parameters and properties. The module's attribute passes them to the module:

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

<!-- snippet: greeting-module -->
<a id='snippet-greeting-module'></a>
```cs
[DependencyModule(OnlyRealm = true)]
public partial class GreetingModule(string word, int times) : IServiceCollectionConfiguration
{
    public string Punctuation { get; set; } = ".";

    private Greeting Greeting => new(string.Join(" ", Enumerable.Repeat(word + Punctuation, times)));

    public void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton(Greeting);

    public override bool Equals(object? obj) =>
        obj is GreetingModule other && other.Greeting == Greeting;

    public override int GetHashCode() => Greeting.GetHashCode();
}
```
<sup><a href='/samples/TestsDependencyModules/Modules.cs#L84-L100' title='Snippet source file'>snippet source</a> | <a href='#snippet-greeting-module' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: module-arguments -->
<a id='snippet-module-arguments'></a>
```cs
[MailModule("smtp.example.com", 25, Sender = "shop@example.com")]
public partial class ModuleArgumentTests
{
    [VerifyTest]
    public void A_referenced_module_gets_its_arguments(MailSettings settings)
    {
        Verify(settings == new MailSettings("smtp.example.com", 25, "shop@example.com"));
    }

    [VerifyTest]
    [GreetingModule("Hello", 2, Punctuation = "!")]
    public void A_test_project_module_gets_its_arguments(Greeting greeting)
    {
        Verify(greeting.Text == "Hello! Hello!");
    }
}
```
<sup><a href='/samples/TestsDependencyModules/ModuleTests.cs#L84-L101' title='Snippet source file'>snippet source</a> | <a href='#snippet-module-arguments' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Name a module with `[ServiceCollection<T>]`

`T` can be a module that has a public parameterless constructor. The container adds `new T()` with the other modules of the test:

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

        Verify(store.Orders.Count == 1);
    }

    [VerifyTest]
    [ServiceCollection<ReceiptModule>]
    public void Names_a_module_of_the_test_project([Mock] IClock clock, ReceiptPrinter printer)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17, 18, 5, 0));

        Verify(printer.Print(3) == "3 at 18:05");
    }
}
```
<sup><a href='/samples/TestsDependencyModules/ModuleTests.cs#L103-L124' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-module' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`T` counts as a module when it implements `IDependencyModule` or is a class marked `[DependencyModule]`. A `T` that has a `Configure` method is called through `Configure`. A module without a public parameterless constructor fails the build with [VGD0001](../diagnostics/VGD0001.md).

### A module attribute without `[ServiceCollection]`

A test with a module attribute and no `[ServiceCollection]` or other `[Container<T>]` gets the same container. It holds the modules of the attributes in scope and the test's `[Mock]` parameters. With DependencyModules.Testing 1.8.0 or later it also applies DependencyModules.Testing's attributes, as the next sections show. The project needs `Microsoft.Extensions.DependencyInjection`, or the build reports [VGT0009](../diagnostics/VGT0009.md). `[Container<SutModule>]` names a module the same way as `[ServiceCollection<SutModule>]`. Use `[ServiceCollection]` for what it adds: a `Configure` method through `[ServiceCollection<T>]`, and a container shared with `Scope`.

In both forms an attribute that implements DependencyModules' `IModuleEnvironmentProvider` names the environment of the test's `[IfEnvironment]` services, and the narrowest one that answers decides.

A test project that does not reference DependencyModules builds without this code, and its generated code names no DependencyModules type. `eng/pack-and-consume.sh` publishes `samples/ModulesConsumer`, a test project with its own modules, with Native AOT and runs its tests.

### Keep DependencyModules' `[Mock]`

A test that moves from DependencyModules' xUnit or NUnit runner to `[VerifyTest]` keeps its `[Mock]` parameters. The generators treat `DependencyModules.Testing.Attributes.MockAttribute` the same as `VerificationGlue.Mocks.MockAttribute`. The parameter gets a generated mock, and a service of the module receives it:

<!-- snippet: dependency-modules-mock-parameter -->
<a id='snippet-dependency-modules-mock-parameter'></a>
```cs
[VerifyTest]
public void A_module_service_receives_the_mock(
    OrderService sut,
    [DependencyModules.Testing.Attributes.Mock] IClock clock)
{
    clock.Now.Returns(new DateTime(2026, 11, 28, 8, 0, 0));

    Verify(sut.Create(quantity: 2, price: 5).Created == new DateTime(2026, 11, 28, 8, 0, 0));
}
```
<sup><a href='/samples/TestsDependencyModules/DependencyModulesMockTests.cs#L24-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-dependency-modules-mock-parameter' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A `[FromKeyedServices]` key on the parameter registers the mock under that key, as it does for VerificationGlue's `[Mock]`.

A file that imports both namespaces writes `[Mock]` as usual:

<!-- snippet: dependency-modules-mock -->
<a id='snippet-dependency-modules-mock'></a>
```cs
using DependencyModules.Testing.Attributes;
using VerificationGlue.Mocks;
```
<sup><a href='/samples/TestsDependencyModules/DependencyModulesMockTests.cs#L2-L5' title='Snippet source file'>snippet source</a> | <a href='#snippet-dependency-modules-mock' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Both namespaces declare `MockAttribute`, so `[Mock]` in that file would be CS0104. VerificationGlue.Tests adds `global using MockAttribute = VerificationGlue.Mocks.MockAttribute;` to the project. A using alias is found before a type that a namespace import brings in, so `[Mock]` binds to VerificationGlue's attribute in every file. A `MockAttribute` declared in the file's own namespace still comes before the alias.

A file that declares its own `MockAttribute` alias fails with CS1537 beside the global alias. Set `VerificationGlueMockAlias` to `false` in that project to leave the global alias out:

```xml
<PropertyGroup>
  <VerificationGlueMockAlias>false</VerificationGlueMockAlias>
</PropertyGroup>
```

DependencyModules' NSubstitute, Moq and FakeItEasy support stays a feature of its xUnit and NUnit runners. Under `[VerifyTest]`, the `[Mock]` attribute's own setup is not called. An `IMockSupportAttribute` such as `[NSubstituteSupport]` runs as a setup attribute in a module container, but it never creates a `[Mock]` parameter's double. A `[Mock]` parameter always gets a VerificationGlue mock, so set it up with `Returns` and check it with `Received` from VerificationGlue.Mocks. [Migrate from NSubstitute](migrate-from-nsubstitute.md) maps the NSubstitute calls.

DependencyModules' generator reports DM0021 when a `[Mock]` parameter and a `[TestExport]` on the same method name one service. From DependencyModules 1.8.0 it reads either `MockAttribute`. VerificationGlue reports nothing of its own for that case. A `[Mock]` type that cannot be mocked is [VGM0001](../diagnostics/VGM0001.md), which DependencyModules does not report.

### DependencyModules.Testing attributes

With DependencyModules.Testing 1.8.0 or later referenced, a module container is built by DependencyModules.Testing's `ModuleTestComposition`, the entry point that DependencyModules' xUnit and NUnit runners call. So `[TestExport]`, `[InjectValues]`, an `IModuleEnvironmentProvider`, an `ITestStartupAttribute`, an `IServiceProviderBuilderAttribute`, a parameter's `ITestParameterValueProvider` and `[Shared]` behave as they do under `DependencyModules.xUnit`. The test's `[Mock]` parameters are registered after the setup attributes, so a `[Mock]` beats a `[TestExport]` for the same service:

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
        Verify(sut.Create(quantity: 1, price: 2).Created == new DateTime(2030, 1, 1));
    }

    [VerifyTest]
    public void A_mock_beats_the_export(OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28));

        Verify(sut.Create(quantity: 1, price: 2).Created == new DateTime(2026, 11, 28));
    }
}
```
<sup><a href='/samples/TestsDependencyModules/TestingAttributeTests.cs#L16-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-testing-attributes' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[InjectValues]` gives the constructor arguments of an unregistered class, and the container supplies the rest:

<!-- snippet: inject-values -->
<a id='snippet-inject-values'></a>
```cs
[VerifyTest]
public void Builds_an_unregistered_class([InjectValues("wholesale")] Quote quote)
{
    Verify(quote.Customer == "wholesale");
    Verify(quote.Clock is SystemClock);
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

    Verify(regional.Now == new DateTime(2026, 11, 28, 7, 0, 0));
}
```
<sup><a href='/samples/TestsDependencyModules/TestingAttributeTests.cs#L98-L106' title='Snippet source file'>snippet source</a> | <a href='#snippet-keyed-mock' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`CurrentTest` from DependencyModules.Testing answers for the running `[VerifyTest]` test: `Key` is its `TestContext`, `DisplayName` its display name, and `TryWriteLine` writes to its output until it ends. Each test container also registers an `ICurrentTestProvider` bound to its test. The container is built inside the test, so a startup attribute sees the running test, where under `DependencyModules.xUnit` it sees none.

`[ServiceCollection]` does not apply these attributes, and neither does a DependencyModules.Testing older than 1.8.0. The build reports [VGT0011](../diagnostics/VGT0011.md) for each such attribute.

The test method reaches DependencyModules as a `MethodInfo` from a generated `typeof(X).GetMethod(name, flags, types)` call, which Native AOT keeps because its name and types are constants. VerificationGlue does no other reflection over the method.

Under Native AOT, DependencyModules.Testing 1.8.0 fails the publish with IL2104 when warnings are errors. Its `[TestExport]` and `[InjectValues]` pass a `Type` without trimming annotations to `Microsoft.Extensions.DependencyInjection`, so in a published binary they cannot find the constructor of a type that only they name. The method lookup, `[Shared]`, `CurrentTest` and `[Mock]` work in a published binary. `samples/ModulesConsumer`, which `eng/pack-and-consume.sh` publishes with Native AOT, uses the Runtime mode for that reason.

### Share a module container with `[Shared]`

`[Container<SutModule>(Scope = ContainerScope.Class)]` builds one module container for the class, and a child container for each test. A `[Shared]` parameter gets the class container's instance, so every test of the class sees one store. Each test's `[Mock]` parameters are registered in its own child, so each test still gets its own mock. `Scope = ContainerScope.Assembly` shares one container across the assembly, and `[TestExport(Shared = true)]` on the class or the assembly shares the exported service the same way:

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

        Verify(sut.Create(quantity: 1, price: 3).Created == new DateTime(2026, 11, 28, 9, 0, 0));
        Verify(Stores.All(seen => ReferenceEquals(seen, store)));
    }

    [VerifyTest]
    public void Evening_order([Shared] IOrderStore store, OrderService sut, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 28, 18, 0, 0));
        Stores.Add(store);

        Verify(sut.Create(quantity: 2, price: 3).Created == new DateTime(2026, 11, 28, 18, 0, 0));
        Verify(Stores.All(seen => ReferenceEquals(seen, store)));
    }
}
```
<sup><a href='/samples/TestsDependencyModules/TestingAttributeTests.cs#L52-L78' title='Snippet source file'>snippet source</a> | <a href='#snippet-shared-module-container' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A parameter without `[Shared]` gets the child's own instance. The shared container is built from the modules and the `[TestExport(Shared = true)]` attributes of its scope, with the default environment. A module whose constructor needs arguments takes them from its attribute on that scope, such as `[Container<MailModule>(Scope = ContainerScope.Class)]` with `[MailModule("smtp.example.com", 25)]` on the class.

## Share a container across a class or the assembly

`Scope = ContainerScope.Class` builds one container for the tests of the class, from the attributes of the class and the assembly. `Scope = ContainerScope.Assembly` builds one from the attributes of the assembly. Each test gets its own service scope, so a scoped service such as `Basket` is new in each test, and a singleton such as the store is shared:

<!-- snippet: service-collection-shared -->
<a id='snippet-service-collection-shared'></a>
```cs
[ServiceCollection<ShopServices>(Scope = ContainerScope.Class)]
public partial class OrderHistoryTests
{
    private static readonly ConcurrentBag<(Basket Basket, IOrderStore Store)> s_seen = [];

    [VerifyTest]
    public void Saves_an_order(OrderService sut, IOrderStore store, Basket basket)
    {
        s_seen.Add((basket, store));
        var order = sut.Create(quantity: 3, price: 2);

        Verify(store.Orders.Contains(order));
        Verify(s_seen.All(seen => seen.Store == store));
        Verify(s_seen.Count(seen => seen.Basket == basket) == 1);
    }

    [VerifyTest]
    public void Sees_the_same_store(IOrderStore store, Basket basket)
    {
        s_seen.Add((basket, store));

        Verify(s_seen.All(seen => seen.Store == store));
        Verify(s_seen.Count(seen => seen.Basket == basket) == 1);
    }
}
```
<sup><a href='/samples/TestsDependencyInjection/ServiceCollectionTests.cs#L74-L100' title='Snippet source file'>snippet source</a> | <a href='#snippet-service-collection-shared' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A shared container does not read the attributes of a narrower target. `[ServiceCollection<T>(Scope = ContainerScope.Class)]` on a method, or `Scope = ContainerScope.Assembly` on a class or a method, fails the build with [VGD0002](../diagnostics/VGD0002.md).

A test of a shared container cannot take a `[Mock]` parameter. The service scope adds no registrations, so the services would not receive the mock. The build fails with [VGT0008](../diagnostics/VGT0008.md). Use the default scope for tests with mocks.

## Next

- [Containers and scopes](containers-and-scopes.md)
- [Parameters and where they come from](test-parameters.md)
