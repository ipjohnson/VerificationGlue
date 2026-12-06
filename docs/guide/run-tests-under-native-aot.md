# Run tests under Native AOT

At the end of this page you can publish a `VerificationGlue.Tests` project with Native AOT and run its tests from the published binary. That includes a project that tests an ASP.NET Core app with `VerificationGlue.Tests.AspNetCore`.

The runner uses no reflection. The generator registers each test from a module initializer, creates the attributes of a test with `new`, and calls the test method directly. A fluent check needs no generated code, and `Mock.Of<T>()` mocks are generated. So the published binary runs the same tests as `dotnet test`.

## Publish

Set `PublishAot` in the test project, and set `OutputType` next to it:

<!-- snippet: publish-tests-with-native-aot -->
<a id='snippet-publish-tests-with-native-aot'></a>
```csproj
<PropertyGroup>
  <OutputType>Exe</OutputType>
  <PublishAot>true</PublishAot>
</PropertyGroup>
```
<sup><a href='/samples/PackageConsumer/PackageConsumer.csproj#L13-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-publish-tests-with-native-aot' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The package sets `OutputType` to `Exe` too, but `dotnet publish` restores the project before the package's props are imported. Without `OutputType` in the project file, that restore has no runtime identifier, and the publish fails with NETSDK1047.

Then publish:

```sh
dotnet publish tests/Shop.Tests -c Release -o artifacts/tests
```

## Run

The published binary is the test application. It takes the same options as `dotnet run`:

```sh
artifacts/tests/Shop.Tests
artifacts/tests/Shop.Tests --list-tests
artifacts/tests/Shop.Tests --filter-uid "Shop.CartTests.Total_adds_the_line_prices()"
artifacts/tests/Shop.Tests --report-trx --results-directory artifacts/results
```

The exit code is 0 when every test passes and 2 when a test fails.

## Test an ASP.NET Core app

A test project that references `VerificationGlue.Tests.AspNetCore` and an app publishes the same way. The app is compiled into the test binary, so the app's code must work under Native AOT too. The publish reports a warning for each part of the app that does not, and `-warnaserror` turns it into an error.

The app must do three things.

First, set `PublishAot` in the app's project file. Without it the app is not self-contained, and the test project's publish fails with NETSDK1150. In a web project `PublishAot` also turns on the request delegate generator, which writes the code for each minimal API endpoint when the app compiles. With the generator off, `MapPost` and `MapGet` build their endpoints with reflection, and the publish fails with IL2026 and IL3050:

<!-- snippet: publish-app-with-native-aot -->
<a id='snippet-publish-app-with-native-aot'></a>
```csproj
<PropertyGroup>
  <PublishAot>true</PublishAot>
</PropertyGroup>
```
<sup><a href='/samples/AppTestsAot/Shop/AotShop.csproj#L14-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-publish-app-with-native-aot' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Second, read and write JSON with a source-generated `JsonSerializerContext`, and put it first in the resolver chain. The tests pass the context's type info to `PostAsJsonAsync` and `ReadFromJsonAsync` for the same reason:

<!-- snippet: app-json-context -->
<a id='snippet-app-json-context'></a>
```cs
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(CreateOrder))]
[JsonSerializable(typeof(Order))]
[JsonSerializable(typeof(Order[]))]
public sealed partial class ShopJson : JsonSerializerContext;
```
<sup><a href='/samples/AppTestsAot/Shop/Shop.cs#L53-L59' title='Snippet source file'>snippet source</a> | <a href='#snippet-app-json-context' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: app-for-native-aot -->
<a id='snippet-app-for-native-aot'></a>
```cs
var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ShopJson.Default));
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IOrderStore, OrderStore>();

var app = builder.Build();

app.MapPost("/orders", (CreateOrder request, IClock clock, IOrderStore store) => store.Add(request.Quantity, clock.Now));
app.MapGet("/orders", (IOrderStore store) => store.Orders);

app.Run();
```
<sup><a href='/samples/AppTestsAot/Shop/Program.cs#L3-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-app-for-native-aot' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Third, use only the ASP.NET Core features that Native AOT supports. MVC controllers and Razor Pages are not among them. Microsoft's page [ASP.NET Core support for Native AOT](https://learn.microsoft.com/aspnet/core/fundamentals/native-aot) lists them.

The tests need nothing more. `[WebAppEntry]` generates code that calls the app's entry point without reflection, and `[Mock]` parameters, the app's services and `[Kestrel]` work as they do on the JIT. This test project publishes with Native AOT, and its tests pass on TestServer and on Kestrel with a mocked `IClock` that the app uses:

<!-- snippet: app-tests-under-native-aot -->
<a id='snippet-app-tests-under-native-aot'></a>
```cs
[WebAppEntry("AotShop")]
public sealed partial class AotShopEntry;

[WebApp<AotShopEntry>]
public partial class OrderTests
{
    [VerifyTest]
    public async Task Post_stamps_the_order_with_the_clock(HttpClient client, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2), ShopJson.Default.CreateOrder);
        var order = await response.Content.ReadFromJsonAsync(ShopJson.Default.Order);

        response.IsSuccessStatusCode.Should().BeTrue();
        order!.Created.Should().Be(new DateTime(2026, 11, 17));
    }

    [VerifyTest]
    public async Task Post_saves_the_order_in_the_store(HttpClient client, IOrderStore store)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(3), ShopJson.Default.CreateOrder);

        var saved = store.Orders.Should().ContainSingle().Which;
        saved.Id.Should().Be(1);
        saved.Quantity.Should().Be(3);
    }

    [VerifyTest]
    public async Task Each_test_gets_its_own_app(HttpClient client)
    {
        var orders = await client.GetFromJsonAsync("/orders", ShopJson.Default.OrderArray);

        orders.Should().BeEmpty();
    }

    [VerifyTest]
    [Kestrel]
    public async Task Post_on_a_real_port_stamps_the_order_with_the_clock(HttpClient client, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 18));

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2), ShopJson.Default.CreateOrder);
        var order = await response.Content.ReadFromJsonAsync(ShopJson.Default.Order);

        client.BaseAddress!.Host.Should().Be("127.0.0.1");
        order!.Created.Should().Be(new DateTime(2026, 11, 18));
    }
}
```
<sup><a href='/samples/AppTestsAot/Tests/OrderTests.cs#L10-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-app-tests-under-native-aot' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## On .NET 8

A net8.0 test project publishes and runs the same way. On net8.0 the project gets the `netstandard2.0` build of Microsoft.Testing.Platform, and the publish reports IL3000 and IL2104 for that assembly. The warnings come from code in Microsoft.Testing.Platform that reads `Assembly.Location`, and the tests run. A project that treats warnings as errors can keep these two as warnings:

```sh
dotnet publish tests/Shop.Tests -c Release -o artifacts/tests -warnaserror -warnnotaserror:IL3000,IL2104
```

## What CI checks

`eng/pack-and-consume.sh` publishes `samples/PackageConsumer` with Native AOT and warnings as errors, against the packed packages. Its tests cover an awaited test, a `CancellationToken` and a `TestContext` parameter, attributes created for the test, a mock, the message of a fluent check and of a `VerifyScope`, the skip attributes, a `[RowSource]` that passes an argument to a method of another type, a generic method that two rows close with two types, and a closed class that runs the test of a generic class. The script runs the binary, lists the tests, runs one test, one row, both closed forms and the closed class's test by ID and checks the TRX report. CI adds the time of a full run to the job summary, next to the time of the same tests on the JIT.

The script also publishes `samples/AppTestsAot`, which tests an ASP.NET Core app with `VerificationGlue.Tests.AspNetCore`, for net10.0 and for net8.0. It runs the app tests on TestServer and Kestrel from each binary, and a `[Mock]` parameter in each of two tests sets the time the app writes on an order. On net8.0 it fails on any warning that does not come from Microsoft.Testing.Platform. CI adds the time of each app test run to the job summary, next to the time of the same tests on the JIT.

<!-- snippet: tests-under-native-aot -->
<a id='snippet-tests-under-native-aot'></a>
```cs
[Area("orders")]
public partial class AotTests
{
    [VerifyTest]
    public void Runs_a_test()
    {
        var lines = new[] { 3, 4 };
        lines.Sum().Should().Be(7);
    }

    [VerifyTest]
    public async Task Awaits_a_test(CancellationToken cancellationToken)
    {
        await Task.Delay(1, cancellationToken);
        cancellationToken.IsCancellationRequested.Should().BeFalse();
    }

    [VerifyTest]
    [Area("checkout")]
    public void Creates_attributes(TestContext context) =>
        context.Attributes.OfType<AreaAttribute>().Select(area => area.Name).Should().Equal(["orders", "checkout"]);

    [VerifyTest]
    public void Uses_a_mock()
    {
        var clock = Mock.Of<IClock>();
        clock.Now.Returns(new DateTime(2026, 11, 17));
        clock.Now.Day.Should().Be(17);
    }

    [VerifyTest]
    public void Reports_a_message()
    {
        var total = 40;
        var failure = Throws<VerifyException>(() =>
        {
            using (VerifyScope.Begin())
            {
                total.Should().Be(30);
            }
        });
        failure.Failures[0].Message.Should().StartWith("check     total.Should().Be(30)\nat        AotTests.cs:");
    }
}
```
<sup><a href='/samples/PackageConsumer/AotTests.cs#L22-L67' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-under-native-aot' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->
