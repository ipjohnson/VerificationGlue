# Getting started with VerificationGlue.Tests.AspNetCore

At the end of this page you have a test project that starts your ASP.NET Core app for each test, calls it with an `HttpClient`, and replaces one of its services with a `[Mock]`.

`VerificationGlue.Tests.AspNetCore` builds on `VerificationGlue.Tests`. Read [Getting started with VerificationGlue.Tests](getting-started-tests.md) first if you have not written a `[VerifyTest]` yet. If your tests use `WebApplicationFactory`, [Migrate from WebApplicationFactory](migrate-from-webapplicationfactory.md) moves them.

## The app

The examples test this app. It has a minimal API endpoint that saves an order with the time from `IClock`, and an MVC controller that returns the time:

<!-- snippet: shop-api-program -->
<a id='snippet-shop-api-program'></a>
```cs
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IOrderStore, OrderStore>();
builder.Services.AddControllers();
builder.Services.AddApiKeyAuthentication();
builder.Services.AddQuotes();
builder.Services.AddPrices();

var app = builder.Build();

app.MapPost("/orders", (CreateOrder request, IClock clock, IOrderStore store, IConfiguration configuration, ILogger<Program> log) =>
{
    if (request.Quantity > int.Parse(configuration["Orders:MaxQuantity"]!, CultureInfo.InvariantCulture))
    {
        return Results.BadRequest();
    }

    var order = store.Add(request.Quantity, clock.Now);
    log.LogInformation("Saved order {Id} of {Quantity}", order.Id, order.Quantity);
    return Results.Ok(order);
});
app.MapGet("/orders", (IOrderStore store) => store.Orders);
app.MapQuotes();
app.MapPrices();
app.MapOrdersPage();
app.MapControllers();

app.Run();
```
<sup><a href='/samples/ShopApi/Program.cs#L4-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-shop-api-program' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shop-api-controller -->
<a id='snippet-shop-api-controller'></a>
```cs
[ApiController]
[Route("clock")]
public sealed class ClockController(IClock clock) : ControllerBase
{
    [HttpGet]
    public DateTime Get() => clock.Now;
}
```
<sup><a href='/samples/ShopApi/Shop.cs#L53-L61' title='Snippet source file'>snippet source</a> | <a href='#snippet-shop-api-controller' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The app needs no change for its tests. It does not declare `public partial class Program`, and it does not give the test project access to its internals.

## Install

The packages support an app and a test project that target `net10.0` or `net8.0`. Build either one with the .NET 10 SDK, version 10.0.403 or a later patch. On `net8.0` the test project runs on the .NET 8 runtime and uses TestHost 8.0. The .NET 8 SDK cannot build it, for the reasons [Install VerificationGlue.Tests](getting-started-tests.md#install) gives.

Add both packages to the test project. They are previews:

```sh
dotnet add package VerificationGlue.Tests --prerelease
dotnet add package VerificationGlue.Tests.AspNetCore --prerelease
```

The two packages must have the same version. `VerificationGlue.Tests` adds its build files only to a project that references it, so the test project needs both references. `VerificationGlue.Tests` needs the MTP 3 preview feed in `NuGet.config` and the test runner in `global.json`. [Install VerificationGlue.Tests](getting-started-tests.md#install) shows the `NuGet.config` and the `global.json` line.

Then reference the app's project:

<!-- snippet: reference-the-app -->
<a id='snippet-reference-the-app'></a>
```csproj
<ItemGroup>
  <ProjectReference Include="../ShopApi/ShopApi.csproj" />
</ItemGroup>
```
<sup><a href='/samples/TestsAspNetCore/TestsAspNetCore.csproj#L25-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-the-app' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Name the app

Write a partial class with `[WebAppEntry<T>]`, where `T` is a public type of the app:

<!-- snippet: name-the-app -->
<a id='snippet-name-the-app'></a>
```cs
using ShopApi;
using VerificationGlue.Tests.AspNetCore;

namespace TestsAspNetCore;

[WebAppEntry<OrderStore>]
public sealed partial class ShopApiEntry;
```
<sup><a href='/samples/TestsAspNetCore/ShopApiEntry.cs#L1-L9' title='Snippet source file'>snippet source</a> | <a href='#snippet-name-the-app' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The type argument names the app by a type it declares, so a rename of the app's assembly needs no change here. A web project on .NET 10 makes the `Program` of top-level statements public, so `[WebAppEntry<Program>]` works there. On .NET 8 that `Program` is internal, and this sample builds for both, so it names `OrderStore`.

Two other forms name the same app:

- `[WebAppEntry]` alone names the one assembly the test project references that has an entry point. If the project references none or more than one, the build fails with [VGA0004](../diagnostics/VGA0004.md), which lists them.
- `[WebAppEntry("ShopApi")]` names the app by its assembly name. It needs no access to any type of the app.

The generator in the package makes `ShopApiEntry` implement `IWebAppEntry`. On .NET 10 the generated code calls the app's entry point with no reflection. On .NET 8 it finds the entry point by constant names, which Native AOT keeps. [Generated entry types](generated/web-app-entry.md) shows both. If the generator cannot find the entry point, it reports [VGA0001](../diagnostics/VGA0001.md). A class that is not partial, is generic, is nested or has two `[WebAppEntry]` attributes gets [VGA0002](../diagnostics/VGA0002.md).

## Write a test

Put `[WebApp<ShopApiEntry>]` on the test class. A test can then take an `HttpClient` that calls the app, and `[Mock]` parameters:

<!-- snippet: first-app-test -->
<a id='snippet-first-app-test'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class OrderTests
{
    [VerifyTest]
    public async Task Post_stamps_the_order_with_the_clock(HttpClient client, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        response.IsSuccessStatusCode.Should().BeTrue();
        order!.Created.Should().Be(new DateTime(2026, 11, 17));
    }
}
```
<sup><a href='/samples/TestsAspNetCore/OrderTests.cs#L10-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-first-app-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each test starts its own copy of the app on TestServer, which needs no port. The `[Mock] IClock` replaces the app's `IClock` registration in that copy, so the endpoint stamps the order with the mocked time. The app stops when the test ends.

A controller receives the mock the same way:

<!-- snippet: app-test-controller -->
<a id='snippet-app-test-controller'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class ClockTests
{
    [VerifyTest]
    public async Task A_controller_receives_the_mock(HttpClient client, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2030, 1, 2));

        var now = await client.GetFromJsonAsync<DateTime>("/clock");

        now.Should().Be(new DateTime(2030, 1, 2));
    }
}
```
<sup><a href='/samples/TestsAspNetCore/OrderTests.cs#L28-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-app-test-controller' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Take the app's services

A test can also take `IHost` and any service the app registers. A scoped service comes from a scope that the test owns. Each test gets its own app, so state saved by one test is not seen by another:

<!-- snippet: app-test-services -->
<a id='snippet-app-test-services'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class StoreTests
{
    [VerifyTest]
    public async Task Post_saves_the_order_in_the_store(HttpClient client, IOrderStore store)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(3));

        store.Orders.Select(order => (order.Id, order.Quantity)).Should().Equal([(1, 3)]);
    }

    [VerifyTest]
    public async Task Each_test_gets_its_own_app(HttpClient client)
    {
        var orders = await client.GetFromJsonAsync<Order[]>("/orders");

        orders.Should().BeEmpty();
    }
}
```
<sup><a href='/samples/TestsAspNetCore/OrderTests.cs#L44-L64' title='Snippet source file'>snippet source</a> | <a href='#snippet-app-test-services' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Run the tests

Run the tests as for any `VerificationGlue.Tests` project:

```sh
dotnet test
```

The app's log at level `Information` and above goes to the test's output, after a line such as `ShopApi started in 25.0 ms`. A TRX report holds the output of each test. [Write a TRX report](getting-started-tests.md#write-a-trx-report) shows how to get one.

## Next

- [Configure the app for a test](configure-the-app-for-a-test.md)
- [Test an app on a real port](test-an-app-on-a-real-port.md)
- [Share an app across a class](share-an-app-across-a-class.md)
- [Sign in a test user](sign-in-a-test-user.md)
- [Set up the app's outbound calls](set-up-the-apps-outbound-calls.md)
- [Control time in a test](control-time-in-a-test.md)
- [Generated entry types](generated/web-app-entry.md)
- [Migrate from WebApplicationFactory](migrate-from-webapplicationfactory.md)
- [Containers and scopes](containers-and-scopes.md)
- [Parameters and where they come from](test-parameters.md)
- [The design of VerificationGlue.Tests.AspNetCore](../design/aspnet.md), with the phases that are not built yet
