# Migrate from Shouldly

This guide shows the VerificationGlue form of each common Shouldly call. After reading it you can move a test class from Shouldly to the [fluent checks](fluent-checks.md), with a code fix for the common calls, and write the calls that have no counterpart in another form.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromShouldly/Before`](../../samples/MigrateFromShouldly/Before), which uses Shouldly 4.3.0, and [`samples/MigrateFromShouldly/After`](../../samples/MigrateFromShouldly/After), which uses VerificationGlue.

## Set up

Add the `VerificationGlue` package and keep Shouldly while you move. Import the checks in each test file:

```csharp
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;
```

The tests stay tests of the same framework. `[Fact]` and `[Theory]` do not change. The [getting started page](getting-started-verify.md#xunit) has the project file.

## Move a project in three commands

The `VerificationGlue.Migrate` package holds the analyzer and code fix that rewrite Shouldly calls. Add it for the move, run its fix over the project, and remove it, so the project does not load the migration analyzers after the move. Run the commands in the directory of the test project, which references Shouldly and VerificationGlue:

```shell
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGX0001 --severity info
dotnet remove package VerificationGlue.Migrate
```

`dotnet format analyzers` applies the code fix of each [VGX0001](../diagnostics/VGX0001.md) the analyzer reports and saves the files. `--severity info` is needed because VGX0001 is an `Info` diagnostic. Fix all in the IDE does the same while the package is referenced. The package is a development dependency, so `dotnet add package` gives its reference `PrivateAssets="all"` and it never flows to a project that references the test project.

## Let the code fix rewrite the common calls

With Shouldly, VerificationGlue and VerificationGlue.Migrate referenced, the IDE reports [VGX0001](../diagnostics/VGX0001.md) on each Shouldly call that a VerificationGlue check can replace. Its code fix writes the call as that check and adds the using directives. Apply it to a document, a project or the solution with fix all.

The fix rewrites a call only when the new check fails on every value on which the Shouldly call fails. A CI spec runs each rewrite and its Shouldly call on the same values, including null, `NaN`, empty strings and other case, and fails when a rewrite passes where Shouldly fails. Some rewrites fail where Shouldly passed, so run the tests after the fix:

- `ShouldStartWith`, `ShouldEndWith` and `ShouldContain` on a string ignore case unless the call passes `Case.Sensitive`. `StartWith`, `EndWith` and `Contain` compare ordinally.
- `BeAssignableTo<T>()` fails on null, where Shouldly passes.
- A comparison with `NaN` fails. Shouldly orders `NaN` before every number.

When every call in a file is rewritten, remove `using Shouldly;`.

The pairs below show what the fix writes.

## Values

<!-- snippet: shouldly-values-before -->
<a id='snippet-shouldly-values-before'></a>
```cs
_order.Total.ShouldBe(40, "the lines are 10 and 30");
_order.Id.ShouldNotBe(0);
_order.Coupon.ShouldBeNull();
_order.Shipping.ShouldNotBeNull();
_order.IsPaid.ShouldBeTrue();
```
<sup><a href='/samples/MigrateFromShouldly/Before/OrderTests.cs#L14-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-values-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-values-after -->
<a id='snippet-shouldly-values-after'></a>
```cs
_order.Total.Should().Be(40, "the lines are 10 and 30");
_order.Id.Should().NotBe(0);
_order.Coupon.Should().BeNull();
_order.Shipping.Should().NotBeNull();
_order.IsPaid.Should().BeTrue();
```
<sup><a href='/samples/MigrateFromShouldly/After/OrderTests.cs#L15-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-values-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A custom message becomes the `because` argument, which the failure shows.

## Numbers

<!-- snippet: shouldly-numbers-before -->
<a id='snippet-shouldly-numbers-before'></a>
```cs
_order.Total.ShouldBeGreaterThan(10);
_order.Total.ShouldBeInRange(1, 100);
_order.Tax.ShouldBe(4.0, 0.001);
_order.Discount.ShouldBePositive();
```
<sup><a href='/samples/MigrateFromShouldly/Before/OrderTests.cs#L26-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-numbers-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-numbers-after -->
<a id='snippet-shouldly-numbers-after'></a>
```cs
_order.Total.Should().BeGreaterThan(10);
_order.Total.Should().BeInRange(1, 100);
_order.Tax.Should().BeApproximately(4.0, 0.001);
_order.Discount.Should().BePositive();
```
<sup><a href='/samples/MigrateFromShouldly/After/OrderTests.cs#L27-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-numbers-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`ShouldBe(expected, tolerance)` becomes `BeApproximately(expected, tolerance)` on a `decimal`, and on a `double` whose expected value is a finite constant. Both pass when the difference is at most the tolerance.

## Strings

<!-- snippet: shouldly-strings-before -->
<a id='snippet-shouldly-strings-before'></a>
```cs
_order.Shipping.ShouldBe("express");
_order.Shipping.ShouldStartWith("exp");
_order.Shipping.ShouldEndWith("press");
_order.Shipping.ShouldContain("pre");
_order.Coupon.ShouldBeNullOrEmpty();
```
<sup><a href='/samples/MigrateFromShouldly/Before/OrderTests.cs#L37-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-strings-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-strings-after -->
<a id='snippet-shouldly-strings-after'></a>
```cs
_order.Shipping.Should().Be("express");
_order.Shipping.Should().StartWith("exp");
_order.Shipping.Should().EndWith("press");
_order.Shipping.Should().Contain("pre");
_order.Coupon.Should().BeNullOrEmpty();
```
<sup><a href='/samples/MigrateFromShouldly/After/OrderTests.cs#L38-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-strings-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Collections

<!-- snippet: shouldly-collections-before -->
<a id='snippet-shouldly-collections-before'></a>
```cs
var cart = new Cart();
cart.Items.ShouldBeEmpty();
cart.Items.Add(10);

cart.Items.ShouldContain(10);
_order.Lines.ShouldBe(new[] { 10, 30 });
_order.Lines.ShouldNotBeEmpty();
var line = _order.Lines.Where(amount => amount > 20).ShouldHaveSingleItem();
line.ShouldBe(30);
```
<sup><a href='/samples/MigrateFromShouldly/Before/OrderTests.cs#L49-L59' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-collections-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-collections-after -->
<a id='snippet-shouldly-collections-after'></a>
```cs
var cart = new Cart();
cart.Items.Should().BeEmpty();
cart.Items.Add(10);

cart.Items.Should().Contain(10);
_order.Lines.Should().Equal(new[] { 10, 30 });
_order.Lines.Should().NotBeEmpty();
var line = _order.Lines.Where(amount => amount > 20).Should().ContainSingle().Which;
line.Should().Be(30);
```
<sup><a href='/samples/MigrateFromShouldly/After/OrderTests.cs#L50-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-collections-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`ShouldBe` on two sequences compares the items in order, and so does `Equal`. `ShouldHaveSingleItem()` returns the item, and `ContainSingle().Which` does the same.

## Dictionaries

<!-- snippet: shouldly-dictionaries-before -->
<a id='snippet-shouldly-dictionaries-before'></a>
```cs
var stock = new Dictionary<string, int> { ["A-1"] = 3, ["B-2"] = 0 };

stock.ShouldContainKey("A-1");
stock.ShouldNotContainKey("C-3");
```
<sup><a href='/samples/MigrateFromShouldly/Before/OrderTests.cs#L65-L70' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-dictionaries-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-dictionaries-after -->
<a id='snippet-shouldly-dictionaries-after'></a>
```cs
var stock = new Dictionary<string, int> { ["A-1"] = 3, ["B-2"] = 0 };

stock.Should().ContainKey("A-1");
stock.Should().NotContainKey("C-3");
```
<sup><a href='/samples/MigrateFromShouldly/After/OrderTests.cs#L66-L71' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-dictionaries-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Both find a key with the dictionary's own comparer.

## Types

<!-- snippet: shouldly-types-before -->
<a id='snippet-shouldly-types-before'></a>
```cs
Order order = new PaidOrder(8, 40, [40], "standard");

var paid = order.ShouldBeOfType<PaidOrder>();
paid.Id.ShouldBe(8);
order.ShouldBeAssignableTo<Order>();
```
<sup><a href='/samples/MigrateFromShouldly/Before/OrderTests.cs#L76-L82' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-types-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-types-after -->
<a id='snippet-shouldly-types-after'></a>
```cs
Order order = new PaidOrder(8, 40, [40], "standard");

var paid = order.Should().BeOfType<PaidOrder>().Which;
paid.Id.Should().Be(8);
order.Should().BeAssignableTo<Order>();
```
<sup><a href='/samples/MigrateFromShouldly/After/OrderTests.cs#L77-L83' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-types-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`BeOfType<T>()` passes only for exactly `T`, as `ShouldBeOfType<T>()` does. `BeAssignableTo<T>()` also passes for a derived type.

## Exceptions

<!-- snippet: shouldly-exceptions-before -->
<a id='snippet-shouldly-exceptions-before'></a>
```cs
var cart = new Cart();

var error = Should.Throw<InvalidOperationException>(() => cart.Checkout());
error.Message.ShouldBe("The cart is empty.");
```
<sup><a href='/samples/MigrateFromShouldly/Before/OrderTests.cs#L88-L93' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-exceptions-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-exceptions-after -->
<a id='snippet-shouldly-exceptions-after'></a>
```cs
var cart = new Cart();

var error = Throws<InvalidOperationException>(() => cart.Checkout());
error.Message.Should().Be("The cart is empty.");
```
<sup><a href='/samples/MigrateFromShouldly/After/OrderTests.cs#L89-L94' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-exceptions-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Throws<T>` passes for `T` and for an exception derived from it, as `Should.Throw<T>` does. It returns the exception.

## Async exceptions

<!-- snippet: shouldly-async-exceptions-before -->
<a id='snippet-shouldly-async-exceptions-before'></a>
```cs
var client = new Client();

var timeout = await Should.ThrowAsync<TimeoutException>(() => client.GetAsync("/orders/7"));
timeout.Message.ShouldStartWith("/orders/7");
```
<sup><a href='/samples/MigrateFromShouldly/Before/OrderTests.cs#L99-L104' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-async-exceptions-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-async-exceptions-after -->
<a id='snippet-shouldly-async-exceptions-after'></a>
```cs
var client = new Client();

var timeout = await ThrowsAsync<TimeoutException>(() => client.GetAsync("/orders/7"));
timeout.Message.Should().StartWith("/orders/7");
```
<sup><a href='/samples/MigrateFromShouldly/After/OrderTests.cs#L100-L105' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-async-exceptions-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An exception thrown before the task is returned counts as thrown by the task under both.

## Calls with no counterpart

The code fix leaves these calls alone. Each row gives the form to write by hand.

| Shouldly | VerificationGlue | Section |
| --- | --- | --- |
| `ShouldBe(expected, StringCompareShould.IgnoreCase)`, and `ShouldNotContain` on a string without `Case.Sensitive` | `Should().BeTrue()` or `Should().BeFalse()` on a comparison with `StringComparison.OrdinalIgnoreCase` | [Strings without case](#strings-without-case) |
| `ShouldBe(expected, ignoreOrder: true)` | `Equal` on the two sequences in order | [Sequences in any order](#sequences-in-any-order) |
| `ShouldContain(item)` and `ShouldNotContain(item)` on a collection typed as an interface | `Should().Contain(item)` when the collection compares with `Equals` | [Collections typed as an interface](#collections-typed-as-an-interface) |
| `ShouldAllBe`, `ShouldContain(predicate)`, `ShouldBeOneOf`, `ShouldMatch` | `Should().BeTrue()` on `All`, `Any`, a pattern or `Regex.IsMatch` | [Predicates](#predicates) |
| `ShouldSatisfyAllConditions` | Fluent checks inside a `VerifyScope` | [Several checks at once](#several-checks-at-once) |
| `ShouldBe(expected, tolerance)` on a `DateTime`, `DateTimeOffset` or `TimeSpan` | `Should().BeTrue()` on a comparison of the difference and `Duration()` | [Dates and times](#dates-and-times) |
| `Should.NotThrow` | `NotThrow()` on an `Action` | [Nothing thrown](#nothing-thrown) |
| `ShouldBeEquivalentTo` | `VerifyEquivalent(actual, expected)` | [Compare two values with VerifyEquivalent](verify-equivalent.md) |
| `ShouldBe` on a `float` with a tolerance | `actual.Should().BeApproximately(expected, tolerance)` | |
| `ShouldBe` and `ShouldNotBe` on a type that implements `IComparable`, on `object` or on an interface | `Should().Be(expected)`, which uses `Equals`, when `Equals` and `CompareTo` agree for the type | |
| `ShouldNotStartWith`, `ShouldNotEndWith`, `ShouldBeInOrder`, `ShouldBeUnique`, `ShouldBeSubsetOf`, `ShouldCompleteIn`, `ShouldMatchApproved` | `Should().BeTrue()` on the condition, or `VerifySnapshot` for an approved file | [Compare with a snapshot](compare-with-a-snapshot.md) |

[VGX0001](../diagnostics/VGX0001.md#calls-the-fix-leaves-alone) gives the reason the fix leaves each call alone.

### Strings without case

<!-- snippet: shouldly-case-before -->
<a id='snippet-shouldly-case-before'></a>
```cs
_order.Shipping.ShouldBe("EXPRESS", StringCompareShould.IgnoreCase);
_order.Shipping.ShouldNotContain("X1");
```
<sup><a href='/samples/MigrateFromShouldly/Before/NoCounterpartTests.cs#L16-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-case-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-case-after -->
<a id='snippet-shouldly-case-after'></a>
```cs
string.Equals(_order.Shipping, "EXPRESS", StringComparison.OrdinalIgnoreCase).Should().BeTrue();
_order.Shipping.Contains("X1", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
```
<sup><a href='/samples/MigrateFromShouldly/After/NoCounterpartTests.cs#L18-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-case-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Sequences in any order

<!-- snippet: shouldly-order-before -->
<a id='snippet-shouldly-order-before'></a>
```cs
_order.Lines.ShouldBe(new[] { 30, 10 }, ignoreOrder: true);
```
<sup><a href='/samples/MigrateFromShouldly/Before/NoCounterpartTests.cs#L25-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-order-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-order-after -->
<a id='snippet-shouldly-order-after'></a>
```cs
_order.Lines.Order().ToList().Should().Equal(new[] { 30, 10 }.Order());
```
<sup><a href='/samples/MigrateFromShouldly/After/NoCounterpartTests.cs#L27-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-order-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Order()` sorts both sides, so `Equal` compares them item by item in the same order. On C# 12, the `IOrderedEnumerable<T>` that `Order()` returns gets the checks of any value, so `ToList()` gives the collection checks. On C# 13 and later, `ToList()` is not needed.

### Collections typed as an interface

<!-- snippet: shouldly-interfaces-before -->
<a id='snippet-shouldly-interfaces-before'></a>
```cs
_order.Lines.ShouldContain(10);
_order.Lines.ShouldNotContain(99);
```
<sup><a href='/samples/MigrateFromShouldly/Before/NoCounterpartTests.cs#L33-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-interfaces-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-interfaces-after -->
<a id='snippet-shouldly-interfaces-after'></a>
```cs
_order.Lines.Should().Contain(10);
_order.Lines.Should().NotContain(99);
```
<sup><a href='/samples/MigrateFromShouldly/After/NoCounterpartTests.cs#L35-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-interfaces-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Shouldly calls the collection's own `Contains`. `Contain` compares each item with `Equals`. The two agree for a list or an array. They differ for a set with its own comparer, such as `new HashSet<string>(StringComparer.OrdinalIgnoreCase)`.

### Predicates

<!-- snippet: shouldly-predicates-before -->
<a id='snippet-shouldly-predicates-before'></a>
```cs
_order.Lines.ShouldAllBe(line => line > 0);
_order.Lines.ShouldContain(line => line > 20);
_order.Total.ShouldBeOneOf(40, 50);
_order.Shipping.ShouldMatch("^ex");
```
<sup><a href='/samples/MigrateFromShouldly/Before/NoCounterpartTests.cs#L42-L47' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-predicates-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-predicates-after -->
<a id='snippet-shouldly-predicates-after'></a>
```cs
_order.Lines.All(line => line > 0).Should().BeTrue();
_order.Lines.Any(line => line > 20).Should().BeTrue();
(_order.Total is 40 or 50).Should().BeTrue();
Regex.IsMatch(_order.Shipping, "^ex").Should().BeTrue();
```
<sup><a href='/samples/MigrateFromShouldly/After/NoCounterpartTests.cs#L44-L49' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-predicates-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Several checks at once

<!-- snippet: shouldly-all-conditions-before -->
<a id='snippet-shouldly-all-conditions-before'></a>
```cs
_order.ShouldSatisfyAllConditions(
    () => _order.Total.ShouldBe(40),
    () => _order.Shipping.ShouldBe("express"));
```
<sup><a href='/samples/MigrateFromShouldly/Before/NoCounterpartTests.cs#L53-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-all-conditions-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-all-conditions-after -->
<a id='snippet-shouldly-all-conditions-after'></a>
```cs
using (VerifyScope.Begin())
{
    _order.Total.Should().Be(40);
    _order.Shipping.Should().Be("express");
}
```
<sup><a href='/samples/MigrateFromShouldly/After/NoCounterpartTests.cs#L55-L61' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-all-conditions-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Inside a `VerifyScope` a failed fluent check records its failure and the test goes on, and the scope reports every failure when it ends. In `VerificationGlue.Tests`, `[SoftChecks]` on a test, a class or the assembly does the same for each test without a `using` block. [Soft checks in a VerifyScope](check.md) explains scopes.

### Dates and times

<!-- snippet: shouldly-dates-before -->
<a id='snippet-shouldly-dates-before'></a>
```cs
_order.PlacedAt.ShouldBe(Placed, TimeSpan.FromSeconds(1));
```
<sup><a href='/samples/MigrateFromShouldly/Before/NoCounterpartTests.cs#L63-L65' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-dates-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-dates-after -->
<a id='snippet-shouldly-dates-after'></a>
```cs
((_order.PlacedAt - Placed).Duration() <= TimeSpan.FromSeconds(1)).Should().BeTrue();
```
<sup><a href='/samples/MigrateFromShouldly/After/NoCounterpartTests.cs#L67-L69' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-dates-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Nothing thrown

<!-- snippet: shouldly-not-throw-before -->
<a id='snippet-shouldly-not-throw-before'></a>
```cs
var cart = new Cart();
cart.Items.Add(10);

Should.NotThrow(() => cart.Checkout());
```
<sup><a href='/samples/MigrateFromShouldly/Before/NoCounterpartTests.cs#L71-L76' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-not-throw-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: shouldly-not-throw-after -->
<a id='snippet-shouldly-not-throw-after'></a>
```cs
var cart = new Cart();
cart.Items.Add(10);

Action checkout = () => cart.Checkout();
checkout.Should().NotThrow();
```
<sup><a href='/samples/MigrateFromShouldly/After/NoCounterpartTests.cs#L75-L81' title='Snippet source file'>snippet source</a> | <a href='#snippet-shouldly-not-throw-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->
