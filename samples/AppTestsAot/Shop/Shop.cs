using System.Text.Json;
using System.Text.Json.Serialization;

namespace AotShop;

public interface IClock
{
    DateTime Now { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime Now => DateTime.UtcNow;
}

public sealed record CreateOrder(int Quantity);

public sealed record Order(int Id, int Quantity, DateTime Created);

public interface IOrderStore
{
    Order[] Orders { get; }

    Order Add(int quantity, DateTime created);
}

public sealed class OrderStore : IOrderStore
{
    private readonly List<Order> _orders = [];

    public Order[] Orders
    {
        get
        {
            lock (_orders)
            {
                return [.. _orders];
            }
        }
    }

    public Order Add(int quantity, DateTime created)
    {
        lock (_orders)
        {
            var order = new Order(_orders.Count + 1, quantity, created);
            _orders.Add(order);
            return order;
        }
    }
}

#region app-json-context
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(CreateOrder))]
[JsonSerializable(typeof(Order))]
[JsonSerializable(typeof(Order[]))]
public sealed partial class ShopJson : JsonSerializerContext;
#endregion
