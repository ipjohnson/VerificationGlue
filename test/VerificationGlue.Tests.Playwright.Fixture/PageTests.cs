using Microsoft.Playwright;
using IClock = Apps.IClock;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;
using VerificationGlue.Tests.Playwright;
using static Microsoft.Playwright.Assertions;

[assembly: Browser]

namespace Fixture;

[WebAppEntry("PageApp")]
public sealed partial class PageAppEntry;

[WebApp<PageAppEntry>]
[Kestrel]
public partial class PageTests
{
    [VerifyTest]
    public async Task Opens_the_app_at_the_base_address_of_its_client(IPage page, HttpClient client)
    {
        var response = await page.GotoAsync("/");

        response!.Ok.Should().BeTrue();
        new Uri(page.Url).Should().Be(new Uri(client.BaseAddress!, "/"));
        await Expect(page.Locator("h1")).ToHaveTextAsync("Page app");
    }

    [VerifyTest]
    public async Task A_mock_reaches_the_app_that_the_page_opens(IPage page, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 12, 6));

        await page.GotoAsync("/");

        await Expect(page.Locator("#today")).ToHaveTextAsync("2026-12-06");
    }

    [VerifyTest]
    public void Takes_the_context_of_its_page_and_the_browser_of_the_process(IPage page, IBrowserContext context, IBrowser browser)
    {
        page.Context.Should().BeSameAs(context);
        context.Browser.Should().BeSameAs(browser);
    }

    [VerifyTest]
    public async Task Fails_a_check_after_it_opens_the_page(IPage page)
    {
        await page.GotoAsync("/");

        (await page.Locator("h1").TextContentAsync()).Should().Be("Another title");
    }

    [VerifyTest]
    public async Task Throws_after_it_opens_the_page(IPage page)
    {
        await page.GotoAsync("/");

        throw new InvalidOperationException("The test failed on purpose.");
    }

    [VerifyTest]
    public async Task Takes_no_browser_parameter(HttpClient client)
    {
        var response = await client.GetAsync("/");

        response.IsSuccessStatusCode.Should().BeTrue();
    }
}

/// <summary>A second class whose tests use the same browser as the tests of <see cref="PageTests"/>.</summary>
[WebApp<PageAppEntry>]
[Kestrel]
public partial class OtherPageTests
{
    [VerifyTest]
    public async Task Opens_the_app_from_another_class(IPage page)
    {
        await page.GotoAsync("/");

        await Expect(page.Locator("h1")).ToHaveTextAsync("Page app");
    }

    [VerifyTest]
    public async Task Opens_the_app_again_from_another_class(IPage page)
    {
        await page.GotoAsync("/");

        await Expect(page).ToHaveTitleAsync("Page app");
    }
}

[WebApp<PageAppEntry>]
public partial class TestServerPageTests
{
    [VerifyTest]
    public void Fails_because_its_app_runs_on_TestServer(IPage page)
    {
    }
}
