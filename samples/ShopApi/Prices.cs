namespace ShopApi;

public sealed record Price(string Currency, decimal Amount);

public static class Prices
{
    #region shop-api-prices
    public static IServiceCollection AddPrices(this IServiceCollection services)
    {
        services.AddHttpClient("rates", (provider, client) =>
            client.BaseAddress = new Uri(provider.GetRequiredService<IConfiguration>()["Rates:Address"]!));
        return services;
    }

    public static void MapPrices(this WebApplication app) =>
        app.MapGet("/prices/{currency}", async (string currency, IHttpClientFactory clients) =>
        {
            var rate = await clients.CreateClient("rates").GetFromJsonAsync<decimal>($"/rates/{currency}");
            return new Price(currency, 40 * rate);
        });
    #endregion
}
