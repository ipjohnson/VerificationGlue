using AotShop;

#region app-for-native-aot
var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ShopJson.Default));
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IOrderStore, OrderStore>();

var app = builder.Build();

app.MapPost("/orders", (CreateOrder request, IClock clock, IOrderStore store) => store.Add(request.Quantity, clock.Now));
app.MapGet("/orders", (IOrderStore store) => store.Orders);

app.Run();
#endregion
