# Set up the app's outbound calls

At the end of this page a test sets the responses of the calls that the app sends to another service, and checks the requests that the app sent. The test takes an `OutboundHttp` parameter. The app's calls through `IHttpClientFactory` then reach that parameter and not the network.

The examples test the ShopApi app from [Getting started with VerificationGlue.Tests.AspNetCore](getting-started-aspnetcore.md). Its `GET /prices/{currency}` endpoint asks a rates service for the exchange rate through the typed client `RatesClient`:

<!-- snippet: shop-api-rates-client -->
<a id='snippet-shop-api-rates-client'></a>
```cs
public sealed class RatesClient(HttpClient client)
{
    public async Task<decimal> RateAsync(string currency) =>
        await client.GetFromJsonAsync<decimal>($"/rates/{currency}");
}
```
<sup><a href='/samples/ShopApi/Prices.cs#L5-L11' title='Snippet source file'>snippet source</a> | <a href='#snippet-shop-api-rates-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shop-api-prices -->
<a id='snippet-shop-api-prices'></a>
```cs
public static IServiceCollection AddPrices(this IServiceCollection services)
{
    services.AddHttpClient<RatesClient>((provider, client) =>
        client.BaseAddress = new Uri(provider.GetRequiredService<IConfiguration>()["Rates:Address"]!));
    return services;
}

public static void MapPrices(this WebApplication app) =>
    app.MapGet("/prices/{currency}", async (string currency, RatesClient rates) =>
        new Price(currency, 40 * await rates.RateAsync(currency)));
```
<sup><a href='/samples/ShopApi/Prices.cs#L15-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-shop-api-prices' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Set the response and check the request

The test takes `OutboundHttp`, sets the rate, and reads the request that the app sent:

<!-- snippet: outbound-http-test -->
<a id='snippet-outbound-http-test'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class RateTests
{
    [VerifyTest]
    public async Task A_price_in_euros_uses_the_rate_that_the_rates_service_returns(HttpClient client, OutboundHttp outbound)
    {
        outbound.Get("/rates/EUR").ReturnsJson(0.5m);

        var price = await client.GetFromJsonAsync<Price>("/prices/EUR");

        price!.Amount.Should().Be(20m);
        var request = outbound.Requests.Single();
        request.Method.Should().Be(HttpMethod.Get);
        request.Uri.AbsolutePath.Should().Be("/rates/EUR");
        request.ClientName.Should().Be("RatesClient");
    }
}
```
<sup><a href='/samples/TestsAspNetCore/OutboundTests.cs#L10-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-outbound-http-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `outbound.Get("/rates/EUR")` starts a setup for GET calls to that path. `ReturnsJson(0.5m)` answers them with `0.5` as JSON.
- The app's `RatesClient` reads the rate, and the endpoint answers 40 times the rate.
- `outbound.Requests` holds each call that the app sent, in the order the calls arrived. `ClientName` is the name of the client in the factory. A typed client's name is the name of its type without the namespace.

The app needs no change. Its configuration still gives the client its base address, and the client's `BaseAddress`, default headers and delegating handlers still apply. Only the last handler, the one that would send the request, is replaced.

A URL that starts with `/` matches the path on any host. In this project a [fixture](share-a-fixture-across-tests.md) sets `Rates:Address` for every app, so the test does not name the host. A setup can name it, as in `outbound.Get("https://rates.test/rates/EUR")`.

## A call with no setup fails the test

When a test takes `OutboundHttp`, each call of the app must match a setup. A call that matches none fails the test with its method, its URL and its client. If `Rates:Address` were `https://rates.test` and the test above asked for a price in dollars, the test would fail with this message:

```text
ShopApi sent 1 request that no setup of OutboundHttp matches:
  GET https://rates.test/rates/USD from the client RatesClient
The setups are:
  GET /rates/EUR
```

Two things happen for such a call:

1. The call throws `InvalidOperationException` to the app, with the method, the URL and the client in its message. The app takes its error path, and its log of the exception is in the test's output.
2. When the test ends, the test fails with the message above. It fails even when the app catches the exception and answers 200, and also when the test's own checks passed.

No setting turns this off. A test that takes `OutboundHttp` owns the app's network, so a call it did not set up is a fault in the test or in the app. A setup that no call used does not fail the test. A test that needs a call to happen checks `Requests`.

The exception is not an `HttpRequestException`. A resilience handler would retry an `HttpRequestException` with a delay between tries, and an app that falls back on an `HttpRequestException` would hide the call.

`OutboundTests` in [`test/VerificationGlue.Tests.AspNetCore.Fixture/OutboundTests.cs`](../../test/VerificationGlue.Tests.AspNetCore.Fixture/OutboundTests.cs) has a test for each case, and `OutboundHttpSpecs` checks their messages.

## Answer a call in sequence

Each response member adds a response to the setup. The calls take the responses in order, and the last one repeats:

<!-- snippet: outbound-http-sequence -->
<a id='snippet-outbound-http-sequence'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class RatesOutageTests
{
    [VerifyTest]
    public async Task A_price_fails_while_the_rates_service_is_down(HttpClient client, OutboundHttp outbound)
    {
        outbound.Get("/rates/*")
            .ForClient<RatesClient>()
            .Returns(HttpStatusCode.ServiceUnavailable)
            .ReturnsJson(1m);

        var first = await client.GetAsync("/prices/USD");
        var second = await client.GetAsync("/prices/USD");

        first.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        outbound.Requests.Count.Should().Be(2);
    }
}
```
<sup><a href='/samples/TestsAspNetCore/OutboundTests.cs#L30-L50' title='Snippet source file'>snippet source</a> | <a href='#snippet-outbound-http-sequence' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The first call gets 503, so `GetFromJsonAsync` in the app throws and the endpoint answers 500. The second call gets `1` and the endpoint answers 200. A third call would get `1` again.

## Setups

A method of `OutboundHttp` starts a setup and returns an `OutboundSetup`:

| Member | Matches |
|---|---|
| `Get(url)`, `Post(url)`, `Put(url)`, `Patch(url)`, `Delete(url)` | That method and the URL |
| `Send(HttpMethod method, string url)` | Any method and the URL |
| `AnyRequest()` | Every call |

A URL matches by these rules:

- An absolute URL matches the scheme, the host, the port and the path. The host compares without case and the path with case.
- A URL that starts with `/` matches the path on any host.
- `*` matches any text within one path segment. `/orders/*` matches `/orders/7` and not `/orders/7/lines`.
- Each parameter of a query in the setup's URL must be in the call's query with the same value, in any order. The call may have more parameters. A setup without a query matches any query.

These members narrow the match:

| Member | Matches when |
|---|---|
| `ForClient(string name)`, `ForClient<TClient>()` | The call came from that client of the factory. |
| `WithHeader(string name, string value)` | The request or its content has the header with that value. |
| `WithBody(string text)` | The body is that text. |
| `WithJson<T>(Func<T, bool> predicate)`, `WithJson<T>(JsonTypeInfo<T> typeInfo, Func<T, bool> predicate)` | The body reads as `T`, and the predicate returns true. |
| `When(Func<OutboundRequest, bool> predicate)` | The predicate returns true for the record of the call. |

These members set what the call gets:

| Member | Response |
|---|---|
| `Returns(HttpStatusCode status)` | The status with no body |
| `Returns(HttpStatusCode status, string content, string mediaType = "text/plain")` | The status and the text |
| `ReturnsJson<T>(T value, HttpStatusCode status = HttpStatusCode.OK)`, `ReturnsJson<T>(T value, JsonTypeInfo<T> typeInfo, HttpStatusCode status = HttpStatusCode.OK)` | The value as JSON |
| `Returns(Func<OutboundRequest, HttpResponseMessage> respond)` | The message that `respond` creates for each call |
| `Throws(Exception exception)` | The call throws the exception, as when the network fails |

A setup with no response answers `200 OK` with no body. When several setups match a call, the last one the test added wins, so a narrow setup after a wide one wins only for the calls it matches. A test can add a setup at any time, and a call uses the setups that exist when it arrives.

## Read the requests

`OutboundHttp.Requests` is a copy of the list of calls. It holds every call, whether a setup matched it or not. Each `OutboundRequest` has these members:

| Member | Value |
|---|---|
| `Method` | The `HttpMethod` |
| `Uri` | The absolute URL, after the client's `BaseAddress` |
| `ClientName` | The name of the client in the factory |
| `Headers` | A copy of the request's headers and its content's headers, by name without case |
| `Body` | The bytes of the content, or an empty array when the request had none |
| `Text` | The body read with the charset of its content type, or UTF-8 |
| `Json<T>()`, `Json<T>(JsonTypeInfo<T> typeInfo)` | The body read as `T` |
| `StatusCode` | The status the setup answered, or null when no setup matched or the call threw |
| `Matched` | Whether a setup matched the call |

The body is read when the call arrives, so the app may dispose the request afterwards. A body stays in memory until the test ends.

## Which calls reach the test

Every client of the app's `IHttpClientFactory` reaches `OutboundHttp`: a named client, a typed client, the client of `CreateClient()`, a keyed client, a client that `ConfigureHttpClientDefaults` configures, and a client with its own `ConfigurePrimaryHttpMessageHandler`. The app's delegating handlers, such as those of `AddHttpMessageHandler` or a resilience handler, still run. The settings of the app's own primary handler do not apply, such as a proxy or a client certificate.

These calls do not reach it:

- A client the app creates itself, with `new HttpClient()` or around its own handler, sends to the network. Register such a client with `AddHttpClient` so a test can answer it.
- A test that does not take `OutboundHttp` gets the app's own handlers. Its calls reach the network as they do outside a test.

A call that the app sends while it starts finds no setup, because the test body has not run yet. The failure marks it `while the app started`. A test of such an app leaves out `OutboundHttp`.

A test that takes `OutboundHttp` for an app that registers no `IHttpClientFactory` fails before it runs:

```text
The test takes OutboundHttp, but VoidApp registers no IHttpClientFactory.
```

## A shared app

`OutboundHttp` works under a [shared app](share-an-app-across-a-class.md), on TestServer and under `[Kestrel]`. Each test that takes it gets its own instance, its own setups and only the calls of its own requests, also when the tests run at once. The test's `HttpClient` sends a `VerificationGlue-Outbound` header with a random key, and middleware that runs before the app's own middleware finds the test's instance for the rest of the request.

In a shared app, a call that does not run in a test's request goes to the app's own handler and so to the network. A `BackgroundService`, a timer and work that a request hands to a queue send such calls. A test of such a call uses an app per test, the default, where every call of the app reaches the test.

## Native AOT

The JSON members without a `JsonTypeInfo<T>` use reflection, as the members of `System.Net.Http.Json` do, and are marked `RequiresUnreferencedCode` and `RequiresDynamicCode`. Under Native AOT, pass the `JsonTypeInfo<T>` of a `JsonSerializerContext`. For a context named `TestJson` that lists `decimal`, that is `ReturnsJson(0.5m, TestJson.Default.Decimal)`.

## Next

- [Share a fixture across tests](share-a-fixture-across-tests.md), to run a real stub of a service instead
- [Share an app across a class](share-an-app-across-a-class.md)
- [The design of VerificationGlue.Tests.AspNetCore](../design/aspnet.md#outbound-http)
