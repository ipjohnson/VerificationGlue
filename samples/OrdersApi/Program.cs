using OrdersApi;

#region orders-api-program
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<OrderStore>();

var app = builder.Build();
await app.Services.GetRequiredService<OrderStore>().CreateSchemaAsync();

app.MapPost("/orders", (CreateOrder request, OrderStore store) => store.AddAsync(request.Quantity));
app.MapGet("/orders", (OrderStore store) => store.ListAsync());

app.Run();
#endregion
