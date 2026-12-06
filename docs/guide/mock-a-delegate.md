# Mock a delegate

After reading this page you can create a mock of `Func<T, TResult>`, `Action<T>` or a delegate type you declare, set up what it returns, and check how it was called.

## Set up what a Func returns

`Mock.Of<T>()` takes a delegate type. Call the mock as you call the delegate, then call `Returns`:

<!-- snippet: mocks-delegate-func -->
<a id='snippet-mocks-delegate-func'></a>
```cs
var format = Mock.Of<Func<int, string>>();

format(1).Returns("one");
format(Arg.Is<int>(n => n > 100)).Returns("many");

format(1).Should().Be("one");
format(250).Should().Be("many");
format(2).Should().Be("");
```
<sup><a href='/samples/MocksGuide/Delegates.cs#L16-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-delegate-func' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A call no setup answers returns the auto-value of the return type, as an interface member does. Here that is an empty string.

## Check how an Action was called

`Received`, `DidNotReceive` and their `WithAnyArgs` forms come before the call, as they do on an interface mock. The call after them is the delegate call:

<!-- snippet: mocks-delegate-action -->
<a id='snippet-mocks-delegate-action'></a>
```cs
var log = Mock.Of<Action<string>>();

new Checkout(log).Pay(12m);

log.Received(1)("paid 12");
log.DidNotReceive()(Arg.Is<string>(line => line.StartsWith("refund")));
```
<sup><a href='/samples/MocksGuide/Delegates.cs#L31-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-delegate-action' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`log.Received(1).Invoke("paid 12")` is the same check, because C# calls `Invoke` for `log(...)`.

## Mock a delegate type you declare

A declared delegate works the same way, with `ref`, `out` and `in` parameters. This one has an `out` parameter:

<!-- snippet: mocks-delegate-declared-type -->
<a id='snippet-mocks-delegate-declared-type'></a>
```cs
public delegate bool TryReadPrice(string sku, out decimal price);
```
<sup><a href='/samples/MocksGuide/Delegates.cs#L7-L9' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-delegate-declared-type' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A `Returns` factory sets the `out` argument through its `CallInfo`:

<!-- snippet: mocks-delegate-declared -->
<a id='snippet-mocks-delegate-declared'></a>
```cs
var tryRead = Mock.Of<TryReadPrice>();

tryRead("pear", out Arg.Any<decimal>()).Returns(call =>
{
    call[1] = 4m;
    return true;
});

tryRead("pear", out var price).Should().BeTrue();
price.Should().Be(4m);
tryRead("plum", out _).Should().BeFalse();
tryRead.Received(1)("pear", out Arg.Any<decimal>());
```
<sup><a href='/samples/MocksGuide/Delegates.cs#L44-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-delegate-declared' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Throws`, `When(...).Do(...)`, `Arg.Do`, `ClearReceivedCalls` and `Received.InOrder` work on a delegate mock too. A delegate that returns an interface returns a [recursive mock](recursive-mocks.md) when no setup answers.

## Use the typed surface

The typed surface has one member, `Invoke`:

<!-- snippet: mocks-delegate-typed -->
<a id='snippet-mocks-delegate-typed'></a>
```cs
format.Setup().Invoke(Arg<int>.Is(n => n < 0)).Returns("negative");

format(-3).Should().Be("negative");
format.Calls().Invoke(Arg<int>.Any()).Count.Should().Be(1);
```
<sup><a href='/samples/MocksGuide/Delegates.cs#L65-L70' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-delegate-typed' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

[Choose a setup style](choose-a-setup-style.md) compares the two styles.

## How it works

The generator writes a class with an `Invoke` method that records each call. `Mock.Of<T>()` returns a delegate bound to that method. `Received` and `Setup()` find the mock through the delegate's `Target`, so they work under Native AOT. `samples/MocksAot` checks a mock of `Func<int, string>`, `Action<string>` and a declared delegate under Native AOT and on the JIT.

A delegate mock takes no constructor arguments. `Mock.Of<Func<int, string>>("text")` reports [VGM0008](../diagnostics/VGM0008.md).
