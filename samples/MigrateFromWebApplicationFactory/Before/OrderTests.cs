using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ShopApi;
using Xunit;

namespace MigrateFromWebApplicationFactory.Before;

#region migrate-from-waf-first-test-before
public class OrderTests(WebApplicationFactory<OrderStore> factory) : IClassFixture<WebApplicationFactory<OrderStore>>
{
    [Fact]
    public async Task Post_saves_the_order()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2), TestContext.Current.CancellationToken);
        var order = await response.Content.ReadFromJsonAsync<Order>(TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(2, order!.Quantity);
    }
}
#endregion

public class ClockTests(WebApplicationFactory<OrderStore> factory) : IClassFixture<WebApplicationFactory<OrderStore>>
{
    [Fact]
    public async Task Post_stamps_the_order_with_the_clock()
    {
        #region migrate-from-waf-replace-service-before
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IClock>(new FixedClock(new DateTime(2026, 11, 17)))));
        var client = app.CreateClient();

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2), TestContext.Current.CancellationToken);
        var order = await response.Content.ReadFromJsonAsync<Order>(TestContext.Current.CancellationToken);

        Assert.Equal(new DateTime(2026, 11, 17), order!.Created);
        #endregion
    }
}

public class StoreTests(WebApplicationFactory<OrderStore> factory) : IClassFixture<WebApplicationFactory<OrderStore>>
{
    [Fact]
    public async Task Post_saves_the_order_in_the_store()
    {
        #region migrate-from-waf-services-before
        var client = factory.CreateClient();
        var store = factory.Services.GetRequiredService<IOrderStore>();

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(3), TestContext.Current.CancellationToken);
        var order = await response.Content.ReadFromJsonAsync<Order>(TestContext.Current.CancellationToken);

        Assert.Contains(order!, store.Orders);
        #endregion
    }
}

#region migrate-from-waf-shared-before
public class ReportTests(WebApplicationFactory<OrderStore> factory) : IClassFixture<WebApplicationFactory<OrderStore>>
{
    [Fact]
    public async Task Each_test_sees_the_orders_of_the_others()
    {
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/orders", new CreateOrder(1), TestContext.Current.CancellationToken);

        var orders = await client.GetFromJsonAsync<Order[]>("/orders", TestContext.Current.CancellationToken);

        Assert.Contains(orders!, order => order.Quantity == 1);
    }
}
#endregion

public class MaxQuantityTests(WebApplicationFactory<OrderStore> factory) : IClassFixture<WebApplicationFactory<OrderStore>>
{
    #region migrate-from-waf-setting-before
    [Fact]
    public async Task Post_rejects_more_than_the_maximum()
    {
        using var app = factory.WithWebHostBuilder(builder => builder.UseSetting("Orders:MaxQuantity", "5"));
        var client = app.CreateClient();

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(6), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
    #endregion
}
