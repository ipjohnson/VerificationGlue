# Failure messages

This page shows the message each kind of failure gives. Under `VerificationGlue.Tests` a failed test also gets [a failure record](#the-failure-record-in-verificationgluetests), whose `check` section holds every line of the message, as [What each message is in the record](#what-each-message-is-in-the-record) shows.

Every message here is the real output of a check in [`samples/Messages`](../../samples/Messages) that fails on purpose. `test/Docs.Specs/MessagePageSpecs.cs` runs them and fails when this page differs from a fresh run.

## Fluent checks

A fluent check gives its text, its file and line, the actual value and the expected value. [Check values with Should()](fluent-checks.md) shows the message of each kind of call. No code is generated for a check, so the message is the same with the generator or without it, and under Native AOT.

### What replaced the tier 2 shapes

The generator used to write an interceptor for each check, which added a line for the shape of the condition. That line restated the condition in words and gave no values. The generator no longer writes them. This table gives the line each shape added and the fluent check that takes its place, which gives both values.

| Shape | The line tier 2 added | The fluent check |
|---|---|---|
| `x == y`, `x != y` | `expected x to equal y`, `expected x to not equal y` | `x.Should().Be(y)`, `x.Should().NotBe(y)` |
| `x < y`, `x <= y`, `x > y`, `x >= y` | `expected x to be less than y`, `to be at most y`, `to be greater than y`, `to be at least y` | `x.Should().BeLessThan(y)`, `BeLessThanOrEqualTo(y)`, `BeGreaterThan(y)`, `BeGreaterThanOrEqualTo(y)` |
| `x != null`, `x is not null`, `x is { }` | `x can not be null` | `x.Should().NotBeNull()` |
| `x == null`, `x is null` | `expected x to be null` | `x.Should().BeNull()` |
| `x is T`, `x is T name` | `expected x to be of type T` | `x.Should().BeAssignableTo<T>()`, or `BeOfType<T>()` for the exact type |
| Any other pattern, such as `x is { Total: > 50 }` | `expected x to match { Total: > 50 }` | A check of each member, such as `x.Total.Should().BeGreaterThan(50)`, or `Should().BeTrue()` on the condition, as [A condition with no fluent call](#a-condition-with-no-fluent-call) shows |
| `!x` | `expected x to be false` | `x.Should().BeFalse()` |
| A call that returns `bool` | `expected call to return true` | The fluent call for it, such as `s.Should().StartWith("e")` for `s.StartsWith("e")`, or `call.Should().BeTrue()` |
| `Throws<T>`, `ThrowsAsync<T>` | `expected call to throw T` | The same call. Its message gives `expected T`, the line the library writes. |
| `ThrowsExactly<T>`, `ThrowsExactlyAsync<T>` | `expected call to throw exactly T` | The same call. Its message gives `expected T` when nothing is thrown, and `expected exactly T, but U was thrown` otherwise. |
| Every call | The path from the project directory, such as `at Tests/OrderTests.cs:15` | The file name, such as `at OrderTests.cs:15` |

### A condition with no fluent call

A condition that no fluent call fits, such as a comparison that ignores case, takes `Should().BeTrue()`. The message gives the condition's text and its value, but not the values of its parts. When a part has a fluent call, check that part instead.

<!-- snippet: message-fluent-be-true -->
<a id='snippet-message-fluent-be-true'></a>
```cs
order.Shipping.Equals("EXPRESS", StringComparison.OrdinalIgnoreCase).Should().BeTrue();
```
<sup><a href='/samples/Messages/FluentMessages.cs#L107-L109' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-be-true' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-be-true -->
```text
check     order.Shipping.Equals("EXPRESS", StringComparison.OrdinalIgnoreCase).Should().BeTrue()
at        FluentMessages.cs:108
actual    order.Shipping.Equals("EXPRESS", StringComparison.OrdinalIgnoreCase) = false
expected  true
```
<!-- endMessage -->

### Because

`because` is a format string, and `becauseArgs` fill its holes:

<!-- snippet: message-fluent-because-args -->
<a id='snippet-message-fluent-because-args'></a>
```cs
order.Total.Should().Be(40, "order {0} has the wrong total", order.Id);
```
<sup><a href='/samples/Messages/FluentMessages.cs#L115-L117' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-because-args' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-because-args -->
```text
check     order.Total.Should().Be(40)
at        FluentMessages.cs:116
actual    order.Total = 30
expected  40
because   order 7 has the wrong total
detail    10 less than expected
```
<!-- endMessage -->

## Checks that return a value

`Throws`, `ThrowsExactly`, `Single`, `Is`, `IsExactly` and `NotNull` return the value they checked, so the test can go on with it. Each throws on failure, also inside a `VerifyScope`. The message gives the source text of the call, a line that says what was expected and found, and the file name and line that the compiler fills in.

### Throws

<!-- snippet: message-throws -->
<a id='snippet-message-throws'></a>
```cs
Throws<InvalidOperationException>(() => new Cart().Add(1));
```
<sup><a href='/samples/Messages/ThrowsMessages.cs#L10-L12' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-throws' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: throws -->
```text
Throws failed: () => new Cart().Add(1)
  expected InvalidOperationException
  no exception was thrown
  at ThrowsMessages.cs:11
```
<!-- endMessage -->

### ThrowsExactly

`ThrowsExactly<T>` fails for an exception derived from `T`. The message names the type that was thrown.

<!-- snippet: message-throws-exactly -->
<a id='snippet-message-throws-exactly'></a>
```cs
ThrowsExactly<ArgumentException>(() => throw new ArgumentNullException("item"));
```
<sup><a href='/samples/Messages/ThrowsMessages.cs#L17-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-throws-exactly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: throws-exactly -->
```text
ThrowsExactly failed: () => throw new ArgumentNullException("item")
  expected exactly ArgumentException, but ArgumentNullException was thrown
  at ThrowsMessages.cs:18
```
<!-- endMessage -->

### Single

`Single` returns the only item. It fails when there are no items or more than one. The message gives the count, and lists up to 10 of the items when there is more than one.

<!-- snippet: message-single -->
<a id='snippet-message-single'></a>
```cs
var line = Single(order.Lines);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L13-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-single' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: single -->
```text
Single failed: order.Lines
  expected one item, but found 2: [10, 20]
  at ValueMessages.cs:14
```
<!-- endMessage -->

With a predicate, `Single` returns the only item that matches. The message gives the count of matches, and lists up to 10 of them when more than one matches.

<!-- snippet: message-single-match -->
<a id='snippet-message-single-match'></a>
```cs
var order = Single(orders, o => o.Total > 50);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L21-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-single-match' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: single-match -->
```text
Single failed: orders, o => o.Total > 50
  expected one match, but found 0
  at ValueMessages.cs:22
```
<!-- endMessage -->

### Is

`Is<T>` returns the value as a `T`. It fails when the value is null or not a `T`, and the message names the actual type.

<!-- snippet: message-is -->
<a id='snippet-message-is'></a>
```cs
var order = Is<Order>(item);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L29-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-is' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: is -->
```text
Is failed: item
  expected Order, but it was Cart
  at ValueMessages.cs:30
```
<!-- endMessage -->

### IsExactly

`IsExactly<T>` returns the value as a `T` when its type is exactly `T`. It fails when the value is null or of any other type, including a type derived from `T`. The message names the expected type and the actual type.

<!-- snippet: message-is-exactly -->
<a id='snippet-message-is-exactly'></a>
```cs
var argument = IsExactly<ArgumentException>(error);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L37-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-is-exactly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: is-exactly -->
```text
IsExactly failed: error
  expected exactly ArgumentException, but it was ArgumentNullException
  at ValueMessages.cs:38
```
<!-- endMessage -->

### NotNull

`NotNull` returns the value when it is not null. Its message has no line beyond the expression and the location.

<!-- snippet: message-not-null-value -->
<a id='snippet-message-not-null-value'></a>
```cs
var found = NotNull(order);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L45-L47' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-not-null-value' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: not-null-value -->
```text
NotNull failed: order
  at ValueMessages.cs:46
```
<!-- endMessage -->

## VerifyEquivalent

`VerifyEquivalent(actual, expected)` compares two values member by member. The generator writes a comparer for each compared type, with no reflection, and registers it from a module initializer. `VerifyEquivalent` finds the comparer by the types of its two values. The message gives the path of each member that differs, with the expected and the found value. It lists up to 10 differences and counts the rest.

The comparer walks the public fields and properties of classes, structs and records, including those of base types. An array or a list compares its items in order, and the path gives the index of each item that differs. A dictionary compares its entries by key, and a set compares its items without order. Primitives, strings, enums, and types that implement `IEquatable<T>` and are not records compare with `Equals`. So do other collections, interfaces, types in `System` and `Microsoft` namespaces, types with no public field or property, and types the generated code cannot name, such as a private nested type. Null on one side is a difference at that path. The comparer does not follow a value that refers back to a value on its own path, and a cycle on one side only is a difference. [Compare two values with VerifyEquivalent](verify-equivalent.md) shows the messages for arrays, lists, dictionaries and sets.

<!-- snippet: message-equivalent -->
<a id='snippet-message-equivalent'></a>
```cs
var parsed = new Shipment(7, new Address("Ada", "London"), ShipmentStatus.Packed, null);
var expected = new Shipment(7, new Address("Ada", "Paris"), ShipmentStatus.Sent, new Address("Ada", "Paris"));
VerifyEquivalent(parsed, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L12-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-equivalent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: equivalent -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  To.City: expected "Paris", found "London"
  Status: expected Sent, found Packed
  ReturnTo: expected Address { Name = Ada, City = Paris }, found null
  at EquivalentMessages.cs:15
```
<!-- endMessage -->

A dictionary names the key of each value that differs, and lists each entry whose key only one side has as missing or extra. A set lists each item that only one side has:

<!-- snippet: message-equivalent-maps -->
<a id='snippet-message-equivalent-maps'></a>
```cs
var parsed = new Stock(new() { ["gift"] = 3, ["wrap"] = 1 }, ["fragile", "gift"]);
var expected = new Stock(new() { ["gift"] = 5, ["card"] = 2 }, ["gift", "express"]);
VerifyEquivalent(parsed, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L39-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-equivalent-maps' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: equivalent-maps -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  Levels["gift"]: expected 5, found 3
  Levels: missing "card": 2
  Levels: extra "wrap": 1
  Tags: missing "express"
  Tags: extra "fragile"
  at EquivalentMessages.cs:42
```
<!-- endMessage -->

Without the generator, `VerifyEquivalent` compares the two values with `Equals`. A record then still compares member by member, but a class compares by reference. The message gives both values and says that the generator registered no comparer for these types.

`VerifyEquivalent` throws inside a `VerifyScope` too. [CheckEquivalent](#checkequivalent) records the failure in the scope instead.

### CheckEquivalent

`CheckEquivalent(actual, expected)` compares as `VerifyEquivalent` does and takes the same options. It records its failure in the scope like a fluent check, so the checks after it still run. The scope lists every failure when it ends, as [Soft checks in a VerifyScope](check.md) shows:

<!-- snippet: check-equivalent -->
<a id='snippet-check-equivalent'></a>
```cs
var parsed = new Invoice(7, [new InvoiceLine("A-1", 1)], ["gift"]);
var expected = new Invoice(8, [new InvoiceLine("A-1", 2)], ["gift"]);

using (VerifyScope.Begin())
{
    CheckEquivalent(parsed, expected, options => options.Ignore(x => x.Id));
    CheckEquivalent(parsed.Tags, expected.Tags);
    parsed.Lines.Should().HaveCount(2);
}
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L102-L112' title='Snippet source file'>snippet source</a> | <a href='#snippet-check-equivalent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: check-equivalent -->
```text
2 checks failed

CheckEquivalent failed: parsed is not equivalent to expected
  Lines[0].Quantity: expected 2, found 1
  at EquivalentMessages.cs:108

check     parsed.Lines.Should().HaveCount(2)
at        EquivalentMessages.cs:110
actual    parsed.Lines = [InvoiceLine { Sku = A-1, Quantity = 1 }]
expected  count 2
detail    count 1
```
<!-- endMessage -->

## Allocations

`Allocated(() => ...)` returns the bytes that sync code allocates on the calling thread. It calls the code once to warm up, then measures it three times and returns the smallest run. It does not count what other threads allocate, but a gen2 collection that another test causes can change the result. Code that awaits can resume on another thread, so `Allocated` does not measure it. `AllocatedAsync` measures that code. [Measure allocations](measure-allocations.md) shows both and their limits, and [Allocation tests](allocation-tests.md) shows `[AllocationTest]`, which runs the test alone.

### The bytes in the message

A fluent check on the result gives the bytes as the actual value:

<!-- snippet: message-allocated -->
<a id='snippet-message-allocated'></a>
```cs
var input = "12345";
Allocated(() => input.ToCharArray()).Should().Be(0);
```
<sup><a href='/samples/Messages/AllocationMessages.cs#L11-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-allocated' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: allocated -->
```text
check     Allocated(() => input.ToCharArray()).Should().Be(0)
at        AllocationMessages.cs:13
actual    Allocated(() => input.ToCharArray()) = 40
expected  0
detail    40 more than expected
```
<!-- endMessage -->

## Benchmark checks

A check on a value that BenchmarkDotNet measured, such as `parse.Allocated`, gives the message of a fluent check and adds one `detail` line. The line gives the case, the mean and its error, the Gen0 collections for each 1,000 operations, the iterations BenchmarkDotNet kept, and the file name of BenchmarkDotNet's report, which the test attaches to its result. [Check a benchmark in a test](benchmark-tests.md) shows the tests.

These messages come from `test/VerificationGlue.Tests.Benchmarks.Fixture/CheckTests.cs`, whose tests fail on purpose. Their numbers change from run to run, so `test/VerificationGlue.Tests.Benchmarks.Specs/BenchmarkCheckSpecs.cs` compares each message here with a fresh run with every number left out.

### A value

<!-- benchmark-message: allocated -->
```text
check     parseLegacy.Allocated.Should().Be(0)
at        CheckTests.cs:63
actual    parseLegacy.Allocated = 104
expected  0
detail    104 more than expected
          ParserBenchmarks.ParseLegacy: 90.38 ns ± 48.21 ns, Gen0 0.0121 per 1,000 operations, 15 iterations; report Fixture.ParserBenchmarks-report-github.md
```
<!-- endBenchmarkMessage -->

### Two cases compared

A check that compares two cases gives a `detail` line for each. `NotAllocateMoreThan` gives the bytes of both:

<!-- benchmark-message: allocates-more -->
```text
check     parseLegacy.Should().NotAllocateMoreThan(parse)
at        CheckTests.cs:69
actual    parseLegacy = 104 bytes for each operation
expected  at most the 0 bytes of parse
detail    ParserBenchmarks.ParseLegacy: 90.38 ns ± 48.21 ns, Gen0 0.0121 per 1,000 operations, 15 iterations; report Fixture.ParserBenchmarks-report-github.md
          ParserBenchmarks.Parse: 20.44 ns ± 11.25 ns, Gen0 0 per 1,000 operations, 12 iterations; report Fixture.ParserBenchmarks-report-github.md
```
<!-- endBenchmarkMessage -->

`BeFasterThan`, `BeSlowerThan` and `NotBeSlowerThan` give what BenchmarkDotNet's statistical test found and both means with their errors. A difference the test cannot tell from noise is `not significantly different`:

<!-- benchmark-message: not-significant -->
```text
check     fast.Should().BeFasterThan(run["Fast"])
at        CheckTests.cs:40
actual    fast = not significantly different from run["Fast"]: 31.36 ns ± 16.05 ns against 31.36 ns ± 16.05 ns
expected  faster than run["Fast"] by more than 10%, Mann-Whitney at 1E-05
detail    SpeedBenchmarks.Fast: 31.36 ns ± 16.05 ns, Gen0 0 per 1,000 operations, 15 iterations; report Fixture.SpeedBenchmarks-report-github.md
          SpeedBenchmarks.Fast: 31.36 ns ± 16.05 ns, Gen0 0 per 1,000 operations, 15 iterations; report Fixture.SpeedBenchmarks-report-github.md
```
<!-- endBenchmarkMessage -->

## Events

`MonitorEvent` records each raise of an event of a real object. The checks of the monitor name the event by the text before `+=` in the subscribe lambda, and list each raise with its arguments and its sender. [Observe the events of a real object](observe-events.md) shows the monitor and each check.

### NotRaised

<!-- snippet: message-event-not-raised -->
<a id='snippet-message-event-not-raised'></a>
```cs
using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
shop.Place(new Order(7, 30, "standard"));
placed.NotRaised();
```
<sup><a href='/samples/Messages/EventMessages.cs#L11-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-event-not-raised' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: event-not-raised -->
```text
NotRaised failed: shop.OrderPlaced
  expected no raise, but found 1 raise
    [0] order 7 from Shop
  at EventMessages.cs:14
```
<!-- endMessage -->

### RaisedOnce

<!-- snippet: message-event-raised-once -->
<a id='snippet-message-event-raised-once'></a>
```cs
using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
shop.Place(new Order(7, 30, "standard"));
shop.Place(new Order(8, 45, "express"));
var order = placed.RaisedOnce();
```
<sup><a href='/samples/Messages/EventMessages.cs#L21-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-event-raised-once' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: event-raised-once -->
```text
RaisedOnce failed: shop.OrderPlaced
  expected 1 raise, but found 2 raises
    [0] order 7 from Shop
    [1] order 8 from Shop
  at EventMessages.cs:25
```
<!-- endMessage -->

With a predicate, the first line adds its text, and the message counts the raises that match. [Read a failure](observe-events.md#read-a-failure) shows it.

### Raised

<!-- snippet: message-event-raised -->
<a id='snippet-message-event-raised'></a>
```cs
using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
shop.Place(new Order(7, 30, "standard"));
var orders = placed.Raised(2);
```
<sup><a href='/samples/Messages/EventMessages.cs#L43-L47' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-event-raised' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: event-raised -->
```text
Raised failed: shop.OrderPlaced
  expected 2 raises, but found 1 raise
    [0] order 7 from Shop
  at EventMessages.cs:46
```
<!-- endMessage -->

## Helpers: the lines that called them

A failure inside a method marked `[VerifyHelper]` gives the line of the failed check after `at`, then each line that called the helper after `called from`, the innermost first. The generator writes an interceptor at each call of the helper that adds its line, so the lines appear on the JIT and under Native AOT. The checks inside the helper need no generated code. The helper can be private. [VG0012](../diagnostics/VG0012.md) reports a call whose line the generator cannot add, such as a helper passed as a delegate.

### A direct call

<!-- snippet: message-helper-direct -->
<a id='snippet-message-helper-direct'></a>
```cs
public static void Direct()
{
    var order = new Order(7, 35, "standard");
    VerifyTotal(order, 40);
}

[VerifyHelper]
internal static void VerifyTotal(Order order, int expected)
{
    order.Total.Should().Be(expected);
}
```
<sup><a href='/samples/Messages/HelperMessages.cs#L9-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-helper-direct' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: helper-direct -->
```text
check     order.Total.Should().Be(40)
at        HelperMessages.cs:19
actual    order.Total = 35
expected  40
detail    5 less than expected
          called from HelperMessages.cs:13
```
<!-- endMessage -->

### A helper that calls a helper

<!-- snippet: message-helper-nested -->
<a id='snippet-message-helper-nested'></a>
```cs
public static void Nested() => VerifyOrder(new Order(7, 35, "standard"));

[VerifyHelper]
internal static void VerifyOrder(Order order)
{
    order.Id.Should().BePositive();
    VerifyTotal(order, 40);
}
```
<sup><a href='/samples/Messages/HelperMessages.cs#L23-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-helper-nested' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: helper-nested -->
```text
check     order.Total.Should().Be(40)
at        HelperMessages.cs:19
actual    order.Total = 35
expected  40
detail    5 less than expected
          called from HelperMessages.cs:30
          called from HelperMessages.cs:24
```
<!-- endMessage -->

### An async helper

The line stays with the call after an `await` in the helper:

<!-- snippet: message-helper-async -->
<a id='snippet-message-helper-async'></a>
```cs
public static async Task Async() => await VerifySavedAsync(new Order(7, 35, "standard"));

[VerifyHelper]
internal static async Task VerifySavedAsync(Order order)
{
    await Task.Yield();
    order.Shipping.Should().Be("express");
}
```
<sup><a href='/samples/Messages/HelperMessages.cs#L34-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-helper-async' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: helper-async -->
```text
check     order.Shipping.Should().Be("express")
at        HelperMessages.cs:41
actual    order.Shipping = "standard"
expected  "express"
detail    first difference at index 0: 's' in actual, 'e' in expected
          called from HelperMessages.cs:35
```
<!-- endMessage -->

### A helper called from a lambda

The second order fails, and the message names the line of the lambda:

<!-- snippet: message-helper-lambda -->
<a id='snippet-message-helper-lambda'></a>
```cs
public static void Lambda()
{
    List<Order> orders = [new(7, 40, "standard"), new(8, 35, "standard")];
    orders.ForEach(order => VerifyTotal(order, 40));
}
```
<sup><a href='/samples/Messages/HelperMessages.cs#L45-L51' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-helper-lambda' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: helper-lambda -->
```text
check     order.Total.Should().Be(40)
at        HelperMessages.cs:19
actual    order.Total = 35
expected  40
detail    5 less than expected
          called from HelperMessages.cs:49
```
<!-- endMessage -->

## The failure record in VerificationGlue.Tests

Under `VerificationGlue.Tests`, a failed test gets one record. The terminal, the TRX report and an IDE show it as the test's message. The exception stays on the result for its stack trace. [The failure record design](../design/failure-record.md) sets out every section and limit.

A record has fixed sections in a fixed order, so a coding agent can read it as data:

| Label | What it holds |
|---|---|
| `FAILED` | The test's name, and its attempt when it has `[Retry]` or `[Repeat]` |
| `check` | Each failed check: its text, then `at` with the file and line from the record root, then `because` and `detail` |
| `message` | An assertion of another library, with the first frame in the test project |
| `error` | Any other exception, with each frame in your code from the frame that threw to the test method, and each inner exception |
| `history` | For each `CaptureValue` that a `DiffValue` compared with, each path whose value changed, with the value and the line of the capture and of each `DiffValue` |
| `tracked` | Each value of a `Track` call, as it is when the test fails, after the line that tracked it |
| `class` | The fields and auto-properties of the test class, then its static ones marked `(shared)`. A `null` line names those that are null or default. |
| `params` | The test method's parameters, then the class constructor's. A service from a project the test project references is marked `(under test)` with the folder of that project. A `[Generate]` parameter is marked `(generated)` and shows its value as it was generated. |
| `generated` | Each value that a `Generate.A<T>()`, `Many<T>` or `Populate<T>` call made in the test, after the call and the name and line of its file, as it was generated |
| `mocks` | Each `[Mock]` parameter, then each mock a field of the test class holds: each member it received calls on, and each call with its arguments and what it returned or threw |
| `fakes` | Each service that a `[Fake<TService>]` parameter replaced. A `TimeProvider` shows its current time. |
| `http` | In an app test of `VerificationGlue.Tests.AspNetCore`, each request the test's `HttpClient` sent: its method, path and query, and status, then the content type and the start of the request body and the response body |
| `cut` | The sections left out when the record reached 120 lines |
| `data` | When the test generated data: the test's seed and where it came from, the language of the data and the version of `VerificationGlue.Data` |
| `rerun` | The command that runs this test again. When the test generated data with the run's seed, it ends with `--vg-seed` and that seed, so it gives the same values. |
| `hint` | One line of advice, when something was cut or the record has no `tracked` and no `class` section |

Paths are relative to the record root, the MSBuild property `VerificationGlueRecordRoot`. It defaults to the nearest folder above the test project that holds a `.git` entry.

The console keeps a record short. A string shows 200 characters, a collection 10 items, and a member of a mock its first call, a count and its last call after 4 calls. The `check` section shows 5 checks and an exception 8 frames. The `http` section shows the latest 3 requests and 200 characters of each body. The `tracked` section shows 5 values, the `generated` section 5 values, the `class` section 20 fields and the `history` section 10 paths. Each cut says how much it left out, as in `... 4 more calls`. When anything was cut, the hint names the command that prints the whole record.

### The JSON file and the whole record

The runner also writes the whole record to `failures/<test ID>.json` under the results directory, and attaches the file to the test's result. The file holds an array with one record for each failed attempt, in order, with the sections of the console as JSON properties. Its limits are larger: 4,000 characters of a string, 100 items of a collection, 50 tracked values, 50 generated values, 200 fields, 100 calls of a member of a mock, 50 frames of an exception, 20 requests and 4,000 characters of a body. A list that left out entries ends with `{ "$cut": 7 }`, and the record's `cut` object counts the entries each section left out. A record of more than 1 MiB drops sections from the end, and `cut` names each one with `"dropped"`. A test that passes deletes the file an earlier run wrote.

For each generated value, and each `[Generate]` parameter, the file also holds the seed of its stream, the paths that its `Where` overrides set as `overridden`, each member that a rule of its plan filled as `members`, with its `path`, its `pattern` and the `reason` the generator gave, and the numbers it drew as `choices`. The `data` object holds `seed`, `runSeed` or `"fixed": true`, `culture` and `version`.

`--show-failure` prints the records of one test from that file as text, with the larger limits, and runs no test. The hint gives the command:

```sh
dotnet run --project tests/Shop.Tests -- --show-failure "Shop.OrderTests.A_refund_restores_the_total(Shop.OrderService,Shop.IClock)"
```

Pass the same `--results-directory` as the run that failed. The command exits with 1 when the folder has no record of the test.

### The output for a coding agent

When a coding agent runs the tests, the runner prints the failures and leaves out the rest. It knows an agent by a variable such as `CLAUDECODE`, `CURSOR_AGENT`, `GEMINI_CLI` or `CODEX_SANDBOX`. `src/VerificationGlue.Tests/AgentVariables.cs` lists them all. `VERIFICATIONGLUE_AGENT=1` turns the output on, and `VERIFICATIONGLUE_AGENT=0` turns it off whatever else is set.

- A failed test shows its record, with no stack trace and no captured output.
- A test that fails and then passes on a `[Retry]` attempt shows one line, `FLAKY   Fails_once  passed on attempt 2 of 3`, and no record. Its failed attempt is in the JSON file.
- A passed or skipped test shows nothing.
- The runner's own summary line counts each test once, by its last attempt: `SUMMARY 4 tests: 1 failed, 1 flaky, 2 passed, 0 skipped`.

The terminal of Microsoft.Testing.Platform still writes its own line before each record, its own summary and the list of attached files. It writes to the console through a stream of its own, so the runner cannot leave them out. Under `dotnet test`, the SDK prints the results and the runner's `FLAKY` and `SUMMARY` lines may not appear.

A test that fails and then passes on a `[Retry]` attempt gets no `FAILED` record. Outside the output for a coding agent, the terminal prints its failed attempt as `failed (try 1)`, and that record starts with `RETRIED`, because the attempt is not the test's result.

### What each message is in the record

Every message on this page has a counterpart in the record: the `check` section. The runner writes it from the `CheckFailure` on the exception's `Check` property, and not from the message's text. `test/Docs.Specs/MessagePageSpecs.Record.cs` runs each case on this page and fails when a line of its message is not in its `CheckFailure`.

| A line of the message | Its place in the `check` section |
|---|---|
| `check`, the first line of each message, such as `order.Total.Should().Be(40)` | `check`, with the call as written |
| `at FluentMessages.cs:116` | `at`, with the path from the record root in place of the file name |
| `actual` and `expected` of a fluent check | `actual`, with the subject's text before the value, and `expected` |
| `because` | `because` |
| `detail`, the lines of `Throws`, `Single`, `Is`, the equivalence differences, the bytes of `Allocated`, the raises of an event monitor and each `called from` line of a helper | `detail`, or `actual` and `expected` for a fluent check |
| `2 checks failed` at the top of a `VerifyScope` | The numbers of the checks, as in `check 1 of 2` and `check 2 of 2` |

A message that is not on this page has no `check` section when its exception has no `CheckFailure`. That is the case for a `VerifyException` that a custom check creates with only a message, and for an assertion of another library. The record shows such an exception in its `error` or `message` section, with its type, its message and its frames.

### A failed check

The test runs `OrderService` from the `Orders` project with a mock clock:

<!-- snippet: record-check -->
<a id='snippet-record-check'></a>
```cs
[VerifyTest]
public void A_refund_restores_the_total(OrderService orders, [Mock] IClock clock)
{
    clock.Now.Returns(Nine);
    var cart = new Cart();
    cart.Prices.AddRange([10, 20]);

    var order = orders.Create(cart);
    orders.ApplyDiscount(order, 0.1m);
    orders.RefundDiscount(order);

    order.Total.Should().Be(30, "a refund restores the total");
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderTests.cs#L12-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-check' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- record: A_refund_restores_the_total -->
```text
FAILED  A_refund_restores_the_total
  check     order.Total.Should().Be(30)
  at        samples/FailureRecords/Orders.Tests/OrderTests.cs:24
  actual    order.Total = 27.0
  expected  30
  because   a refund restores the total
  detail    3.0 less than expected
  class     Nine (shared) = "2026-11-17T09:00:00.0000000+00:00"
  params    orders = OrderService (under test)    project samples/FailureRecords/Orders
            clock = mock of IClock
  mocks     clock  IClock.Now  2 calls
              1  returned "2026-11-17T09:00:00.0000000+00:00"
              2  returned "2026-11-17T09:00:00.0000000+00:00"
  rerun     dotnet run --project samples/FailureRecords/Orders.Tests -- --filter-uid "Orders.Tests.OrderTests.A_refund_restores_the_total(Orders.OrderService,Orders.IClock)"
```
<!-- endRecord -->

### A check of every item

`OnlyContain` shows the predicate as written, and the index and value of the first item that does not match it:

<!-- snippet: record-only-contain -->
<a id='snippet-record-only-contain'></a>
```cs
[VerifyTest]
public void A_refund_leaves_every_total_round(OrderService orders, [Mock] IClock clock)
{
    clock.Now.Returns(Nine);
    List<Order> placed = [];
    foreach (var price in new[] { 10, 20, 30 })
    {
        var cart = new Cart();
        cart.Prices.Add(price);
        placed.Add(orders.Create(cart));
    }

    orders.ApplyDiscount(placed[1], 0.1m);
    orders.RefundDiscount(placed[1]);

    var totals = placed.Select(order => order.Total).ToList();
    totals.Should().OnlyContain(total => total % 10 == 0, "a refund restores the total");
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderTests.cs#L38-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-only-contain' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- record: A_refund_leaves_every_total_round -->
```text
FAILED  A_refund_leaves_every_total_round
  check     totals.Should().OnlyContain(total => total % 10 == 0)
  at        samples/FailureRecords/Orders.Tests/OrderTests.cs:55
  actual    totals = [10, 18.0, 30]
  expected  only items matching total => total % 10 == 0
  because   a refund restores the total
  detail    item at index 1 does not match: 18.0
  class     Nine (shared) = "2026-11-17T09:00:00.0000000+00:00"
  params    orders = OrderService (under test)    project samples/FailureRecords/Orders
            clock = mock of IClock
  mocks     clock  IClock.Now  4 calls
              1  returned "2026-11-17T09:00:00.0000000+00:00"
              2  returned "2026-11-17T09:00:00.0000000+00:00"
              3  returned "2026-11-17T09:00:00.0000000+00:00"
              4  returned "2026-11-17T09:00:00.0000000+00:00"
  rerun     dotnet run --project samples/FailureRecords/Orders.Tests -- --filter-uid "Orders.Tests.OrderTests.A_refund_leaves_every_total_round(Orders.OrderService,Orders.IClock)"
```
<!-- endRecord -->

### An exception in the code under test

The `error` section keeps the frame in `OrderService`, where the exception was thrown, and the frame of the test that called it:

<!-- snippet: record-error -->
<a id='snippet-record-error'></a>
```cs
[VerifyTest]
public void An_empty_cart_cannot_be_ordered(OrderService orders, [Mock] IClock clock)
{
    var order = orders.Create(new Cart());

    order.Total.Should().Be(0);
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderTests.cs#L28-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-error' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- record: An_empty_cart_cannot_be_ordered -->
```text
FAILED  An_empty_cart_cannot_be_ordered
  error     System.InvalidOperationException: An order needs at least one price.
  at        samples/FailureRecords/Orders/OrderService.cs:32  Orders.OrderService.Create
  at        samples/FailureRecords/Orders.Tests/OrderTests.cs:32  Orders.Tests.OrderTests.An_empty_cart_cannot_be_ordered
  class     Nine (shared) = "2026-11-17T09:00:00.0000000+00:00"
  params    orders = OrderService (under test)    project samples/FailureRecords/Orders
            clock = mock of IClock
  mocks     clock  IClock  no calls
  rerun     dotnet run --project samples/FailureRecords/Orders.Tests -- --filter-uid "Orders.Tests.OrderTests.An_empty_cart_cannot_be_ordered(Orders.OrderService,Orders.IClock)"
```
<!-- endRecord -->

### A local that the test tracks

`Track(order)` adds the order to the record, with the line that tracked it, and returns it. The record writes a reference type as it is when the test fails, and a value type as it was at the call.

`CaptureValue(order)` writes the order as JSON at the call, keeps it in the running test, and returns it. `DiffValue(order)` writes it again and returns an `IReadOnlyList<ValueChange>`, one for each path whose value changed since the capture. A `ValueChange` has the `Path`, such as `Total`, and the `Captured` and `Current` values as JSON text. A path that one side does not have holds `(none)`. The list is empty when nothing changed. `DiffValue` does not change the capture, so each call compares with it. When the test fails, the `history` section shows each changed path with its value at the capture and at each `DiffValue`, and the line of each call. The record keeps the capture and the latest 19 `DiffValue` calls. A captured value does not appear in `tracked`, so call `Track` too when you want it there.

A capture is kept by the type of the value. Pass a key to keep two captures of one type apart, as in `CaptureValue(order, "before")` and `DiffValue(order, "before")`. The key can be any value, such as a string or an `int`. The `history` section labels a keyed capture `Order["before"].Total`. Capturing the same key again replaces the capture. `DiffValue` with no capture of its key throws an `InvalidOperationException`, such as `DiffValue<Order>("before") found no CaptureValue<Order>("before") in this test.` A capture made in a helper that the test awaits is found by a `DiffValue` in the test body.

A test calls `Track`, `CaptureValue` and `DiffValue` with no `using`. Each throws an `InvalidOperationException` when no test is running.

<!-- snippet: record-track -->
<a id='snippet-record-track'></a>
```cs
[VerifyTest]
public void A_refund_restores_the_discounted_total(OrderService orders, [Mock] IClock clock)
{
    var cart = new Cart();
    cart.Prices.AddRange([10, 20]);
    var order = orders.Create(cart);
    Track(order);
    CaptureValue(order);
    order.Total.Should().Be(30);

    orders.ApplyDiscount(order, 0.1m);
    orders.RefundDiscount(order);
    DiffValue(order);
    order.Total.Should().Be(30, "a refund restores the total");
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderHistoryTests.cs#L10-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-track' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- record: A_refund_restores_the_discounted_total -->
```text
FAILED  A_refund_restores_the_discounted_total
  check     order.Total.Should().Be(30)
  at        samples/FailureRecords/Orders.Tests/OrderHistoryTests.cs:24
  actual    order.Total = 27.0
  expected  30
  because   a refund restores the total
  detail    3.0 less than expected
  history   Order.Total  30 at line 18, 27.0 at line 23
  tracked   order (line 17) = { "Id": 1, "Total": 27.0 }
  params    orders = OrderService (under test)    project samples/FailureRecords/Orders
            clock = mock of IClock
  mocks     clock  IClock.Now  2 calls
              1  returned "0001-01-01T00:00:00.0000000+00:00"
              2  returned "0001-01-01T00:00:00.0000000+00:00"
  rerun     dotnet run --project samples/FailureRecords/Orders.Tests -- --filter-uid "Orders.Tests.OrderHistoryTests.A_refund_restores_the_discounted_total(Orders.OrderService,Orders.IClock)"
```
<!-- endRecord -->

`CaptureValue` and `DiffValue` have these limits:

- A method named `CaptureValue` or `DiffValue` on the test class hides the one the package imports. Call `TrackSyntax.CaptureValue` there.
- A member marked `[DoNotWrite]` or `[Redact]` never shows as changed, because its written value does not change.
- A change past the cut of the JSON file's limits, such as item 101 of a list or the end of a string past 4,000 characters, is not reported.
- The record shows the line of each `DiffValue`, and not which check first saw a change.

A failure shows the state of the test class with no annotation. A `partial` class gets a generated implementation that reads its fields directly, including a primary constructor parameter that a member uses. A class that is not `partial` is read through `[UnsafeAccessor]` methods. Such a class cannot show a primary constructor parameter, a field of a type that only the class can name, or, on .NET 8, a field of a generic base class. The `class` section names those as `not readable`. A field that holds a mock shows as `mock of IClock`, and the `mocks` section lists its calls.

### Generated data

A `[Generate]` parameter and each `Generate.A<T>()` call draw their values from the test's seed. The record shows each value as it was generated, so a test that changed it afterwards still shows what it was given. The runner makes each value again from the numbers it drew, and only when the test fails, so a test that passes pays one list entry for each value. A value that `Generate.Populate` filled was made by the test, so the record shows it as it is when the test fails, and says `as it is now`.

<!-- snippet: record-generated -->
<a id='snippet-record-generated'></a>
```cs
[VerifyTest]
public void A_refund_restores_the_total_of_any_items(OrderService orders, [Mock] IClock clock, [Generate] Item item)
{
    var other = Generate.A<Item>();
    var cart = new Cart();
    cart.Prices.AddRange([item.Price, other.Price]);

    var order = orders.Create(cart);
    orders.ApplyDiscount(order, 0.1m);
    orders.RefundDiscount(order);

    order.Total.Should().Be(item.Price + other.Price, "a refund restores the total");
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderDataTests.cs#L20-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-generated' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- record: A_refund_restores_the_total_of_any_items -->
```text
FAILED  A_refund_restores_the_total_of_any_items
  check     order.Total.Should().Be(155)
  at        samples/FailureRecords/Orders.Tests/OrderDataTests.cs:32
  actual    order.Total = 139.5
  expected  155
  because   a refund restores the total
  detail    15.5 less than expected
  params    orders = OrderService (under test)    project samples/FailureRecords/Orders
            clock = mock of IClock
            item (generated) = { "Sku": "SP-03658", "Price": 84 }
  generated Generate.A<Orders.Tests.Item>() at OrderDataTests.cs:24 =
              {
                "Sku": "MU-29545",
                "Price": 71
              }
  mocks     clock  IClock.Now  2 calls
              1  returned "0001-01-01T00:00:00.0000000+00:00"
              2  returned "0001-01-01T00:00:00.0000000+00:00"
  data      seed -69719229879989092 from run seed 81723, en, VerificationGlue.Data 1.0.0-dev
  rerun     dotnet run --project samples/FailureRecords/Orders.Tests -- --filter-uid "Orders.Tests.OrderDataTests.A_refund_restores_the_total_of_any_items(Orders.OrderService,Orders.IClock,Orders.Tests.Item)" --vg-seed 81723
  hint      add Track(...) for a local you want to see here
```
<!-- endRecord -->

The `data` line says the test's seed came from the run seed 81723. Without `--vg-seed`, a run picks a random seed and prints it at the end. With `[Seed(81723)]` on the test, its class or the assembly, the line says `from [Seed]` and the rerun line has no `--vg-seed`, because that seed does not depend on the run.

A value that breaks a rule, from `Validity.Invalid`, `Invalid()`, `Breaks(rule)` or a case of `Generate.EachInvalid<T>()`, adds a line after it that names the member and the rule, such as `invalid   Customer.Email breaks [EmailAddress]`. The JSON file holds it as `broken`, with `path`, `rule`, `from` and `text`.

### The requests of an app test

An app test's `HttpClient` records each request it sends. The `http` section lists them. Here the app returned a `Location` that names `/order/1` and not `/orders/1`:

<!-- snippet: record-http -->
<a id='snippet-record-http'></a>
```cs
[WebApp<OrdersApiEntry>]
public partial class OrderApiTests
{
    [VerifyTest]
    public async Task A_new_order_can_be_read_at_its_location(HttpClient client)
    {
        var created = await client.PostAsJsonAsync("/orders", new { Prices = new[] { 10, 20 } });
        var read = await client.GetAsync(created.Headers.Location);

        read.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderApiTests.cs#L12-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-http' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- record: A_new_order_can_be_read_at_its_location -->
```text
FAILED  A_new_order_can_be_read_at_its_location
  check     read.StatusCode.Should().Be(OK)
  at        samples/FailureRecords/Orders.Tests/OrderApiTests.cs:22
  actual    read.StatusCode = NotFound
  expected  OK
  params    client = HttpClient
  http      1  POST /orders  201 Created
              request   application/json; charset=utf-8  {"prices":[10,20]}
              response  application/json; charset=utf-8  {"id":1,"total":30}
            2  GET /order/1  404 Not Found
  rerun     dotnet run --project samples/FailureRecords/Orders.Tests -- --filter-uid "Orders.Tests.OrderApiTests.A_new_order_can_be_read_at_its_location(System.Net.Http.HttpClient)"
  hint      add Track(...) for a local you want to see here
```
<!-- endRecord -->

The record reads the bodies only when the test failed, so a test that passes pays one list entry for each request. A body that the test disposed, or read as a stream, can then no longer be read, and the line says `(not read: the content was disposed)` or gives the reason. `GetFromJsonAsync` and `GetStringAsync` dispose their response. To see a response body in the record, send the request with `GetAsync` or `PostAsJsonAsync` and read the body from the response. A request that threw shows `threw` and the exception in place of the status.

The records are the real output of [`samples/FailureRecords`](../../samples/FailureRecords), whose tests fail on purpose. `test/Docs.Specs/FailureRecordPageSpecs.cs` runs them with `--vg-seed 81723` and fails when this page differs from a fresh run.
