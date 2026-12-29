# Migrate from xunit Assert

This guide shows the fluent check for each common xunit `Assert` call. After reading it you can move a test class from `Assert` to fluent checks, `Throws` and `Fail`, and keep it running on xunit.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromXunitAssert/Before`](../../samples/MigrateFromXunitAssert/Before), which uses only xunit, and [`samples/MigrateFromXunitAssert/After`](../../samples/MigrateFromXunitAssert/After), which uses VerificationGlue.

## Set up

Add the package and import the checks in each test file:

```csharp
using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;
```

The tests stay xunit tests. `[Fact]` and `[Theory]` do not change. The [getting started page](getting-started-verify.md#xunit) has the project file.

## Move a project in three commands

The `VerificationGlue.Migrate` package holds the analyzer and code fix that rewrite `Assert` calls. Add it for the move, run its fix over the project, and remove it, so the project does not load the migration analyzers after the move. Run the commands in the directory of the test project, which references xunit and VerificationGlue:

```shell
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGX0002 --severity info
dotnet remove package VerificationGlue.Migrate
```

`dotnet format analyzers` applies the code fix of each [VGX0002](../diagnostics/VGX0002.md) the analyzer reports and saves the files. `--severity info` is needed because VGX0002 is an `Info` diagnostic. Fix all in the IDE does the same while the package is referenced.

The fix rewrites `Assert.Equal`, `NotEqual`, `True`, `False`, `Null`, `NotNull`, `IsType`, `IsAssignableFrom`, the exception checks, `Contains`, `DoesNotContain`, `Empty`, `NotEmpty`, `Single`, `StartsWith`, `EndsWith`, `InRange`, `Skip`, `SkipWhen` and `SkipUnless`. It rewrites a call only when the new check fails on every value on which the `Assert` call fails. A CI spec runs each rewrite and its `Assert` call on the same values and fails when a rewrite passes where `Assert` fails. [VGX0002](../diagnostics/VGX0002.md) lists each rewrite, the few that fail where `Assert` passed, and the reason the fix leaves each other call alone.

The fix leaves these calls for a hand edit. The sections below show the form to write:

- `Contains`, `DoesNotContain`, `StartsWith` and `EndsWith` on a string without `StringComparison.Ordinal`. xunit compares them under the current culture, and the fluent checks compare ordinally. Write the fluent check when an ordinal comparison is what the test means, as in [Strings](#strings).
- `Contains` and `DoesNotContain` on a collection typed as an interface or on a set, and any call with a comparer or a predicate.
- `Contains` on a dictionary whose value the test reads. Write `ContainKey`, then read the value from the dictionary.
- `Equal` on sequences other than arrays and `List<T>` values, `Equal` with a precision, and `Equal` with a tolerance on `float`. [Precision and tolerance](#precision-and-tolerance) shows the forms.
- `Equal` with an ignore option on two strings, as in [Ignore case, line endings and white space](#ignore-case-line-endings-and-white-space).
- `All`, `Collection`, `Equivalent`, `Multiple`, `Matches` and `Fail`, as in [Assert.All with one check](#assertall-with-one-check), [Assert.Collection](#assertcollection), [Several checks at once](#several-checks-at-once) and [Explicit failure](#explicit-failure). `Assert.Equivalent(expected, actual)` maps to `VerifyEquivalent(actual, expected)`, as [Compare two values with VerifyEquivalent](verify-equivalent.md) shows.
- `Skip`, `SkipWhen` and `SkipUnless` in a project that does not reference `VerificationGlue.Tests`. [Migrate from xunit](migrate-from-xunit.md#skipped-tests) shows the `Skip` calls.

The fix rewrites only `Assert` calls. It writes `Assert.Null(Record.Exception(action))` as `Record.Exception(action).Should().BeNull()`, which still uses xunit's `Record`. Replace `Record` by hand, as [Record.Exception](#recordexception) describes.

When every call in a file is rewritten, remove `using Xunit;` if the file uses nothing else from it.

## The rule

`Assert` has a method per kind of comparison, and so do the fluent checks. `Should()` returns the checks that fit the type of the value. The compiler passes the check's text, so `_order.Total.Should().Be(40)` fails with that text, the file and line, the actual value and the expected value. A condition that no fluent check fits takes `Should().BeTrue()`. [Check values with Should()](fluent-checks.md) lists every check and its message.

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
_order.Total.Should().Be(40);
_order.Id.Should().NotBe(0);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L24-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-equal-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Equal(expected, actual)` takes the expected value first. A fluent check starts from the actual value and takes the expected value as its argument.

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
_order.IsPaid.Should().BeTrue();
_order.Lines.Should().NotBeEmpty();
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L33-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-bool-after' title='Start of snippet'>anchor</a></sup>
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
_order.Coupon.Should().BeNull();
_order.Shipping.Should().NotBeNull();
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L42-L45' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-null-after' title='Start of snippet'>anchor</a></sup>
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
_order.Lines.Should().Contain(10);
_order.Lines.Should().NotContain(99);
cart.Items.Should().BeEmpty();
_order.Lines.Should().HaveCount(2);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L53-L58' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-collections-after' title='Start of snippet'>anchor</a></sup>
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
foreach (var line in _order.Lines)
{
    line.Should().BeGreaterThan(0);
}
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L64-L69' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-all-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The loop stops at the first item that fails. With a line of 0 at index 1, it fails with this message, which gives the value of the item but not its index:

<!-- message: xunit-assert-all -->
```text
check     line.Should().BeGreaterThan(0)
at        XunitAssertMessages.cs:30
actual    line = 0
expected  greater than 0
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
foreach (var line in _order.Lines)
{
    line.Should().BeGreaterThan(0);
    (line % 10).Should().Be(0);
}
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L75-L81' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-all-checks-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Write each check in the loop. The failure names the check that failed and gives its value. With a line of 25 at index 1, the loop fails with this message:

<!-- message: xunit-assert-all-checks -->
```text
check     line % 10.Should().Be(0)
at        XunitAssertMessages.cs:39
actual    line % 10 = 5
expected  0
detail    5 more than expected
```
<!-- endMessage -->

Inside a `VerifyScope`, the loop goes on after a failed check, and the scope reports every item that fails. Each failure shows the value of the item. It does not show the index, so two items with the same value give the same failure.

<!-- snippet: xunit-assert-all-scope-after -->
<a id='snippet-xunit-assert-all-scope-after'></a>
```cs
using (VerifyScope.Begin())
{
    foreach (var line in _order.Lines)
    {
        line.Should().BeGreaterThan(0);
        (line % 10).Should().Be(0);
    }
}
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L87-L96' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-all-scope-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

With the lines 10, 0 and 25, the scope fails with this message:

<!-- message: xunit-assert-all-scope -->
```text
2 checks failed

check     line.Should().BeGreaterThan(0)
at        XunitAssertMessages.cs:49
actual    line = 0
expected  greater than 0

check     line % 10.Should().Be(0)
at        XunitAssertMessages.cs:50
actual    line % 10 = 5
expected  0
detail    5 more than expected
```
<!-- endMessage -->

### Assert.Collection

`Assert.Collection` takes one inspector for each item. Check the count first, then write one check for each index.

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
_order.Lines.Should().HaveCount(2);
_order.Lines[0].Should().Be(10);
_order.Lines[1].Should().Be(30);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L102-L106' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-collection-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The count check fails first when the count is wrong, so no index is read past the end. The text of each check holds its index, so a failure names it. With the lines 10 and 20, the check of index 1 fails with this message:

<!-- message: xunit-assert-collection -->
```text
check     _order.Lines[1].Should().Be(30)
at        XunitAssertMessages.cs:59
actual    _order.Lines[1] = 20
expected  30
detail    10 less than expected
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
_order.Shipping.Should().StartWith("exp");
_order.Shipping.Should().Contain("press");
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L112-L115' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-strings-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.StartsWith`, `EndsWith`, `Contains` and `DoesNotContain` on a string compare under the current culture unless the call passes a `StringComparison`. `StartWith`, `EndWith`, `Contain` and `NotContain` compare ordinally. The two agree on most text. They differ on combining marks and ignorable characters: under `en-US`, `"e\u0301x"` does not start with `"e"`, and `"a\u00ADb"` contains `"ab"`. The code fix rewrites only the calls that pass `StringComparison.Ordinal`.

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
string.Equals(_order.Receipt, "order 7\r\nshipping:  EXPRESS", StringComparison.OrdinalIgnoreCase).Should().BeTrue();
_order.Receipt.ReplaceLineEndings("\n").Should().Be("Order 7\nShipping:  express");
Regex.Replace(_order.Receipt, "[ \t]+", " ").Should().Be("Order 7\r\nShipping: express");
Regex.Replace(_order.Receipt, "[ \t]+", "").Should().Be("Order7\r\nShipping:express");
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L121-L126' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-strings-ignore-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each ignore argument of `Assert.Equal` on two strings maps to one form:

| xunit | VerificationGlue |
| --- | --- |
| `Assert.Equal(expected, actual, ignoreCase: true)` | `string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase).Should().BeTrue()` |
| `Assert.Equal(expected, actual, ignoreLineEndingDifferences: true)` | `actual.ReplaceLineEndings("\n").Should().Be(expected.ReplaceLineEndings("\n"))` |
| `Assert.Equal(expected, actual, ignoreWhiteSpaceDifferences: true)` | `Regex.Replace(actual, "[ \t]+", " ").Should().Be(Regex.Replace(expected, "[ \t]+", " "))` |
| `Assert.Equal(expected, actual, ignoreAllWhiteSpace: true)` | `Regex.Replace(actual, "[ \t]+", "").Should().Be(Regex.Replace(expected, "[ \t]+", ""))` |

When the expected value is a literal, write it in the replaced form and leave out its call, as the sample does. For two ignore arguments in one call, apply both replacements to each side. Add `StringComparison.OrdinalIgnoreCase` to compare the replaced strings without case.

`ReplaceLineEndings` also turns the rarer line separators, such as U+2028, into `\n`. xunit treats more characters than spaces and tabs as horizontal white space, such as the no-break space. The pattern `[\t\p{Zs}]+` matches all of them except U+180E, U+200B and U+FEFF.

A failed `Be` on two strings gives the first index where they differ, as [Check a string](fluent-checks.md#check-a-string) shows. For a replacement, the message shows the replaced strings. The form that ignores case gives only the value `false`.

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
paid.Id.Should().Be(8);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L134-L138' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-types-after' title='Start of snippet'>anchor</a></sup>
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
_order.Total.Should().BeInRange(1, 100);
_order.Total.Should().BeGreaterThan(10);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L144-L147' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-range-after' title='Start of snippet'>anchor</a></sup>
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
_order.Tax.Should().BeApproximately(4.0, 0.0000005);
_order.Discount.Should().BeApproximately(2m, 0.005m);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L153-L156' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-precision-after' title='Start of snippet'>anchor</a></sup>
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
_order.Tax.Should().BeApproximately(4.0, 0.01);
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L158-L160' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-tolerance-after' title='Start of snippet'>anchor</a></sup>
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
((_order.PlacedAt - Placed).Duration() <= TimeSpan.FromSeconds(1)).Should().BeTrue();
((_order.PaidAt - new DateTimeOffset(Placed, TimeSpan.Zero)).Duration() <= TimeSpan.FromMinutes(5)).Should().BeTrue();
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L166-L169' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-dates-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Compare within a tolerance. Each precision and tolerance overload of `Assert.Equal` maps to one form:

| xunit | VerificationGlue |
| --- | --- |
| `Assert.Equal(expected, actual, precision)` on `double`, `float` or `decimal` | `actual.Should().BeApproximately(expected, t)` |
| `Assert.Equal(expected, actual, precision, rounding)` on `double` or `float` | `actual.Should().BeApproximately(expected, t)` |
| `Assert.Equal(expected, actual, tolerance)` on `double` or `float` | `actual.Should().BeApproximately(expected, tolerance)` |
| `Assert.Equal(expected, actual, precision)` on `DateTime` or `DateTimeOffset`, with a `TimeSpan` precision | `((actual - expected).Duration() <= precision).Should().BeTrue()` |

The overloads with an `int` precision round both values to that many decimal places and compare the results. The `MidpointRounding` argument picks how they round. A tolerance `t` of half a unit in the last place accepts nearly the same values: `0.0000005` for a precision of 6, and `0.005m` for a precision of 2. The two checks differ only for values close to a rounding boundary. A tolerance does not depend on where the boundaries fall, so the `rounding` argument has no counterpart.

`Duration` gives the difference without its sign, so the order of the two dates does not matter. The same form works for two `TimeSpan` values.

A failed `BeApproximately` gives both values and how far apart they were, as [Check a value](fluent-checks.md#check-a-value) shows. The form for dates gives only the value `false`.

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
_order.Total.Should().BeGreaterThan(10, $"order {_order.Id} is too small");
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L175-L177' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-message-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The reason goes on the `because` line of the failure. An interpolated reason is built before the check runs. To build it only when the check fails, pass the values as `becauseArgs`: `_order.Total.Should().BeGreaterThan(10, "order {0} is too small", _order.Id)`.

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
error.Message.Should().Be("The cart is empty.");
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L185-L188' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-throws-after' title='Start of snippet'>anchor</a></sup>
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
timeout.Message.Should().Contain("/orders/7");
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L196-L199' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-throws-async-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Record.Exception

`Record.Exception` and `Record.ExceptionAsync` build while the project references `xunit.v3`. `xunit.v3.assert` does not include them, so replace them before a move to `VerificationGlue.Tests`. [Replace Record.Exception](migrate-from-xunit.md#replace-recordexception) shows the replacement when nothing is thrown, when the test expects an exception, and when only some data rows throw.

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
    _order.Total.Should().Be(40);
    _order.Shipping.Should().Be("express");
    _order.Lines.Should().HaveCount(2);
}
```
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L205-L212' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-multiple-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Inside the scope, a failed check records its failure and the test goes on. The scope reports every failure when it ends. [Soft checks in a VerifyScope](check.md) explains scopes.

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
<sup><a href='/samples/MigrateFromXunitAssert/After/OrderTests.cs#L223-L233' title='Snippet source file'>snippet source</a> | <a href='#snippet-xunit-assert-fail-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Fail(message)` becomes `Fail(message)`. `Fail` always throws. Its return type is `VerifyException`, so `throw Fail(...)` ends a method that returns a value, and the compiler needs no `return` after it. `Fail` throws inside a `VerifyScope` too. With the option `pickup`, the method fails with this message:

<!-- message: xunit-assert-fail -->
```text
Fail: no shipping option named pickup
  at XunitAssertMessages.cs:72
```
<!-- endMessage -->
