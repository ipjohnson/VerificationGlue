# Arguments and matchers

After reading this page you can match any value or a value that passes a test, set `out` arguments, read the arguments of a call, match and write span arguments, and use matchers in checks.

## Any and Is

`Arg.Any<T>()` matches every value of `T`, including null. `Arg.Is<T>(predicate)` matches a value for which the predicate returns true, and `Arg.Is(value)` matches an equal value. Any other argument must be equal:

<!-- snippet: mocks-matchers-any-is -->
<a id='snippet-mocks-matchers-any-is'></a>
```cs
calc.Add(Arg.Any<int>(), Arg.Is<int>(x => x > 10)).Returns(-1);
calc.Add(Arg.Is(7), 7).Returns(49);

calc.Add(3, 11).Should().Be(-1);
calc.Add(3, 10).Should().Be(0);
calc.Add(7, 7).Should().Be(49);
```
<sup><a href='/samples/MocksGuide/Matchers.cs#L14-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-matchers-any-is' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An array argument matches an array with equal elements. `Arg.Is<int[]>(candidate => ReferenceEquals(candidate, values))` matches only the same array object. [Array arguments after a move from NSubstitute](nsubstitute-array-arguments.md) compares this with NSubstitute.

A predicate that throws does not match, and its exception does not reach the caller. For example, `Arg.Is<string>(s => s.Length > 3)` does not match a null argument, and another setup answers the call. NSubstitute does the same.

## A matcher belongs to the argument it is written at

The generator reads the position of each `Arg` call from the source, so the matcher below applies to the second argument:

<!-- snippet: mocks-matchers-position -->
<a id='snippet-mocks-matchers-position'></a>
```cs
calc.Add(0, Arg.Any<int>()).Returns(5);

calc.Add(0, 9).Should().Be(5);
calc.Add(9, 0).Should().Be(0);
```
<sup><a href='/samples/MocksGuide/Matchers.cs#L29-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-matchers-position' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

NSubstitute cannot tell which `0` the matcher stands for, and throws `AmbiguousArgumentsException`. [Known differences from NSubstitute](nsubstitute-differences.md#argument-matching) has the cases.

A matcher stored in a local has no position. [VGM0002](../diagnostics/VGM0002.md) reports it, and at run time it falls back to NSubstitute's rule: it takes the first argument that holds the default value.

## Typed matchers

The typed surface takes `Arg<T>` for each parameter. Its matchers are `Arg<T>.Any()`, `Arg<T>.Is(predicate)` and `Arg<T>.Is(value)`:

<!-- snippet: mocks-matchers-typed -->
<a id='snippet-mocks-matchers-typed'></a>
```cs
calc.Setup().Add(Arg<int>.Any(), Arg<int>.Is(x => x > 10)).Returns(-1);
calc.Setup().Since(Arg<IClock>.Is(clock)).Returns(TimeSpan.FromMinutes(5));

calc.Add(3, 11).Should().Be(-1);
calc.Since(clock).Should().Be(TimeSpan.FromMinutes(5));
```
<sup><a href='/samples/MocksGuide/Matchers.cs#L43-L49' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-matchers-typed' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A plain value converts to `Arg<T>` as an exact match. C# applies no conversion from an interface type, so the `IClock` parameter needs `Arg<IClock>.Is(clock)`. Passing `Arg.Any<int>()` to a typed member is an error, [VGM0002](../diagnostics/VGM0002.md), because it would match only `0`.

## Out and ref arguments

`Arg.Any<T>()` can stand in for an `out` or `ref` argument. Set the value in a `Returns` factory through the argument's index:

<!-- snippet: mocks-matchers-out -->
<a id='snippet-mocks-matchers-out'></a>
```cs
calc.TryParse("7", out Arg.Any<int>()).Returns(call =>
{
    call[1] = 7;
    return true;
});

var parsed = calc.TryParse("7", out var value);

parsed.Should().BeTrue();
value.Should().Be(7);
```
<sup><a href='/samples/MocksGuide/Matchers.cs#L57-L68' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-matchers-out' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Read the arguments

A `Returns` factory receives a `CallInfo`. `ArgAt<T>(index)` reads an argument, and the indexer reads or sets one:

<!-- snippet: mocks-matchers-call-info -->
<a id='snippet-mocks-matchers-call-info'></a>
```cs
calc.Add(Arg.Any<int>(), Arg.Any<int>()).Returns(call => call.ArgAt<int>(0) * call.ArgAt<int>(1));

calc.Add(3, 4).Should().Be(12);
```
<sup><a href='/samples/MocksGuide/Matchers.cs#L76-L80' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-matchers-call-info' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`When(...).Do(...)` and the typed `Does(...)` receive the same `CallInfo`.

## Span arguments

A mock supports a member with a `Span<T>` or `ReadOnlySpan<T>` parameter or return value. A plain argument matches a span with equal items. In the typed surface, a span parameter takes `SpanArg<T>`. Its matchers are `SpanArg<T>.Any()`, `SpanArg<T>.Is(predicate)` and `SpanArg<T>.Is(items)`, and an array converts to an exact match:

<!-- snippet: mocks-matchers-span -->
<a id='snippet-mocks-matchers-span'></a>
```cs
tokenizer.Count("one").Returns(1);
tokenizer.Setup().Count(SpanArg<char>.Is(text => text.IndexOf(' ') >= 0)).Returns(2);

tokenizer.Count("one").Should().Be(1);
tokenizer.Count("one two").Should().Be(2);
tokenizer.Count("three").Should().Be(0);
tokenizer.Calls().Count(SpanArg<char>.Is("one")).Count.Should().Be(1);
```
<sup><a href='/samples/MocksGuide/Matchers.cs#L104-L112' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-matchers-span' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The predicate is a `SpanPredicate<T>`, which takes a `ReadOnlySpan<T>`. It compiles on .NET 8 as well as .NET 10. `Func<ReadOnlySpan<T>, bool>` does not compile on .NET 8, because `Func` accepts a `ref struct` type argument only from .NET 9.

The mock passes each span argument to its setups as a copy in a `T[]`, and a response reads it with `ArgAt<T[]>(index)`. For a `Span<T>` parameter, the mock copies the array's items back into the caller's span after the call. A response can write to the array or put a new array in its place. Items past the end of the caller's span are dropped:

<!-- snippet: mocks-matchers-span-write -->
<a id='snippet-mocks-matchers-span-write'></a>
```cs
tokenizer.Setup().TryWrite(SpanArg<char>.Any(), Arg<int>.Any()).Returns(call =>
{
    "ok".CopyTo(call.ArgAt<char[]>(0));
    call[1] = 2;
    return true;
});

Span<char> buffer = stackalloc char[8];
var wrote = tokenizer.TryWrite(buffer, out var written);

wrote.Should().BeTrue();
new string(buffer[..written]).Should().Be("ok");
```
<sup><a href='/samples/MocksGuide/Matchers.cs#L120-L133' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-matchers-span-write' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A setup of a member that returns a span gives an array, such as `writer.GetSpan(Arg.Any<int>()).Returns(buffer)` for an `IBufferWriter<byte>`. The member returns a span over that array, so the code under test writes into `buffer`. An unconfigured member returns an empty span.

The call record holds the array the response saw. A check of a `Span<T>` argument therefore matches the items a response wrote.

The NSubstitute-style `Arg` matchers have no span form, because `Arg.Any<T>()` returns `ref T` and a span cannot be its type argument. Match a span with `SpanArg<T>` in the typed surface, or ignore the arguments with `ReturnsForAnyArgs` and `ReceivedWithAnyArgs`.

A `ref struct` other than `Span<T>` and `ReadOnlySpan<T>`, and a span returned by reference, still cannot travel through the mock. [VGM0003](../diagnostics/VGM0003.md) reports such a member.

## Capture an argument with Arg.Do

`Arg.Do<T>(action)` matches any value of `T`. Each later call that matches passes its argument to the action when the call is made. The call that holds `Arg.Do` is a setup, so it is not a received call:

<!-- snippet: mocks-matchers-arg-do -->
<a id='snippet-mocks-matchers-arg-do'></a>
```cs
var seen = new List<int>();
calc.Add(Arg.Do<int>(seen.Add), 1);

calc.Add(4, 1);
calc.Add(5, 2);

seen.Should().Equal([4]);
```
<sup><a href='/samples/MocksGuide/Matchers.cs#L88-L96' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-matchers-arg-do' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Arg<T>.Do(action)` does the same in a `Setup()` call.

## Match any type argument

`Arg.AnyType` stands for any type in a type argument. It also matches inside another type, such as an array or `Func<Arg.AnyType, Exception?, string>`. A check of `ILogger.Log<TState>` uses it for the state type: `logger.Received().Log<Arg.AnyType>(LogLevel.Error, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>())`. `Arg.Is` with a predicate matches only values of its own type.

## Matchers in checks

`Received`, `DidNotReceive` and `Calls()` take the same matchers:

<!-- snippet: mocks-matchers-received -->
<a id='snippet-mocks-matchers-received'></a>
```cs
calc.Received().Add(Arg.Is<int>(x => x > 0), 2);
calc.Calls().Add(Arg<int>.Is(x => x > 0), 2).Count.Should().Be(1);
```
<sup><a href='/samples/MocksGuide/Matchers.cs#L142-L145' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-matchers-received' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->
