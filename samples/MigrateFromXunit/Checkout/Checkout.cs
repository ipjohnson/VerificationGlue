namespace Checkout;

public static class Pricing
{
    public static int Total(int quantity, int price) => quantity * price;

    public static int Discounted(int total, string code) => code switch
    {
        "SAVE10" => total * 90 / 100,
        "HALF" => total / 2,
        _ => total,
    };
}

public sealed class Receipts
{
    public async Task<string> PrintAsync(int total, CancellationToken cancellationToken)
    {
        await Task.Delay(1, cancellationToken);
        return $"Total: {total}";
    }
}

/// <summary>Prices that are loaded asynchronously and released when the caller is done with them.</summary>
public sealed class PriceList : IAsyncDisposable
{
    private readonly Dictionary<string, int> _prices;

    private PriceList(Dictionary<string, int> prices) => _prices = prices;

    public int this[string item] => _prices[item];

    public static async Task<PriceList> LoadAsync()
    {
        await Task.Delay(1);
        return new PriceList(new Dictionary<string, int> { ["pen"] = 2, ["ink"] = 5 });
    }

    public ValueTask DisposeAsync()
    {
        _prices.Clear();
        return default;
    }
}

/// <summary>Stock that every test in the process shares, so two tests that change it must not overlap.</summary>
public static class Stock
{
    private static int s_count;

    public static void Reset(int count) => s_count = count;

    public static async Task<int> TakeAsync(int count)
    {
        var before = s_count;
        await Task.Delay(10);
        s_count = before - count;
        return s_count;
    }
}

/// <summary>The payment sandbox that the <c>PAYMENTS_SANDBOX_URL</c> environment variable names.</summary>
public static class Sandbox
{
    public static string? Url => Environment.GetEnvironmentVariable("PAYMENTS_SANDBOX_URL");
}

/// <summary>The tax rate of the whole process. A test that changes it changes it for every test that runs beside it.</summary>
public static class TaxRate
{
    public static int Percent { get; set; }

    public static int WithTax(int total) => total + (total * Percent / 100);
}
