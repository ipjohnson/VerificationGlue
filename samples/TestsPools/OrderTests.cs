using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using OrdersApi;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace TestsPools;

#region order-tests-lease
[WebApp<OrdersApiEntry>]
[Lease<OrdersDatabase>]
public partial class OrderTests
{
    [VerifyTest]
    public async Task Post_saves_the_order_in_the_leased_database(HttpClient client, OrdersDatabase database)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(2));

        (await database.CountOrdersAsync()).Should().Be(1);
    }

    [VerifyTest]
    public void The_app_reads_the_connection_string_of_the_leased_database(IConfiguration configuration, OrdersDatabase database)
    {
        configuration.GetConnectionString("Orders").Should().Be(database.ConnectionString);
    }

    [VerifyTest]
    public async Task Get_lists_only_the_orders_of_this_test(HttpClient client)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(1));
        await client.PostAsJsonAsync("/orders", new CreateOrder(5));

        var orders = await client.GetFromJsonAsync<Order[]>("/orders");

        orders!.Select(order => order.Quantity).Should().Equal([1, 5]);
    }
}
#endregion

public partial class OrderTests
{
    [VerifyTest]
    public async Task A_leased_database_has_no_orders_from_an_earlier_test(HttpClient client)
    {
        var orders = await client.GetFromJsonAsync<Order[]>("/orders");

        orders.Should().BeEmpty();
    }

    [VerifyTest]
    public async Task The_first_order_of_each_lease_gets_id_1(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(3));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        order.Should().Be(new Order(1, 3));
    }

    [VerifyTest]
    public async Task Three_posts_save_three_orders(HttpClient client, OrdersDatabase database)
    {
        for (var quantity = 1; quantity <= 3; quantity++)
        {
            await client.PostAsJsonAsync("/orders", new CreateOrder(quantity));
        }

        (await database.CountOrdersAsync()).Should().Be(3);
    }
}
