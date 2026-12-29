# Migrate from WebApplicationFactory

At the end of this page you can move a test that uses `WebApplicationFactory<TEntryPoint>` from `Microsoft.AspNetCore.Mvc.Testing` to `VerificationGlue.Tests.AspNetCore`. Each test keeps its requests, its replaced services and its configuration, and the factory goes away.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromWebApplicationFactory/Before`](../../samples/MigrateFromWebApplicationFactory/Before), which uses xunit v3 and `WebApplicationFactory`, and [`samples/MigrateFromWebApplicationFactory/After`](../../samples/MigrateFromWebApplicationFactory/After), which uses `VerificationGlue.Tests.AspNetCore`. Both test the app in [`samples/ShopApi`](../../samples/ShopApi), which [Getting started with VerificationGlue.Tests.AspNetCore](getting-started-aspnetcore.md#the-app) shows.

This page covers the app and its host. `[Fact]` becomes `[VerifyTest]` and `Assert` becomes a fluent check with `Should()`, as [Migrate from xunit](migrate-from-xunit.md) and [Migrate from xunit assertions](migrate-from-xunit-assert.md) describe.

## Change the project

Remove the `xunit.v3` and `Microsoft.AspNetCore.Mvc.Testing` references and the `OutputType`:

<!-- snippet: migrate-from-waf-project-before -->
<a id='snippet-migrate-from-waf-project-before'></a>
```csproj
<PropertyGroup>
  <OutputType>Exe</OutputType>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="xunit.v3" />
  <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/Before/MigrateFromWebApplicationFactory.Before.csproj#L3-L11' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-project-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Reference `VerificationGlue.Tests` and `VerificationGlue.Tests.AspNetCore` instead:

<!-- snippet: reference-verificationglue-tests-aspnetcore -->
<a id='snippet-reference-verificationglue-tests-aspnetcore'></a>
```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Tests" Version="$(VerificationGlueVersion)" />
  <PackageReference Include="VerificationGlue.Tests.AspNetCore" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```
<sup><a href='/samples/AppTestsAot/Tests/AppTestsAot.csproj#L16-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-verificationglue-tests-aspnetcore' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The two packages must have the same version. Keep the reference to the app's project. `VerificationGlue.Tests` needs the test runner setting that [Install](getting-started-aspnetcore.md#install) shows.

## Name the app

`WebApplicationFactory<OrderStore>` names the app by a type that the app declares. Write a partial class with `[WebAppEntry<T>]` that names the same type:

<!-- snippet: migrate-from-waf-entry-after -->
<a id='snippet-migrate-from-waf-entry-after'></a>
```cs
using ShopApi;
using VerificationGlue.Tests.AspNetCore;

namespace MigrateFromWebApplicationFactory.After;

[WebAppEntry<OrderStore>]
public sealed partial class ShopApiEntry;
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/After/ShopApiEntry.cs#L1-L9' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-entry-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test classes name this entry type in `[WebApp<ShopApiEntry>]`. One entry type serves every test class of the project. [Name the app](getting-started-aspnetcore.md#name-the-app) shows the other forms of `[WebAppEntry]`.

## Write a test

A test with the factory takes it from a class fixture and asks it for a client:

<!-- snippet: migrate-from-waf-first-test-before -->
<a id='snippet-migrate-from-waf-first-test-before'></a>
```cs
public class OrderTests(WebApplicationFactory<OrderStore> factory) : IClassFixture<WebApplicationFactory<OrderStore>>
{
    [Fact]
    public async Task Post_saves_the_order()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2), TestContext.Current.CancellationToken);
        var order = await response.Content.ReadFromJsonAsync<Order>(TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(2, order!.Quantity);
    }
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/Before/OrderTests.cs#L12-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-first-test-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

With `VerificationGlue.Tests.AspNetCore`, the class is partial and has `[WebApp<ShopApiEntry>]`. The test takes the `HttpClient` as a parameter:

<!-- snippet: migrate-from-waf-first-test-after -->
<a id='snippet-migrate-from-waf-first-test-after'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class OrderTests
{
    [VerifyTest]
    public async Task Post_saves_the_order(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        response.IsSuccessStatusCode.Should().BeTrue();
        order!.Quantity.Should().Be(2);
    }
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/After/OrderTests.cs#L11-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-first-test-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The class has no constructor and does not implement `IClassFixture`. The client calls the app on TestServer, as the factory's client does. A test that passed `TestContext.Current.CancellationToken` takes a `CancellationToken` parameter instead, as [Migrate from xunit](migrate-from-xunit.md) shows.

## Take the app's services

The factory gives the app's services through `factory.Services`. A class fixture shares one app across the class, so the store also holds the orders of the class's other tests:

<!-- snippet: migrate-from-waf-services-before -->
<a id='snippet-migrate-from-waf-services-before'></a>
```cs
var client = factory.CreateClient();
var store = factory.Services.GetRequiredService<IOrderStore>();

var response = await client.PostAsJsonAsync("/orders", new CreateOrder(3), TestContext.Current.CancellationToken);
var order = await response.Content.ReadFromJsonAsync<Order>(TestContext.Current.CancellationToken);

Assert.Contains(order!, store.Orders);
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/Before/OrderTests.cs#L52-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-services-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test takes the service as a parameter instead. `[WebApp<ShopApiEntry>]` starts an app for each test, so the store holds the orders of this test alone:

<!-- snippet: migrate-from-waf-services-after -->
<a id='snippet-migrate-from-waf-services-after'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class StoreTests
{
    [VerifyTest]
    public async Task Post_saves_the_order_in_the_store(HttpClient client, IOrderStore store)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(3));

        var order = store.Orders.Should().ContainSingle().Which;
        order.Id.Should().Be(1);
        order.Quantity.Should().Be(3);
    }
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/After/OrderTests.cs#L60-L74' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-services-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A scoped service comes from a scope that the test owns. A test can also take `IHost`.

## Keep one app for the class

A test that reads what another test of the class saved needs the app that the class fixture shared:

<!-- snippet: migrate-from-waf-shared-before -->
<a id='snippet-migrate-from-waf-shared-before'></a>
```cs
public class ReportTests(WebApplicationFactory<OrderStore> factory) : IClassFixture<WebApplicationFactory<OrderStore>>
{
    [Fact]
    public async Task Each_test_sees_the_orders_of_the_others()
    {
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/orders", new CreateOrder(1), TestContext.Current.CancellationToken);

        var orders = await client.GetFromJsonAsync<Order[]>("/orders", TestContext.Current.CancellationToken);

        Assert.Contains(orders!, order => order.Quantity == 1);
    }
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/Before/OrderTests.cs#L64-L78' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-shared-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Set `Scope = ContainerScope.Class` on `[WebApp<ShopApiEntry>]` to start one app for the class:

<!-- snippet: migrate-from-waf-shared-after -->
<a id='snippet-migrate-from-waf-shared-after'></a>
```cs
[WebApp<ShopApiEntry>(Scope = ContainerScope.Class)]
public partial class ReportTests
{
    [VerifyTest]
    public async Task Each_test_sees_the_orders_of_the_others(HttpClient client)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(1));

        var orders = await client.GetFromJsonAsync<Order[]>("/orders");

        orders!.Any(order => order.Quantity == 1).Should().BeTrue();
    }
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/After/OrderTests.cs#L76-L90' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-shared-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`ContainerScope.Assembly` shares one app across the test project, as an xunit assembly fixture does. A test of a shared app cannot take a `[Mock]` parameter, and a configuration attribute on its method fails the build. [What a shared app cannot do](share-an-app-across-a-class.md#what-a-shared-app-cannot-do) gives both rules.

## Replace a service

The factory replaces a service in `ConfigureTestServices` on a copy of itself:

<!-- snippet: migrate-from-waf-replace-service-before -->
<a id='snippet-migrate-from-waf-replace-service-before'></a>
```cs
using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
    services.AddSingleton<IClock>(new FixedClock(new DateTime(2026, 11, 17)))));
var client = app.CreateClient();

var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2), TestContext.Current.CancellationToken);
var order = await response.Content.ReadFromJsonAsync<Order>(TestContext.Current.CancellationToken);

Assert.Equal(new DateTime(2026, 11, 17), order!.Created);
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/Before/OrderTests.cs#L34-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-replace-service-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A `[Mock]` parameter replaces the app's registration of its type in the test's app:

<!-- snippet: migrate-from-waf-replace-service-after -->
<a id='snippet-migrate-from-waf-replace-service-after'></a>
```cs
[VerifyTest]
public async Task Post_stamps_the_order_with_the_clock(HttpClient client, [Mock] IClock clock)
{
    clock.Now.Returns(new DateTime(2026, 11, 17));

    var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
    var order = await response.Content.ReadFromJsonAsync<Order>();

    order!.Created.Should().Be(new DateTime(2026, 11, 17));
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/After/OrderTests.cs#L30-L41' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-replace-service-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The mock is registered before the app starts. The parameter and the service that the endpoint receives are the same instance, so a setup in the test reaches the app. [Getting started with VerificationGlue.Mocks](getting-started-mocks.md) shows the setup syntax.

## Keep a hand-written fake

A project may have its own fake for `ConfigureTestServices`, such as this `FixedClock`:

<!-- snippet: migrate-from-waf-fixed-clock -->
<a id='snippet-migrate-from-waf-fixed-clock'></a>
```cs
public sealed class FixedClock(DateTime now) : IClock
{
    public DateTime Now => now;
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/Before/FixedClock.cs#L5-L10' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-fixed-clock' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

To keep it, write an attribute that implements `ITestScopeListener` and registers the fake with `TestScope.AddOverride`:

<!-- snippet: migrate-from-waf-fixed-clock-attribute -->
<a id='snippet-migrate-from-waf-fixed-clock-attribute'></a>
```cs
/// <summary>Registers a <see cref="FixedClock"/> in the app of each test of the class.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class FixedClockAttribute(int year, int month, int day) : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope)
    {
        if (scope.Kind == TestScopeKind.Test)
        {
            scope.AddOverride<IClock>(new FixedClock(new DateTime(year, month, day)));
        }

        return default;
    }

    public ValueTask OnDisposingAsync(TestScope scope) => default;
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/After/FixedClockAttribute.cs#L11-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-fixed-clock-attribute' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Put the attribute on the test class. Each test's app gets the fake in place of its `IClock`:

<!-- snippet: migrate-from-waf-keep-fake-after -->
<a id='snippet-migrate-from-waf-keep-fake-after'></a>
```cs
[WebApp<ShopApiEntry>]
[FixedClock(2026, 11, 17)]
public partial class FixedClockTests
{
    [VerifyTest]
    public async Task Post_stamps_the_order_with_the_fake(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        order!.Created.Should().Be(new DateTime(2026, 11, 17));
    }
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/After/OrderTests.cs#L44-L58' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-keep-fake-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

When the test sets the fake's state itself, it can take the fake as a parameter instead, and needs no attribute class. Give the fake a constructor that takes no arguments, and mark the parameter `[Fake<IClock>]`. [Control time in a test](control-time-in-a-test.md) shows it, with `FakeTimeProvider` for an app that takes `TimeProvider`.

`OnCreatedAsync` for a test scope runs before the app starts, which is when the scope takes overrides. [Scope listeners](extending.md#scope-listeners) describes when each method runs.

## Set a configuration value

The factory sets a value with `UseSetting` on a copy of itself:

<!-- snippet: migrate-from-waf-setting-before -->
<a id='snippet-migrate-from-waf-setting-before'></a>
```cs
[Fact]
public async Task Post_rejects_more_than_the_maximum()
{
    using var app = factory.WithWebHostBuilder(builder => builder.UseSetting("Orders:MaxQuantity", "5"));
    var client = app.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new CreateOrder(6), TestContext.Current.CancellationToken);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/Before/OrderTests.cs#L82-L93' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-setting-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Put `[AppSetting]` on the test instead:

<!-- snippet: migrate-from-waf-setting-after -->
<a id='snippet-migrate-from-waf-setting-after'></a>
```cs
[VerifyTest]
[AppSetting("Orders:MaxQuantity", "5")]
public async Task Post_rejects_more_than_the_maximum(HttpClient client)
{
    var response = await client.PostAsJsonAsync("/orders", new CreateOrder(6));

    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/After/OrderTests.cs#L95-L104' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-setting-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[AppSetting]` also goes on the class or the assembly. The app receives the value as a command-line argument. [Configure the app for a test](configure-the-app-for-a-test.md) gives the placement rules and shows how the values reach the app.

## Move a custom factory

A factory subclass sets the environment and the configuration for each class that uses it:

<!-- snippet: migrate-from-waf-custom-factory-before -->
<a id='snippet-migrate-from-waf-custom-factory-before'></a>
```cs
public sealed class StagingShopFactory : WebApplicationFactory<OrderStore>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Staging");
        builder.UseSetting("Orders:MaxQuantity", "3");
    }
}

public class StagingTests(StagingShopFactory factory) : IClassFixture<StagingShopFactory>
{
    [Fact]
    public void The_app_runs_as_staging()
    {
        var environment = factory.Services.GetRequiredService<IHostEnvironment>();

        Assert.True(environment.IsStaging());
    }

    [Fact]
    public async Task Post_rejects_more_than_the_staging_maximum()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(4), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/Before/StagingTests.cs#L12-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-custom-factory-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Put `[AppEnvironment]` and `[AppSetting]` on the class instead of `UseEnvironment` and `UseSetting`:

<!-- snippet: migrate-from-waf-custom-factory-after -->
<a id='snippet-migrate-from-waf-custom-factory-after'></a>
```cs
[WebApp<ShopApiEntry>]
[AppEnvironment("Staging")]
[AppSetting("Orders:MaxQuantity", "3")]
public partial class StagingTests
{
    [VerifyTest]
    public void The_app_runs_as_staging(IHostEnvironment environment)
    {
        environment.IsStaging().Should().BeTrue();
    }

    [VerifyTest]
    public async Task Post_rejects_more_than_the_staging_maximum(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(4));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
```
<sup><a href='/samples/MigrateFromWebApplicationFactory/After/StagingTests.cs#L11-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-waf-custom-factory-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The factory subclass goes away. Each test of the class gets its own app with these values. Add `Scope = ContainerScope.Class` to keep one app for the class, as the fixture did. Services that the subclass replaced in `ConfigureTestServices` move to an attribute, as [Keep a hand-written fake](#keep-a-hand-written-fake) shows.

## Keep a test on WebApplicationFactory

A test with `WebApplicationFactory` also runs on `VerificationGlue.Tests` as it is, so you can change the runner first and move the tests off the factory later. Keep the `Microsoft.AspNetCore.Mvc.Testing` reference until the last such test has moved. This test is in [`samples/TestsWebApplicationFactory`](../../samples/TestsWebApplicationFactory), which CI runs:

<!-- snippet: waf-on-verificationglue-tests -->
<a id='snippet-waf-on-verificationglue-tests'></a>
```cs
[VerifyTest]
public async Task Post_saves_the_order()
{
    await using var factory = new WebApplicationFactory<OrderStore>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
    var order = await response.Content.ReadFromJsonAsync<Order>();

    response.IsSuccessStatusCode.Should().BeTrue();
    order!.Quantity.Should().Be(2);
}
```
<sup><a href='/samples/TestsWebApplicationFactory/OrderTests.cs#L13-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-waf-on-verificationglue-tests' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test runs in the test project's output directory, whatever directory the run was started from. The build writes `MvcTestingAppManifest.json` there, and the factory reads the app's content root from it. So the factory finds an app in any folder of the solution, under `dotnet test` and when the test executable is started directly. [Current directory](test-lifecycle.md#current-directory) has the rules.

## Other differences

- The app reads its `appsettings.json` from the test output directory. `WebApplicationFactory` uses the app's project directory. [How the values reach the app](configure-the-app-for-a-test.md#how-the-values-reach-the-app) explains why.
- The app's log goes to the test's output. [Run the tests](getting-started-aspnetcore.md#run-the-tests) shows it.
- A test that needs a real port takes `[Kestrel]`. [Test an app on a real port](test-an-app-on-a-real-port.md) shows it.

## Next

- [Getting started with VerificationGlue.Tests.AspNetCore](getting-started-aspnetcore.md)
- [Configure the app for a test](configure-the-app-for-a-test.md)
- [Share an app across a class](share-an-app-across-a-class.md)
- [Migrate from xunit](migrate-from-xunit.md)
