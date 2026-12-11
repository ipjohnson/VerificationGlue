using RequestRulesApi;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<OrderBook>();
builder.Services.AddControllers();

var app = builder.Build();
app.MapControllers();

app.Run();
