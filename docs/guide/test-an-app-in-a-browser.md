# Test an app in a browser

At the end of this page a test opens your app in Chromium with Playwright, fills in a form and checks an element of the page. One browser starts for the test run, and each test gets a page of its own whose base address is its app. A test that fails keeps a trace and a screenshot on its result. A test that passes keeps nothing.

The examples test the ShopApi app from [Getting started with VerificationGlue.Tests.AspNetCore](getting-started-aspnetcore.md). Its `/orders/page` endpoint serves an HTML page that lists the orders and places one from a form.

## Add the package

Reference `VerificationGlue.Tests.Playwright` from a `VerificationGlue.Tests.AspNetCore` test project, at the same version as the other VerificationGlue packages:

```sh
dotnet add package VerificationGlue.Tests.Playwright
```

The package depends on [Microsoft.Playwright](https://playwright.dev/dotnet/). Playwright does not support Native AOT, so a browser test runs on the JIT.

## Turn on the browser

`[Browser]` on the assembly gives each test a browser page when the test asks for one:

<!-- snippet: browser-assembly -->
<a id='snippet-browser-assembly'></a>
```cs
[assembly: Browser]
```
<sup><a href='/samples/TestsPlaywright/OrderPageTests.cs#L11-L13' title='Snippet source file'>snippet source</a> | <a href='#snippet-browser-assembly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

It can also go on a class or a method, and the narrowest one applies. `[Browser("firefox")]` and `[Browser("webkit")]` run the other browsers of Playwright. `Headless = false` shows the browser's window.

## Write a test

A test takes an `IPage` parameter. The app must run on a real port, so the class has `[Kestrel]`, as [Test an app on a real port](test-an-app-on-a-real-port.md) shows:

<!-- snippet: browser-test -->
<a id='snippet-browser-test'></a>
```cs
[WebApp<ShopApiEntry>]
[Kestrel]
public partial class OrderPageTests
{
    [VerifyTest]
    public async Task The_page_lists_an_order_placed_in_its_form(IPage page, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 12, 6));

        await page.GotoAsync("/orders/page");
        await page.GetByLabel("Quantity").FillAsync("3");
        await page.GetByRole(AriaRole.Button, new() { Name = "Order" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Listitem)).ToHaveTextAsync("Order 1: 3 on 2026-12-06");
    }

    [VerifyTest]
    public async Task The_page_lists_an_order_that_the_client_placed(IPage page, HttpClient client)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(2));

        await page.GotoAsync("/orders/page");

        await Expect(page.GetByRole(AriaRole.Listitem)).ToContainTextAsync("Order 1: 2 on ");
    }
}
```
<sup><a href='/samples/TestsPlaywright/OrderPageTests.cs#L20-L47' title='Snippet source file'>snippet source</a> | <a href='#snippet-browser-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The page's base address is the address of the test's app, so `GotoAsync("/orders/page")` opens the page of that app. It is the `BaseAddress` of the test's `HttpClient`.
- The `[Mock] IClock` reaches the app that the page opens, as it does for an `HttpClient`. The order shows the date of the mock.
- The page and the `HttpClient` call the same app, so the second test places an order with the client and finds it on the page.
- `Expect` comes from `Microsoft.Playwright.Assertions`. It waits until the element has the text or a time limit passes.

A test also takes the page's `IBrowserContext` and the `IBrowser`. Each is the one of the test's page.

`ShopApi` and Playwright both have an `IClock` type, so the sample file names the app's with `using IClock = ShopApi.IClock;`.

## What a failed test keeps

Each test's browser context records a [Playwright trace](https://playwright.dev/dotnet/docs/trace-viewer) while the test runs. When the test fails, the trace and a screenshot of the page are attached to its result as `trace.zip` and `screenshot.png`. They are copied to `files/<test ID>/` under the results directory, as `TestContext.AddFile` does, and the TRX report lists them as result files. When the test passes, the trace is dropped and no file is written.

The trace is kept when the test's body throws and when a fluent check such as `Should().Be` fails without throwing. `test/VerificationGlue.Tests.Playwright.Specs/BrowserSpecs.cs` runs both cases and a passing test.

Open a trace with the Playwright CLI that the build copies to the test project's output folder:

```sh
pwsh bin/Release/net10.0/playwright.ps1 show-trace TestResults/files/<test ID>/trace.zip
```

[trace.playwright.dev](https://trace.playwright.dev) also opens it, in the browser and without sending the file anywhere.

## The browser's lifetime

One browser starts for the test process, when the first test that takes an `IPage`, an `IBrowserContext` or an `IBrowser` starts. The output of that test says so, with a line such as `Started chromium 159.0.8154.6 for the test process.` The browser closes after the last test. A test that takes none of these parameters opens nothing, so `[Browser]` on the assembly costs nothing for the other tests.

Each test gets its own browser context, which has its own cookies and storage. Tests that run at once each have their own page, so they do not see each other's state.

## Install the browser

The first run on a machine finds no browser. The first test then runs `playwright install chromium` and writes `Installing chromium with playwright install, because it is not installed.` to its output. The download goes to the Playwright cache of the user, such as `~/.cache/ms-playwright` on Linux, and later runs find it there. Test processes that start at once, such as the projects of one `dotnet test` run, wait while one of them installs the browser.

On Linux the browser also needs system packages. Install them once, after the build, in a CI job:

```sh
pwsh bin/Release/net10.0/playwright.ps1 install --with-deps chromium
```

## An app on TestServer

A browser cannot reach an app on TestServer, which opens no socket. A test that takes an `IPage` without `[Kestrel]` fails with this message:

```text
<test> takes a Playwright page, but its app runs on TestServer, which a browser cannot reach. Put [Kestrel] on the test, its class or its assembly.
```

## Next

- [Test an app on a real port](test-an-app-on-a-real-port.md)
- [Getting started with VerificationGlue.Tests.AspNetCore](getting-started-aspnetcore.md)
- [Extending VerificationGlue.Tests](extending.md), for the middleware and scope listener that `[Browser]` is built on
