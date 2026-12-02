using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ShopApi;

public sealed record Quote(int Id, int Price, DateTimeOffset Expires);

public sealed record AcceptQuote(int QuoteId);

public sealed class QuoteStore
{
    private readonly List<Quote> _quotes = [];

    public Quote Add(int price, DateTimeOffset expires)
    {
        lock (_quotes)
        {
            var quote = new Quote(_quotes.Count + 1, price, expires);
            _quotes.Add(quote);
            return quote;
        }
    }

    public Quote? Find(int id)
    {
        lock (_quotes)
        {
            return _quotes.Find(quote => quote.Id == id);
        }
    }
}

public static class Quotes
{
    #region shop-api-quotes
    public static IServiceCollection AddQuotes(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<QuoteStore>();
        return services;
    }

    public static void MapQuotes(this WebApplication app)
    {
        app.MapPost("/quotes", (QuoteStore quotes, TimeProvider time) =>
            quotes.Add(price: 40, expires: time.GetUtcNow().AddMinutes(30)));

        app.MapPost("/orders/from-quote", (AcceptQuote request, QuoteStore quotes, TimeProvider time) =>
            quotes.Find(request.QuoteId) is not { } quote ? Results.NotFound()
            : time.GetUtcNow() > quote.Expires ? Results.StatusCode(StatusCodes.Status410Gone)
            : Results.Ok(quote));
    }
    #endregion
}
