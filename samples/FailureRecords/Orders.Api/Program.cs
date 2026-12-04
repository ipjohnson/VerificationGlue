using Orders.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<OrderBook>();

var app = builder.Build();

app.MapPost("/orders", (NewOrder request, OrderBook book) =>
{
    var order = book.Add(request.Prices);

    // The defect the sample's failing app test finds: the location names /order and not /orders.
    return Results.Created($"/order/{order.Id}", order);
});
app.MapGet("/orders/{id:int}", (int id, OrderBook book) => book.Find(id) is { } order ? Results.Ok(order) : Results.NotFound());

app.Run();
