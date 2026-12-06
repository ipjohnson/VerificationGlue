# Share a fixture across tests

At the end of this page you can start a service once for the test assembly or a class, such as a database server or a stub of another API, and hand its address to the app that each test starts. No static field holds the service, and it is disposed once, after the last test that uses it.

The examples test the ShopApi app from [Getting started with VerificationGlue.Tests.AspNetCore](getting-started-aspnetcore.md). Its `GET /prices/{currency}` endpoint asks a rates service for the exchange rate. The app reads the address of that service from `Rates:Address`:

<!-- snippet: shop-api-prices -->
<a id='snippet-shop-api-prices'></a>
```cs
public static IServiceCollection AddPrices(this IServiceCollection services)
{
    services.AddHttpClient("rates", (provider, client) =>
        client.BaseAddress = new Uri(provider.GetRequiredService<IConfiguration>()["Rates:Address"]!));
    return services;
}

public static void MapPrices(this WebApplication app) =>
    app.MapGet("/prices/{currency}", async (string currency, IHttpClientFactory clients) =>
    {
        var rate = await clients.CreateClient("rates").GetFromJsonAsync<decimal>($"/rates/{currency}");
        return new Price(currency, 40 * rate);
    });
```
<sup><a href='/samples/ShopApi/Prices.cs#L7-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-shop-api-prices' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Write the fixture

A fixture is a class that implements `ITestFixture<TSelf>`. This one starts a stub of the rates service on a free port:

<!-- snippet: rates-server-fixture -->
<a id='snippet-rates-server-fixture'></a>
```cs
public sealed class RatesServer : ITestFixture<RatesServer>
{
    private readonly WebApplication _server;

    private RatesServer(WebApplication server, string address)
    {
        _server = server;
        Address = address;
    }

    public string Address { get; }

    public static async ValueTask<RatesServer> StartAsync(TestFixtureContext context)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var server = builder.Build();
        server.MapGet("/rates/{currency}", (string currency) => currency == "EUR" ? 0.5m : 1m);
        await server.StartAsync(context.CancellationToken);

        context.Output.WriteLine($"The rates server listens on {server.Urls.First()}");
        return new RatesServer(server, server.Urls.First());
    }

    public void Configure(TestScope scope) => scope.AddSetting("Rates:Address", Address);

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}
```
<sup><a href='/samples/TestsAspNetCore/PriceTests.cs#L18-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-rates-server-fixture' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `StartAsync` starts the fixture. It runs once for the scope that owns the fixture, and the tests under that scope wait for it.
- `Configure` adds the settings and overrides that each container under the scope reads. `AddSetting("Rates:Address", Address)` makes `Rates:Address` a configuration value of each app.
- `DisposeAsync` stops the fixture. The scope calls it after its last test and after its containers are disposed.

`TestFixtureContext` holds the `Scope` that owns the fixture, the `Output` of the test that started it, the `CancellationToken` of the run, and an `InstanceName`. `InstanceName` differs for each fixture and each test process, so a fixture can use it to name a database on a server that several runs share.

## Start it for the assembly

`[Fixture<T>]` on the assembly starts the fixture when the first selected test starts:

<!-- snippet: rates-server-assembly -->
<a id='snippet-rates-server-assembly'></a>
```cs
[assembly: Fixture<RatesServer>]
```
<sup><a href='/samples/TestsAspNetCore/PriceTests.cs#L12-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-rates-server-assembly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each test below starts its own app, and each app calls the one rates server:

<!-- snippet: price-tests -->
<a id='snippet-price-tests'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class PriceTests
{
    [VerifyTest]
    public async Task Prices_in_euros_with_the_rate_of_the_rates_server(HttpClient client)
    {
        var price = await client.GetFromJsonAsync<Price>("/prices/EUR");

        price!.Amount.Should().Be(20m);
    }

    [VerifyTest]
    public async Task Prices_in_dollars_with_the_rate_of_the_rates_server(HttpClient client)
    {
        var price = await client.GetFromJsonAsync<Price>("/prices/USD");

        price!.Amount.Should().Be(40m);
    }

    [VerifyTest]
    public void Each_app_reads_the_address_of_the_one_rates_server(IConfiguration configuration, RatesServer rates)
    {
        configuration["Rates:Address"].Should().Be(rates.Address);
    }
}
```
<sup><a href='/samples/TestsAspNetCore/PriceTests.cs#L50-L76' title='Snippet source file'>snippet source</a> | <a href='#snippet-price-tests' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The settings of a fixture reach the app after the `[AppSetting]` attributes, so a fixture's value replaces an attribute's value for the same key. A test also takes the fixture itself as a parameter, as `Each_app_reads_the_address_of_the_one_rates_server` does.

## Choose the scope

`Scope` on `[Fixture<T>]` chooses the scope that owns the fixture:

| Placed on | `Scope` | The fixture starts | `Configure` runs on |
|---|---|---|---|
| The assembly | not set, or `TestScopeKind.Assembly` | once, when the first selected test starts | the assembly scope |
| A class | not set, or `TestScopeKind.Class` | once for each class, when its first selected test starts | the class scope |
| The assembly | `TestScopeKind.Class` | once for each class | each class scope |
| A class | `TestScopeKind.Assembly` | once for the assembly, when the first class that names it starts | each class scope that names it |
| The assembly or a class | `TestScopeKind.Test` | once for each test | each test scope |

`Scope = TestScopeKind.Assembly` on a class starts the fixture only in a run that selects a test of a class that names it.

Fixtures start in the order of the attributes: the assembly's, then the class's, each in declaration order. A fixture reads one declared before it with `context.Scope.GetValue<T>()`.

## Read a fixture in a bootstrap

A container bootstrap reads a fixture from the scope of the container it builds, with `context.Scope.GetValue<T>()`. The lookup starts at that scope and goes up through `TestScope.Parent` to the class scope and the assembly scope. The narrowest value wins. A listener reads it the same way in `ITestScopeListener.OnCreatedAsync`.

A bootstrap that applies `TestContainerContext.Settings` to the configuration of its container implements `IReadsTestSettings`. `WebAppBootstrap<TEntry>` does. The DI bootstraps register no `IConfiguration`, so they do not. A test fails before its container is built when one of its scopes adds a setting and its bootstrap does not implement `IReadsTestSettings`. A fixture that must reach such a container adds an override with `scope.AddOverride<TService>(instance)` instead.

## A shared app

An app with `Scope = ContainerScope.Class` or `ContainerScope.Assembly` is built once from the settings and overrides of its scope and the wider ones. A fixture of that scope or a wider one reaches it. A setting that a test scope adds cannot reach it, so the test fails with a message that says so. [Share an app across a class](share-an-app-across-a-class.md) describes shared apps.

## Lease an instance from a pool

A fixture is shared by every test under its scope at the same time. A value that only one test may use at a time, such as one database on a shared server, is a pooled fixture. It implements `IPooledFixture<TSelf>`, which adds `ResetAsync(PoolResetContext context)` to `ITestFixture<TSelf>`.

`[assembly: Pool<ShopDatabase>(Size = 4)]` declares a pool of up to four instances for the test process. A test leases one when it takes a parameter of type `ShopDatabase`. `[Lease<ShopDatabase>(Count = 2)]` on a method or a class leases two, and the test takes them as `IReadOnlyList<ShopDatabase>`. A method's lease replaces its class's lease of the same type.

- The pool starts an instance only when a lease finds no free one. `TestFixtureContext.Slot` is the instance's slot, from 0 to `Size - 1`, and `Scope` is the assembly scope.
- With one instance, the runner calls its `Configure` on the test scope before the test's container is built, so the app of each test reads the instance that the test holds.
- After the test, the runner calls `ResetAsync` and puts the instance back. `PoolResetContext.TestFailed` says whether the test failed, and `Replace()` disposes the instance and empties its slot. A reset that throws fails the test that held the instance, and the pool replaces the instance.
- The pool disposes each instance once, after the last test.

The scheduler starts a test only when its schedule group has room, its `[Resource]` keys are free and each of its pools has enough free instances, and it takes all of them in one step. A waiting test holds nothing, so tests that lease from two pools, or from a pool and a `[Resource]` key, never wait on each other. A lease whose `Count` is above its pool's `Size` is build error [VGT0018](../diagnostics/VGT0018.md), and a lease with no pool is [VGT0017](../diagnostics/VGT0017.md).

When an instance fails to start, the test that needed it and each later test that leases from the pool fail with the failure. When the run is cancelled, the runner puts each instance back without a reset.

[Lease a database for each app test](lease-a-database-for-each-app-test.md) shows a pool of databases whose connection strings reach the app of each test.

## When a fixture fails

- When `StartAsync` throws, each test under the fixture's scope fails with the exception, and the runner does not start the fixture again.
- When `StartAsync` calls `Skip.Test(reason)`, each of those tests is skipped with the reason.
- When `DisposeAsync` throws, the failure is reported with the scope, as a container's disposal failure is.

## Next

- [Configure the app for a test](configure-the-app-for-a-test.md)
- [Containers and scopes](containers-and-scopes.md)
- [The design of fixtures, pools and leases](../design/fixtures-and-leases.md)
