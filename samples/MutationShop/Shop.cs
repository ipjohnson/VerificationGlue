using DependencyModules.Runtime.Attributes;
using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace MutationShop;

[DependencyModule]
public partial class ShopModule;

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

public interface IClock
{
    DateTime Now { get; }
}

[SingletonService]
public sealed class SystemClock : IClock
{
    public DateTime Now => DateTime.UtcNow;
}

public sealed record Order(int Quantity, int Price, DateTime Created)
{
    public int Total => Pricing.Total(Quantity, Price);
}

[TransientService]
public sealed class OrderService(IClock clock)
{
    public Order Create(int quantity, int price)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity));
        }

        var order = new Order(quantity, price, clock.Now);
        OrderRules.Valid(order);
        return order;
    }
}

#region mutation-order-rules
public static partial class OrderRules
{
    [Verify]
    public static void Valid(Order order)
    {
        Verify(order.Total >= order.Price);
    }
}
#endregion
