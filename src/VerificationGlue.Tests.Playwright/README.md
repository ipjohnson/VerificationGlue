![VerificationGlue](https://raw.githubusercontent.com/ipjohnson/VerificationGlue/main/assets/logo/lockup-card.png)

# VerificationGlue.Tests.Playwright

Gives a `VerificationGlue.Tests.AspNetCore` test of an app on Kestrel a [Playwright](https://playwright.dev/dotnet/) page. The page's base address is the test's app. One browser starts for the test run, and each test gets a browser context of its own. A test that fails keeps a trace and a screenshot of the page on its result. A test that passes keeps nothing.

<!-- snippet: browser-assembly -->
<a id='snippet-browser-assembly'></a>
```cs
[assembly: Browser]
```
<sup><a href='/samples/TestsPlaywright/OrderPageTests.cs#L11-L13' title='Snippet source file'>snippet source</a> | <a href='#snippet-browser-assembly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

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

The test project references this package, `VerificationGlue.Tests` and `VerificationGlue.Tests.AspNetCore` at one version. The first run on a machine installs Chromium with `playwright install`. Playwright does not support Native AOT, so these tests run on the JIT.

## Docs

- [Test an app in a browser](../../docs/guide/test-an-app-in-a-browser.md)
- [Test an app on a real port](../../docs/guide/test-an-app-on-a-real-port.md)
