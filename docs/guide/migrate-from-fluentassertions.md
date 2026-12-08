# Migrate from FluentAssertions

This guide moves a test class from FluentAssertions to the [fluent checks](fluent-checks.md) of VerificationGlue. For the calls the two libraries share, the move is a change of one using directive. After reading it you can move those calls, and write the calls that have no counterpart in another form.

The samples come from two test projects that CI builds and runs: [`samples/MigrateFromFluentAssertions/Before`](../../samples/MigrateFromFluentAssertions/Before), which uses FluentAssertions 7.2.2, and [`samples/MigrateFromFluentAssertions/After`](../../samples/MigrateFromFluentAssertions/After), which uses VerificationGlue. Their `OrderTests.cs` files hold the same test code. `test/Docs.Specs/MigrationSampleSpecs.cs` fails when the two differ in anything but their using directives.

## Change the using directive

Add the `VerificationGlue` package and replace the FluentAssertions namespace:

<!-- snippet: fluentassertions-using-before -->
<a id='snippet-fluentassertions-using-before'></a>
```cs
using FluentAssertions;
```
<sup><a href='/samples/MigrateFromFluentAssertions/Before/OrderTests.cs#L1-L3' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-using-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: fluentassertions-using-after -->
<a id='snippet-fluentassertions-using-after'></a>
```cs
using VerificationGlue.Fluent;
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/OrderTests.cs#L1-L3' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-using-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The tests stay tests of the same framework. `[Fact]` and `[Theory]` do not change. The [getting started page](getting-started-verify.md#xunit) has the project file.

A failed check throws a `VerifyException` whose message gives the check's text, the file and line, the actual value and the expected value. [Check values with Should()](fluent-checks.md) shows the message of each check.

## The calls that keep their form

Each block below compiles under both libraries and passes under both.

### Values

<!-- snippet: fluentassertions-values -->
<a id='snippet-fluentassertions-values'></a>
```cs
_order.Total.Should().Be(40, "the lines are {0} and {1}", 10, 30);
_order.Id.Should().NotBe(0);
_order.Coupon.Should().BeNull();
_order.Shipping.Should().NotBeNull();
_order.IsPaid.Should().BeTrue();
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/OrderTests.cs#L16-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-values' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`because` and `becauseArgs` work as they do in FluentAssertions. The reason is formatted only when the check fails.

### Numbers

<!-- snippet: fluentassertions-numbers -->
<a id='snippet-fluentassertions-numbers'></a>
```cs
_order.Total.Should().BeGreaterThan(10).And.BeLessThanOrEqualTo(100);
_order.Total.Should().BeInRange(1, 100);
_order.Tax.Should().BeApproximately(4.0, 0.001);
_order.Discount.Should().BePositive();
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/OrderTests.cs#L28-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-numbers' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Strings

<!-- snippet: fluentassertions-strings -->
<a id='snippet-fluentassertions-strings'></a>
```cs
_order.Shipping.Should().Be("express");
_order.Shipping.Should().StartWith("exp").And.EndWith("press");
_order.Shipping.Should().Contain("pre").And.HaveLength(7);
_order.Coupon.Should().BeNullOrEmpty();
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/OrderTests.cs#L39-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-strings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Collections

<!-- snippet: fluentassertions-collections -->
<a id='snippet-fluentassertions-collections'></a>
```cs
_order.Lines.Should().HaveCount(2);
_order.Lines.Should().Contain(10).And.NotContain(99);
_order.Lines.Should().Equal([10, 30]);
_order.Lines.Where(line => line > 20).Should().ContainSingle().Which.Should().Be(30);
_order.Lines.Should().OnlyContain(line => line > 0).And.Contain(line => line > 20);
new Cart().Items.Should().BeEmpty();
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/OrderTests.cs#L50-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-collections' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Dictionaries

<!-- snippet: fluentassertions-dictionaries -->
<a id='snippet-fluentassertions-dictionaries'></a>
```cs
var stock = new Dictionary<string, int> { ["A-1"] = 3, ["B-2"] = 0 };

stock.Should().ContainKey("A-1").And.NotContainKey("C-3");
stock.Should().HaveCount(2);
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/OrderTests.cs#L63-L68' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-dictionaries' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Types

<!-- snippet: fluentassertions-types -->
<a id='snippet-fluentassertions-types'></a>
```cs
Order order = new PaidOrder(8, 40, [40], "standard");

order.Should().BeOfType<PaidOrder>().Which.Id.Should().Be(8);
order.Should().BeAssignableTo<Order>();
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/OrderTests.cs#L74-L79' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-types' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Exceptions

<!-- snippet: fluentassertions-exceptions -->
<a id='snippet-fluentassertions-exceptions'></a>
```cs
var cart = new Cart();
Action checkout = () => cart.Checkout();

checkout.Should().Throw<InvalidOperationException>().WithMessage("*empty*");
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/OrderTests.cs#L85-L90' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-exceptions' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Async exceptions

<!-- snippet: fluentassertions-async-exceptions -->
<a id='snippet-fluentassertions-async-exceptions'></a>
```cs
var client = new Client();
Func<Task> get = () => client.GetAsync("/orders/7");

await get.Should().ThrowAsync<TimeoutException>().WithMessage("/orders/7*");
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/OrderTests.cs#L96-L101' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-async-exceptions' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

[The first set of calls](../design/fluent-checks.md#the-first-set-of-calls) lists every call the fluent checks share with FluentAssertions.

## Where the same call behaves differently

The comparison suite runs each shared call under both libraries. [Known differences from FluentAssertions](fluentassertions-differences.md) lists each case whose outcome differs and the reason. Three of them change a test that moves:

- `WithMessage` compares case. Match the case of the message.
- `Throw<T>()` does not look inside an `AggregateException`. Write `Throw<AggregateException>().WithInnerException<T>()`.
- A collection has no `BeSameAs`, `NotBeSameAs`, `BeOfType` or `BeAssignableTo`, so `items.Should().BeSameAs(other)` does not compile. Write `((object)items).Should().BeSameAs(other)`.

`OnlyContain` and `Contain(predicate)` take a `Func<T, bool>` and have no `becauseArgs`, so the failure can show the predicate's text. A call that passes `becauseArgs` to them does not compile, or shows a string argument as the predicate. Write the reason with an interpolated string.

The compiler also reports a check whose argument has another type than the subject, such as `count.Should().Be("3")`, with error CS1503.

## Calls with no counterpart

These FluentAssertions calls have no fluent check. Each row gives the form to write instead.

| FluentAssertions | VerificationGlue | Section |
| --- | --- | --- |
| `BeEquivalentTo` and `NotBeEquivalentTo` on an object or a collection | `VerifyEquivalent(actual, expected)` | [Equivalence](#equivalence) |
| `AllSatisfy`, `Match`, `Satisfy` | A fluent check in a `foreach`, or a fluent check of the value the predicate tests | [Predicates](#predicates) |
| `new AssertionScope()` | `VerifyScope.Begin()`, with the same fluent checks inside | [Several checks at once](#several-checks-at-once) |
| `BeCloseTo` and the other date and time checks, except the four that compare order | `Should().BeTrue()` on a comparison of the difference and `Duration()` | [Dates and times](#dates-and-times) |
| `BeEquivalentTo`, `StartWithEquivalentOf` and the other string checks that ignore case | `Should().BeTrue()` on a comparison with `StringComparison.OrdinalIgnoreCase` | [Strings without case](#strings-without-case) |
| `BeInAscendingOrder` and the other order checks | `items.SequenceEqual(items.Order()).Should().BeTrue()` | |
| `Monitor` and `Raise` | `MonitorEvent` | [Observe events](observe-events.md) |
| `ExecutionTime` and `CompleteWithinAsync` | `(watch.Elapsed < limit).Should().BeTrue()` after a `Stopwatch` times the call | |
| XML and JSON checks, and custom assertions written against FluentAssertions' extension points | A custom check on the struct `Should()` returns | [Custom checks](../design/fluent-checks.md#custom-checks) |

### Equivalence

<!-- snippet: fluentassertions-equivalent-before -->
<a id='snippet-fluentassertions-equivalent-before'></a>
```cs
_order.Should().BeEquivalentTo(new { Id = 7, Total = 40, Shipping = "express" });
```
<sup><a href='/samples/MigrateFromFluentAssertions/Before/NoCounterpartTests.cs#L17-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-equivalent-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: fluentassertions-equivalent-after -->
<a id='snippet-fluentassertions-equivalent-after'></a>
```cs
VerifyEquivalent(_order, new { Id = 7, Total = 40, Shipping = "express" });
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/NoCounterpartTests.cs#L18-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-equivalent-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`VerifyEquivalent` compares the members the two values share, as `BeEquivalentTo` does. [Compare two values with VerifyEquivalent](verify-equivalent.md) gives its options, such as `Unordered` and `Ignore`.

### Predicates

<!-- snippet: fluentassertions-predicates-before -->
<a id='snippet-fluentassertions-predicates-before'></a>
```cs
_order.Lines.Should().AllSatisfy(line => line.Should().BeGreaterThan(0));
_order.Total.Should().Match(total => total % 10 == 0);
```
<sup><a href='/samples/MigrateFromFluentAssertions/Before/NoCounterpartTests.cs#L25-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-predicates-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: fluentassertions-predicates-after -->
<a id='snippet-fluentassertions-predicates-after'></a>
```cs
foreach (var line in _order.Lines)
{
    line.Should().BeGreaterThan(0);
}

(_order.Total % 10).Should().Be(0);
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/NoCounterpartTests.cs#L26-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-predicates-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`AllSatisfy`, `Match` and `Satisfy` are not in the first set. A fluent check inside a `foreach` shows the value of the item that fails. `OnlyContain` and `Contain(predicate)` keep their names, as [Collections](#collections) shows.

### Several checks at once

<!-- snippet: fluentassertions-scope-before -->
<a id='snippet-fluentassertions-scope-before'></a>
```cs
using (new AssertionScope())
{
    _order.Total.Should().Be(40);
    _order.Shipping.Should().Be("express");
}
```
<sup><a href='/samples/MigrateFromFluentAssertions/Before/NoCounterpartTests.cs#L34-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-scope-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: fluentassertions-scope-after -->
<a id='snippet-fluentassertions-scope-after'></a>
```cs
using (VerifyScope.Begin())
{
    _order.Total.Should().Be(40);
    _order.Shipping.Should().Be("express");
}
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/NoCounterpartTests.cs#L39-L45' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-scope-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Inside a `VerifyScope` a failed fluent check records its failure and the test goes on, and the scope reports every failure when it ends. In `VerificationGlue.Tests`, `[SoftChecks]` on a test, a class or the assembly does the same for each test without a `using` block. [Soft checks in a VerifyScope](check.md) explains scopes.

### Dates and times

`BeAfter`, `BeBefore`, `BeOnOrAfter` and `BeOnOrBefore` become `BeGreaterThan`, `BeLessThan`, `BeGreaterThanOrEqualTo` and `BeLessThanOrEqualTo`. `BeCloseTo` has no fluent check, so it becomes a comparison of the difference:

<!-- snippet: fluentassertions-dates-before -->
<a id='snippet-fluentassertions-dates-before'></a>
```cs
_order.PlacedAt.Should().BeCloseTo(Placed, TimeSpan.FromSeconds(1));
_order.PlacedAt.Should().BeAfter(Placed.AddDays(-1));
```
<sup><a href='/samples/MigrateFromFluentAssertions/Before/NoCounterpartTests.cs#L46-L49' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-dates-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: fluentassertions-dates-after -->
<a id='snippet-fluentassertions-dates-after'></a>
```cs
((_order.PlacedAt - Placed).Duration() <= TimeSpan.FromSeconds(1)).Should().BeTrue();
_order.PlacedAt.Should().BeGreaterThan(Placed.AddDays(-1));
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/NoCounterpartTests.cs#L51-L54' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-dates-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Strings without case

<!-- snippet: fluentassertions-case-before -->
<a id='snippet-fluentassertions-case-before'></a>
```cs
_order.Shipping.Should().BeEquivalentTo("EXPRESS");
_order.Shipping.Should().StartWithEquivalentOf("EXP");
```
<sup><a href='/samples/MigrateFromFluentAssertions/Before/NoCounterpartTests.cs#L55-L58' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-case-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: fluentassertions-case-after -->
<a id='snippet-fluentassertions-case-after'></a>
```cs
string.Equals(_order.Shipping, "EXPRESS", StringComparison.OrdinalIgnoreCase).Should().BeTrue();
_order.Shipping.StartsWith("EXP", StringComparison.OrdinalIgnoreCase).Should().BeTrue();
```
<sup><a href='/samples/MigrateFromFluentAssertions/After/NoCounterpartTests.cs#L60-L63' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluentassertions-case-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Keep FluentAssertions in a test project for now

A file can keep `using FluentAssertions;` while others move, because the using directive decides which `Should()` a file calls. Move one file at a time, and do not import both namespaces in one file.

FluentAssertions 8 needs a paid licence for commercial use. FluentAssertions 7 is under the Apache 2.0 licence.
