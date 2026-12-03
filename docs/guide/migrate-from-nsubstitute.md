# Migrate from NSubstitute

This guide shows the VerificationGlue.Mocks form of each common NSubstitute call. After reading it you can move a test project from NSubstitute to VerificationGlue.Mocks, and run it under Native AOT.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromNSubstitute/Before`](../../samples/MigrateFromNSubstitute/Before/InvoiceTests.cs), which uses NSubstitute, and [`samples/MigrateFromNSubstitute/After`](../../samples/MigrateFromNSubstitute/After/InvoiceTests.cs), which uses VerificationGlue.Mocks. The tests and their assertions do not change.

## Set up

Replace the `NSubstitute` package with `VerificationGlue.Mocks`, as [getting started](getting-started-mocks.md#install) shows. Then replace the `using` directives:

<!-- snippet: nsubstitute-usings-before -->
<a id='snippet-nsubstitute-usings-before'></a>
```cs
using NSubstitute;
using NSubstitute.ExceptionExtensions;
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L1-L4' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-usings-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-usings-after -->
<a id='snippet-nsubstitute-usings-after'></a>
```cs
using VerificationGlue.Mocks;
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L1-L3' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-usings-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Throws` is in the `VerificationGlue.Mocks` namespace, so `NSubstitute.ExceptionExtensions` has no counterpart.

## Create a mock

`Substitute.For<T>()` becomes `Mock.Of<T>()`:

<!-- snippet: nsubstitute-create-before -->
<a id='snippet-nsubstitute-create-before'></a>
```cs
var prices = Substitute.For<IPriceList>();
var receipts = Substitute.For<IReceipts>();
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L15-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-create-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-create-after -->
<a id='snippet-nsubstitute-create-after'></a>
```cs
var prices = Mock.Of<IPriceList>();
var receipts = Mock.Of<IReceipts>();
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L14-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-create-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Mock.Of<T>()` also takes a class. `Substitute.ForPartsOf<T>(arguments)` becomes `Mock.Of<T>(arguments)`, which calls the base member of each virtual member no setup answers. `Substitute.For<T>(arguments)` for a class becomes `Mock.Of<T>(MockOptions.NoBase, arguments)`, which calls no base member. [Mock a class](mock-a-class.md) shows both. Inside a generic helper, name the type in `[assembly: GenerateMock(typeof(T))]`. [Mock a type from a generic helper](mock-a-type-from-a-generic-helper.md) shows how.

## Mock several interfaces

`Substitute.For<T1, T2>()` becomes `Mock.Of<T1, T2>()`, and `Substitute.For<T1, T2, T3>()` becomes `Mock.Of<T1, T2, T3>()`:

<!-- snippet: nsubstitute-several-before -->
<a id='snippet-nsubstitute-several-before'></a>
```cs
var prices = Substitute.For<IPriceList, IReceipts>();
var receipts = (IReceipts)prices;
prices.PriceOf("apple").Returns(3);
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L128-L132' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-several-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-several-after -->
<a id='snippet-nsubstitute-several-after'></a>
```cs
var prices = Mock.Of<IPriceList, IReceipts>();
var receipts = (IReceipts)prices;
prices.PriceOf("apple").Returns(3);
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L141-L145' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-several-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The call returns `T1`. A cast to another of the interfaces returns the same mock. A setup made through one interface answers calls made through any of them, and `Received` checks calls made through any of them. A member of a base interface the types share is one member. The `Setup()` and `Calls()` members of each interface reach the same mock.

Each type must be an interface. NSubstitute also takes a class as `T1`, and VGM0001 reports that call. Name the types at the call site, because the generator does not see the types a generic helper passes to `Mock.Of<T1, T2>()`.

## Returns and matchers

`Returns`, `Arg.Any` and `Arg.Is` keep their form:

<!-- snippet: nsubstitute-returns-before -->
<a id='snippet-nsubstitute-returns-before'></a>
```cs
prices.PriceOf("apple").Returns(3);
prices.PriceOf(Arg.Is<string>(sku => sku.StartsWith('p'))).Returns(4);
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L20-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-returns-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-returns-after -->
<a id='snippet-nsubstitute-returns-after'></a>
```cs
prices.PriceOf("apple").Returns(3);
prices.PriceOf(Arg.Is<string>(sku => sku.StartsWith('p'))).Returns(4);
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L19-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-returns-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A matcher applies to the argument it is written at. NSubstitute gives it to the first argument that holds the default value instead, so a setup such as `calc.Add(0, Arg.Any<int>())` behaves differently. [Arguments and matchers](arguments-and-matchers.md#a-matcher-belongs-to-the-argument-it-is-written-at) explains it.

## Received and DidNotReceive

<!-- snippet: nsubstitute-received-before -->
<a id='snippet-nsubstitute-received-before'></a>
```cs
receipts.Received(1).Send("ana", 7);
receipts.DidNotReceive().Send("bob", Arg.Any<int>());
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L28-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-received-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-received-after -->
<a id='snippet-nsubstitute-received-after'></a>
```cs
receipts.Received(1).Send("ana", 7);
receipts.DidNotReceive().Send("bob", Arg.Any<int>());
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L27-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-received-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`receipts.ClearReceivedCalls()` needs no change. It forgets the calls received so far and keeps every setup, as in NSubstitute. [Clear the received calls](choose-a-setup-style.md#clear-the-received-calls) shows it.

`Received.InOrder(() => { ... })` needs no change. It compares the same calls as NSubstitute does. A failed check throws `ReceivedCallsException`, where NSubstitute throws `CallSequenceNotFoundException`. A property read inside the block returns the value its setup gives, where NSubstitute returns the default value. [Check the order of calls across mocks](check-the-order-of-calls.md) shows it.

## Async members

<!-- snippet: nsubstitute-async-before -->
<a id='snippet-nsubstitute-async-before'></a>
```cs
prices.PriceOfAsync("apple").Returns(3);
prices.PriceOfAsync("pear").Returns(Task.FromResult(4));
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L40-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-async-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-async-after -->
<a id='snippet-nsubstitute-async-after'></a>
```cs
prices.PriceOfAsync("apple").Returns(3);
prices.PriceOfAsync("pear").Returns(Task.FromResult(4));
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L39-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-async-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A setup whose value comes from an `await`, such as `calc.Add(1, 2).Returns(await LoadAsync())`, works when the `await` resumes on another thread. Under NSubstitute it fails. [Mock async members](mock-async-members.md) has more.

## Throws

<!-- snippet: nsubstitute-throws-before -->
<a id='snippet-nsubstitute-throws-before'></a>
```cs
prices.PriceOf("plum").Throws(new KeyNotFoundException());
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L54-L56' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-throws-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-throws-after -->
<a id='snippet-nsubstitute-throws-after'></a>
```cs
prices.PriceOf("plum").Throws(new KeyNotFoundException());
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L53-L55' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-throws-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## ThrowsAsync

<!-- snippet: nsubstitute-throws-async-before -->
<a id='snippet-nsubstitute-throws-async-before'></a>
```cs
prices.PriceOfAsync("plum").ThrowsAsync(new TimeoutException());
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L84-L86' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-throws-async-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-throws-async-after -->
<a id='snippet-nsubstitute-throws-async-after'></a>
```cs
prices.PriceOfAsync("plum").ThrowsAsync(new TimeoutException());
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L83-L85' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-throws-async-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`ThrowsAsync` makes the call return a faulted task, so the exception surfaces when the caller awaits it. It works on `Task`, `Task<T>`, `ValueTask` and `ValueTask<T>` members, and takes an exception, a factory that reads the call's arguments, or an exception type such as `ThrowsAsync<TimeoutException>()`.

## ReturnsForAnyArgs and ReceivedWithAnyArgs

<!-- snippet: nsubstitute-any-args-before -->
<a id='snippet-nsubstitute-any-args-before'></a>
```cs
prices.PriceOf("").ReturnsForAnyArgs(5);

new Invoice(prices, receipts).Bill("ana", "apple", "pear");

receipts.ReceivedWithAnyArgs(1).Send("", 0);
prices.DidNotReceiveWithAnyArgs().PriceOfAsync("");
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L68-L75' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-any-args-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-any-args-after -->
<a id='snippet-nsubstitute-any-args-after'></a>
```cs
prices.PriceOf("").ReturnsForAnyArgs(5);

new Invoice(prices, receipts).Bill("ana", "apple", "pear");

receipts.ReceivedWithAnyArgs(1).Send("", 0);
prices.DidNotReceiveWithAnyArgs().PriceOfAsync("");
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L67-L74' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-any-args-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`ReturnsForAnyArgs`, `ReceivedWithAnyArgs` and `DidNotReceiveWithAnyArgs` ignore the arguments written in the call, matchers included. They still keep the type arguments of a generic method.

## When and Do

<!-- snippet: nsubstitute-when-do-before -->
<a id='snippet-nsubstitute-when-do-before'></a>
```cs
var sent = new List<int>();
receipts.When(r => r.Send("ana", Arg.Any<int>())).Do(call => sent.Add(call.ArgAt<int>(1)));
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L98-L101' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-when-do-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-when-do-after -->
<a id='snippet-nsubstitute-when-do-after'></a>
```cs
var sent = new List<int>();
receipts.When(r => r.Send("ana", Arg.Any<int>())).Do(call => sent.Add(call.ArgAt<int>(1)));
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L97-L100' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-when-do-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Arg.Do

`Arg.Do` keeps its form. It matches any value and passes the argument of each matching call to its action when the call is made. The call that holds `Arg.Do` sets it up and is not a received call, as in NSubstitute.

<!-- snippet: nsubstitute-arg-do-before -->
<a id='snippet-nsubstitute-arg-do-before'></a>
```cs
var totals = new List<int>();
receipts.Send("ana", Arg.Do<int>(totals.Add));
```
<sup><a href='/samples/MigrateFromNSubstitute/Before/InvoiceTests.cs#L115-L118' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-arg-do-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: nsubstitute-arg-do-after -->
<a id='snippet-nsubstitute-arg-do-after'></a>
```cs
var totals = new List<int>();
receipts.Send("ana", Arg.Do<int>(totals.Add));
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L114-L117' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-arg-do-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

In the typed surface, write `Arg<int>.Do(totals.Add)` in a `Setup()` call.

## Arg.AnyType

`Arg.AnyType` stands for any type in a type argument, as in NSubstitute. It also matches inside another type, such as the formatter of `ILogger.Log<TState>`. A check that an `ILogger<T>` logged an error keeps its form:

<!-- snippet: mocks-any-type-logger -->
<a id='snippet-mocks-any-type-logger'></a>
```cs
var logger = Mock.Of<ILogger<ICalculator>>();
logger.LogError(new InvalidOperationException("boom"), "Order {Id} failed", 7);
logger.LogInformation("Order {Id} saved", 8);
logger.Received(1).Log<Arg.AnyType>(
    LogLevel.Error, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>());
```
<sup><a href='/samples/MocksAot/Program.cs#L95-L101' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-any-type-logger' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## The typed surface

After the move, new tests can use the generated `Setup()` and `Calls()` members, which the compiler checks:

<!-- snippet: nsubstitute-typed-after -->
<a id='snippet-nsubstitute-typed-after'></a>
```cs
var prices = Mock.Of<IPriceList>();
var receipts = Mock.Of<IReceipts>();
prices.Setup().PriceOf(Arg<string>.Any()).Returns(2);

new Invoice(prices, receipts).Bill("ana", "apple", "pear");

Assert.True(receipts.Calls().Send("ana", 4) == 1);
```
<sup><a href='/samples/MigrateFromNSubstitute/After/InvoiceTests.cs#L127-L135' title='Snippet source file'>snippet source</a> | <a href='#snippet-nsubstitute-typed-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

[Choose a setup style](choose-a-setup-style.md) compares the two styles.

## Build-time checks

The generator reports two mistakes that NSubstitute finds only at run time, or not at all:

- [VGM0005](../diagnostics/VGM0005.md): `Returns`, `ReturnsForAnyArgs`, `Throws` or `ThrowsAsync` on a value that is not a mock call, such as `"abc".Length.Returns(3)`. Under NSubstitute that line rebinds the mock call before it without an error. It also reports a `Received`, `DidNotReceive` or `WithAnyArgs` check that no mock call follows directly, such as `calc.Received();` on its own line.
- [VGM0002](../diagnostics/VGM0002.md): an `Arg` matcher that is not an argument of a mock call, such as one stored in a local.

## Not supported yet

These NSubstitute features have no counterpart in the first release:

- `Substitute.For<T1, T2>()` with a class as `T1`.
- Several `Returns` factories in one call.
- `ThrowsForAnyArgs`, `ThrowsAsyncForAnyArgs`, `ReturnsNullForAnyArgs` and `WhenForAnyArgs`.
- `Arg.Invoke`. Use `When(...).Do(...)` and call the delegate argument from `CallInfo`.

## Behaviour that differs

[Known differences from NSubstitute](nsubstitute-differences.md) lists every case in the comparison suite where the two libraries behave differently, and why.

An ordinary array argument matches an array with equal elements, where NSubstitute requires the same array object. A moved test can get a different value from a setup with no error. [Array arguments after a move from NSubstitute](nsubstitute-array-arguments.md) shows where that happens and how to ask for either comparison.
