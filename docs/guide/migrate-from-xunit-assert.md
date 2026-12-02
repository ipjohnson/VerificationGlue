# Migrate from xunit Assert

This guide shows the `Verify` form of each common xunit `Assert` call. After reading it you can move a test class from `Assert` to `Verify`, `Check`, `Throws` and `Fail`, and keep it running on xunit.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromXunitAssert/Before`](../../samples/MigrateFromXunitAssert/Before), which uses only xunit, and [`samples/MigrateFromXunitAssert/After`](../../samples/MigrateFromXunitAssert/After), which uses VerificationGlue.

## Set up

Add the package and import the methods in each test file:

```csharp
using VerificationGlue;
using static VerificationGlue.VerifySyntax;
```

The tests stay xunit tests. `[Fact]` and `[Theory]` do not change. The [getting started page](getting-started-verify.md#xunit) has the project file.

## The rule

`Assert` has a method per kind of comparison. `Verify` takes one `bool` condition written in C#. The generator reads the condition and writes the message, so `Verify(order.Total == 40)` fails with `expected order.Total to equal 40` and the file and line. The [messages page](messages.md) shows each message.

## Equality

<!-- snippet: xunit-assert-equal-before -->
<a id='snippet-xunit-assert-equal-before'></a>
```cs
Assert.Equal(40, _order.Total);
Assert.NotEqual(0, _order.Id);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L20-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-equal-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-equal-after -->
<a id='snippet-xunit-assert-equal-after'></a>
```cs
Verify(_order.Total == 40);
Verify(_order.Id != 0);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L23-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-equal-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Equal(expected, actual)` takes the expected value first. In `Verify` the order does not matter to the message, which quotes the condition as written.

## Booleans

<!-- snippet: xunit-assert-bool-before -->
<a id='snippet-xunit-assert-bool-before'></a>
```cs
Assert.True(_order.IsPaid);
Assert.False(_order.Lines.Count == 0);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L29-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-bool-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-bool-after -->
<a id='snippet-xunit-assert-bool-after'></a>
```cs
Verify(_order.IsPaid);
Verify(_order.Lines.Count != 0);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L32-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-bool-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Null

<!-- snippet: xunit-assert-null-before -->
<a id='snippet-xunit-assert-null-before'></a>
```cs
Assert.Null(_order.Coupon);
Assert.NotNull(_order.Shipping);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L38-L41' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-null-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-null-after -->
<a id='snippet-xunit-assert-null-after'></a>
```cs
Verify(_order.Coupon is null);
Verify(_order.Shipping is not null);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L41-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-null-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

When the test uses the value after the check, `NotNull(value)` checks it and returns it, typed as non-null.

## Collections

<!-- snippet: xunit-assert-collections-before -->
<a id='snippet-xunit-assert-collections-before'></a>
```cs
Assert.Contains(10, _order.Lines);
Assert.DoesNotContain(99, _order.Lines);
Assert.Empty(cart.Items);
Assert.Equal(2, _order.Lines.Count);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L49-L54' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-collections-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-collections-after -->
<a id='snippet-xunit-assert-collections-after'></a>
```cs
Verify(_order.Lines.Contains(10));
Verify(!_order.Lines.Contains(99));
Verify(cart.Items.Count == 0);
Verify(_order.Lines.Count == 2);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L52-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-collections-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Single(items)` returns the element, and `Single(items)` does the same. `Assert.Single(items, predicate)` maps to `Single(items, predicate)`.

### Assert.All with one check

<!-- snippet: xunit-assert-all-before -->
<a id='snippet-xunit-assert-all-before'></a>
```cs
Assert.All(_order.Lines, line => Assert.True(line > 0));
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L60-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-all-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-all-after -->
<a id='snippet-xunit-assert-all-after'></a>
```cs
Verify(() => _order.Lines.All(line => line > 0));
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L63-L65' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-all-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Write `All` inside a lambda. A failure then names the index and the value of the first item that fails. With a line of 0 at index 1, the check fails with this message:

<!-- message: xunit-assert-all -->
```text
Verify failed: _order.Lines.All(line => line > 0)
  first item that fails at index 1: 0
  _order.Lines → 3 items: 10, 0, 30
  _order       → order 7
  at XunitAssertMessages.cs:29
```
<!-- endMessage -->

Without the lambda, `Verify(_order.Lines.All(line => line > 0))` in an xunit test body gives no index:

<!-- message: xunit-assert-all-plain -->
```text
Verify failed: _order.Lines.All(line => line > 0)
  expected _order.Lines.All(line => line > 0) to return true
  at XunitAssertMessages.cs:34
```
<!-- endMessage -->

### Assert.All with several checks

<!-- snippet: xunit-assert-all-checks-before -->
<a id='snippet-xunit-assert-all-checks-before'></a>
```cs
Assert.All(_order.Lines, line =>
{
    Assert.True(line > 0);
    Assert.Equal(0, line % 10);
});
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L68-L74' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-all-checks-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-all-checks-after -->
<a id='snippet-xunit-assert-all-checks-after'></a>
```cs
Verify(() => _order.Lines.All(line => line > 0 && line % 10 == 0));
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L71-L73' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-all-checks-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Join the checks with `&&` in one `All`. A failure names the index and the value of the first item that fails. It does not say which of the joined checks failed. With a line of 25 at index 1, the check fails with this message:

<!-- message: xunit-assert-all-checks -->
```text
Verify failed: _order.Lines.All(line => line > 0 && line % 10 == 0)
  first item that fails at index 1: 25
  _order.Lines → 3 items: 10, 25, 30
  _order       → order 7
  at XunitAssertMessages.cs:39
```
<!-- endMessage -->

A `foreach` with `Check` inside a `VerifyScope` reports every item that fails, and each failure shows the value of the item. It does not show the index, so two items with the same value give the same failure.

<!-- snippet: xunit-assert-all-scope-after -->
<a id='snippet-xunit-assert-all-scope-after'></a>
```cs
using (VerifyScope.Begin())
{
    foreach (var line in _order.Lines)
    {
        Check(() => line > 0);
        Check(() => line % 10 == 0);
    }
}
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L79-L88' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-all-scope-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

With the lines 10, 0 and 25, the scope fails with this message:

<!-- message: xunit-assert-all-scope -->
```text
2 checks failed

Check failed: line > 0
  line → 0
  at XunitAssertMessages.cs:48

Check failed: line % 10 == 0
  line % 10 → 5
  line      → 25
  at XunitAssertMessages.cs:49
```
<!-- endMessage -->

### Assert.Collection

`Assert.Collection` takes one inspector for each item. Check the count first, then write one `Verify` for each index.

<!-- snippet: xunit-assert-collection-before -->
<a id='snippet-xunit-assert-collection-before'></a>
```cs
Assert.Collection(
    _order.Lines,
    line => Assert.Equal(10, line),
    line => Assert.Equal(30, line));
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L80-L85' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-collection-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-collection-after -->
<a id='snippet-xunit-assert-collection-after'></a>
```cs
Verify(_order.Lines.Count == 2);
Verify(_order.Lines[0] == 10);
Verify(_order.Lines[1] == 30);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L94-L98' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-collection-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The count check fails first when the count is wrong, so no index is read past the end. The text of each condition holds its index, so a failure names it. With the lines 10 and 20, the check of index 1 fails with this message:

<!-- message: xunit-assert-collection -->
```text
Verify failed: _order.Lines[1] == 30
  expected _order.Lines[1] to equal 30
  at XunitAssertMessages.cs:58
```
<!-- endMessage -->

## Strings

<!-- snippet: xunit-assert-strings-before -->
<a id='snippet-xunit-assert-strings-before'></a>
```cs
Assert.StartsWith("exp", _order.Shipping);
Assert.Contains("press", _order.Shipping);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L91-L94' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-strings-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-strings-after -->
<a id='snippet-xunit-assert-strings-after'></a>
```cs
Verify(_order.Shipping.StartsWith("exp"));
Verify(_order.Shipping.Contains("press"));
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L104-L107' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-strings-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Ignore case, line endings and white space

<!-- snippet: xunit-assert-strings-ignore-before -->
<a id='snippet-xunit-assert-strings-ignore-before'></a>
```cs
Assert.Equal("order 7\r\nshipping:  EXPRESS", _order.Receipt, ignoreCase: true);
Assert.Equal("Order 7\nShipping:  express", _order.Receipt, ignoreLineEndingDifferences: true);
Assert.Equal("Order 7\r\nShipping: express", _order.Receipt, ignoreWhiteSpaceDifferences: true);
Assert.Equal("Order 7\r\nShipping:express", _order.Receipt, ignoreAllWhiteSpace: true);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L100-L105' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-strings-ignore-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-strings-ignore-after -->
<a id='snippet-xunit-assert-strings-ignore-after'></a>
```cs
Verify(string.Equals(_order.Receipt, "order 7\r\nshipping:  EXPRESS", StringComparison.OrdinalIgnoreCase));
Verify(_order.Receipt.ReplaceLineEndings("\n") == "Order 7\nShipping:  express");
Verify(Regex.Replace(_order.Receipt, "[ \t]+", " ") == "Order 7\r\nShipping: express");
Verify(Regex.Replace(_order.Receipt, "[ \t]+", "") == "Order7\r\nShipping:express");
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L113-L118' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-strings-ignore-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each ignore argument of `Assert.Equal` on two strings maps to one form:

| xunit | VerificationGlue |
| --- | --- |
| `Assert.Equal(expected, actual, ignoreCase: true)` | `Verify(string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))` |
| `Assert.Equal(expected, actual, ignoreLineEndingDifferences: true)` | `Verify(actual.ReplaceLineEndings("\n") == expected.ReplaceLineEndings("\n"))` |
| `Assert.Equal(expected, actual, ignoreWhiteSpaceDifferences: true)` | `Verify(Regex.Replace(actual, "[ \t]+", " ") == Regex.Replace(expected, "[ \t]+", " "))` |
| `Assert.Equal(expected, actual, ignoreAllWhiteSpace: true)` | `Verify(Regex.Replace(actual, "[ \t]+", "") == Regex.Replace(expected, "[ \t]+", ""))` |

When the expected value is a literal, write it in the replaced form and leave out its call, as the sample does. For two ignore arguments in one call, apply both replacements to each side. Add `StringComparison.OrdinalIgnoreCase` to compare the replaced strings without case.

`ReplaceLineEndings` also turns the rarer line separators, such as U+2028, into `\n`. xunit treats more characters than spaces and tabs as horizontal white space, such as the no-break space. The pattern `[\t\p{Zs}]+` matches all of them except U+180E, U+200B and U+FEFF.

At tier 3 and in `Verify(() => ...)`, a failed check of any of these forms shows where the two strings first differ, as [Strings](messages.md#strings) shows. For a replacement, the lines show the replaced strings.

## Types

<!-- snippet: xunit-assert-types-before -->
<a id='snippet-xunit-assert-types-before'></a>
```cs
Assert.IsAssignableFrom<Order>(order);
var paid = Assert.IsType<PaidOrder>(order);
Assert.Equal(8, paid.Id);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L113-L117' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-types-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-types-after -->
<a id='snippet-xunit-assert-types-after'></a>
```cs
Is<Order>(order);
var paid = IsExactly<PaidOrder>(order);
Verify(paid.Id == 8);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L126-L130' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-types-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.IsType<T>` becomes `IsExactly<T>(value)`. Both pass only when the type of the value is exactly `T`, and both return the value as a `T`. `Assert.IsAssignableFrom<T>` becomes `Is<T>(value)`, which also passes for a type derived from `T`. Each one fails for null, and its message names the expected type and the actual type.

## Ranges

<!-- snippet: xunit-assert-range-before -->
<a id='snippet-xunit-assert-range-before'></a>
```cs
Assert.InRange(_order.Total, 1, 100);
Assert.True(_order.Total > 10);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L123-L126' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-range-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-range-after -->
<a id='snippet-xunit-assert-range-after'></a>
```cs
Verify(_order.Total is >= 1 and <= 100);
Verify(_order.Total > 10);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L136-L139' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-range-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Precision and tolerance

<!-- snippet: xunit-assert-precision-before -->
<a id='snippet-xunit-assert-precision-before'></a>
```cs
Assert.Equal(4.0, _order.Tax, 6);
Assert.Equal(4.0, _order.Tax, 6, MidpointRounding.AwayFromZero);
Assert.Equal(2m, _order.Discount, 2);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L132-L136' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-precision-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-precision-after -->
<a id='snippet-xunit-assert-precision-after'></a>
```cs
Verify(Math.Abs(_order.Tax - 4.0) <= 0.0000005);
Verify(Math.Abs(_order.Discount - 2m) <= 0.005m);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L145-L148' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-precision-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-tolerance-before -->
<a id='snippet-xunit-assert-tolerance-before'></a>
```cs
Assert.Equal(4.0, _order.Tax, 0.01);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L138-L140' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-tolerance-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-tolerance-after -->
<a id='snippet-xunit-assert-tolerance-after'></a>
```cs
Verify(Math.Abs(_order.Tax - 4.0) <= 0.01);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L150-L152' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-tolerance-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-dates-before -->
<a id='snippet-xunit-assert-dates-before'></a>
```cs
Assert.Equal(Placed, _order.PlacedAt, TimeSpan.FromSeconds(1));
Assert.Equal(new DateTimeOffset(Placed, TimeSpan.Zero), _order.PaidAt, TimeSpan.FromMinutes(5));
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L146-L149' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-dates-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-dates-after -->
<a id='snippet-xunit-assert-dates-after'></a>
```cs
Verify((_order.PlacedAt - Placed).Duration() <= TimeSpan.FromSeconds(1));
Verify((_order.PaidAt - new DateTimeOffset(Placed, TimeSpan.Zero)).Duration() <= TimeSpan.FromMinutes(5));
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L158-L161' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-dates-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Compare the difference with a tolerance. Each precision and tolerance overload of `Assert.Equal` maps to one form:

| xunit | VerificationGlue |
| --- | --- |
| `Assert.Equal(expected, actual, precision)` on `double`, `float` or `decimal` | `Verify(Math.Abs(actual - expected) <= t)` |
| `Assert.Equal(expected, actual, precision, rounding)` on `double` or `float` | `Verify(Math.Abs(actual - expected) <= t)` |
| `Assert.Equal(expected, actual, tolerance)` on `double` or `float` | `Verify(Math.Abs(actual - expected) <= tolerance)` |
| `Assert.Equal(expected, actual, precision)` on `DateTime` or `DateTimeOffset`, with a `TimeSpan` precision | `Verify((actual - expected).Duration() <= precision)` |

The overloads with an `int` precision round both values to that many decimal places and compare the results. The `MidpointRounding` argument picks how they round. A tolerance `t` of half a unit in the last place accepts nearly the same values: `0.0000005` for a precision of 6, and `0.005m` for a precision of 2. The two checks differ only for values close to a rounding boundary. A tolerance does not depend on where the boundaries fall, so the `rounding` argument has no counterpart.

`Duration` gives the difference without its sign, so the order of the two dates does not matter. The same form works for two `TimeSpan` values.

At tier 3 and in `Verify(() => ...)`, a failed check of either form adds a line that says how far apart the values were and what the tolerance was, as [Tolerances](messages.md#tolerances) shows. Analyzer [VG0004](../diagnostics/VG0004.md) warns about `==` on `double` and `float`, and its code fix writes the comparison in the first form.

## Messages

<!-- snippet: xunit-assert-message-before -->
<a id='snippet-xunit-assert-message-before'></a>
```cs
Assert.True(_order.Total > 10, $"order {_order.Id} is too small");
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L155-L157' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-message-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-message-after -->
<a id='snippet-xunit-assert-message-after'></a>
```cs
Verify(_order.Total > 10, $"order {_order.Id} is too small");
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L167-L169' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-message-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The holes of the interpolated message run only when the check fails.

## Exceptions

<!-- snippet: xunit-assert-throws-before -->
<a id='snippet-xunit-assert-throws-before'></a>
```cs
var error = Assert.Throws<InvalidOperationException>(() => cart.Checkout());
Assert.Equal("The cart is empty.", error.Message);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L165-L168' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-throws-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-throws-after -->
<a id='snippet-xunit-assert-throws-after'></a>
```cs
var error = Throws<InvalidOperationException>(() => cart.Checkout());
Verify(error.Message == "The cart is empty.");
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L177-L180' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-throws-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Throws<T>` passes only for exactly `T`, and `ThrowsExactly<T>` does the same. `Throws<T>` also passes for an exception derived from `T`, as `Assert.ThrowsAny<T>` does. `Assert.ThrowsAsync<T>` maps to `ThrowsExactlyAsync<T>` in the same way.

## Async exceptions

<!-- snippet: xunit-assert-throws-async-before -->
<a id='snippet-xunit-assert-throws-async-before'></a>
```cs
var timeout = await Assert.ThrowsAsync<TimeoutException>(() => client.GetAsync("/orders/7"));
Assert.Contains("/orders/7", timeout.Message);
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L176-L179' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-throws-async-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-throws-async-after -->
<a id='snippet-xunit-assert-throws-async-after'></a>
```cs
var timeout = await ThrowsAsync<TimeoutException>(() => client.GetAsync("/orders/7"));
Verify(timeout.Message.Contains("/orders/7"));
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L188-L191' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-throws-async-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Several checks at once

<!-- snippet: xunit-assert-multiple-before -->
<a id='snippet-xunit-assert-multiple-before'></a>
```cs
Assert.Multiple(
    () => Assert.Equal(40, _order.Total),
    () => Assert.Equal("express", _order.Shipping),
    () => Assert.Equal(2, _order.Lines.Count));
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L185-L190' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-multiple-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-multiple-after -->
<a id='snippet-xunit-assert-multiple-after'></a>
```cs
using (VerifyScope.Begin())
{
    Check(_order.Total == 40);
    Check(_order.Shipping == "express");
    Check(_order.Lines.Count == 2);
}
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L197-L204' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-multiple-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Check` records each failure, and the scope reports them all when it ends. The [Check guide](check.md) explains scopes.

## Explicit failure

<!-- snippet: xunit-assert-fail-before -->
<a id='snippet-xunit-assert-fail-before'></a>
```cs
switch (shipping)
{
    case "express":
        return 1;
    case "standard":
        return 5;
}

Assert.Fail($"no shipping option named {shipping}");
return 0;
```
<sup><a href='/samples/MigrateFromXunitAssert/Before/OrderTests.cs#L201-L212' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-fail-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: xunit-assert-fail-after -->
<a id='snippet-xunit-assert-fail-after'></a>
```cs
switch (shipping)
{
    case "express":
        return 1;
    case "standard":
        return 5;
}

throw Fail($"no shipping option named {shipping}");
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L215-L225' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-fail-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Fail(message)` becomes `Fail(message)`. `Fail` always throws. Its return type is `VerifyException`, so `throw Fail(...)` ends a method that returns a value, and the compiler needs no `return` after it. `Fail` throws inside a `VerifyScope` too. With the option `pickup`, the method fails with this message:

<!-- message: xunit-assert-fail -->
```text
Fail: no shipping option named pickup
  at XunitAssertMessages.cs:71
```
<!-- endMessage -->

## Get captured values

An xunit test method runs through reflection, so its checks give tier 2 messages. To see the value of each part of a condition, move the checks into a `[Verify]` method in a `partial` class, turn tier 3 on, and call the method from the test. The [tiers guide](tiers.md) explains how.
