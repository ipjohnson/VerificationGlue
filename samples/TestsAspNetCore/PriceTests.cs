using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ShopApi;
using TestsAspNetCore;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;
using static VerificationGlue.VerifySyntax;

#region rates-server-assembly
[assembly: Fixture<RatesServer>]
#endregion

namespace TestsAspNetCore;

#region rates-server-fixture
public sealed class RatesServer : ITestFixture<RatesServer>
{
    private readonly WebApplication _server;

    private RatesServer(WebApplication server, string address)
    {
        _server = server;
        Address = address;
    }

    public string Address { get; }

    public static async ValueTask<RatesServer> StartAsync(TestFixtureContext context)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var server = builder.Build();
        server.MapGet("/rates/{currency}", (string currency) => currency == "EUR" ? 0.5m : 1m);
        await server.StartAsync(context.CancellationToken);

        context.Output.WriteLine($"The rates server listens on {server.Urls.First()}");
        return new RatesServer(server, server.Urls.First());
    }

    public void Configure(TestScope scope) => scope.AddSetting("Rates:Address", Address);

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}
#endregion

#region price-tests
[WebApp<ShopApiEntry>]
public partial class PriceTests
{
    [VerifyTest]
    public async Task Prices_in_euros_with_the_rate_of_the_rates_server(HttpClient client)
    {
        var price = await client.GetFromJsonAsync<Price>("/prices/EUR");

        Verify(price!.Amount == 20m);
    }

    [VerifyTest]
    public async Task Prices_in_dollars_with_the_rate_of_the_rates_server(HttpClient client)
    {
        var price = await client.GetFromJsonAsync<Price>("/prices/USD");

        Verify(price!.Amount == 40m);
    }

    [VerifyTest]
    public void Each_app_reads_the_address_of_the_one_rates_server(IConfiguration configuration, RatesServer rates)
    {
        Verify(configuration["Rates:Address"] == rates.Address);
    }
}
#endregion
