using System.Net.Http.Json;
using AotShop;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace AppTestsAot;

#region app-tests-under-native-aot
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
#endregion
