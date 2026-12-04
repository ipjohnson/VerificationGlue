using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using OrdersApi;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;
using static VerificationGlue.VerifySyntax;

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

        Verify(await database.CountOrdersAsync() == 1);
    }

    [VerifyTest]
    public void The_app_reads_the_connection_string_of_the_leased_database(IConfiguration configuration, OrdersDatabase database)
    {
        Verify(configuration.GetConnectionString("Orders") == database.ConnectionString);
    }

    [VerifyTest]
    public async Task Get_lists_only_the_orders_of_this_test(HttpClient client)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(1));
        await client.PostAsJsonAsync("/orders", new CreateOrder(5));

        var orders = await client.GetFromJsonAsync<Order[]>("/orders");

        Verify(orders is [{ Quantity: 1 }, { Quantity: 5 }]);
    }
}
#endregion

public partial class OrderTests
{
    [VerifyTest]
    public async Task A_leased_database_has_no_orders_from_an_earlier_test(HttpClient client)
    {
        var orders = await client.GetFromJsonAsync<Order[]>("/orders");

        Verify(orders is []);
    }

    [VerifyTest]
    public async Task The_first_order_of_each_lease_gets_id_1(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(3));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        Verify(order is { Id: 1, Quantity: 3 });
    }

    [VerifyTest]
    public async Task Three_posts_save_three_orders(HttpClient client, OrdersDatabase database)
    {
        for (var quantity = 1; quantity <= 3; quantity++)
        {
            await client.PostAsJsonAsync("/orders", new CreateOrder(quantity));
        }

        Verify(await database.CountOrdersAsync() == 3);
    }
}
