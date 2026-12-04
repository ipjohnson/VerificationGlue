namespace MocksGuide;

public enum Mode
{
    Basic,
    Scientific,
}

public interface ICalculator
{
    int Add(int a, int b);

    int Divide(int a, int b);

    bool TryParse(string text, out int value);

    void Reset();

    Mode Mode { get; set; }

    TimeSpan Since(IClock clock);

    Task<int> ComputeAsync(int value);

    ValueTask<string> NameAsync();

    Task SaveAsync();

    IHistory History { get; }
}

public interface IHistory
{
    int Last { get; }

    IEntry Find(int index);
}

public interface IEntry
{
    string Text { get; }

    IEntry Next { get; }
}

public interface ITokenizer
{
    int Count(ReadOnlySpan<char> text);

    bool TryWrite(Span<char> destination, out int written);
}

public interface IClock
{
    DateTime Now { get; }
}

public sealed record Order(int Id);

public interface IOrders
{
    void Save(Order order);

    Order? Find(int id);
}

public interface INotifier
{
    void Notify(int orderId);
}

public sealed class OrderService(IOrders orders, INotifier notifier)
{
    public void Place(Order order)
    {
        orders.Save(order);
        notifier.Notify(order.Id);
    }
}
