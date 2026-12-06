# Migrate from DependencyModules.xUnit

At the end of this page you can move tests from `DependencyModules.xUnit`'s `[ModuleTest]` to `[VerifyTest]`. Each test keeps its modules, its service parameters, its `[Mock]` parameters and its DependencyModules.Testing attributes.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromDependencyModulesXunit/Before`](../../samples/MigrateFromDependencyModulesXunit/Before), which uses `DependencyModules.xUnit4`, and [`samples/MigrateFromDependencyModulesXunit/After`](../../samples/MigrateFromDependencyModulesXunit/After), which uses `VerificationGlue.Tests`. `DependencyModules.xUnit` and `DependencyModules.xUnit4` have the same types, so the page applies to both. The modules come from [`samples/ModulesShop`](../../samples/ModulesShop). [Test a DependencyModules application](dependency-modules.md) covers each feature in full.

## Change the project

Remove the `xunit.v3`, `DependencyModules.xUnit` or `DependencyModules.xUnit4`, and mock support references, and the `OutputType`:

<!-- snippet: migrate-from-dependencymodules-xunit-project-before -->
<a id='snippet-migrate-from-dependencymodules-xunit-project-before'></a>
```csproj
<PropertyGroup>
  <OutputType>Exe</OutputType>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="xunit.v3" />
  <PackageReference Include="DependencyModules.xUnit4" />
  <PackageReference Include="DependencyModules.NSubstitute" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/Before/MigrateFromDependencyModulesXunit.Before.csproj#L3-L12' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-project-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Reference `VerificationGlue.Tests`:

<!-- snippet: reference-verificationglue-tests -->
<a id='snippet-reference-verificationglue-tests'></a>
```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Tests" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```
<sup><a href='/samples/PackageConsumer/PackageConsumer.csproj#L20-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-verificationglue-tests' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Reference `DependencyModules.Testing` 1.8.0 or later. The xUnit package brought it before:

<!-- snippet: migrate-from-dependencymodules-xunit-project-after -->
<a id='snippet-migrate-from-dependencymodules-xunit-project-after'></a>
```csproj
<ItemGroup>
  <PackageReference Include="DependencyModules.Testing" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/After/MigrateFromDependencyModulesXunit.After.csproj#L19-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-project-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Keep the reference to the project that declares the modules, and keep `DependencyModules.SourceGenerator` when the test project declares modules. `xunit.v3` and `VerificationGlue.Tests` run on different versions of Microsoft.Testing.Platform, so one project cannot reference both. `dotnet test` needs `"test": { "runner": "Microsoft.Testing.Platform" }` in `global.json`, as [Migrate from xunit](migrate-from-xunit.md#change-the-project) shows.

## What changes

| DependencyModules.xUnit | VerificationGlue.Tests |
|---|---|
| `[ModuleTest(typeof(SutModule))]` | `[VerifyTest]` with `[Container<SutModule>]` or `[SutModule]` |
| `[ModuleTest]` with module attributes | `[VerifyTest]` with the same module attributes |
| `[ModuleTest(typeof(A), typeof(B))]` | `[VerifyTest]` with `[Container<A>]` and `[B]`, or `[A]` and `[B]` |
| `[NSubstituteSupport]`, `[MoqSupport]` or `[FakeItEasySupport]` | Nothing on a `[VerifyTest]`. `[Mock]` gives a VerificationGlue mock. Code that calls `TestParameterResolver` and a test still on `[ModuleTest]` use the generated `[VerificationGlueMockSupport]`. |
| `[InlineData]` | `[Row]` |
| `[MemberData]` or `[ClassData]` | `[RowSource]` |
| `ITestCaseInfo` | a `TestContext` parameter |
| `ITestMethodContext` cast to `IXunitTestMethodContext` | `ITestMethodContext` with `Method` and `Attributes` only |
| `Skip`, `Explicit`, `Timeout` and `DisplayName` on `[ModuleTest]` | See [Skipped tests](migrate-from-xunit.md#skipped-tests) |

Put `using VerificationGlue.Tests;` and `using static VerificationGlue.VerifySyntax;` in each test file, or add them as global usings.

## What stays

These work as they do under `DependencyModules.xUnit`, because DependencyModules.Testing's `ModuleTestComposition` builds the container:

- Module attributes on the assembly, the class and the method, with their arguments, applied in the same order.
- `[TestExport]`, `[InjectValues]` and `[FromKeyedServices]` on a parameter.
- An `IModuleEnvironmentProvider`, an `ITestServiceSetupAttribute`, an `ITestStartupAttribute`, an `IServiceProviderBuilderAttribute` and an `ITestParameterValueProvider`.
- `[Shared]`.
- `CurrentTest` and `TestOutputLoggerProvider`.
- An `IServiceProvider` parameter, and a parameter that is an unregistered class.
- DM0021 for a `[Mock]` and a `[TestExport]` on the same method that name one service.

## Tests

<!-- snippet: migrate-from-dependencymodules-xunit-module-test-before -->
<a id='snippet-migrate-from-dependencymodules-xunit-module-test-before'></a>
```cs
[ModuleTest(typeof(SutModule))]
public void Create_saves_the_order(OrderService sut, IOrderStore store)
{
    var order = sut.Create(quantity: 2, price: 10);

    Assert.Contains(order, store.Orders);
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/Before/OrderServiceTests.cs#L22-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-module-test-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-dependencymodules-xunit-module-test-after -->
<a id='snippet-migrate-from-dependencymodules-xunit-module-test-after'></a>
```cs
[VerifyTest]
[Container<SutModule>]
public void Create_saves_the_order(OrderService sut, IOrderStore store)
{
    var order = sut.Create(quantity: 2, price: 10);

    store.Orders.Should().Contain(order);
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/After/OrderServiceTests.cs#L16-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-module-test-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[Container<SutModule>]` can go on the class or the assembly instead of each method. A module attribute such as `[SutModule]` gives the same services without `[Container<T>]`. [Name a module with `[Container<T>]`](dependency-modules.md#name-a-module-with-containert) gives the rules.

## Tests without parameters

A `[ModuleTest]` without parameters built a container under `DependencyModules.xUnit`, and its startup attributes ran. A `[VerifyTest]` without parameters builds none when its module comes from the class or the assembly. `TestContext.Services` is then null, and the startup attributes of the class and the assembly do not run for it. The same holds for a test that takes only row values and the built-in values `CancellationToken`, `TestContext` and `ITestOutput`.

To keep the container, take a parameter such as `IServiceProvider`, or put the module attribute on the method:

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

`[Container<SutModule>]` or a DependencyModules.Testing attribute such as an `ITestStartupAttribute` on the method keeps the container too. [A test that takes nothing from the container](dependency-modules.md#a-test-that-takes-nothing-from-the-container) gives the rule.

## Module attributes

A module attribute stays as it is:

<!-- snippet: migrate-from-dependencymodules-xunit-module-attribute-before -->
<a id='snippet-migrate-from-dependencymodules-xunit-module-attribute-before'></a>
```cs
[ModuleTest(typeof(SutModule))]
[MailModule("smtp.example.com", 25, Sender = "shop@example.com")]
public void Reads_the_mail_settings(MailSettings settings)
{
    Assert.Equal(new MailSettings("smtp.example.com", 25, "shop@example.com"), settings);
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/Before/OrderServiceTests.cs#L52-L59' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-module-attribute-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-dependencymodules-xunit-module-attribute-after -->
<a id='snippet-migrate-from-dependencymodules-xunit-module-attribute-after'></a>
```cs
[VerifyTest]
[Container<SutModule>]
[MailModule("smtp.example.com", 25, Sender = "shop@example.com")]
public void Reads_the_mail_settings(MailSettings settings)
{
    settings.Should().Be(new MailSettings("smtp.example.com", 25, "shop@example.com"));
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/After/OrderServiceTests.cs#L49-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-module-attribute-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Mocks

Remove the mock support attribute:

<!-- snippet: migrate-from-dependencymodules-xunit-mock-support-before -->
<a id='snippet-migrate-from-dependencymodules-xunit-mock-support-before'></a>
```cs
[assembly: NSubstituteSupport]
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/Before/OrderServiceTests.cs#L9-L11' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-mock-support-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Keep the `[Mock]` parameters. VerificationGlue's generators read DependencyModules.Testing's `[Mock]` as their own, so each parameter gets a mock generated at build time. The services of the module receive it:

<!-- snippet: migrate-from-dependencymodules-xunit-mock-before -->
<a id='snippet-migrate-from-dependencymodules-xunit-mock-before'></a>
```cs
[ModuleTest(typeof(SutModule))]
public void Create_stamps_the_order_with_the_clock([Mock] IClock clock, OrderService sut)
{
    clock.Now.Returns(new DateTime(2026, 11, 17));

    Assert.Equal(new DateTime(2026, 11, 17), sut.Create(quantity: 1, price: 1).Created);
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/Before/OrderServiceTests.cs#L32-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-mock-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-dependencymodules-xunit-mock-after -->
<a id='snippet-migrate-from-dependencymodules-xunit-mock-after'></a>
```cs
[VerifyTest]
[Container<SutModule>]
public void Create_stamps_the_order_with_the_clock([Mock] IClock clock, OrderService sut)
{
    clock.Now.Returns(new DateTime(2026, 11, 17));

    sut.Create(quantity: 1, price: 1).Created.Should().Be(new DateTime(2026, 11, 17));
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/After/OrderServiceTests.cs#L27-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-mock-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The file imports `VerificationGlue.Mocks` for `Returns` and `DependencyModules.Testing.Attributes` for `[TestExport]`. `[Mock]` still compiles, because VerificationGlue.Tests adds a global `MockAttribute` alias. [`[Mock]` from either package](dependency-modules.md#mock-from-either-package) describes it. The setup calls move from NSubstitute to VerificationGlue.Mocks. [Migrate from NSubstitute](migrate-from-nsubstitute.md) maps them.

Some code still asks DependencyModules for a `[Mock]` parameter's mock: a test that stays on `[ModuleTest]` during the move, and a test that calls `TestParameterResolver` itself. Replace `[NSubstituteSupport]` there with `[VerificationGlueMockSupport]`. The VerificationGlue.Mocks generator writes that attribute into each project that references DependencyModules.Testing, so the project declares no attribute class of its own. Delete a `VerificationGlueMockSupportAttribute` that the project wrote itself, or `[VerificationGlueMockSupport]` is CS0104 in a file that imports both namespaces. [Call `TestParameterResolver` yourself](dependency-modules.md#call-testparameterresolver-yourself) shows the attribute, and which types need `[assembly: GenerateMock]`.

## Rows

<!-- snippet: migrate-from-dependencymodules-xunit-rows-before -->
<a id='snippet-migrate-from-dependencymodules-xunit-rows-before'></a>
```cs
[ModuleTest(typeof(SutModule))]
[InlineData(2, 10, 20)]
[InlineData(3, 5, 15)]
public void Totals(int quantity, int price, int expected, OrderService sut)
{
    Assert.Equal(expected, sut.Create(quantity, price).Total);
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/Before/OrderServiceTests.cs#L42-L50' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-rows-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-dependencymodules-xunit-rows-after -->
<a id='snippet-migrate-from-dependencymodules-xunit-rows-after'></a>
```cs
[VerifyTest]
[Container<SutModule>]
[Row(2, 10, 20)]
[Row(3, 5, 15)]
public void Totals(int quantity, int price, int expected, OrderService sut)
{
    sut.Create(quantity, price).Total.Should().Be(expected);
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/After/OrderServiceTests.cs#L38-L47' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-rows-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A row's values go to the method's first parameters, and the container supplies the rest, as before. Each row is its own test with its own container. `DependencyModules.xUnit` disposes the containers of all rows after the last row. VerificationGlue disposes each one when its row ends. [Data rows](data-rows.md) describes `[Row]` and `[RowSource]`.

## `[TestExport]`

<!-- snippet: migrate-from-dependencymodules-xunit-test-export-before -->
<a id='snippet-migrate-from-dependencymodules-xunit-test-export-before'></a>
```cs
[TestExport(typeof(IClock), Implementation = typeof(FixedClock))]
public class FixedClockTests
{
    [ModuleTest(typeof(SutModule))]
    public void The_export_replaces_the_clock(OrderService sut)
    {
        Assert.Equal(new DateTime(2030, 1, 1), sut.Create(quantity: 1, price: 1).Created);
    }
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/Before/OrderServiceTests.cs#L70-L80' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-test-export-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-dependencymodules-xunit-test-export-after -->
<a id='snippet-migrate-from-dependencymodules-xunit-test-export-after'></a>
```cs
[Container<SutModule>]
[TestExport(typeof(IClock), Implementation = typeof(FixedClock))]
public partial class FixedClockTests
{
    [VerifyTest]
    public void The_export_replaces_the_clock(OrderService sut)
    {
        sut.Create(quantity: 1, price: 1).Created.Should().Be(new DateTime(2030, 1, 1));
    }
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/After/OrderServiceTests.cs#L76-L87' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-test-export-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Test information

`ITestCaseInfo` is an xUnit type, so VerificationGlue does not register it. Take a `TestContext` parameter instead. It has the test's `Uid`, `DisplayName`, `TestClass`, `Method` and `Attributes`:

<!-- snippet: migrate-from-dependencymodules-xunit-test-info-before -->
<a id='snippet-migrate-from-dependencymodules-xunit-test-info-before'></a>
```cs
[ModuleTest(typeof(SutModule))]
public void Knows_its_name(ITestCaseInfo info)
{
    Assert.Equal(nameof(Knows_its_name), info.TestMethod.MethodName);
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/Before/OrderServiceTests.cs#L61-L67' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-test-info-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-dependencymodules-xunit-test-info-after -->
<a id='snippet-migrate-from-dependencymodules-xunit-test-info-after'></a>
```cs
[VerifyTest]
[Container<SutModule>]
public void Knows_its_name(TestContext context)
{
    (context.Method?.Name).Should().Be(nameof(Knows_its_name));
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/After/OrderServiceTests.cs#L59-L66' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-test-info-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`CurrentTest` answers for the running test in a setup or startup attribute too. Under `DependencyModules.xUnit` it has no test there. [`CurrentTest`](dependency-modules.md#currenttest) shows it.

## Constructor parameters

`DependencyModules.xUnit` lets xUnit supply the test class constructor. Under VerificationGlue the test's container supplies it:

<!-- snippet: migrate-from-dependencymodules-xunit-constructor-after -->
<a id='snippet-migrate-from-dependencymodules-xunit-constructor-after'></a>
```cs
[Container<SutModule>]
public partial class StoreTests(IOrderStore store)
{
    [VerifyTest]
    public void The_constructor_gets_a_service_of_the_test_container(OrderService sut)
    {
        var order = sut.Create(quantity: 1, price: 2);

        store.Orders.Should().Contain(order);
    }
}
```
<sup><a href='/samples/MigrateFromDependencyModulesXunit/After/OrderServiceTests.cs#L89-L101' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-dependencymodules-xunit-constructor-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## What VerificationGlue does not support

- **NSubstitute, Moq and FakeItEasy support.** A `[Mock]` parameter always gets a VerificationGlue mock. An `IMockSupportAttribute` such as `[NSubstituteSupport]` still runs as a setup attribute, but it never creates a `[Mock]` parameter's mock. Move the setup and the checks to VerificationGlue.Mocks. Where DependencyModules itself creates the mock, `[VerificationGlueMockSupport]` supplies a VerificationGlue mock, as [Mocks](#mocks) describes.
- **Environments and startup attributes in a shared container.** A container shared with `Scope = ContainerScope.Class` or `Scope = ContainerScope.Assembly` is built before any test, so it uses the default environment and runs no `ITestStartupAttribute`. A `[Shared]` service can come from another environment than the test declares. Each test's child uses the test's environment. [Environments](dependency-modules.md#environments) shows it.
- **DependencyModules parameter attributes on constructor parameters.** A test class constructor parameter gets a registered service or a mock. Its `[InjectValues]` and other `ITestParameterValueProvider` attributes do not run. Move such a parameter to the test method.
- **xUnit types.** `ITestCaseInfo`, `IXunitTestMethodContext`, xUnit's data attributes and `TheoryDataRow` do not apply. The tables above give the replacements.
- **Native AOT with `[TestExport]` or `[InjectValues]`.** DependencyModules.Testing 1.8.0 fails a Native AOT publish with IL2104 when warnings are errors. [Native AOT](dependency-modules.md#native-aot) describes it.

## Next

- [Test a DependencyModules application](dependency-modules.md)
- [Migrate from xunit](migrate-from-xunit.md)
- [Migrate from NSubstitute](migrate-from-nsubstitute.md)
