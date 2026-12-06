using System.Net.Http.Json;
using Microsoft.Playwright;
using ShopApi;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;
using VerificationGlue.Tests.Playwright;
using static Microsoft.Playwright.Assertions;
using IClock = ShopApi.IClock;

#region browser-assembly
[assembly: Browser]
#endregion

namespace TestsPlaywright;

[WebAppEntry<OrderStore>]
public sealed partial class ShopApiEntry;

#region browser-test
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
#endregion
