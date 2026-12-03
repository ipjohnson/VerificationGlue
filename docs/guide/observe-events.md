# Observe the events of a real object

At the end of this page you can subscribe to an event of a real object, run the code under test, and check how many times the event was raised, in what order and with what arguments. A failure names the event and lists each raise.

`MonitorEvent` adds a handler with the subscribe lambda and returns an `EventMonitor<TArgs>`. The monitor records the sender and the arguments of each raise until it is disposed. Disposing it calls the unsubscribe lambda. It uses no reflection, so it works on the JIT and under Native AOT.

The code on this page is in `samples/VerifyAot`, which CI publishes and runs under Native AOT and on the JIT. Its events come from this class:

<!-- snippet: monitor-event-publisher -->
<a id='snippet-monitor-event-publisher'></a>
```cs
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
```
<sup><a href='/samples/VerifyAot/EventChecks.cs#L159-L203' title='Snippet source file'>snippet source</a> | <a href='#snippet-monitor-event-publisher' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Check that an event was not raised

<!-- snippet: monitor-event-not-raised -->
<a id='snippet-monitor-event-not-raised'></a>
```cs
var cart = new Cart();
using var cleared = MonitorEvent(h => cart.Cleared += h, h => cart.Cleared -= h);

cart.Clear();

cleared.NotRaised();
```
<sup><a href='/samples/VerifyAot/EventChecks.cs#L22-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-monitor-event-not-raised' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`MonitorEvent` without a type argument takes an `EventHandler` event and returns an `EventMonitor<EventArgs>`. `NotRaised` fails when the event was raised.

## Check one raise and its arguments

<!-- snippet: monitor-event-raised-once -->
<a id='snippet-monitor-event-raised-once'></a>
```cs
var cart = new Cart();
using var added = MonitorEvent<AddedItem>(h => cart.ItemAdded += h, h => cart.ItemAdded -= h);

cart.Add("A-1", 2);

var item = added.RaisedOnce();
Verify(() => item.Sku == "A-1" && item.Quantity == 2);
```
<sup><a href='/samples/VerifyAot/EventChecks.cs#L34-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-monitor-event-raised-once' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`MonitorEvent<TArgs>` takes an `EventHandler<TArgs>` event. `RaisedOnce` returns the arguments of the only raise, so the next check reads them. It fails when the event was raised no times or more than once. `Deliveries` gives the sender of each raise with its arguments, as an `EventDelivery<TArgs>`.

## Check repeated raises and their order

<!-- snippet: monitor-event-repeated -->
<a id='snippet-monitor-event-repeated'></a>
```cs
var cart = new Cart();
using var added = MonitorEvent<AddedItem>(h => cart.ItemAdded += h, h => cart.ItemAdded -= h);

cart.Add("A-1", 2);
cart.Add("B-2", 1);
cart.Add("A-1", 3);

var items = added.Raised(3);
Verify(() => items.Select(item => item.Sku).SequenceEqual(new[] { "A-1", "B-2", "A-1" }));
Verify(() => items[2].Quantity == 3);
```
<sup><a href='/samples/VerifyAot/EventChecks.cs#L49-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-monitor-event-repeated' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Raised(times)` returns the arguments of each raise in the order the publisher raised them. It fails when the event was not raised exactly `times` times. `Args` and `Deliveries` give the same list without a check, and `Count` gives the number of raises.

## Find the raise with a given payload

<!-- snippet: monitor-event-payload -->
<a id='snippet-monitor-event-payload'></a>
```cs
var cart = new Cart();
using var added = MonitorEvent<AddedItem>(h => cart.ItemAdded += h, h => cart.ItemAdded -= h);

cart.Add("A-1", 2);
cart.Add("B-2", 5);

var bulk = added.RaisedOnce(item => item.Quantity > 4);
Verify(() => bulk.Sku == "B-2");
```
<sup><a href='/samples/VerifyAot/EventChecks.cs#L65-L74' title='Snippet source file'>snippet source</a> | <a href='#snippet-monitor-event-payload' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`RaisedOnce(predicate)` returns the arguments of the only raise that matches. It fails when none or more than one match, and the failure lists every raise.

## Check PropertyChanged

<!-- snippet: monitor-event-property-changed -->
<a id='snippet-monitor-event-property-changed'></a>
```cs
var cart = new Cart();
using var changed = MonitorEvent(h => cart.PropertyChanged += h, h => cart.PropertyChanged -= h);

cart.Add("A-1", 2);

var names = changed.Args.Select(args => args.PropertyName);
Verify(() => names.SequenceEqual(new[] { "Count", "Units" }));
```
<sup><a href='/samples/VerifyAot/EventChecks.cs#L79-L87' title='Snippet source file'>snippet source</a> | <a href='#snippet-monitor-event-property-changed' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`MonitorEvent` takes a `PropertyChanged` event without a type argument and returns an `EventMonitor<PropertyChangedEventArgs>`. A failure shows the `PropertyName` of each raise.

## Observe an event of another delegate type

<!-- snippet: monitor-event-other-delegate -->
<a id='snippet-monitor-event-other-delegate'></a>
```cs
var cart = new Cart();
using var units = MonitorEvent<Action<int>, int>(deliver => count => deliver(null, count), h => cart.UnitsChanged += h, h => cart.UnitsChanged -= h);

cart.Add("A-1", 2);
cart.Add("B-2", 1);

var counts = units.Raised(2);
Verify(() => counts[0] == 2 && counts[1] == 3);
```
<sup><a href='/samples/VerifyAot/EventChecks.cs#L92-L101' title='Snippet source file'>snippet source</a> | <a href='#snippet-monitor-event-other-delegate' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`MonitorEvent<THandler, TArgs>` takes a first lambda that turns the monitor's handler into a `THandler`. It runs once, and the same `THandler` goes to the subscribe and the unsubscribe lambda. Pass null as the sender for an event without one. For an event with more than one argument, record a tuple, such as `MonitorEvent<PriceMoved, (decimal From, decimal To)>(deliver => (from, to) => deliver(null, (from, to)), ...)`.

## Remove the handler when a check fails

Declare the monitor with `using`. A check that throws then still disposes it, and the handler is removed:

<!-- snippet: monitor-event-dispose -->
<a id='snippet-monitor-event-dispose'></a>
```cs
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

Verify(() => kept!.Count == 1);
Verify(() => !cart.HasItemAddedHandlers);
```
<sup><a href='/samples/VerifyAot/EventChecks.cs#L106-L121' title='Snippet source file'>snippet source</a> | <a href='#snippet-monitor-event-dispose' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

After `Dispose`, a raise is not recorded, also when the unsubscribe lambda removed nothing. The raises recorded before it stay readable. `MonitorEvent` throws an `ArgumentException` when the unsubscribe lambda adds the handler with `+=`, because its `Dispose` would add a second handler.

## Read a failure

`NotRaised`, `RaisedOnce` and `Raised` name the event by the text before `+=` in the subscribe lambda, then list each raise with its arguments and its sender:

<!-- snippet: message-event-raised-once-match -->
<a id='snippet-message-event-raised-once-match'></a>
```cs
using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
shop.Place(new Order(7, 30, "standard"));
shop.Place(new Order(8, 45, "express"));
var order = placed.RaisedOnce(o => o.Total > 50);
```
<sup><a href='/samples/Messages/EventMessages.cs#L32-L37' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-event-raised-once-match' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: event-raised-once-match -->
```text
RaisedOnce failed: shop.OrderPlaced, o => o.Total > 50
  expected 1 matching raise, but found 0 of 2 raises
    [0] order 7 from Shop
    [1] order 8 from Shop
  at EventMessages.cs:36
```
<!-- endMessage -->

The arguments show with their `ToString`. A record lists its members, and a class without its own `ToString` shows its type name. A failure lists the first 10 raises. These checks throw inside a `VerifyScope` too, as `Single` does. A lambda that reads a monitor, such as `Verify(() => placed.Count == 1)`, lists it as the event and its raises. The [messages page](messages.md#events) shows each failure.

The events are recorded on any thread. A raise is recorded once the publisher calls the handler, so code that raises an event later, such as after an `await` the test does not wait for, needs the test to wait first.
