using System.Net;
using System.Net.Http.Json;
using ShopApi;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace MigrateFromWebApplicationFactory.After;

#region migrate-from-waf-first-test-after
[WebApp<ShopApiEntry>]
public partial class OrderTests
{
    [VerifyTest]
    public async Task Post_saves_the_order(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        response.IsSuccessStatusCode.Should().BeTrue();
        order!.Quantity.Should().Be(2);
    }
}
#endregion

[WebApp<ShopApiEntry>]
public partial class ClockTests
{
    #region migrate-from-waf-replace-service-after
    [VerifyTest]
    public async Task Post_stamps_the_order_with_the_clock(HttpClient client, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        order!.Created.Should().Be(new DateTime(2026, 11, 17));
    }
    #endregion
}

#region migrate-from-waf-keep-fake-after
[WebApp<ShopApiEntry>]
[FixedClock(2026, 11, 17)]
public partial class FixedClockTests
{
    [VerifyTest]
    public async Task Post_stamps_the_order_with_the_fake(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        order!.Created.Should().Be(new DateTime(2026, 11, 17));
    }
}
#endregion

#region migrate-from-waf-services-after
[WebApp<ShopApiEntry>]
public partial class StoreTests
{
    [VerifyTest]
    public async Task Post_saves_the_order_in_the_store(HttpClient client, IOrderStore store)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(3));

        var order = store.Orders.Should().ContainSingle().Which;
        order.Id.Should().Be(1);
        order.Quantity.Should().Be(3);
    }
}
#endregion

#region migrate-from-waf-shared-after
[WebApp<ShopApiEntry>(Scope = ContainerScope.Class)]
public partial class ReportTests
{
    [VerifyTest]
    public async Task Each_test_sees_the_orders_of_the_others(HttpClient client)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(1));

        var orders = await client.GetFromJsonAsync<Order[]>("/orders");

        orders!.Any(order => order.Quantity == 1).Should().BeTrue();
    }
}
#endregion

[WebApp<ShopApiEntry>]
public partial class MaxQuantityTests
{
    #region migrate-from-waf-setting-after
    [VerifyTest]
    [AppSetting("Orders:MaxQuantity", "5")]
    public async Task Post_rejects_more_than_the_maximum(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(6));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    #endregion
}
