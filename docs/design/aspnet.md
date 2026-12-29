# VerificationGlue.Tests.AspNetCore: an ASP.NET Core app as the container of a test

Status: design. Parent: `docs/north-star.md`. Research: `docs/research/aspnet-report.md`, from ipjohnson/VerificationGlue#37. The spikes are under `spikes/aspnet`.

## What the user gets

- A test project installs `VerificationGlue.Tests.AspNetCore` and references the app's project. Nothing in the app changes for tests.
- A test takes an `HttpClient` as a parameter. The app starts for that test, and it stops when the test ends.
- The test's `[Mock]` parameters are registered in the app, so the app's endpoints, controllers and services receive the same instances as the test.
- A test can also take `IHost` and any service the app registers.
- What the app logs while it serves the test goes to that test's output.
- Attributes on the test, its class or its assembly set configuration values, the environment name, and whether the app listens on a real port.
- An attribute or a call in the test body states the user a request runs as. The app sees that user through its own authentication schemes, with no identity provider. See [A test user](#a-test-user).
- A test that takes an `OutboundHttp` parameter answers the calls that the app sends through `IHttpClientFactory`, and reads them afterwards. A call it did not set up fails the test. See [Outbound HTTP](#outbound-http).
- The test project publishes with Native AOT on net10.0 and net8.0. On .NET 10 the app starts with no reflection.

```csharp
using static VerificationGlue.VerifySyntax;

[WebAppEntry("ShopApi")]
public sealed partial class ShopApiEntry;

[WebApp<ShopApiEntry>]
public partial class OrderEndpointTests
{
    [VerifyTest]
    [AppSetting("Orders:MaxQuantity", "5")]
    public async Task Post_stamps_the_order_with_the_mocked_clock(HttpClient client, [Mock] IClock clock, IOrderStore store)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2, 10));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        order!.Created.Should().Be(new DateTime(2026, 11, 17));
        store.Orders.Should().HaveCount(1);
    }
}
```

The spike ran the same test without `[AppSetting]`. An app start took a median of 3.1 ms on the JIT, and 46 tests with 45 app starts ran in about 400 ms.

## Decisions

The user took these on 2026-11-17:

- App testing ships as a fourth package, not as part of `VerificationGlue.Tests`.
- The first cut covers HTTP with mocks. Fixtures that outlive a test, such as a database, are not in it. There are many databases and one HTTP client.

## Answers to the report's questions

`docs/research/aspnet-report.md` lists seven questions under "What the design must answer". This design answers each one.

1. **Name, surface and north star.** The package is `VerificationGlue.Tests.AspNetCore`. Its surface is under [Package](#package) and [Attributes](#attributes). The north star lists it as the fourth package, with its dependencies, its place in the layout and its release.
2. **Who writes the entry type.** A generator in the package writes it. The test author writes one attribute on a partial class. See [The entry type](#the-entry-type). An edit to the test project does not read the app again, and an edit to the app reads it once. [Cost in the IDE](#cost-in-the-ide) has the measured times.
3. **Parameters.** A test takes `HttpClient`, `IHost` and the app's services directly. No type of ours wraps them. See [Parameters](#parameters).
4. **Configuration, environment and server.** `[AppSetting]`, `[AppEnvironment]` and `[Kestrel]` on the test, the class or the assembly. The default is TestServer in the `Development` environment. See [Configuration](#configuration).
5. **The configuration watcher.** The bootstrap turns it off by default. `[WatchAppConfiguration]` turns it back on. The watcher is the difference between a 3 ms and a 64 ms start in the spike.
6. **Serial host builds.** The bootstrap builds one host at a time under Native AOT only. On the JIT, hosts build at once. See [Apps that start at once](#apps-that-start-at-once).
7. **Standard error of an app that stops early.** The failure does not show it. The message keeps the exit code and says that the app's standard error went to the console of the test process. See [An app that stops before it builds a host](#an-app-that-stops-before-it-builds-a-host).

## Package

`VerificationGlue.Tests.AspNetCore` holds a runtime library and a generator.

- It depends on the exact version of `VerificationGlue.Tests`, and through it on `VerificationGlue` and `VerificationGlue.Mocks`.
- It depends on `Microsoft.AspNetCore.TestHost`.
- It has a `FrameworkReference` to `Microsoft.AspNetCore.App`, which flows to the test project.
- It targets net10, like the other three packages.

The runtime holds `IWebAppEntry`, `WebAppEntryAttribute`, `WebAppAttribute<TEntry>`, `WebAppBootstrap<TEntry>`, the configuration attributes and the container. The generator writes the entry type and reports the VGA diagnostics.

The package does not use `WebApplicationFactory`. `WebApplicationFactory` calls the entry point through reflection and reads the app's `deps.json` file, which does not suit a Native AOT test binary **(inference, from the report)**.

A test project that already references `VerificationGlue.Tests` adds this package and a project reference to the app. It needs no other setting. The `global.json` line that `VerificationGlue.Tests` needs is the same.

## Attributes

| Attribute | Placement | Meaning |
|---|---|---|
| `[WebAppEntry<TApp>]`, `[WebAppEntry(assemblyName)]` or `[WebAppEntry]` | Partial class | Asks the generator to make this class the entry type of an app assembly: the one that declares `TApp`, the one named, or the one referenced assembly with an entry point. |
| `[WebApp<TEntry>] where TEntry : IWebAppEntry` | Assembly, class, method | The app is the container of these tests. It derives from `ContainerAttribute<WebAppBootstrap<TEntry>>`, so `Scope = Test` (default), `Class` or `Assembly` works as for any container. |
| `[AppSetting(key, value)]` | Assembly, class, method, many | One configuration value for the app. |
| `[AppEnvironment(name)]` | Assembly, class, method | The environment name. The default is `Development`. |
| `[Kestrel]` | Assembly, class, method | The app listens on a free loopback port instead of TestServer. |
| `[WatchAppConfiguration]` | Assembly, class, method | Leaves the configuration file watcher on. |
| `[AppUser(name, Roles = [...])]` | Assembly, class, method | The user that the requests of the test's `HttpClient` run as. See [A test user](#a-test-user). |
| `[AppUserClaim(type, value)]` | Assembly, class, method, many | One more claim of the `[AppUser]` on the same element. |
| `[NoAppUser]` | Assembly, class, method | The test's `HttpClient` sends no user, even when a wider scope states one. |

The placement rules are those of `docs/design/tests.md`. `[AppEnvironment]`, `[Kestrel]` and `[WatchAppConfiguration]` are single-valued, so the narrowest wins. `[AppUser]` and `[NoAppUser]` count as one single-valued setting, so the narrowest of the two wins. The claims are those of the winning `[AppUser]`'s element only. `[AppSetting]` adds up widest first, and a narrower value for the same key replaces a wider one.

The bootstrap reads all of these from `TestContainerContext.Attributes`, which already holds the materialised attributes of the scope. They need no change to `VerificationGlue.Tests`.

## The entry type

`WebAppBootstrap<TEntry>` calls the app's entry point through `TEntry`:

```csharp
public interface IWebAppEntry
{
    static abstract string ApplicationName { get; }
    static abstract int Run(string[] args);
}
```

A generator writes `ApplicationName` and `Run` for each partial class marked `[WebAppEntry]`. The test author does not write them by hand. This follows the recommendation of ipjohnson/VerificationGlue#37.

The result of #37, in the "Entry point shapes" section of the report, is that a generator in the test project can write the entry type for every shape it tried **(verified)**:

- Top-level statements that return `void`, `int`, `Task` and `Task<int>`, an explicit `Main` in a static class, an internal `Program` with and without `InternalsVisibleTo`, and `Host.CreateDefaultBuilder` with a `Startup` class.
- Each shape starts on the JIT and under Native AOT, and the test's `[Mock]` reaches the app.
- The generator switches the compilation to `MetadataImportOptions.All` and looks for a static method named `Main`, `<Main>` or `<Main>$` with an entry point signature. A reference assembly keeps only the PE entry point, which is `<Main>` for an async shape and `<Main>$` or `Main` otherwise.
- The generated accessor names the app's type as a string through `UnsafeAccessorType`, such as `"Program, InternalApp"`. An internal `Program` and a static class need no `InternalsVisibleTo`.
- .NET 8 has no `UnsafeAccessorType`. For a compilation without it, the generator writes a `Type.GetType` and `GetMethod` lookup with constant names and calls a delegate to the method. The trimmer keeps a method it can name from constants, so `samples/AppTestsAot` publishes on net8.0 under Native AOT with no warning from the entry type. The only warnings are IL3000 and IL2104 from the `netstandard2.0` build of Microsoft.Testing.Platform **(verified)**.
- In the IDE and in the build the generator can see different methods for an async shape. Both methods exist in the app at run time, so either accessor works.

A hand-written entry type is rejected. It fails with CS0122 on an internal `Program` without `InternalsVisibleTo`, it cannot name a static class as an accessor's parameter type, and an analyzer that checked it would read the same private method the generator reads.

The generated file for the example above:

```csharp
partial class ShopApiEntry : global::VerificationGlue.Tests.AspNetCore.IWebAppEntry
{
    public static string ApplicationName => "ShopApi";

    public static int Run(string[] args)
    {
        EntryPoint(null, args);
        return 0;
    }

    [global::System.Runtime.CompilerServices.UnsafeAccessor(global::System.Runtime.CompilerServices.UnsafeAccessorKind.StaticMethod, Name = "<Main>$")]
    private static extern void EntryPoint(
        [global::System.Runtime.CompilerServices.UnsafeAccessorType("Program, ShopApi")] object? type,
        string[] args);
}
```

ShopApi's top-level statements return `void`, so `Run` returns 0. For an `int` shape `Run` returns the exit code. For an async shape it calls the `<Main>` method the compiler writes, or blocks on the task that `<Main>$` returns.

### Cost in the IDE

`compilation.WithOptions(...)` creates a new compilation, and the spike did this on every run of the generator. The package's generator does not:

- It takes the app's reference from `MetadataReferencesProvider`, filtered to the assembly that `[WebAppEntry]` names. `[WebAppEntry]` without a name keeps every reference outside .NET and VerificationGlue that has a method named `Main`, `<Main>` or `<Main>$`, which the generator checks in the reference's metadata tables.
- It builds a compilation that holds only that reference, with `MetadataImportOptions.All`, and reads the entry point from it.
- The model it caches holds the shape as plain values: the type name, the method name and the return type.

An edit to the test project leaves the reference unchanged, and the stage that reads it does not run again **(verified)**. An edit to the app's project changes the reference, and the stage runs once **(verified)**. The generator's pipeline needed no change for either.

`test/VerificationGlue.Tests.AspNetCore.Generator.Specs/CachingSpecs.cs` shows which stages run, with `GeneratorDriverHarness`:

- After an edit to a test file, the `Apps` stage is `Cached`. The `Entries` stage is `Unchanged`, because Roslyn runs the transform of `ForAttributeWithMetadataName` again for each new compilation. Its model compares equal, so the stages after it do not run.
- After a new reference to the app, `Apps` runs once. It reports `Unchanged` when the entry point is the same, and the generated file is not written again. It reports `Modified` when the entry point changes, as from `void` to `int`.

`EntryGeneratorBenchmarks` in `test/Generator.Benchmarks` times the generator over a test project of 200 test classes and one `[WebAppEntry]` class. The project references an app of 500 types through its reference assembly. Each edit to the app gives the generator a new reference object, as the IDE does after each build of the app. The medians from BenchmarkDotNet's medium job, in process, on an Apple M3 Pro with .NET SDK 10.0.403:

| Run | Median | Allocated |
|---|---|---|
| After an edit to the test project | 0.41 ms | 431 KB |
| After an edit to the app | 7.9 ms | 4,599 KB |
| Cold run | 4.7 ms | 5,110 KB |

An edit to the app costs about as much as a cold run, because the stage that reads the app runs again. The run after an edit to the app ranged from 7.2 to 17.1 ms over 27 iterations. The IDE pays this once for each build of the app, not for each edit to the test project.

## How the app starts

`WebAppBootstrap<TEntry>.BuildAsync` does what the spike's `WebApp.StartAsync` does:

1. It starts a thread, sets the host capture of that thread, and calls `TEntry.Run(args)`.
2. On the `HostBuilding` event of the `Microsoft.Extensions.Hosting` `DiagnosticListener`, it adds the server, a host lifetime that does nothing, the test's overrides, and a logger provider that writes to the test's output. It removes the app's other logger providers.
3. On `HostBuilt` it takes the host.
4. It waits for `IHostApplicationLifetime.ApplicationStarted` and returns the container.
5. `DisposeAsync` disposes the test's `HttpClient` and service scope, calls `StopApplication`, and waits for the entry point to return.

The arguments it passes are `--applicationName=<ApplicationName>`, `--contentRoot=<test output directory>`, `--environment=<name>`, `--hostBuilder:reloadConfigOnChange=false` unless `[WatchAppConfiguration]` applies, and one `--<key>=<value>` for each `[AppSetting]`.

`--applicationName` is needed for controllers. Without it, MVC looks for controllers in the test assembly and `GET /clock` returns 404 **(verified)**.

The app's content root is the test output directory, `AppContext.BaseDirectory`. The build copies the app's `appsettings.json` and `appsettings.<environment>.json` there through the project reference. Without `--contentRoot`, `WebApplication.CreateBuilder` uses the current directory. The runner sets that to the test output directory too, since #603, but a test can change it. `WebApplicationFactory` uses the app's project directory instead. We do not, because that path comes from the build machine and does not exist where a published or Native AOT test executable runs. The test output directory exists wherever the tests run. If the test project has its own `appsettings.json`, the build copies one of the two files to the output directory, so the app may read the test project's file. An app that does not pass `args` to its builder keeps the current directory as its content root, which is the same directory unless a test changes it.

The host capture is an `AsyncLocal` set on the app's thread. The hosting `DiagnosticListener` is created on the thread that builds the host, so each app's capture receives only its own host **(verified)**.

## Parameters

The resolution order of `docs/design/tests.md` applies. The app's container answers step 4 of it:

| Parameter type | Value |
|---|---|
| `HttpClient` | A client for this test. Under TestServer it comes from `TestServer.CreateClient()`. Under `[Kestrel]` it is a client whose `BaseAddress` is the app's address. |
| `IHost` | The app's host. |
| `OutboundHttp` | The handler of the calls that the app sends through `IHttpClientFactory`, for this test. See [Outbound HTTP](#outbound-http). |
| Any other type | A service from a service scope created for this test, or no value if the app does not register it. |

`[Mock]` parameters are registered as overrides before the app starts, so the parameter and the app's service are the same instance.

No type of ours wraps the client or the host. A wrapper would add a name to learn and hide the framework types a test author already knows. A test that needs the TestServer itself takes `IHost` and resolves `IServer`.

## Configuration

A test sets configuration with attributes, which the bootstrap turns into command-line arguments for the entry point. Command-line arguments are the last configuration source of `WebApplication.CreateBuilder` and `Host.CreateDefaultBuilder`, so a test's value replaces the value from `appsettings.json` or an environment variable.

This works when the app passes `args` to its builder, which the ASP.NET Core templates do. For an app that does not, the bootstrap also adds the values as an in-memory source on `HostBuilding`. Code that reads configuration before `Build()` then does not see them, and the app keeps its own environment name and its configuration watcher **(verified)**. `test/VerificationGlue.Tests.AspNetCore.Fixture/ConfigurationTests.cs` tests both cases, and the guide "Configure the app for a test" says so.

`[Kestrel]` binds `http://127.0.0.1:0`. The bootstrap reads the bound address from `IServerAddressesFeature` after the app starts. The spike ran a test on Kestrel on the JIT and under Native AOT **(verified)**.

## Scopes

The app is a container, so it follows the container scopes of `docs/design/tests.md`:

- **Test scope, the default.** Each test starts its own app with its own overrides and its own configuration.
- **Class or assembly scope.** One app starts for the class or the assembly. Each test gets a child with its own `HttpClient` and service scope. The app reads only the class and assembly attributes.

A shared app writes its log to the runner's shared output, which follows the test's execution context. TestServer does not pass that context to a request by default, so the bootstrap sets `TestServerOptions.PreserveExecutionContext` for a shared app, and a request's log goes to the test that sent it **(verified)**. Kestrel runs a request without it, so under `[Kestrel]` a shared app's request log is in no test's output **(verified)**. `SharedAppSpecs` checks both. [Per-test monitoring](monitoring.md#what-the-runner-and-the-bootstrap-change) sets `PreserveExecutionContext` for every TestServer app, so a listener can attribute the requests of a per-test app too.

`WebAppBootstrap<TEntry>` does not implement `ISupportsChildOverrides`. A built service provider takes no new registrations, so a test's mock cannot reach an app that other tests share. A class-scoped or assembly-scoped app with `[Mock]` parameters therefore stays build error VGT0008 **(verified in the spike)**.

A configuration attribute on a test method whose app is shared cannot reach the app either. The generator reports it as VGA0003.

## A test user

This section is the design for ipjohnson/VerificationGlue#280. A test states the user its requests run as. The app's endpoints, `[Authorize]` attributes and policies see that user with its name, roles and claims. A test that states no user is anonymous, and the app's own schemes answer it.

```csharp
[WebApp<ShopApiEntry>]
public partial class RefundTests
{
    [VerifyTest]
    [AppUser("alice", Roles = ["admin"])]
    public async Task An_admin_can_refund(HttpClient client)
    {
        var response = await client.PostAsync("/orders/7/refund", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [VerifyTest]
    public async Task An_anonymous_caller_cannot_refund(HttpClient client)
    {
        var response = await client.PostAsync("/orders/7/refund", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [VerifyTest]
    [AppUser("alice")]
    public async Task A_clerk_cannot_refund_an_order_that_alice_placed(HttpClient client)
    {
        var placed = await client.PostAsJsonAsync("/orders", new CreateOrder(2, 10));
        var order = await placed.Content.ReadFromJsonAsync<Order>();

        var bob = client.AsUser("bob", "clerk");
        var refund = await bob.PostAsync($"/orders/{order!.Id}/refund", null);

        refund.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
```

The second test gets 401 when the app's scheme answers an anonymous request with 401, as a bearer scheme does. An app whose default challenge is a cookie scheme redirects to its login page instead. The test sees what the real app does for an anonymous caller.

### The user

`[AppUser(name)]` makes a `ClaimsPrincipal` with one `ClaimsIdentity`:

- a `ClaimTypes.Name` claim with the name,
- a `ClaimTypes.Role` claim for each entry of `Roles`,
- a claim for each `[AppUserClaim(type, value)]` on the same element as the `[AppUser]`.

The identity's name and role claim types are `ClaimTypes.Name` and `ClaimTypes.Role`, so `User.Identity.Name`, `User.IsInRole` and `RequireRole` work. The identity's authentication type is the name of the scheme the app asked for, so `User.Identity.IsAuthenticated` is true. An app that reads another claim, such as `sub`, needs an `[AppUserClaim]` for it.

### How the user travels with a request

The user travels in a header that holds a key, not the claims:

1. The bootstrap registers a table of users in the app's services, keyed by a random 128-bit value.
2. The test's `HttpClient` has a handler of ours in front of the server's handler. When the client has a user, the handler puts the user in the table once under a new key, and adds the header `VerificationGlue-User: <key>` to each request.
3. On `HostBuilding` the bootstrap adds an `IStartupFilter`. Its middleware runs before the app's own middleware. It removes the header, looks the key up, and sets an `IAppUserFeature` on the `HttpContext` with the user. A key that is not in the table leaves the request anonymous.
4. The container removes a client's entry from the table when it disposes the client.

A key keeps the claims out of the request, so no format for claims is needed and the size of the header does not grow with them. A `ClaimsPrincipal` from the test body reaches the app as the same instance. Under `[Kestrel]` another process on the machine can reach the port, but it cannot guess a key.

The execution context is not used to carry the user. Kestrel does not pass it to a request, as [Scopes](#scopes) says. A test that acts as two users at once would need two contexts.

Requests that do not go through the test's client carry no user. These are a client the test builds itself from `IHost`, a WebSocket client from `TestServer.CreateWebSocketClient`, and requests the app makes to itself.

### How the test user wins over the app's schemes

The bootstrap does not add a scheme or change `AuthenticationOptions`. It wraps the app's `IAuthenticationHandlerProvider`:

- On `HostBuilding` it finds the `IAuthenticationHandlerProvider` registration that `AddAuthentication` made, and replaces it with a scoped wrapper around the same registration. The services of `HostBuilding` are added after the app's own, so the wrapper sees the app's registration in every entry point shape. This is the same order that lets `[Mock]` overrides replace the app's services **(inference, from the overrides verified in #37)**.
- When the request has an `IAppUserFeature`, the wrapper's `GetHandlerAsync(context, scheme)` returns a handler of ours for any scheme name. It does not ask the app's handler.
- When the request has no `IAppUserFeature`, the wrapper returns the app's handler. A test without a user runs the app's authentication unchanged.

The handler implements `IAuthenticationHandler` directly, not `AuthenticationHandler<TOptions>`, because it serves scheme names it does not know in advance and has no options for them:

- `AuthenticateAsync` returns success with a ticket for the user, under the scheme the app asked for.
- `ChallengeAsync` sets 401 and `ForbidAsync` sets 403.
- It also implements `IAuthenticationSignInHandler`. Sign-in and sign-out go to the app's handler for the scheme, so a test user can call an endpoint that signs in with a cookie.
- It does not implement `IAuthenticationRequestHandler`, so the callbacks of a remote scheme, such as OpenID Connect, do not run for a request with a test user.

`AuthenticationService` gets every handler through `IAuthenticationHandlerProvider`. So the wrapper reaches the authentication middleware, `[Authorize]`, policies and `HttpContext.AuthenticateAsync` with one change **(inference, from the ASP.NET Core source)**.

### Answers to the issue's questions

ipjohnson/VerificationGlue#280 lists four open questions.

1. **How the test scheme wins over the app's default scheme.** There is no test scheme to win. The authentication middleware authenticates the app's default scheme by its name, and the wrapper returns the test user's handler for that name. Setting `DefaultScheme` or `DefaultAuthenticateScheme` through `PostConfigure<AuthenticationOptions>` was rejected. It would miss a policy or an `[Authorize]` that names a scheme, and it would change what an anonymous test sees. Setting `ForwardDefaultSelector` on each scheme's options was rejected too. Each handler has its own options type, and the bootstrap would need reflection to find them, which Native AOT does not allow.
2. **A shared app.** The user works under class and assembly scope. The wrapper and the middleware are part of every app the bootstrap starts, because a shared app is built before the bootstrap sees a test's attributes. A child container reads `[AppUser]` from `TestContainerContext.Attributes`, which holds the method's attributes for a test scope, and gives its own client that user. Tests that share an app and run at once each send their own key. VGA0003 therefore does not report `[AppUser]`, `[AppUserClaim]` or `[NoAppUser]` on a test method under a shared app.
3. **An app with several schemes or with policies that name a scheme.** Every scheme the app asks for returns the test user. This covers the default scheme, `[Authorize(AuthenticationSchemes = "ApiKey")]`, a policy built with `AddAuthenticationSchemes`, and a scheme from `AddPolicyScheme`, whose forwarding does not run. One request carries one user, so a test cannot make one scheme return alice and another return bob in the same request. A test of a scheme's own behaviour, such as an expired token, sends no test user and sets the real credentials on the request.
4. **A user set in the test body.** Extension methods on `HttpClient` return a new client for another user:

   ```csharp
   public static HttpClient AsUser(this HttpClient client, string name, params string[] roles);
   public static HttpClient AsUser(this HttpClient client, ClaimsPrincipal user);
   public static HttpClient AsAnonymous(this HttpClient client);
   ```

   The new client has the same server handler and `BaseAddress` as `client`. The container disposes it when the test ends, so the test need not. The `ClaimsPrincipal` form passes the principal to the app as it is. Its identity needs an authentication type, or the app sees a user that is not authenticated. `AsUser` throws `InvalidOperationException` for a client that a `[WebApp<TEntry>]` container did not give.

   The methods return a new client instead of changing the user of `client`. A test can then send requests as two users at once, and the parameter keeps the user that the attribute stated. No type of ours is added for the test to take as a parameter, as [Parameters](#parameters) says.

### An app without authentication

An app that does not call `AddAuthentication` has no `IAuthenticationHandlerProvider`, and the bootstrap adds none. A test that states a user for such an app fails when its container is built, with `InvalidOperationException`: "The test states a user with [AppUser], but ShopApi registers no authentication." `AsUser` throws the same exception. Adding authentication to the app would change the app for the test, and the app's endpoints would still not ask for a user.

## Outbound HTTP

This section is the design for ipjohnson/VerificationGlue#250. A test takes an `OutboundHttp` parameter. Each call that the app sends through a client of its `IHttpClientFactory` then reaches that parameter and not the network. The test sets the response for a request, and afterwards it reads the requests that the app sent. A call that no setup matches fails the test with its method and its URL.

ShopApi asks a rates service for an exchange rate through a typed client:

```csharp
public sealed class RatesClient(HttpClient client)
{
    public async Task<decimal> RateAsync(string currency) =>
        await client.GetFromJsonAsync<decimal>($"/rates/{currency}");
}

services.AddHttpClient<RatesClient>((provider, client) =>
    client.BaseAddress = new Uri(provider.GetRequiredService<IConfiguration>()["Rates:Address"]!));
```

The test sets the rate and checks the request that the app sent:

```csharp
[WebApp<ShopApiEntry>]
[AppSetting("Rates:Address", "https://rates.test")]
public partial class PriceTests
{
    [VerifyTest]
    public async Task A_price_in_euros_uses_the_rate_of_the_rates_service(HttpClient client, OutboundHttp outbound)
    {
        outbound.Get("https://rates.test/rates/EUR").ReturnsJson(0.5m);

        var price = await client.GetFromJsonAsync<Price>("/prices/EUR");

        price!.Amount.Should().Be(20m);
        outbound.Requests.Should().ContainSingle().Which.ClientName.Should().Be("RatesClient");
    }
}
```

The app's configuration still gives the client its base address. Nothing is sent to `https://rates.test`.

### The parameter

`OutboundHttp` is a class of `VerificationGlue.Tests.AspNetCore`. The app's container answers it, as it answers `HttpClient` in [Parameters](#parameters).

- It is opt-in. The bootstrap reads `TestContainerContext.Parameters` before it starts the app. When the test's constructor or method takes `OutboundHttp`, the bootstrap creates one instance for the test and installs it. A test that does not take it gets the app's own handlers, and its calls reach the network as they do today. The fixture of [Share a fixture across tests](../guide/share-a-fixture-across-tests.md) keeps working.
- An `OutboundHttp` in the constructor and one in the method of the same test are the same instance.
- It is not a service of the app and not an override. It needs no `[Mock]` or `[Fake<TService>]`, and VGT0008 does not report it under a shared app.
- A test that takes it for an app that registers no `IHttpClientFactory` fails when its container is built, with `InvalidOperationException`: "The test takes OutboundHttp, but ShopApi registers no IHttpClientFactory." This follows [An app without authentication](#an-app-without-authentication).

### How the handler reaches every client of the factory

On `HostBuilding` the bootstrap adds an `IHttpMessageHandlerBuilderFilter`. `DefaultHttpClientFactory` runs each filter around the configuration of a client when it builds the client's handler pipeline. The first filter registered is the outermost, so the bootstrap inserts its filter before the app's filters in the service collection. The bootstrap's filter first runs the other filters and the client's own configuration. Then it sets `HttpMessageHandlerBuilder.PrimaryHandler` to a handler of ours, which keeps the primary handler that the app configured **(inference, from the Microsoft.Extensions.Http source)**.

The filter sets the primary handler after all of the client's configuration, so it reaches each of these:

- a named client, a typed client from `AddHttpClient<TClient>`, the client of `CreateClient()` with no name, and a keyed client from `AddAsKeyed`,
- a client that `ConfigureHttpClientDefaults` configures,
- a client that sets its own primary handler with `ConfigurePrimaryHttpMessageHandler` or `UseSocketsHttpHandler`,
- a library client that registers itself with `AddHttpClient`, such as Refit's `AddRefitClient`.

The app's delegating handlers stay in the pipeline in front of ours. These are the handlers of `AddHttpMessageHandler`, the factory's logging handlers and a resilience handler such as `AddStandardResilienceHandler`. The test therefore runs the app's HTTP code with its headers, its retries and its log. The client's `BaseAddress`, default headers and `Timeout` apply too. The settings of the app's primary handler do not apply, such as a proxy, a client certificate or a cookie container.

The factory keeps a client's pipeline for `HandlerLifetime`, two minutes by default, and disposes it some time after it expires. The filter therefore gives each pipeline its own instance of our handler. Disposing that instance disposes the app's primary handler and not the test's `OutboundHttp`.

These ways were rejected:

- `ConfigureHttpClientDefaults` with `ConfigurePrimaryHttpMessageHandler`. The factory applies the defaults before a client's own configuration, so a client that sets its own primary handler would keep it **(inference, from the Microsoft.Extensions.Http source)**.
- Replacing `IHttpClientFactory` or `IHttpMessageHandlerFactory`. The replacement would drop the app's delegating handlers and the configuration of each client, or it would have to repeat what the factory does.

### A client the app creates itself

`new HttpClient()` and a client the app builds around its own handler do not go through the factory. The handler does not reach them, and their calls go to the network as they would without the parameter. `HttpClient` has no hook that runs when the app constructs one. Setting `HttpClient.DefaultProxy` to an address that refuses every call was rejected. It is global to the process, so it would also stop the calls of a fixture and of other tests that run at once, and it does not reach a handler with its own proxy.

The guide tells the reader to register such a client with `AddHttpClient`. Detecting such a call is [not in the first cut](#not-in-the-first-cut).

### A call with no setup

When the test takes `OutboundHttp`, a call that no setup matches fails the test. No setting turns this off.

1. Our handler throws `InvalidOperationException` to the app. Its message names the method, the URL and the client. The app takes its error path, and its log of the exception is in the test's output.
2. The handler records the call. When the test ends, the container returns one `InvalidOperationException` that lists each call with no setup and the setups the test made. The runner adds it to the test's failures before it reads the failure record, so the record of that failure shows the app's calls. The test fails even when the app catches the exception and answers 200.

The runner reaches this check through `IChecksAtTestEnd`, a new interface of `VerificationGlue.Tests` with one member, `Exception? CheckAtTestEnd()`. `WebAppContainer` implements it, and so does a child of a shared app. `TestRunner.RunAsync` calls it on the test's container right after `UnusedSetups.Check`, and before it decides whether the test failed and calls `FailureRecord.ReadAsync`. A non-null result is added to the test's failures. The failure record finds the container's requests the same way, through `IRecordsHttpExchanges` on `TestContext.Container`.

`UnusedSetups.Check` runs only for a test that has not failed yet, because a test that failed may have stopped before the calls that its setups wait for. `CheckAtTestEnd` runs for every test. A call with no setup did happen, and it often explains why the test failed, such as an app that answered 500. A call that the app sends after the check is still thrown to the app, but the test does not report it. The app's stop, which runs when the container is disposed, can send such a call. The container's `DisposeAsync` reports no call with no setup, so a call is never reported twice.

```text
ShopApi sent 1 request that no setup of OutboundHttp matches:
  GET https://rates.test/rates/USD from the client RatesClient
The setups are:
  GET https://rates.test/rates/EUR
```

A call that the app sent while it started is marked `while the app started` in the list, because a test cannot set it up. See [Not in the first cut](#not-in-the-first-cut).

The exception is not an `HttpRequestException`. A resilience handler retries an `HttpRequestException` with a delay between tries, so the test would wait seconds before it fails. An app that catches `HttpRequestException` to fall back to a cached value would also hide the call. The test fails at its end in either case, so the type of the exception changes only what the app does and how long the test takes.

The default is to fail, because a lenient answer such as a 404 lets the app take its error path without the test knowing. A test that checks the result of that path could then pass by accident. A test that takes `OutboundHttp` has said that it owns the app's network, so a call it did not set up is a fault in the test or in the app.

A setup that no call used does not fail the test. A test that needs a call to happen checks `Requests`.

### Setups

A method of `OutboundHttp` starts a setup and returns an `OutboundSetup`:

| Member | Matches |
|---|---|
| `Get(url)`, `Post(url)`, `Put(url)`, `Patch(url)`, `Delete(url)` | That method and the URL |
| `Send(HttpMethod method, string url)` | Any method and the URL |
| `AnyRequest()` | Every call |

A URL matches by these rules:

- An absolute URL matches the scheme, the host, the port and the path. The host compares without case and the path with case, as `Uri` does.
- A URL that starts with `/` matches the path on any host.
- `*` matches any text within one path segment. `/orders/*` matches `/orders/7` and not `/orders/7/lines`.
- A query in the setup's URL must be in the request with the same values, in any order. The request may have more parameters. A setup without a query matches any query.

These members of `OutboundSetup` narrow the match:

| Member | Matches when |
|---|---|
| `ForClient(string name)`, `ForClient<TClient>()` | The call came from that client. A typed client's name is the name of `TClient` without its namespace, as `AddHttpClient<TClient>` names it. |
| `WithHeader(string name, string value)` | The request or its content has the header with that value. |
| `WithBody(string text)` | The body is that text. |
| `WithJson<T>(Func<T, bool> predicate)`, `WithJson<T>(JsonTypeInfo<T> typeInfo, Func<T, bool> predicate)` | The body reads as `T`, and the predicate returns true. |
| `When(Func<OutboundRequest, bool> predicate)` | The predicate returns true for the [record](#the-record-of-requests) of the call. |

These members set what the call gets:

| Member | Response |
|---|---|
| `Returns(HttpStatusCode status)` | The status with no body |
| `Returns(HttpStatusCode status, string content, string mediaType = "text/plain")` | The status and the text |
| `ReturnsJson<T>(T value, HttpStatusCode status = HttpStatusCode.OK)`, `ReturnsJson<T>(T value, JsonTypeInfo<T> typeInfo, HttpStatusCode status = HttpStatusCode.OK)` | The value as JSON |
| `Returns(Func<OutboundRequest, HttpResponseMessage> respond)` | The message that `respond` creates for each call |
| `Throws(Exception exception)` | The call throws the exception, as when the network fails |

The rules:

- A setup with no response answers `200 OK` with no body.
- Each response member adds a response to the setup. Calls that the setup matches take the responses in order, and the last one repeats. `Get(url).Returns(HttpStatusCode.ServiceUnavailable).ReturnsJson(0.5m)` answers 503 to the first call and 0.5 to each later one. This is the rule of `Returns(1, 2, 3)` for a mock.
- When several setups match a call, the last one the test added wins. A later setup with a narrower match wins only for the calls it matches. This is the rule for mocks in [Choose a setup style](../guide/choose-a-setup-style.md).
- Each call gets a new `HttpResponseMessage`, because the app disposes the one it gets.
- A test can add a setup at any time, also while the app handles a request. A call uses the setups that exist when it arrives.
- The JSON members without a `JsonTypeInfo<T>` serialize with reflection and are marked `RequiresUnreferencedCode` and `RequiresDynamicCode`, as the members of `System.Net.Http.Json` are. Under Native AOT a test passes the `JsonTypeInfo<T>` of its `JsonSerializerContext`. Both use the options of `JsonSerializerDefaults.Web`, as `System.Net.Http.Json` does.
- A predicate reads the body from the record, so it is a plain synchronous `Func`.

### The record of requests

`OutboundHttp.Requests` is a copy of the list of calls in the order they arrived. It holds every call, whether a setup matched it or not. Each `OutboundRequest` has these members:

| Member | Value |
|---|---|
| `Method` | The `HttpMethod` |
| `Uri` | The absolute URL, after the client's `BaseAddress` |
| `ClientName` | The name of the client in the factory |
| `Headers` | A copy of the request's headers and its content's headers |
| `Body` | The bytes of the content, or an empty array when the request had none |
| `Text` | The body read with the charset of its content type, or UTF-8 |
| `Json<T>()`, `Json<T>(JsonTypeInfo<T> typeInfo)` | The body read as `T` |
| `StatusCode` | The status the handler answered, or null when the call threw |
| `Matched` | Whether a setup matched the call |

The handler reads the content into a byte array when the call arrives, before it matches the setups. The record keeps that copy and not the `HttpRequestMessage`. The app may dispose the request and its content after the call, and a streamed content can be read only once. The record of the test's own requests in the failure record reads each body only when the test fails, so a test that passes pays nothing. That record shows a disposed body as not read. A setup needs the body while the call is answered, so this record cannot wait. A body stays in memory until the test ends.

### A shared app

A shared app is built before any test's `OutboundHttp` exists. Its factory also keeps one pipeline for each client, which every test's calls share. The handler therefore finds the test for each call:

1. Every shared app that the bootstrap starts gets the filter. A per-test app gets it only when its test takes `OutboundHttp`.
2. The app has a table of `OutboundHttp` instances, keyed by a random 128-bit value, as it has a table of users.
3. A child container whose test takes `OutboundHttp` creates one and adds it to the table. Its client adds the header `VerificationGlue-Outbound: <key>` to each request. `AsUser` and `AsAnonymous` copy the key to the client they return.
4. The middleware of the bootstrap's `IStartupFilter`, which reads the user's header, removes this header. It puts the instance in an `AsyncLocal` for the rest of the request.
5. Our handler in each pipeline reads that `AsyncLocal`. With an instance, the instance answers the call. Without one, the app's own primary handler sends it.
6. The child removes its key from the table when it is disposed.

A header works on TestServer and on Kestrel. The execution context of the test would not, as [Scopes](#scopes) says. Tests that share an app and run at once each get only their own calls.

In a shared app, a call that does not run in the flow of a test's request goes to the app's own primary handler, and so to the network. A `BackgroundService`, a timer, work that a request hands to a queue and the app's start send such calls. This is the limit of [per-test monitoring](monitoring.md#the-limit). A per-test app has no such limit. All of its calls belong to its test, so our handler answers every call with the test's instance from the start of the app.

### Build or adapt

The package builds the handler and adapts no library:

- `RichardSzalay.MockHttp` has a `MockHttpMessageHandler`, which could be the primary handler. Its record of requests is the open request richardszalay/mockhttp#82, and a better message for an unmet expectation is richardszalay/mockhttp#78. The filter, the table, the record and the failure would still be ours. The library would add only the matching, and a dependency whose version every user of the package then takes.
- `JustEat.HttpClientInterception` is in the same position. A list of the registrations in its message for an unmatched request is justeattakeaway/httpclient-interception#855.
- WireMock.Net runs a real server. A test then needs a port and sets the app's base address to it. [Share a fixture across tests](../guide/share-a-fixture-across-tests.md) already does this with a small app.
- `Mock.Of<HttpMessageHandler>()` from `VerificationGlue.Mocks` can be the primary handler today, as [Mock a class](../guide/mock-a-class.md#set-up-a-protected-member) shows. Its predicates get the `HttpRequestMessage`, whose body can be read only with `await`. A call with no setup gets a null result, and `HttpClient` throws an `InvalidOperationException` that does not name the URL.

The handler matches a method, a URL, headers and a body. It uses no reflection apart from the JSON members above, so it runs under Native AOT.

### How the record fits per-test monitoring

- The failure record's `http` section lists the app's calls to `OutboundHttp` after the test's own requests. Each line has the client, the method, the URL, and the status, the exception or `no setup`. The bodies follow the limits of [failure-record.md](failure-record.md).
- [Per-test monitoring](monitoring.md#attribution) finds the test through `TestContext.Current` or the trace id. `OutboundHttp` uses neither. A per-test app's calls all belong to its test, and a shared app's calls find their test by the header. It therefore works on Kestrel, where `TestContext.Current` does not reach a shared app's requests.
- `OutboundHttp` is not an `ITestObserver`. The runner creates an observer with `new T()` and does not give it to the bootstrap. `OutboundHttp` must be installed in the app while the app builds, so the container creates it. Its failure goes through `IChecksAtTestEnd`, which needs one call in `TestRunner.RunAsync` and does not wait for the observer base of ipjohnson/VerificationGlue#299. The disposal of the container would be too late. The runner reads the failure record before it disposes the container, so a test whose only failure came from disposal would get no record.
- The app's primary handler does not run for these calls. A `TestTrace` from ipjohnson/VerificationGlue#300 therefore has no `System.Net.Http` client span for them **(inference, from the System.Net.Http source)**. The app's own spans and the factory's log stay.

### Answers to the issue's questions

ipjohnson/VerificationGlue#250 lists seven open questions.

1. **Every client of the factory, and a client the app creates itself.** A filter on the factory replaces the primary handler of every client after the client's own configuration, and keeps the app's delegating handlers. See [How the handler reaches every client of the factory](#how-the-handler-reaches-every-client-of-the-factory). A client the app creates itself is not reached, and its calls go to the network. See [A client the app creates itself](#a-client-the-app-creates-itself).
2. **Fail by default or by opt-in.** The handler is opt-in by parameter. When a test takes it, a call with no setup fails the test by default, and nothing turns that off. See [A call with no setup](#a-call-with-no-setup).
3. **The setup surface.** A method and a URL start a setup. The client, a header, the body as text or JSON, and a predicate narrow it. A status, text, JSON, a factory or an exception answer it, in a sequence. See [Setups](#setups).
4. **How the record keeps request bodies.** As a byte array, read when the call arrives. See [The record of requests](#the-record-of-requests).
5. **A shared app.** The filter is in every shared app from its start. A header from the test's client finds the test's instance for each call, and other calls go to the app's own handler. See [A shared app](#a-shared-app).
6. **Build or adapt.** Build. See [Build or adapt](#build-or-adapt).
7. **How the record fits ipjohnson/VerificationGlue#249.** It appears in the failure record's `http` section. It does not depend on the attribution of monitoring or on its observer base. See [How the record fits per-test monitoring](#how-the-record-fits-per-test-monitoring).

## Apps that start at once

Apps start at once when the runner runs tests in parallel. Each app gets its own host and its own overrides, on the JIT and under Native AOT **(verified)**.

Under Native AOT, hosts that build at the same time can fail with a `NullReferenceException` in `ActivatorUtilities.CreateInstance`, called from `GenericWebHostBuilder.UseStartup`. The `ConcurrentBuild` project shows the same failure with no bootstrap. The fault is in the framework **(verified)**.

The bootstrap therefore builds one host at a time when `RuntimeFeature.IsDynamicCodeSupported` is false. Only the build is serial: an app releases the lock on `HostBuilt`, and the hosts still start and serve requests at the same time. With this, 13 of 13 native tests passed in 20 of 20 runs.

On the JIT the bootstrap does not serialise. The JIT showed no failure in 10 runs of `ConcurrentBuild` or 3 runs of the test project, and a serial build would add the first start's 61 to 145 ms to each app that waits behind it. The bootstrap cannot tell an app with a `Startup` class from one without before the entry point runs, so under Native AOT it serialises every app.

## An app that stops before it builds a host

The bootstrap waits for the host or the end of the entry point, whichever comes first. The test fails with the reason and does not hang **(verified)**:

- If the entry point throws, the bootstrap rethrows its exception. The test shows the app's exception and the line of `Program.cs` that threw.
- If the entry point returns, the bootstrap throws `InvalidOperationException`: "The entry point of ShopApi returned 2 before it built a host. What the app wrote to standard error went to the console of the test process."

The same check runs while the bootstrap waits for `ApplicationStarted`.

The message does not include the app's standard error. `Console.SetError` is global to the process, so capturing it would mix the output of apps that start at once **(inference)**. The test's output holds no log line from the app either, because the bootstrap's logger is added on `HostBuilding`.

## Diagnostics

| ID | Severity | Reports |
|---|---|---|
| VGA0001 | Error | `[WebAppEntry]` names an assembly the test project does not reference, the test project itself, or one with no entry point or entry points in more than one type. The message lists what the generator found. |
| VGA0002 | Error | `[WebAppEntry]` is on a class that is not `partial`, is generic, is nested or has both forms of the attribute. |
| VGA0004 | Error | `[WebAppEntry]` names no app, and the test project references no assembly with an entry point or more than one. The message lists the candidates. |
| VGA0003 | Error | `[AppSetting]`, `[AppEnvironment]`, `[Kestrel]` or `[WatchAppConfiguration]` on a test method whose `[WebApp<TEntry>]` has class or assembly scope. |
| VGA0005 | Error | `[AppUserClaim]` on an element without `[AppUser]`, or `[AppUser]` and `[NoAppUser]` on the same element. |

VGT0008 from `VerificationGlue.Tests` covers a `[Mock]` parameter under a shared app.

The app's log reaches the test's output through the logger provider. The spike's failing test showed the request, the endpoint and the app's own log line under "Standard output" **(verified)**. The bootstrap also writes one line with the app's name and its start time.

## Not in the first cut

- **Fixtures that outlive a test.** A database is the usual case: start it once for the assembly and give each app its connection string. The core has no place for it today:
  - `[Container<T>]` is single-valued, so a test cannot have an assembly container for the database and a test container for the app.
  - A test-scoped container gets a null `TestContainerContext.Parent`.
  - `TestScope` holds no state, and the runner creates the attributes again for each scope, so an `ITestScopeListener` on the assembly scope cannot hand a value to a test scope without a static field.

  The core needs a place for a scope to hold a value that narrower scopes can read. The database itself stays outside the package. A test can set a fixed connection string with `[AppSetting]` in the meantime. [Fixtures, pools and leases](fixtures-and-leases.md) is the design for it.
- **A per-test mock under a shared app.** VGT0008 stays.
- **Authentication.** The first cut has no helper for a test user. A test can add a scheme with a `[Mock]` of the app's own abstraction, or set the header on its `HttpClient`. [A test user](#a-test-user) is the design for it, delivered in Phase 3.
- **Capturing the app's standard error.** See above.
- **Setups for the calls an app sends while it starts.** The app starts before the test body runs, so such a call finds no setup and fails the test. A test of such an app leaves out `OutboundHttp` in the first cut.
- **A client that passes its calls to the network.** A test that takes `OutboundHttp` cannot send one client's calls to a real service, such as a fixture's. Such a test leaves out the parameter.
- **Detecting a client the app creates itself.** The `System.Net.Http` spans of such a client could name the call in a failure. The call would still have reached the network.
- **Setups for a class or an assembly.** Each test of a shared app makes its own setups. A call that belongs to no test reaches the network.
- **A span for an outbound call.** Our handler starts no `Activity` in the first cut.
- **Apps that are not ASP.NET Core.** A worker service has a host but no `HttpClient`. The entry type and the host capture would work for it, but it is not tested.

## Documentation

This package owns these pages. The rules for producing and checking them are in the north star.

- README and `docs/guide/getting-started-aspnetcore.md`.
- Guides: "Configure the app for a test", "Share an app across a class", "Test an app on a real port", "Run app tests under Native AOT", "Sign in a test user", "Set up the app's outbound calls".
- A migration guide from `WebApplicationFactory`, as paired samples that both compile.
- `docs/diagnostics/VGA0001.md` to `VGA0005.md`.
- A generated-code page showing an entry type for each shape.
- The package's `llms.txt`.

## Delivery

Phases 1 and 2 ship as previews, and together they are the first public release. The release map is in the north star.

### Phase 0: spikes

When done, we know that an app can be the container of a test on the JIT and under Native AOT, and which entry points a generator can call.

Needs: `tests.md` Phase 2.

- [x] An app per test through `ITestContainerBootstrap`, with `HttpClient`, `[Mock]` parameters and the app's services, on TestServer and Kestrel, on the JIT and under Native AOT. `docs/research/aspnet-report.md`, "What it showed".
- [x] Entry point shapes and what a generator can read (ipjohnson/VerificationGlue#37). The report's "Entry point shapes".
- [x] An app that stops before it builds a host, and apps that start at once. The report's sections of the same names.

### Phase 1: an app per test

When done, a user references an app's project, writes `[WebAppEntry]` and `[WebApp<TEntry>]`, and writes tests that take `HttpClient`, `IHost`, the app's services and `[Mock]` parameters. Each test starts the app on TestServer and stops it when the test ends. The app's log is in the test's output, and the test project publishes with Native AOT.

Needs: Phase 0, and `tests.md` Phase 2, which holds containers, overrides and VGT0008.

- [x] The projects `src/VerificationGlue.Tests.AspNetCore` and `src/VerificationGlue.Tests.AspNetCore.Generator`, with their specs, and the package in `eng/pack-and-consume.sh`.
- [x] The entry generator, built on CSharpAuthor, for every shape in the report, with VGA0001 and VGA0002. `test/VerificationGlue.Tests.AspNetCore.Generator.Specs` generates and calls the entry type of each shape, and `test/VerificationGlue.Tests.AspNetCore.Fixture` starts one app of each shape in `test/VerificationGlue.Tests.AspNetCore.Apps` with a mock.
- [x] The measurement of the generator in the IDE pipeline described under "Cost in the IDE", with the result recorded in this document. `CachingSpecs` and `EntryGeneratorBenchmarks`.
- [x] `WebAppBootstrap<TEntry>` on TestServer with test scope, the watcher off, the logger provider, and the parameters above. `test/VerificationGlue.Tests.AspNetCore.Specs`.
- [x] The serial host build under Native AOT, and a test that starts many apps at once. The specs take the serial path on the JIT by switching `RuntimeFeature.IsDynamicCodeSupported` off in the fixture's runtimeconfig.json.
- [x] The failures of an app that throws or returns before it builds a host, with the exit code in the message.
- [x] A Native AOT test project in CI that runs app tests with no warnings. `samples/AppTestsAot` in `eng/pack-and-consume.sh`, on net10.0, and on net8.0 with the warnings of Microsoft.Testing.Platform's `netstandard2.0` build.
- [ ] Pages: README, `docs/guide/getting-started-aspnetcore.md`, the guide "Run app tests under Native AOT", `docs/diagnostics/VGA0001.md` and `VGA0002.md`, the generated-code page, and the package's `llms.txt`.

### Phase 2: configuration and shared apps

When done, a user sets configuration values, the environment name and Kestrel on a test, a class or an assembly, and shares one app across a class or an assembly.

Needs: Phase 1.

- [x] `[AppSetting]`, `[AppEnvironment]` and `[WatchAppConfiguration]`, with the placement rules above. `ConfigurationSpecs`.
- [x] `[Kestrel]`. `KestrelSpecs`.
- [x] Tests for an app that passes `args` to its builder and one that does not. `NoArgsApp` in `test/VerificationGlue.Tests.AspNetCore.Apps`.
- [x] Class and assembly scope, with a child per test. `SharedAppSpecs`.
- [x] VGA0003, from `ConfigurationAnalyzer`. `ConfigurationAnalyzerSpecs`.
- [x] The guide "Configure the app for a test", `docs/guide/configure-the-app-for-a-test.md`.
- [x] The guides "Share an app across a class" and "Test an app on a real port", `docs/guide/share-an-app-across-a-class.md` and `docs/guide/test-an-app-on-a-real-port.md`.
- [x] Pages: `docs/diagnostics/VGA0003.md` and the migration guide from `WebApplicationFactory`, `docs/guide/migrate-from-webapplicationfactory.md`.

### Phase 3: a test user

When done, a test states its user with `[AppUser]` or `AsUser`, and the app sees that user through each of its schemes. This is ipjohnson/VerificationGlue#280.

Needs: Phase 2.

- [ ] An app in `test/VerificationGlue.Tests.AspNetCore.Apps` with a default scheme that answers 401, a second scheme named by a policy, a cookie scheme, a scheme from `AddPolicyScheme`, and endpoints that require a role, a claim and each scheme. An app with no authentication is already there.
- [ ] The wrapper around `IAuthenticationHandlerProvider`, the handler, the middleware, the table of users and the client's handler, on TestServer and `[Kestrel]`. Specs check that each scheme and each policy returns the user, that a test without a user gets the app's 401, and that sign-in reaches the cookie handler.
- [ ] `[AppUser]`, `[AppUserClaim]` and `[NoAppUser]` with the placement rules above, and VGA0005.
- [ ] `AsUser` and `AsAnonymous`, with a test that sends requests as two users at once.
- [ ] Class and assembly scope, with tests that run at once as different users of one app.
- [ ] The failure for an app without authentication.
- [ ] `samples/AppTestsAot` runs a test with a user under Native AOT with no new warning.
- [ ] Pages: the guide "Sign in a test user", `docs/guide/sign-in-a-test-user.md`, and `docs/diagnostics/VGA0005.md`.

### Phase 4: outbound HTTP

When done, a test takes `OutboundHttp`, sets the responses of the calls that the app sends through `IHttpClientFactory`, and reads the requests afterwards. A call with no setup fails the test with its method and its URL. This is ipjohnson/VerificationGlue#250.

Needs: Phase 2. The shared app uses the startup filter's middleware of Phase 3.

- [x] ShopApi calls the rates service through the typed client `RatesClient`. A test in `samples/TestsAspNetCore` sets the rate and checks the request that the app sent. `OutboundTests.cs`.
- [x] An app in `test/VerificationGlue.Tests.AspNetCore.Apps` with a named client, a typed client, the client of `CreateClient()`, a keyed client, `ConfigureHttpClientDefaults`, a client with its own `ConfigurePrimaryHttpMessageHandler`, a client with a delegating handler of the app, and a `new HttpClient()`. `OutboundApp`. The keyed client is built on .NET 9 and later only, because `AddAsKeyed` is not in .NET 8.
- [x] The filter, our handler, `OutboundHttp`, `OutboundSetup` and `OutboundRequest`. Specs check that each client of the factory reaches the test, that the app's delegating handler still runs, and that a test without the parameter reaches the app's own handler. `OutboundHttpSpecs`.
- [x] `IChecksAtTestEnd` in `VerificationGlue.Tests`, and its call in `TestRunner.RunAsync` after `UnusedSetups.Check` and before `FailureRecord.ReadAsync`. `OutboundHttpSpecs` checks through `WebAppContainer` that its failure is in the record and that it runs for a test that already failed. The record's `state` line says that the test body passed and a later step failed.
- [x] The failure of a call with no setup, both thrown to the app and from `CheckAtTestEnd`, with the setups in the message. Specs check a call that the app catches and answers 200, whose failure record lists the call. Other specs check a call sent while the app starts and a test whose body also failed.
- [x] The URL rules, the narrowing members, the response sequence, the last setup winning, and the JSON members with a `JsonTypeInfo<T>`.
- [x] The failure for an app that registers no `IHttpClientFactory`.
- [ ] A shared app on TestServer and `[Kestrel]`, with tests that run at once and each get only their own calls, a client from `AsUser` that keeps the key, and a call from a `BackgroundService` that reaches the app's own handler. All but `AsUser` are built and checked by `OutboundHttpSpecs`. `AsUser` does not exist yet, so it waits for Phase 3.
- [ ] The app's calls in the failure record's `http` section. The failure of a call with no setup lists each such call in the record's `error` section today.
- [ ] `samples/AppTestsAot` runs a test with `OutboundHttp` under Native AOT with no new warning.
- [x] Pages: the guide "Set up the app's outbound calls", `docs/guide/set-up-the-apps-outbound-calls.md`, and the package's `llms.txt`.

## Risks and open questions

- The bootstrap depends on the `HostBuilding` and `HostBuilt` events of the hosting `DiagnosticListener`. `WebApplicationFactory` depends on them too, so they are unlikely to change, but they are not a documented API.
- The Native AOT fault in `UseStartup` is in ASP.NET Core. If it is fixed, the serial build can be removed. It should be reported to the ASP.NET Core repository with the `ConcurrentBuild` project.
- The spike's app has three services. An app with EF Core, hosted services or a slow start was not measured, so an app per test may be slower for such apps. A class-scoped app is the answer when it is.
- An app that reads configuration before `Build()` and does not pass `args` to its builder does not see a test's `[AppSetting]` values in that code.
- The test user depends on `AuthenticationService` getting every handler through `IAuthenticationHandlerProvider`. App code that creates a handler itself does not see the test user. The mechanics of [A test user](#a-test-user) are read from the ASP.NET Core source and are not yet run. The specs of Phase 3 run them.
- `OutboundHttp` depends on `DefaultHttpClientFactory` running each `IHttpMessageHandlerBuilderFilter` around a client's own configuration, with the first registered filter outermost. An app that replaces `IHttpClientFactory` does not see the handler. `OutboundHttpSpecs` runs the mechanics of [Outbound HTTP](#outbound-http) on ASP.NET Core 10.
- The package follows ASP.NET Core 10 and 8, with the TestHost of each. A new ASP.NET Core major may need a new major of the package, which the shared version number then forces on all four packages.
