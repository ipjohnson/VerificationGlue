using System.ComponentModel;
using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

// The code in docs/guide/observe-events.md, run on the JIT and under Native AOT.
public static class EventChecks
{
    public static void Run()
    {
        NotRaised();
        RaisedOnce();
        Repeated();
        Payload();
        PropertyChanged();
        OtherDelegate();
        DisposedOnFailure();
        Messages();
    }

    private static void NotRaised()
    {
        #region monitor-event-not-raised
        var cart = new Cart();
        using var cleared = MonitorEvent(h => cart.Cleared += h, h => cart.Cleared -= h);

        cart.Clear();

        cleared.NotRaised();
        #endregion
    }

    private static void RaisedOnce()
    {
        #region monitor-event-raised-once
        var cart = new Cart();
        using var added = MonitorEvent<AddedItem>(h => cart.ItemAdded += h, h => cart.ItemAdded -= h);

        cart.Add("A-1", 2);

        var item = added.RaisedOnce();
        item.Sku.Should().Be("A-1");
        item.Quantity.Should().Be(2);
        #endregion

        added.Deliveries[0].Sender.Should().BeSameAs(cart);
    }

    private static void Repeated()
    {
        #region monitor-event-repeated
        var cart = new Cart();
        using var added = MonitorEvent<AddedItem>(h => cart.ItemAdded += h, h => cart.ItemAdded -= h);

        cart.Add("A-1", 2);
        cart.Add("B-2", 1);
        cart.Add("A-1", 3);

        var items = added.Raised(3);
        items.Select(item => item.Sku).Should().Equal(["A-1", "B-2", "A-1"]);
        items[2].Quantity.Should().Be(3);
        #endregion
    }

    private static void Payload()
    {
        #region monitor-event-payload
        var cart = new Cart();
        using var added = MonitorEvent<AddedItem>(h => cart.ItemAdded += h, h => cart.ItemAdded -= h);

        cart.Add("A-1", 2);
        cart.Add("B-2", 5);

        var bulk = added.RaisedOnce(item => item.Quantity > 4);
        bulk.Sku.Should().Be("B-2");
        #endregion
    }

    private static void PropertyChanged()
    {
        #region monitor-event-property-changed
        var cart = new Cart();
        using var changed = MonitorEvent(h => cart.PropertyChanged += h, h => cart.PropertyChanged -= h);

        cart.Add("A-1", 2);

        var names = changed.Args.Select(args => args.PropertyName);
        names.Should().Equal(["Count", "Units"]);
        #endregion
    }

    private static void OtherDelegate()
    {
        #region monitor-event-other-delegate
        var cart = new Cart();
        using var units = MonitorEvent<Action<int>, int>(deliver => count => deliver(null, count), h => cart.UnitsChanged += h, h => cart.UnitsChanged -= h);

        cart.Add("A-1", 2);
        cart.Add("B-2", 1);

        var counts = units.Raised(2);
        counts[0].Should().Be(2);
        counts[1].Should().Be(3);
        #endregion
    }

    private static void DisposedOnFailure()
    {
        #region monitor-event-dispose
        var cart = new Cart();
        EventMonitor<AddedItem>? kept = null;

        Throws<VerifyException>(() =>
        {
            using var added = MonitorEvent<AddedItem>(h => cart.ItemAdded += h, h => cart.ItemAdded -= h);
            kept = added;
            cart.Add("A-1", 2);
            added.NotRaised();
        });
        cart.Add("B-2", 1);

        kept!.Count.Should().Be(1);
        cart.HasItemAddedHandlers.Should().BeFalse();
        #endregion
    }

    private static void Messages()
    {
        var cart = new Cart();
        using var added = MonitorEvent<AddedItem>(h => cart.ItemAdded += h, h => cart.ItemAdded -= h);
        cart.Add("A-1", 2);
        cart.Add("A-1", 2);

        var twice = Throws<VerifyException>(() => added.RaisedOnce());
        twice.Message.Should().Be("""
            RaisedOnce failed: cart.ItemAdded
              expected 1 raise, but found 2 raises
                [0] AddedItem { Sku = A-1, Quantity = 2 } from Cart
                [1] AddedItem { Sku = A-1, Quantity = 2 } from Cart
              at EventChecks.cs:134
            """);

        var noMatch = Throws<VerifyException>(() => added.RaisedOnce(item => item.Quantity > 4));
        noMatch.Message.Should().Be("""
            RaisedOnce failed: cart.ItemAdded, item => item.Quantity > 4
              expected 1 matching raise, but found 0 of 2 raises
                [0] AddedItem { Sku = A-1, Quantity = 2 } from Cart
                [1] AddedItem { Sku = A-1, Quantity = 2 } from Cart
              at EventChecks.cs:143
            """);
    }
}

#region monitor-event-publisher
public sealed record AddedItem(string Sku, int Quantity);

public sealed class Cart : INotifyPropertyChanged
{
    private readonly List<AddedItem> _items = [];

    public event EventHandler<AddedItem>? ItemAdded;

    public event EventHandler? Cleared;

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action<int>? UnitsChanged;

    public int Count => _items.Count;

    public int Units => _items.Sum(item => item.Quantity);

    public bool HasItemAddedHandlers => ItemAdded is not null;

    public void Add(string sku, int quantity)
    {
        var item = new AddedItem(sku, quantity);
        _items.Add(item);
        ItemAdded?.Invoke(this, item);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Units)));
        UnitsChanged?.Invoke(Units);
    }

    public void Clear()
    {
        if (_items.Count == 0)
        {
            return;
        }

        _items.Clear();
        Cleared?.Invoke(this, EventArgs.Empty);
    }

    public override string ToString() => "Cart";
}
#endregion
