# Control time in a test

At the end of this page you can give a test a hand-written fake that replaces a service in the test's container or app, move a fake clock forward inside an app, and know what the fake does not reach.

The code on this page is in `samples/TestsAspNetCore` and `samples/TestsContainers`, which `dotnet test` runs with the solution.

## Replace a service with a fake of your own

`[Fake<TService>]` on a test parameter registers the parameter as `TService`. The runner creates the parameter's class with its parameterless constructor, and registers the instance as an override before it builds the test's container. The test and every service that the container creates share that instance.

This fake clock is a class of the test project:

<!-- snippet: tests-hand-written-fake -->
<a id='snippet-tests-hand-written-fake'></a>
```cs
/// <summary>A clock whose time the test sets.</summary>
public sealed class FixedClock : IClock
{
    public DateTime Now { get; set; } = new(2026, 1, 1);
}
```
<sup><a href='/samples/TestsContainers/FakeTests.cs#L6-L12' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-hand-written-fake' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test takes it as `IClock`. `OrderService` takes an `IClock`, so the container gives it the fake, and the order carries the time the test set:

<!-- snippet: tests-fake-parameter -->
<a id='snippet-tests-fake-parameter'></a>
```cs
[Container<ShopBootstrap>]
public partial class FixedClockTests
{
    [VerifyTest]
    public void Create_stamps_the_order_with_the_fake([Fake<IClock>] FixedClock clock, OrderService sut, IClock resolved)
    {
        clock.Now = new DateTime(2026, 11, 17);

        var order = sut.Create(quantity: 2, price: 10);

        order.Created.Should().Be(new DateTime(2026, 11, 17));
        resolved.Should().BeSameAs(clock);
    }
}
```
<sup><a href='/samples/TestsContainers/FakeTests.cs#L14-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-fake-parameter' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[Mock]` does the same for a generated mock. Use `[Fake<TService>]` when the test needs a class with its own behaviour, such as a clock that moves.

## Move a clock inside an app

.NET has `TimeProvider`, and `Microsoft.Extensions.TimeProvider.Testing` has `FakeTimeProvider`, a `TimeProvider` whose time moves only when the test moves it. Add the package to the test project:

```sh
dotnet add package Microsoft.Extensions.TimeProvider.Testing
```

The app takes `TimeProvider` from its container. This endpoint gives a quote that expires 30 minutes after it is made:

<!-- snippet: shop-api-quotes -->
<a id='snippet-shop-api-quotes'></a>
```cs
public static IServiceCollection AddQuotes(this IServiceCollection services)
{
    services.TryAddSingleton(TimeProvider.System);
    services.AddSingleton<QuoteStore>();
    return services;
}

public static void MapQuotes(this WebApplication app)
{
    app.MapPost("/quotes", (QuoteStore quotes, TimeProvider time) =>
        quotes.Add(price: 40, expires: time.GetUtcNow().AddMinutes(30)));

    app.MapPost("/orders/from-quote", (AcceptQuote request, QuoteStore quotes, TimeProvider time) =>
        quotes.Find(request.QuoteId) is not { } quote ? Results.NotFound()
        : time.GetUtcNow() > quote.Expires ? Results.StatusCode(StatusCodes.Status410Gone)
        : Results.Ok(quote));
}
```
<sup><a href='/samples/ShopApi/Quotes.cs#L34-L52' title='Snippet source file'>snippet source</a> | <a href='#snippet-shop-api-quotes' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`AddQuotes` registers `TimeProvider.System`, so the app runs on the real clock. A test that takes `[Fake<TimeProvider>] FakeTimeProvider time` gets an app whose `TimeProvider` is that fake. `time.Advance` moves the time that the endpoint reads:

<!-- snippet: control-time-app-test -->
<a id='snippet-control-time-app-test'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class QuoteTests
{
    [VerifyTest]
    public async Task A_quote_expires_after_30_minutes(HttpClient client, [Fake<TimeProvider>] FakeTimeProvider time)
    {
        var quote = await (await client.PostAsync("/quotes", null)).Content.ReadFromJsonAsync<Quote>();

        time.Advance(TimeSpan.FromMinutes(31));

        var response = await client.PostAsJsonAsync("/orders/from-quote", new AcceptQuote(quote!.Id));
        response.StatusCode.Should().Be(HttpStatusCode.Gone);
    }

    [VerifyTest]
    public async Task A_quote_is_accepted_within_30_minutes(HttpClient client, [Fake<TimeProvider>] FakeTimeProvider time)
    {
        var quote = await (await client.PostAsync("/quotes", null)).Content.ReadFromJsonAsync<Quote>();

        time.Advance(TimeSpan.FromMinutes(29));

        var response = await client.PostAsJsonAsync("/orders/from-quote", new AcceptQuote(quote!.Id));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
```
<sup><a href='/samples/TestsAspNetCore/QuoteTests.cs#L11-L37' title='Snippet source file'>snippet source</a> | <a href='#snippet-control-time-app-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A `FakeTimeProvider` starts at midnight on 1 January 2000, UTC. Set the time before the test calls the app when the test needs a date:

<!-- snippet: control-time-set-the-start -->
<a id='snippet-control-time-set-the-start'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class QuoteDateTests
{
    [VerifyTest]
    public async Task A_quote_expires_30_minutes_after_the_time_the_test_sets(HttpClient client, [Fake<TimeProvider>] FakeTimeProvider time)
    {
        time.SetUtcNow(new DateTimeOffset(2026, 12, 24, 23, 45, 0, TimeSpan.Zero));

        var quote = await (await client.PostAsync("/quotes", null)).Content.ReadFromJsonAsync<Quote>();

        quote!.Expires.Should().Be(new DateTimeOffset(2026, 12, 25, 0, 15, 0, TimeSpan.Zero));
    }
}
```
<sup><a href='/samples/TestsAspNetCore/QuoteTests.cs#L39-L53' title='Snippet source file'>snippet source</a> | <a href='#snippet-control-time-set-the-start' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Rules

- The fake is opt-in. A test without a `[Fake<TService>]` parameter gets the app's own service. A fake clock that no test moves would stop timers and cache expiry in the app, so VerificationGlue registers no fake by default and ships no clock type.
- Each test gets its own fake. Parameters of the same service type and the same `[FromKeyedServices]` key share one instance, so the test class's constructor and the test method see the same fake.
- A `[FromKeyedServices(key)]` on the parameter registers the fake under that key.
- The parameter's type is the fake's class. It is a concrete class that derives from or implements `TService`, with an accessible constructor that takes no arguments. Otherwise the build fails with [VGT0016](../diagnostics/VGT0016.md). Use `[Mock]` for an interface.
- A `[Mock]` and a `[Fake<TService>]` of the same service type and key in one test fail the test, with a message that names both parameters.
- The runner disposes a fake that implements `IDisposable` or `IAsyncDisposable` after the test's container. [Test lifecycle](test-lifecycle.md#who-disposes-what) gives the order.

## Limits

A fake reaches only the code that asks the container for `TService`.

- Code that reads `DateTime.UtcNow`, `DateTimeOffset.UtcNow` or `Stopwatch` does not see the fake. Change that code to take a `TimeProvider`:

  <!-- snippet: control-time-date-time-now -->
  <a id='snippet-control-time-date-time-now'></a>
  ```cs
  [WebApp<ShopApiEntry>]
  public partial class ClockLimitTests
  {
      [VerifyTest]
      public void The_fake_does_not_move_DateTime_UtcNow([Fake<TimeProvider>] FakeTimeProvider time)
      {
          time.SetUtcNow(new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero));
  
          DateTime.UtcNow.Year.Should().BeLessThan(2100);
      }
  }
  ```
  <sup><a href='/samples/TestsAspNetCore/QuoteTests.cs#L55-L67' title='Snippet source file'>snippet source</a> | <a href='#snippet-control-time-date-time-now' title='Start of snippet'>anchor</a></sup>
  <!-- endSnippet -->

- A library that takes its clock from its own options, or that uses `TimeProvider.System` directly, keeps the real clock. Set the fake in that library's options too, or check its documentation for how it reads the time.
- The app starts before the test body runs. Work that the app does while it starts, such as a hosted service's first run, sees the fake's start time and not a time that the test sets later.
- `FakeTimeProvider` runs the timers that the app created with `time.CreateTimer`, and completes `Task.Delay(delay, time)`, when the test calls `Advance` or `SetUtcNow`. A `Task.Delay` without the `TimeProvider` waits for real time.
- `SetUtcNow` moves time forward only, and throws `ArgumentOutOfRangeException` for an earlier time. `AdjustTime` moves it back and runs no timer.
- A shared container or app cannot take a fake. Under `Scope = ContainerScope.Class` or `Scope = ContainerScope.Assembly`, the build fails with [VGT0008](../diagnostics/VGT0008.md), as it does for `[Mock]`, unless the bootstrap implements `ISupportsChildOverrides`. A shared app is built once, before any one test's fake exists.

`test/VerificationGlue.Tests.Generator.Specs/FakeParameterSpecs.cs` checks the rules, and `test/VerificationGlue.Tests.AspNetCore.Specs/WebAppSpecs.cs` checks a `FakeTimeProvider` inside an app.

## Next

- [Containers and scopes](containers-and-scopes.md)
- [Parameters and where they come from](test-parameters.md)
- [Getting started with VerificationGlue.Tests.AspNetCore](getting-started-aspnetcore.md)
