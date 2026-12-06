using System.Globalization;

namespace ShopApi;

/// <summary>An HTML page that lists the orders and places one from a form. samples/TestsPlaywright opens it in a browser.</summary>
public static class OrdersPage
{
    public static void MapOrdersPage(this WebApplication app)
    {
        app.MapGet("/orders/page", (IOrderStore store) => Results.Content(Html(store.Orders), "text/html"));
        app.MapPost("/orders/page", async (HttpRequest request, IClock clock, IOrderStore store) =>
        {
            var form = await request.ReadFormAsync();
            store.Add(int.Parse(form["quantity"].ToString(), CultureInfo.InvariantCulture), clock.Now);
            return Results.Redirect("/orders/page");
        });
    }

    private static string Html(IReadOnlyList<Order> orders)
    {
        var items = string.Concat(orders.Select(order =>
            $"<li>Order {order.Id}: {order.Quantity} on {order.Created.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}</li>"));
        return $"""
            <!DOCTYPE html>
            <html>
            <head><title>Orders</title></head>
            <body>
            <h1>Orders</h1>
            <ul>{items}</ul>
            <form method="post">
            <label>Quantity <input name="quantity" type="number"></label>
            <button type="submit">Order</button>
            </form>
            </body>
            </html>
            """;
    }
}
