namespace Orders.Api;

public sealed record NewOrder(int[] Prices);

public sealed record PlacedOrder(int Id, int Total);

public sealed class OrderBook
{
    private readonly List<PlacedOrder> _orders = [];

    public PlacedOrder Add(int[] prices)
    {
        lock (_orders)
        {
            var order = new PlacedOrder(_orders.Count + 1, prices.Sum());
            _orders.Add(order);
            return order;
        }
    }

    public PlacedOrder? Find(int id)
    {
        lock (_orders)
        {
            return _orders.Find(order => order.Id == id);
        }
    }
}
