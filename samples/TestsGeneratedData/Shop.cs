using System.ComponentModel.DataAnnotations;

namespace GeneratedData;

#region generate-types
public sealed class Customer
{
    public string Name { get; set; } = "";

    public string Email { get; set; } = "";
}

public sealed class OrderLine
{
    public string Sku { get; set; } = "";

    [Range(1, 10)]
    public int Quantity { get; set; }

    [Range(1, 500)]
    public decimal Price { get; set; }
}

public sealed class Order
{
    public Customer Customer { get; set; } = new();

    public List<OrderLine> Lines { get; set; } = [];
}

public static class Shipping
{
    public const decimal FreeFrom = 100m;

    public const decimal FlatRate = 4.95m;

    public static decimal Cost(Order order) =>
        order.Lines.Sum(line => line.Price * line.Quantity) >= FreeFrom ? 0m : FlatRate;
}
#endregion

public static class Receipt
{
    public static string For(Order order) =>
        $"Thank you, {order.Customer.Name}. {order.Lines.Count} lines are on their way. A copy went to {order.Customer.Email}.";
}

public static class OrderBook
{
    public static Order Merge(Order first, Order second) =>
        new() { Customer = first.Customer, Lines = [.. first.Lines, .. second.Lines] };
}
