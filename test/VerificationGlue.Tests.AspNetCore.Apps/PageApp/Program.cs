using System.Globalization;
using Apps;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IClock, SystemClock>();

var app = builder.Build();
app.MapGet("/", (IClock clock) => Results.Content(
    $"""
    <!DOCTYPE html>
    <html>
    <head><title>Page app</title></head>
    <body>
    <h1>Page app</h1>
    <p id="today">{clock.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}</p>
    </body>
    </html>
    """,
    "text/html"));

app.Run();
