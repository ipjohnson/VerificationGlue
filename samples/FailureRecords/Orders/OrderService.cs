namespace Orders;

public interface IClock
{
    DateTimeOffset Now { get; }
}

public sealed class Cart
{
    public List<int> Prices { get; } = [];
}

public sealed class Order(int id, decimal total, DateTimeOffset placed)
{
    public int Id { get; } = id;

    public decimal Total { get; set; } = total;

    public decimal Discount { get; set; }

    public DateTimeOffset Placed { get; } = placed;
}

public sealed class OrderService(IClock clock)
{
    private int _next;

    public Order Create(Cart cart)
    {
        if (cart.Prices.Count == 0)
        {
            throw new InvalidOperationException("An order needs at least one price.");
        }

        return new Order(++_next, cart.Prices.Sum(), clock.Now);
    }

    public void ApplyDiscount(Order order, decimal discount)
    {
        order.Discount = discount;
        order.Total -= order.Total * discount;
    }

    // The defect the sample's failing test finds: the refund does not add the discount back.
    public void RefundDiscount(Order order)
    {
        order.Discount = 0;
        _ = clock.Now;
    }
}
