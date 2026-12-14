namespace TestsAllocations;

/// <summary>Reads and writes order lines such as <c>SKU-1 x4</c>.</summary>
public static class OrderLine
{
    public static int Quantity(string line) => int.Parse(line.AsSpan(line.LastIndexOf('x') + 1));

    public static string Label(string sku, int quantity) => $"{sku} x{quantity}";
}

/// <summary>Keeps the label of each SKU after the first call for it.</summary>
public sealed class LabelCache
{
    private readonly Dictionary<string, string> _labels = [];

    public string For(string sku)
    {
        if (!_labels.TryGetValue(sku, out var label))
        {
            label = string.Concat("Item ", sku);
            _labels.Add(sku, label);
        }

        return label;
    }
}

/// <summary>Collects quantities in blocks of 1,000 and starts a new block when one is full.</summary>
public sealed class QuantityBatch
{
    public const int BlockSize = 1000;

    private int[] _block = new int[BlockSize];
    private int _count;

    public void Add(int quantity)
    {
        if (_count == _block.Length)
        {
            _block = new int[BlockSize];
            _count = 0;
        }

        _block[_count++] = quantity;
    }
}

/// <summary>Prices from memory, or from a slow source that a timer stands in for.</summary>
public sealed class PriceList
{
    private readonly Dictionary<string, decimal> _cached = new() { ["SKU-1"] = 9.50m };

    public ValueTask<decimal> PriceAsync(string sku) =>
        _cached.TryGetValue(sku, out var price) ? new(price) : new(LoadAsync());

    private static async Task<decimal> LoadAsync()
    {
        await Task.Delay(1);
        return 12.00m;
    }
}
