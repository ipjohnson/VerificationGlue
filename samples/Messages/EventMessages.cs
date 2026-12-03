using VerificationGlue;
using static VerificationGlue.VerifySyntax;

namespace Messages;

/// <summary>The checks of an <c>EventMonitor</c> and a tier 3 check that reads one.</summary>
public static partial class EventMessages
{
    public static void NotRaised()
    {
        var shop = new Shop();
        #region message-event-not-raised
        using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(new Order(7, 30, "standard"));
        placed.NotRaised();
        #endregion
    }

    public static void RaisedOnce()
    {
        var shop = new Shop();
        #region message-event-raised-once
        using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(new Order(7, 30, "standard"));
        shop.Place(new Order(8, 45, "express"));
        var order = placed.RaisedOnce();
        #endregion
    }

    public static void RaisedOnceMatch()
    {
        var shop = new Shop();
        #region message-event-raised-once-match
        using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(new Order(7, 30, "standard"));
        shop.Place(new Order(8, 45, "express"));
        var order = placed.RaisedOnce(o => o.Total > 50);
        #endregion
    }

    public static void Raised()
    {
        var shop = new Shop();
        #region message-event-raised
        using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(new Order(7, 30, "standard"));
        var orders = placed.Raised(2);
        #endregion
    }

    public static void Tier3()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(new Order(7, 30, "standard"));
        shop.Place(new Order(8, 45, "express"));
        VerifyPlacedOnce(placed);
    }

    #region message-event-tier3
    [Verify]
    public static void VerifyPlacedOnce(EventMonitor<Order> placed)
    {
        Verify(placed.Count == 1);
    }
    #endregion
}

public sealed class Shop
{
    public event EventHandler<Order>? OrderPlaced;

    public void Place(Order order) => OrderPlaced?.Invoke(this, order);

    public override string ToString() => "Shop";
}
