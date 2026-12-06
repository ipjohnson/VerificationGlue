namespace ShopApi;

public sealed record Price(string Currency, decimal Amount);

#region shop-api-rates-client
public sealed class RatesClient(HttpClient client)
{
    public async Task<decimal> RateAsync(string currency) =>
        await client.GetFromJsonAsync<decimal>($"/rates/{currency}");
}
#endregion

public static class Prices
{
    #region shop-api-prices
    public static IServiceCollection AddPrices(this IServiceCollection services)
    {
        services.AddHttpClient<RatesClient>((provider, client) =>
            client.BaseAddress = new Uri(provider.GetRequiredService<IConfiguration>()["Rates:Address"]!));
        return services;
    }

    public static void MapPrices(this WebApplication app) =>
        app.MapGet("/prices/{currency}", async (string currency, RatesClient rates) =>
            new Price(currency, 40 * await rates.RateAsync(currency)));
    #endregion
}
