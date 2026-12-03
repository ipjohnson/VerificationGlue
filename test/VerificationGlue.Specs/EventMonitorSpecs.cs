using System.ComponentModel;
using System.Runtime.CompilerServices;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

public class EventMonitorSpecs
{
    [VerifyTest]
    public void An_event_that_is_not_raised_has_no_deliveries()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);

        shop.Browse();

        placed.NotRaised();
        Assert.Equal(0, placed.Count);
        Assert.Empty(placed.Deliveries);
        Assert.Equal("shop.OrderPlaced, no raises", placed.ToString());
    }

    [VerifyTest]
    public void RaisedOnce_returns_the_arguments_of_the_one_raise()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);

        shop.Place(7, 30m);

        var order = placed.RaisedOnce();
        Assert.Equal(new PlacedOrder(7, 30m), order);
        Assert.Same(shop, Assert.Single(placed.Deliveries).Sender);
    }

    [VerifyTest]
    public void Raised_returns_the_arguments_of_each_raise_in_the_order_they_were_raised()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);

        shop.Place(7, 30m);
        shop.Place(8, 12m);
        shop.Place(7, 5m);

        var orders = placed.Raised(3);
        Assert.Equal([new PlacedOrder(7, 30m), new PlacedOrder(8, 12m), new PlacedOrder(7, 5m)], orders);
        Assert.Equal(orders, placed.Args);
        Assert.Equal(3, placed.Count);
    }

    [VerifyTest]
    public void RaisedOnce_with_a_predicate_returns_the_arguments_of_the_one_match()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);

        shop.Place(7, 30m);
        shop.Place(8, 12m);

        Assert.Equal(12m, placed.RaisedOnce(order => order.Id == 8).Total);
    }

    [VerifyTest]
    public void The_order_of_raises_of_two_events_shows_in_each_monitor()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        using var changed = MonitorEvent(h => shop.PropertyChanged += h, h => shop.PropertyChanged -= h);

        shop.Place(7, 30m);
        shop.Place(8, 12m);

        Assert.Equal([7, 8], placed.Args.Select(order => order.Id));
        Assert.Equal(["OrderCount", "Revenue", "OrderCount", "Revenue"], changed.Args.Select(args => args.PropertyName));
    }

    [VerifyTest]
    public void A_raise_after_Dispose_is_not_recorded_and_the_handler_is_removed()
    {
        var shop = new Shop();
        var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(7, 30m);
        Assert.True(shop.HasOrderPlacedHandlers);

        placed.Dispose();
        shop.Place(8, 12m);

        Assert.False(shop.HasOrderPlacedHandlers);
        Assert.Equal(new PlacedOrder(7, 30m), placed.RaisedOnce());
    }

    [VerifyTest]
    public void A_check_that_throws_inside_using_still_removes_the_handler()
    {
        var shop = new Shop();
        EventMonitor<PlacedOrder>? monitor = null;

        Assert.Throws<VerifyException>(() =>
        {
            using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
            monitor = placed;
            shop.Place(7, 30m);
            placed.NotRaised();
        });
        shop.Place(8, 12m);

        Assert.False(shop.HasOrderPlacedHandlers);
        Assert.Equal(1, monitor!.Count);
    }

    [VerifyTest]
    public void A_raise_after_Dispose_is_not_recorded_when_the_unsubscribe_lambda_removes_nothing()
    {
        var shop = new Shop();
        EventHandler<PlacedOrder>? kept = null;
        var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += kept = h, _ => { });

        placed.Dispose();
        shop.Place(8, 12m);

        Assert.NotNull(kept);
        Assert.True(shop.HasOrderPlacedHandlers);
        placed.NotRaised();
    }

    [VerifyTest]
    public void A_raise_that_started_before_Dispose_and_runs_after_it_is_not_recorded()
    {
        var shop = new Shop();
        EventHandler<PlacedOrder>? copied = null;
        var placed = MonitorEvent<PlacedOrder>(h => { shop.OrderPlaced += h; copied = h; }, h => shop.OrderPlaced -= h);

        placed.Dispose();
        copied!(shop, new PlacedOrder(9, 1m));

        placed.NotRaised();
    }

    [VerifyTest]
    public void A_second_Dispose_does_not_unsubscribe_again()
    {
        var shop = new Shop();
        var removed = 0;
        var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => { shop.OrderPlaced -= h; removed++; });

        placed.Dispose();
        placed.Dispose();

        Assert.Equal(1, removed);
    }

    [VerifyTest]
    public void An_unsubscribe_lambda_that_adds_the_handler_is_rejected_before_subscribing()
    {
        var shop = new Shop();

        var error = Assert.Throws<ArgumentException>(() => MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced += h));

        Assert.Equal("unsubscribe", error.ParamName);
        Assert.StartsWith("The unsubscribe lambda adds the handler: h => shop.OrderPlaced += h. Remove it with -=.", error.Message);
        Assert.False(shop.HasOrderPlacedHandlers);
    }

    [VerifyTest]
    public void A_subscribe_lambda_that_throws_leaves_no_monitor()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            MonitorEvent<PlacedOrder>(_ => throw new InvalidOperationException("closed"), _ => { }));

        Assert.Equal("closed", error.Message);
    }

    [VerifyTest]
    public void NotRaised_names_the_event_and_lists_each_raise()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(7, 30m);
        shop.Place(8, 12m);

        var failure = Assert.Throws<VerifyException>(() => placed.NotRaised("/src/Tests/ShopTests.cs", 12));

        Assert.Equal("""
            NotRaised failed: shop.OrderPlaced
              expected no raise, but found 2 raises
                [0] PlacedOrder { Id = 7, Total = 30 } from Shop
                [1] PlacedOrder { Id = 8, Total = 12 } from Shop
              at ShopTests.cs:12
            """.Replace("\r\n", "\n"), failure.Message);
    }

    [VerifyTest]
    public void RaisedOnce_names_the_event_when_it_was_not_raised()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);

        var failure = Assert.Throws<VerifyException>(() => placed.RaisedOnce("/src/Tests/ShopTests.cs", 20));

        Assert.Equal("RaisedOnce failed: shop.OrderPlaced\n  expected 1 raise, but found 0 raises\n  at ShopTests.cs:20", failure.Message);
    }

    [VerifyTest]
    public void RaisedOnce_names_the_event_and_lists_each_raise_when_it_was_raised_twice()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(7, 30m);
        shop.Place(7, 30m);

        var line = NextLine();
        var failure = Assert.Throws<VerifyException>(() => placed.RaisedOnce());

        Assert.Equal($$"""
            RaisedOnce failed: shop.OrderPlaced
              expected 1 raise, but found 2 raises
                [0] PlacedOrder { Id = 7, Total = 30 } from Shop
                [1] PlacedOrder { Id = 7, Total = 30 } from Shop
              at EventMonitorSpecs.cs:{{line}}
            """.Replace("\r\n", "\n"), failure.Message);
    }

    [VerifyTest]
    public void RaisedOnce_with_a_predicate_names_the_predicate_and_lists_every_raise()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(7, 30m);
        shop.Place(8, 12m);

        var failure = Assert.Throws<VerifyException>(() => placed.RaisedOnce(order => order.Total > 50m, file: "ShopTests.cs", line: 31));

        Assert.Equal("""
            RaisedOnce failed: shop.OrderPlaced, order => order.Total > 50m
              expected 1 matching raise, but found 0 of 2 raises
                [0] PlacedOrder { Id = 7, Total = 30 } from Shop
                [1] PlacedOrder { Id = 8, Total = 12 } from Shop
              at ShopTests.cs:31
            """.Replace("\r\n", "\n"), failure.Message);
    }

    [VerifyTest]
    public void RaisedOnce_with_a_predicate_fails_when_two_raises_match()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(7, 30m);
        shop.Place(8, 30m);

        var failure = Assert.Throws<VerifyException>(() => placed.RaisedOnce(order => order.Total == 30m));

        Assert.Contains("\n  expected 1 matching raise, but found 2 of 2 raises\n", failure.Message);
    }

    [VerifyTest]
    public void Raised_names_the_expected_and_the_found_count()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(7, 30m);

        var failure = Assert.Throws<VerifyException>(() => placed.Raised(2, "ShopTests.cs", 40));

        Assert.Equal("""
            Raised failed: shop.OrderPlaced
              expected 2 raises, but found 1 raise
                [0] PlacedOrder { Id = 7, Total = 30 } from Shop
              at ShopTests.cs:40
            """.Replace("\r\n", "\n"), failure.Message);
    }

    [VerifyTest]
    public void Raised_rejects_a_negative_count()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);

        Assert.Throws<ArgumentOutOfRangeException>(() => placed.Raised(-1));
    }

    [VerifyTest]
    public void A_failure_lists_the_first_ten_raises()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        for (var id = 1; id <= 12; id++)
        {
            shop.Place(id, 1m);
        }

        var failure = Assert.Throws<VerifyException>(() => placed.NotRaised("ShopTests.cs", 50));

        Assert.Contains("\n    [9] PlacedOrder { Id = 10, Total = 1 } from Shop\n    …\n  at ShopTests.cs:50", failure.Message);
        Assert.DoesNotContain("Id = 11", failure.Message);
        Assert.EndsWith(", [9] PlacedOrder { Id = 10, Total = 1 } from Shop, …", placed.ToString());
    }

    [VerifyTest]
    public void The_checks_throw_inside_a_VerifyScope()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(7, 30m);

        var scope = VerifyScope.Begin();
        Assert.Throws<VerifyException>(() => placed.NotRaised());
        Assert.Throws<VerifyException>(() => placed.Raised(2));
        Assert.Empty(scope.Failures);
        scope.Dispose();
    }

    [VerifyTest]
    public void ToString_names_the_event_and_lists_each_raise()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
        shop.Place(7, 30m);

        Assert.Equal("shop.OrderPlaced, 1 raise: [0] PlacedOrder { Id = 7, Total = 30 } from Shop", placed.ToString());
    }

    [VerifyTest]
    public void An_EventHandler_event_records_its_sender_and_EventArgs()
    {
        var shop = new Shop();
        using var cleared = MonitorEvent(h => shop.Cleared += h, h => shop.Cleared -= h);

        shop.Clear();

        Assert.Same(EventArgs.Empty, cleared.RaisedOnce());
        Assert.Equal("shop.Cleared, 1 raise: [0] EventArgs from Shop", cleared.ToString());
    }

    [VerifyTest]
    public void A_PropertyChanged_event_shows_the_property_name()
    {
        var shop = new Shop();
        using var changed = MonitorEvent(h => shop.PropertyChanged += h, h => shop.PropertyChanged -= h);

        shop.Place(7, 30m);

        Assert.Equal("Revenue", changed.RaisedOnce(args => args.PropertyName == "Revenue").PropertyName);
        Assert.Equal(
            "shop.PropertyChanged, 2 raises: [0] PropertyChangedEventArgs { PropertyName = \"OrderCount\" } from Shop, [1] PropertyChangedEventArgs { PropertyName = \"Revenue\" } from Shop",
            changed.ToString());
    }

    [VerifyTest]
    public void An_event_of_another_delegate_type_records_through_the_adapt_lambda()
    {
        var quote = new Quote();
        using var prices = MonitorEvent<Action<decimal>, decimal>(deliver => price => deliver(null, price), h => quote.PriceChanged += h, h => quote.PriceChanged -= h);
        using var moves = MonitorEvent<PriceMoved, (decimal From, decimal To)>(deliver => (from, to) => deliver(quote, (from, to)), h => quote.Moved += h, h => quote.Moved -= h);

        quote.Set(10m);
        quote.Set(12m);

        Assert.Equal([10m, 12m], prices.Raised(2));
        Assert.Equal((10m, 12m), moves.RaisedOnce());
        Assert.Equal("quote.PriceChanged, 2 raises: [0] 10, [1] 12", prices.ToString());
        Assert.Equal("quote.Moved, 1 raise: [0] (10, 12) from Quote", moves.ToString());

        prices.Dispose();
        moves.Dispose();
        Assert.False(quote.HasHandlers);
    }

    [VerifyTest]
    public void An_adapt_lambda_that_returns_null_is_rejected()
    {
        var quote = new Quote();

        var error = Assert.Throws<ArgumentException>(() => MonitorEvent<Action<decimal>, decimal>(_ => null!, h => quote.PriceChanged += h, h => quote.PriceChanged -= h));

        Assert.Equal("adapt", error.ParamName);
        Assert.False(quote.HasHandlers);
    }

    [VerifyTest]
    public void Arguments_without_their_own_ToString_show_their_type_name()
    {
        var shop = new Shop();
        using var refunded = MonitorEvent<RefundArgs>(h => shop.Refunded += h, h => shop.Refunded -= h);

        shop.Refund();

        Assert.Equal("shop.Refunded, 1 raise: [0] RefundArgs from Shop", refunded.ToString());
    }

    [VerifyTest]
    [Row("h => { shop.OrderPlaced += h; }", "shop.OrderPlaced")]
    [Row("(h) => this.shop.OrderPlaced+=h", "this.shop.OrderPlaced")]
    [Row("Subscribe", "Subscribe")]
    [Row("", "event")]
    public void The_event_name_is_the_text_before_the_add(string subscribeExpression, string eventName)
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h, subscribeExpression);

        Assert.Equal(eventName, placed.EventName);
    }

    [VerifyTest]
    public async Task Raises_from_many_threads_are_each_recorded()
    {
        var shop = new Shop();
        using var placed = MonitorEvent<PlacedOrder>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(thread => Task.Run(() =>
        {
            for (var i = 0; i < 1000; i++)
            {
                shop.Place((thread * 1000) + i, 1m);
            }
        })));

        Assert.Equal(8000, placed.Count);
        Assert.Equal(8000, placed.Args.Select(order => order.Id).Distinct().Count());
    }

    private static int NextLine([CallerLineNumber] int line = 0) => line + 1;

    public sealed record PlacedOrder(int Id, decimal Total);

    public sealed class RefundArgs : EventArgs;

    private sealed class Shop : INotifyPropertyChanged
    {
        public event EventHandler<PlacedOrder>? OrderPlaced;

        public event EventHandler? Cleared;

        public event EventHandler<RefundArgs>? Refunded;

        public event PropertyChangedEventHandler? PropertyChanged;

        public bool HasOrderPlacedHandlers => OrderPlaced is not null;

        public void Browse()
        {
        }

        public void Place(int id, decimal total)
        {
            OrderPlaced?.Invoke(this, new PlacedOrder(id, total));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("OrderCount"));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Revenue"));
        }

        public void Clear() => Cleared?.Invoke(this, EventArgs.Empty);

        public void Refund() => Refunded?.Invoke(this, new RefundArgs());

        public override string ToString() => "Shop";
    }

    private delegate void PriceMoved(decimal from, decimal to);

    private sealed class Quote
    {
        private decimal? _price;

        public event Action<decimal>? PriceChanged;

        public event PriceMoved? Moved;

        public bool HasHandlers => PriceChanged is not null || Moved is not null;

        public void Set(decimal price)
        {
            PriceChanged?.Invoke(price);
            if (_price is { } from)
            {
                Moved?.Invoke(from, price);
            }

            _price = price;
        }

        public override string ToString() => "Quote";
    }
}
