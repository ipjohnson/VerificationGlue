using System.Text;
using OutboundApp;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpClientDefaults(defaults => defaults.ConfigureHttpClient(client => client.DefaultRequestHeaders.Add("X-Defaults", "on")));
builder.Services.AddHttpClient("named", client => client.BaseAddress = new Uri("https://named.test"));
builder.Services.AddHttpClient<TypedClient>(client => client.BaseAddress = new Uri("https://typed.test"));
builder.Services.AddHttpClient("own-primary").ConfigurePrimaryHttpMessageHandler(() => new FixedHandler("own primary handler"));
builder.Services.AddTransient<AppHeaderHandler>();
builder.Services.AddHttpClient("delegating").AddHttpMessageHandler<AppHeaderHandler>();
#if NET9_0_OR_GREATER
builder.Services.AddHttpClient("keyed").AddAsKeyed();
#endif
builder.Services.AddSingleton<WorkQueue>();
builder.Services.AddHostedService<QueueWorker>();

var app = builder.Build();

if (app.Configuration["Outbound:CallOnStart"] == "true")
{
    try
    {
        await app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("named").GetAsync("/start");
    }
    catch (InvalidOperationException)
    {
    }
}

app.MapGet("/named", (IHttpClientFactory clients) => Calls.Text(clients.CreateClient("named").GetAsync("/items/1")));
app.MapGet("/typed", (TypedClient typed) => Calls.Text(typed.Client.GetAsync("/items/2")));
app.MapGet("/default", (IHttpClientFactory clients) => Calls.Text(clients.CreateClient().GetAsync("https://default.test/items/3")));
app.MapGet("/own-primary", (IHttpClientFactory clients) => Calls.Text(clients.CreateClient("own-primary").GetAsync("https://own.test/items/4")));
app.MapGet("/delegating", (IHttpClientFactory clients) => Calls.Text(clients.CreateClient("delegating").GetAsync("https://delegating.test/items/5")));
#if NET9_0_OR_GREATER
app.MapGet("/keyed", ([FromKeyedServices("keyed")] HttpClient client) => Calls.Text(client.GetAsync("https://keyed.test/items/6")));
#endif
app.MapGet("/new-client", async () =>
{
    using var client = new HttpClient(new FixedHandler("new HttpClient"));
    return await Calls.Text(client.GetAsync("https://new.test/items/7"));
});
app.MapGet("/send", (string url, IHttpClientFactory clients) => Calls.Text(clients.CreateClient("named").GetAsync(url)));
app.MapGet("/caught", async (IHttpClientFactory clients) =>
{
    try
    {
        await clients.CreateClient("named").GetAsync("/missing");
        return "reached";
    }
    catch (InvalidOperationException)
    {
        return "fallback";
    }
});
app.MapPost("/queue", (WorkQueue queue) => queue.Items.Writer.TryWrite(0) ? "queued" : "full");
app.MapGet("/queued", (WorkQueue queue) => queue.Last ?? "");
app.MapPost("/forward", async (HttpRequest request, IHttpClientFactory clients) =>
{
    var body = await new StreamReader(request.Body).ReadToEndAsync();
    return await Calls.Text(clients.CreateClient("named").PostAsync("/orders?source=app&kind=forward", new StringContent(body, Encoding.UTF8, "application/json")));
});

app.Run();

namespace OutboundApp
{
    public sealed class TypedClient(HttpClient client)
    {
        public HttpClient Client => client;
    }

    internal static class Calls
    {
        /// <summary>The status code and the body of the response, such as <c>200 text</c>.</summary>
        public static async Task<string> Text(Task<HttpResponseMessage> call)
        {
            using var response = await call;
            return $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
        }
    }

    /// <summary>Answers every request with its text, so a test can tell that the app's own handler answered.</summary>
    internal sealed class FixedHandler(string text) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(text) });
    }

    /// <summary>Work that a request hands to <see cref="QueueWorker"/>, and the result of the last item.</summary>
    public sealed class WorkQueue
    {
        public System.Threading.Channels.Channel<int> Items { get; } = System.Threading.Channels.Channel.CreateUnbounded<int>();

        public volatile string? Last;
    }

    /// <summary>Sends a call for each queued item outside the request that queued it.</summary>
    internal sealed class QueueWorker(WorkQueue queue, IHttpClientFactory clients) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var _ in queue.Items.Reader.ReadAllAsync(stoppingToken))
            {
                queue.Last = await Calls.Text(clients.CreateClient("own-primary").GetAsync("https://own.test/queued", stoppingToken));
            }
        }
    }

    /// <summary>A delegating handler of the app, which adds the header <c>X-App: delegating</c>.</summary>
    internal sealed class AppHeaderHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Headers.Add("X-App", "delegating");
            return base.SendAsync(request, cancellationToken);
        }
    }
}
