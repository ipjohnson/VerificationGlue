using FixtureShop;

BuildWindow.Enter();
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IOrderStore, OrderStore>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<QuoteStore>();
builder.Services.AddScoped<Basket>();
builder.Services.AddControllers();

BuildWindow.Exit();
var app = builder.Build();

app.MapPost("/orders", (CreateOrder request, IClock clock, IOrderStore store, ILoggerFactory logs) =>
{
    var order = store.Add(request.Quantity, clock.Now);
    logs.CreateLogger("FixtureShop.Orders").LogInformation("Saved order {Id} of {Quantity}", order.Id, order.Quantity);
    return order;
});
app.MapGet("/orders", (IOrderStore store) => store.Orders);
app.MapPost("/quotes", (QuoteStore quotes, TimeProvider time) => quotes.Add(time.GetUtcNow().AddMinutes(30)));
app.MapPost("/quotes/{id:int}/accept", (int id, QuoteStore quotes, TimeProvider time) =>
    quotes.Find(id) is not { } quote ? Results.NotFound()
    : time.GetUtcNow() > quote.Expires ? Results.StatusCode(StatusCodes.Status410Gone)
    : Results.Ok(quote));
app.MapGet("/fail", string () => throw new InvalidOperationException("The app failed the request."));
app.MapControllers();

app.Run();
app.Logger.LogInformation("The entry point of FixtureShop is returning");
return 0;
