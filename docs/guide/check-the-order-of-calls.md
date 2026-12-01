# Check the order of calls across mocks

After reading this page you can check that one mock received a call before another mock received its call, such as an order that is saved before anyone hears about it. You can also tell which calls the check compares, and which order calls from several threads get.

## Check that one call came before another

`Received.InOrder` takes a block that makes the calls you expect, in the order you expect them. The block's calls are not made on the mocks. The check compares them with the calls the mocks received:

<!-- snippet: mocks-in-order -->
<a id='snippet-mocks-in-order'></a>
```cs
var orders = Mock.Of<IOrders>();
var notifier = Mock.Of<INotifier>();
var order = new Order(7);

new OrderService(orders, notifier).Place(order);

Received.InOrder(() =>
{
    orders.Save(order);
    notifier.Notify(7);
});
```
<sup><a href='/samples/MocksGuide/CallOrder.cs#L12-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-order' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

When the calls came in another order, `Received.InOrder` throws `ReceivedCallsException`. The message lists the calls the block expects and the calls the mocks received, each in its order. This block expects the notification first:

<!-- snippet: mocks-in-order-reversed -->
<a id='snippet-mocks-in-order-reversed'></a>
```cs
Received.InOrder(() =>
{
    notifier.Notify(7);
    orders.Save(order);
})
```
<sup><a href='/samples/MocksGuide/CallOrder.cs#L36-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-order-reversed' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The order service saved the order first, so the check fails with this message:

```text
Expected these calls in this order:
  1. MocksGuide_INotifier_Mock.Notify(7)
  2. MocksGuide_IOrders_Mock.Save(Order { Id = 7 })
Received the calls that match them in this order:
  1. MocksGuide_IOrders_Mock.Save(Order { Id = 7 })
  2. MocksGuide_INotifier_Mock.Notify(7)
```

Each line names the generated mock class. When the block uses two mocks of one type, the message numbers them in the order the block first uses them, such as `MocksGuide_INotifier_Mock#1` and `MocksGuide_INotifier_Mock#2`. When the mocks received none of the expected calls, the message ends with `Received none of these calls.`

## Which calls the check compares

The check takes the calls that the mocks in the block received and keeps those that match one of the block's calls. It compares the kept calls with the block's calls, one by one, in order. So:

- A call that the code made twice must appear twice in the block. A block with one `Save` and one `Notify` fails after two orders, because four calls match it.
- Calls that match none of the block's calls are left out. They can be calls to other members of the same mocks, calls with other arguments, or calls to mocks the block does not use.
- `Arg.Any` and `Arg.Is` in the block match as they do in `Received()`, and decide which calls are kept.
- Property and indexer reads are left out, as in NSubstitute. A read inside the block, such as `notifier.Notify(orders.Count)`, returns the value its setup gives and is not an expected call.
- Calls that `ClearReceivedCalls` cleared are not compared.

This test places the same order twice, so its block has four calls:

<!-- snippet: mocks-in-order-repeated -->
<a id='snippet-mocks-in-order-repeated'></a>
```cs
var service = new OrderService(orders, notifier);
service.Place(new Order(1));
service.Place(new Order(1));

Received.InOrder(() =>
{
    orders.Save(new Order(1));
    notifier.Notify(1);
    orders.Save(new Order(1));
    notifier.Notify(1);
});
```
<sup><a href='/samples/MocksGuide/CallOrder.cs#L61-L73' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-order-repeated' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

This test also reads an order and sends an unrelated notification. Neither matches the block, so the check passes:

<!-- snippet: mocks-in-order-matchers -->
<a id='snippet-mocks-in-order-matchers'></a>
```cs
orders.Find(7);
new OrderService(orders, notifier).Place(new Order(7));
notifier.Notify(99);

Received.InOrder(() =>
{
    orders.Save(Arg.Is<Order>(o => o.Id == 7));
    notifier.Notify(Arg.Is<int>(id => id < 10));
});
```
<sup><a href='/samples/MocksGuide/CallOrder.cs#L88-L98' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-order-matchers' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A block that awaits its mock calls, such as `await notifier.NotifyAsync(7)`, can be an `async` lambda. `Received.InOrder` waits for it before it compares the calls.

## Which order calls from several threads get

A mock gives each call a place in one order that every mock in the process shares. It takes that place when it records the call, before any callback or response runs. These rules follow from it:

- Calls that one flow makes one after another keep that order, whichever threads its awaits resume on.
- A call that a callback makes, such as one in `When(...).Do(...)`, comes after the call that ran the callback.
- A call that starts after another flow's call returned, because the test awaited or joined that flow, comes after that call.
- Calls from flows that run at the same time and do not wait for each other get the order in which they reached their mocks. That order can change from run to run, so a check must not rely on it. Check the calls of each flow in their own block instead.

The check reads only the mocks in its block. Tests that run in parallel, each with its own mocks, do not affect each other's checks.

The cases in [`InOrder.cs`](../../test/VerificationGlue.Mocks.Specs/Behaviour/InOrder.cs) check each rule, including 200 parallel flows on shared mocks and 200 independent checks run in parallel. The [comparison with NSubstitute](nsubstitute-differences.md#call-order) checks that the two libraries compare the same calls.
