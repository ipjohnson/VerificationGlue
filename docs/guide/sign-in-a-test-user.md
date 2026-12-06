# Sign in a test user

At the end of this page a test can call an endpoint that requires a role, as a user with that role. The test states the user with `[AppUser]`. The app sees the user through its own authentication scheme, with no identity provider and no token.

The examples test the ShopApi app from [Getting started with VerificationGlue.Tests.AspNetCore](getting-started-aspnetcore.md). It registers an API key scheme as its default scheme:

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

Its refund endpoint requires the role `admin`:

<!-- snippet: shop-api-refund -->
<a id='snippet-shop-api-refund'></a>
```cs
[ApiController]
[Route("orders/{id:int}/refund")]
[Authorize(Roles = "admin")]
public sealed class RefundController : ControllerBase
{
    [HttpPost]
    public Refund Post(int id) => new(id, User.Identity!.Name!);
}
```
<sup><a href='/samples/ShopApi/Shop.cs#L65-L74' title='Snippet source file'>snippet source</a> | <a href='#snippet-shop-api-refund' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## State the user of a test

Put `[AppUser(name, Roles = [...])]` on the test:

<!-- snippet: app-user-test -->
<a id='snippet-app-user-test'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class RefundTests
{
    [VerifyTest]
    [AppUser("alice", Roles = ["admin"])]
    public async Task An_admin_can_refund(HttpClient client)
    {
        var response = await client.PostAsync("/orders/7/refund", null);
        var refund = await response.Content.ReadFromJsonAsync<Refund>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        refund.Should().Be(new Refund(7, "alice"));
    }

    [VerifyTest]
    public async Task An_anonymous_caller_cannot_refund(HttpClient client)
    {
        var response = await client.PostAsync("/orders/7/refund", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [VerifyTest]
    [AppUser("bob", Roles = ["clerk"])]
    public async Task A_clerk_cannot_refund(HttpClient client)
    {
        var response = await client.PostAsync("/orders/7/refund", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
```
<sup><a href='/samples/TestsAspNetCore/AppUserTests.cs#L10-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-app-user-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `An_admin_can_refund` runs as alice with the role `admin`. The controller reads `alice` from `User.Identity.Name`.
- `An_anonymous_caller_cannot_refund` states no user. The app's own API key scheme finds no key, so the endpoint answers 401.
- `A_clerk_cannot_refund` runs as bob, who lacks the role `admin`, so the endpoint answers 403.

The app needs no change. The user has a `ClaimTypes.Name` claim with the name and a `ClaimTypes.Role` claim for each role. So `User.Identity.Name`, `User.IsInRole`, `[Authorize(Roles = ...)]` and `RequireRole` see them. `User.Identity.IsAuthenticated` is true, and `User.Identity.AuthenticationType` is the name of the scheme the app asked for, here `ApiKey`.

A test without `[AppUser]` runs the app's authentication unchanged. Such a test can still send the app's real credentials, such as an `X-Api-Key` header, and the app's scheme reads them.

## State the user of a class

`[AppUser]` also goes on the class or the assembly. The narrowest one wins, so a test can replace the user of its class with its own.

The user works under a shared app too. The app starts once, and each test's `HttpClient` runs as that test's user:

<!-- snippet: app-user-shared -->
<a id='snippet-app-user-shared'></a>
```cs
[WebApp<ShopApiEntry>(Scope = ContainerScope.Class)]
[AppUser("alice", Roles = ["admin"])]
public partial class SharedRefundTests
{
    [VerifyTest]
    public async Task Alice_refunds_through_the_shared_app(HttpClient client)
    {
        var refund = await (await client.PostAsync("/orders/1/refund", null)).Content.ReadFromJsonAsync<Refund>();

        refund!.RefundedBy.Should().Be("alice");
    }

    [VerifyTest]
    [AppUser("carol", Roles = ["admin"])]
    public async Task Carol_refunds_through_the_same_app(HttpClient client)
    {
        var refund = await (await client.PostAsync("/orders/2/refund", null)).Content.ReadFromJsonAsync<Refund>();

        refund!.RefundedBy.Should().Be("carol");
    }
}
```
<sup><a href='/samples/TestsAspNetCore/AppUserTests.cs#L44-L66' title='Snippet source file'>snippet source</a> | <a href='#snippet-app-user-shared' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Unlike `[AppSetting]`, `[AppUser]` on a test method of a shared app does not fail the build with [VGA0003](../diagnostics/VGA0003.md). The user belongs to the test's `HttpClient`, not to the app.

## How the user reaches the app

The test's `HttpClient` sends a `VerificationGlue-User` header with a random key, not the claims. Middleware that runs before the app's own middleware removes the header and finds the user by the key. A key the app does not hold leaves the request anonymous.

For a request with a user, every authentication scheme of the app returns that user. The app's scheme handlers do not run for it. The bootstrap does this by wrapping the app's `IAuthenticationHandlerProvider`, so it adds no scheme and does not change the app's default scheme. [A test user](../design/aspnet.md#a-test-user) in the design has the details.

## An app without authentication

An app that does not call `AddAuthentication` cannot see a user. A test that states one fails before it runs, with this message:

```text
The test states a user with [AppUser], but VoidApp registers no authentication.
```

`NoAuthenticationAppUserTests` in [`test/VerificationGlue.Tests.AspNetCore.Fixture/AppUserTests.cs`](../../test/VerificationGlue.Tests.AspNetCore.Fixture/AppUserTests.cs) shows it.

## Next

- [Share an app across a class](share-an-app-across-a-class.md)
- [Configure the app for a test](configure-the-app-for-a-test.md)
- [The design of VerificationGlue.Tests.AspNetCore](../design/aspnet.md#a-test-user), with the parts of the test user that are not built yet
