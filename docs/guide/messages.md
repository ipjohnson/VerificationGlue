# Failure messages

This page shows the message each kind of failure gives. After reading it you can tell from a message which tier produced it, and read the values a tier 3 message lists. Under `VerificationGlue.Tests` a failed test also gets [a failure record](#the-failure-record-in-verificationgluetests), whose `check` section holds every line of the message, as [What each message is in the record](#what-each-message-is-in-the-record) shows.

Every message here is the real output of a check in [`samples/Messages`](../../samples/Messages) that fails on purpose. `test/Docs.Specs/MessagePageSpecs.cs` runs them and fails when this page differs from a fresh run. The [tiers guide](tiers.md) explains when each tier applies.

## Tier 1: the text, file and line

A call that tier 3 does not rewrite runs the library method. Its message gives the source text of the condition, the message the call passes if any, and the file name and line that the compiler fills in. The message is the same with the generator or without it, and under Native AOT.

### What replaced the tier 2 shapes

The generator used to write an interceptor for each call, which added a line for the shape of the condition. That line restated the condition in words, and the interceptors cost build time for each call, as [the build-cost report](../research/verify-build-cost.md) measured. The generator no longer writes them. This table gives the line each shape added and what the message shows in its place. The sections below show each message as a call gives it now.

| Shape | The line tier 2 added | What the message shows now |
|---|---|---|
| `x == y`, `x != y` | `expected x to equal y`, `expected x to not equal y` | The condition, such as `Verify failed: order.Total == 40` |
| `x < y`, `x <= y`, `x > y`, `x >= y` | `expected x to be less than y`, `to be at most y`, `to be greater than y`, `to be at least y` | The condition |
| `x != null`, `x is not null`, `x is { }` | `x can not be null` | The condition |
| `x == null`, `x is null` | `expected x to be null` | The condition |
| `x is T`, `x is T name` | `expected x to be of type T` | The condition |
| Any other pattern, such as `x is { Total: > 50 }` | `expected x to match { Total: > 50 }` | The condition |
| `!x` | `expected x to be false` | The condition |
| A call that returns `bool` | `expected call to return true` | The condition |
| `Throws<T>`, `ThrowsAsync<T>` | `expected call to throw T` | `expected T`, the line the library writes |
| `ThrowsExactly<T>`, `ThrowsExactlyAsync<T>` | `expected call to throw exactly T` | `expected T` when nothing is thrown, and `expected exactly T, but U was thrown` otherwise |
| Every call | The path from the project directory, such as `at Tests/OrderTests.cs:15` | The file name, such as `at OrderTests.cs:15` |

The values that tier 2 left out are still left out. To see them, put the check in a `[Verify]` method that tier 3 rewrites, as the [tiers guide](tiers.md#get-values-with-tier-3) shows.

### Equality

<!-- snippet: message-tier1-equal -->
<a id='snippet-message-tier1-equal'></a>
```cs
Verify(order.Total == 40);
```
<sup><a href='/samples/Messages/Tier1Messages.cs#L14-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-equal' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-equal -->
```text
Verify failed: order.Total == 40
  at Tier1Messages.cs:15
```
<!-- endMessage -->

### Null checks

<!-- snippet: message-tier1-not-null -->
<a id='snippet-message-tier1-not-null'></a>
```cs
Verify(order is not null);
```
<sup><a href='/samples/Messages/Tier1Messages.cs#L22-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-not-null' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-not-null -->
```text
Verify failed: order is not null
  at Tier1Messages.cs:23
```
<!-- endMessage -->

### Comparisons

<!-- snippet: message-tier1-relational -->
<a id='snippet-message-tier1-relational'></a>
```cs
Verify(order.Total >= 50);
```
<sup><a href='/samples/Messages/Tier1Messages.cs#L30-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-relational' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-relational -->
```text
Verify failed: order.Total >= 50
  at Tier1Messages.cs:31
```
<!-- endMessage -->

### A call that returns bool

<!-- snippet: message-tier1-bool-call -->
<a id='snippet-message-tier1-bool-call'></a>
```cs
Verify(order.Shipping.StartsWith("express"));
```
<sup><a href='/samples/Messages/Tier1Messages.cs#L38-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-bool-call' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-bool-call -->
```text
Verify failed: order.Shipping.StartsWith("express")
  at Tier1Messages.cs:39
```
<!-- endMessage -->

### Patterns

<!-- snippet: message-tier1-pattern -->
<a id='snippet-message-tier1-pattern'></a>
```cs
Verify(order is Order { Total: > 50 });
```
<sup><a href='/samples/Messages/Tier1Messages.cs#L46-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-pattern' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-pattern -->
```text
Verify failed: order is Order { Total: > 50 }
  at Tier1Messages.cs:47
```
<!-- endMessage -->

### An interpolated message

The holes of the message run only when the check fails.

<!-- snippet: message-tier1-with-message -->
<a id='snippet-message-tier1-with-message'></a>
```cs
Verify(order.Total == 40, $"order {order.Id} has the wrong total");
```
<sup><a href='/samples/Messages/Tier1Messages.cs#L54-L56' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-with-message' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-with-message -->
```text
Verify failed: order.Total == 40
  order 7 has the wrong total
  at Tier1Messages.cs:55
```
<!-- endMessage -->

### Throws

<!-- snippet: message-tier1-throws -->
<a id='snippet-message-tier1-throws'></a>
```cs
Throws<InvalidOperationException>(() => new Cart().Add(1));
```
<sup><a href='/samples/Messages/Tier1Messages.cs#L61-L63' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-throws' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-throws -->
```text
Throws failed: () => new Cart().Add(1)
  expected InvalidOperationException
  no exception was thrown
  at Tier1Messages.cs:62
```
<!-- endMessage -->

### ThrowsExactly

`ThrowsExactly<T>` fails for an exception derived from `T`. The message names the type that was thrown.

<!-- snippet: message-tier1-throws-exactly -->
<a id='snippet-message-tier1-throws-exactly'></a>
```cs
ThrowsExactly<ArgumentException>(() => throw new ArgumentNullException("item"));
```
<sup><a href='/samples/Messages/Tier1Messages.cs#L68-L70' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-throws-exactly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-throws-exactly -->
```text
ThrowsExactly failed: () => throw new ArgumentNullException("item")
  expected exactly ArgumentException, but ArgumentNullException was thrown
  at Tier1Messages.cs:69
```
<!-- endMessage -->

### Single

`Single` returns the only item. It fails when there are no items or more than one. The message gives the count, and lists up to 10 of the items when there is more than one.

<!-- snippet: message-tier1-single -->
<a id='snippet-message-tier1-single'></a>
```cs
var line = Single(order.Lines);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L13-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-single' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-single -->
```text
Single failed: order.Lines
  expected one item, but found 2: [10, 20]
  at ValueMessages.cs:14
```
<!-- endMessage -->

With a predicate, `Single` returns the only item that matches. The message gives the count of matches, and lists up to 10 of them when more than one matches.

<!-- snippet: message-tier1-single-match -->
<a id='snippet-message-tier1-single-match'></a>
```cs
var order = Single(orders, o => o.Total > 50);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L21-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-single-match' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-single-match -->
```text
Single failed: orders, o => o.Total > 50
  expected one match, but found 0
  at ValueMessages.cs:22
```
<!-- endMessage -->

### Is

`Is<T>` returns the value as a `T`. It fails when the value is null or not a `T`, and the message names the actual type.

<!-- snippet: message-tier1-is -->
<a id='snippet-message-tier1-is'></a>
```cs
var order = Is<Order>(item);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L29-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-is' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-is -->
```text
Is failed: item
  expected Order, but it was Cart
  at ValueMessages.cs:30
```
<!-- endMessage -->

### IsExactly

`IsExactly<T>` returns the value as a `T` when its type is exactly `T`. It fails when the value is null or of any other type, including a type derived from `T`. The message names the expected type and the actual type.

<!-- snippet: message-tier1-is-exactly -->
<a id='snippet-message-tier1-is-exactly'></a>
```cs
var argument = IsExactly<ArgumentException>(error);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L37-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-is-exactly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-is-exactly -->
```text
IsExactly failed: error
  expected exactly ArgumentException, but it was ArgumentNullException
  at ValueMessages.cs:38
```
<!-- endMessage -->

### NotNull

`NotNull` returns the value when it is not null. Its message has no line beyond the expression and the location.

<!-- snippet: message-tier1-not-null-value -->
<a id='snippet-message-tier1-not-null-value'></a>
```cs
var found = NotNull(order);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L45-L47' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier1-not-null-value' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier1-not-null-value -->
```text
NotNull failed: order
  at ValueMessages.cs:46
```
<!-- endMessage -->

### VerifyEquivalent

`VerifyEquivalent(actual, expected)` compares two values member by member. The generator writes a comparer for each compared type, with no reflection, and an interceptor at each call that sends it to the comparer. The message gives the path of each member that differs, with the expected and the found value. It lists up to 10 differences and counts the rest.

The comparer walks the public fields and properties of classes, structs and records, including those of base types. An array or a list compares its items in order, and the path gives the index of each item that differs. A dictionary compares its entries by key, and a set compares its items without order. Primitives, strings, enums, and types that implement `IEquatable<T>` and are not records compare with `Equals`. So do other collections, interfaces, types in `System` and `Microsoft` namespaces, types with no public field or property, and types the generated code cannot name, such as a private nested type. Null on one side is a difference at that path. The comparer does not follow a value that refers back to a value on its own path, and a cycle on one side only is a difference. [Compare two values with VerifyEquivalent](verify-equivalent.md) shows the messages for arrays, lists, dictionaries and sets.

<!-- snippet: message-equivalent -->
<a id='snippet-message-equivalent'></a>
```cs
var parsed = new Shipment(7, new Address("Ada", "London"), ShipmentStatus.Packed, null);
var expected = new Shipment(7, new Address("Ada", "Paris"), ShipmentStatus.Sent, new Address("Ada", "Paris"));
VerifyEquivalent(parsed, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L11-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-equivalent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: equivalent -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  To.City: expected "Paris", found "London"
  Status: expected Sent, found Packed
  ReturnTo: expected Address { Name = Ada, City = Paris }, found null
  at EquivalentMessages.cs:14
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
<sup><a href='/samples/Messages/EquivalentMessages.cs#L38-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-equivalent-maps' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: equivalent-maps -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  Levels["gift"]: expected 5, found 3
  Levels: missing "card": 2
  Levels: extra "wrap": 1
  Tags: missing "express"
  Tags: extra "fragile"
  at EquivalentMessages.cs:41
```
<!-- endMessage -->

Without the generator, `VerifyEquivalent` compares the two values with `Equals`. A record then still compares member by member, but a class compares by reference. The message gives both values and says that the generator did not run.

`VerifyEquivalent` throws inside a `VerifyScope` too. [CheckEquivalent](#checkequivalent) records the failure in the scope instead.

## Tier 3: captured values

A `[Verify]` method in a `partial` type gets a tier 3 copy unless the project sets `VerificationGlueRewrite` to `false`. The message lists the value of each part of the condition, as it was when the condition ran. Nothing is evaluated again to build the message, except the lambda of a failed `All`, as [Collections](#collections) says.

### Values

<!-- snippet: message-tier3-values -->
<a id='snippet-message-tier3-values'></a>
```cs
[Verify]
public static void VerifyShipping(Order order)
{
    Verify(order.Shipping.StartsWith("express") && order.Lines.Count < 3);
}
```
<sup><a href='/samples/Messages/Tier3Messages.cs#L25-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-values' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-values -->
```text
Verify failed: order.Shipping.StartsWith("express") && order.Lines.Count < 3
  order.Shipping.StartsWith("express") → false
  order.Shipping                       → "standard"
  order                                → order 7
  order.Lines.Count < 3                → <not evaluated>
  order.Lines.Count                    → <not evaluated>
  order.Lines                          → <not evaluated>
  at Tier3Messages.cs:29
```
<!-- endMessage -->

### Collection values

A value that is a collection, such as an array, a list, a set, a queue or a dictionary, shows its count and its items. The items go on the same line when they fit, and one per line when they do not. The list stops after 10 items with `…`. A dictionary shows each key and its value. A collection inside a collection shows its items in brackets. A string shows as a string. The message reads the items when it is built, so a collection that the condition changed shows its items after the change.

<!-- snippet: message-tier3-collection -->
<a id='snippet-message-tier3-collection'></a>
```cs
[Verify]
public static void VerifyNoProblems(List<string> problems)
{
    Verify(problems.Count == 0);
}
```
<sup><a href='/samples/Messages/Tier3Messages.cs#L57-L63' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-collection' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-collection -->
```text
Verify failed: problems.Count == 0
  problems.Count → 2
  problems       → 2 items
                     "flowchart/a: box differs"
                     "pie/b: missing label"
  at Tier3Messages.cs:61
```
<!-- endMessage -->

A sequence that is not a collection, such as the result of `Select` or a method that uses `yield`, is not read again, because reading it could run its code. It shows its type with a note. The runtime picks the type of a LINQ result, so the name can differ under Native AOT. This case passes `new[] { 30, 45 }.Select(total => total * 2)`:

<!-- snippet: message-tier3-lazy -->
<a id='snippet-message-tier3-lazy'></a>
```cs
[Verify]
public static void VerifyNoTotals(IEnumerable<int> totals)
{
    Verify(totals.Count() == 0);
}
```
<sup><a href='/samples/Messages/Tier3Messages.cs#L65-L71' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-lazy' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-lazy -->
```text
Verify failed: totals.Count() == 0
  totals.Count() → 2
  totals         → ArraySelectIterator<Int32, Int32> (not read again, because reading it could run its code)
  at Tier3Messages.cs:69
```
<!-- endMessage -->

### The skipped side of `&&` and `||`

A part that `&&`, `||`, `?:` or `??` skipped shows `<not evaluated>`.

<!-- snippet: message-tier3-skipped -->
<a id='snippet-message-tier3-skipped'></a>
```cs
[Verify]
public static void VerifyDiscount(Order order, string? code)
{
    Verify(code != null && code.Length == 6 || order.Total > 100);
}
```
<sup><a href='/samples/Messages/Tier3Messages.cs#L33-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-skipped' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-skipped -->
```text
Verify failed: code != null && code.Length == 6 || order.Total > 100
  code != null && code.Length == 6 → false
  code != null                     → false
  code                             → null
  code.Length == 6                 → <not evaluated>
  code.Length                      → <not evaluated>
  order.Total > 100                → false
  order.Total                      → 30
  order                            → order 7
  at Tier3Messages.cs:37
```
<!-- endMessage -->

### Because

`.Because(...)` adds a reason. It works only in a tier 3 copy. Analyzer [VG0001](../diagnostics/VG0001.md) reports it anywhere else.

<!-- snippet: message-tier3-because -->
<a id='snippet-message-tier3-because'></a>
```cs
[Verify]
public static void VerifyTotal(Order order)
{
    Verify(order.Total - Discount(order) == 25).Because("orders over 20 get 10 off");
}
```
<sup><a href='/samples/Messages/Tier3Messages.cs#L41-L47' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-because' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-because -->
```text
Verify failed: order.Total - Discount(order) == 25
  order.Total - Discount(order) → 30
  order.Total                   → 30
  order                         → order 7
  Discount(order)               → 0
  because orders over 20 get 10 off
  at Tier3Messages.cs:45
```
<!-- endMessage -->

### Property patterns

The members a property pattern tests show `<unavailable>`. Their getters run once, in the pattern, and are not read again for the message.

<!-- snippet: message-tier3-pattern -->
<a id='snippet-message-tier3-pattern'></a>
```cs
[Verify]
public static void VerifyShape(Order order)
{
    Verify(order is { Total: > 50, Shipping: "express" });
}
```
<sup><a href='/samples/Messages/Tier3Messages.cs#L49-L55' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-pattern' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-pattern -->
```text
Verify failed: order is { Total: > 50, Shipping: "express" }
  order          → order 7
  order.Total    → <unavailable>
  order.Shipping → <unavailable>
  at Tier3Messages.cs:53
```
<!-- endMessage -->

### Tolerances

A condition of the form `Math.Abs(a - b) <= t` or `Math.Abs(a - b) < t` adds a line that says how far apart the values were and what the tolerance was. The line also says when either value is NaN. It works for `double`, `float` and `decimal`, and for the comparison written either way round. [VG0004](../diagnostics/VG0004.md) has a code fix that writes `a == b` on `double` or `float` values in this form.

<!-- snippet: message-tier3-tolerance -->
<a id='snippet-message-tier3-tolerance'></a>
```cs
[Verify]
public static void VerifyLeft(Box box)
{
    Verify(Math.Abs(box.X - 120.5) <= 0.01);
}
```
<sup><a href='/samples/Messages/ToleranceMessages.cs#L27-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-tolerance' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-tolerance -->
```text
Verify failed: Math.Abs(box.X - 120.5) <= 0.01
  box.X differs from 120.5 by 0.0625, tolerance 0.01
  Math.Abs(box.X - 120.5) → 0.0625
  box.X - 120.5           → 0.0625
  box.X                   → 120.5625
  box                     → Box { X = 120.5625, Y = 40 }
  at ToleranceMessages.cs:31
```
<!-- endMessage -->

For `DateTime`, `DateTimeOffset` and `TimeSpan` values, write the condition as `(a - b).Duration() <= t` or `(a - b).Duration() < t`. `Duration` gives the difference without its sign, so the order of `a` and `b` does not matter. The line gives the difference and the tolerance as `TimeSpan` values:

<!-- snippet: message-tier3-tolerance-date -->
<a id='snippet-message-tier3-tolerance-date'></a>
```cs
[Verify]
public static void VerifyOnTime(Delivery delivery)
{
    Verify((delivery.ArrivedAt - delivery.PromisedAt).Duration() <= TimeSpan.FromMinutes(5));
}
```
<sup><a href='/samples/Messages/ToleranceMessages.cs#L35-L41' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-tolerance-date' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-tolerance-date -->
```text
Verify failed: (delivery.ArrivedAt - delivery.PromisedAt).Duration() <= TimeSpan.FromMinutes(5)
  delivery.ArrivedAt differs from delivery.PromisedAt by 00:12:30, tolerance 00:05:00
  (delivery.ArrivedAt - delivery.PromisedAt).Duration() → 00:12:30
  delivery.ArrivedAt - delivery.PromisedAt              → 00:12:30
  delivery.ArrivedAt                                    → 12/01/2026 09:12:30
  delivery                                              → delivery 12
  delivery.PromisedAt                                   → 12/01/2026 09:00:00
  TimeSpan.FromMinutes(5)                               → 00:05:00
  at ToleranceMessages.cs:39
```
<!-- endMessage -->

### Strings

A condition of the form `a == b` on two strings adds lines after the values that show where the strings first differ. So do `string.Equals(a, b)` and `a.Equals(b)`, with or without a `StringComparison`. Lines from `a` start with `-` and lines from `b` start with `+`. Once these lines are shown, each string value is cut to 40 characters.

When either string has more than one line, the message gives the line and column of the first difference and two lines on each side of it. Lines split at `\n`, so a `\r` stays in its line and shows as `\r`. A side with no line at that point shows `<end of text>`.

<!-- snippet: message-tier3-string-lines -->
<a id='snippet-message-tier3-string-lines'></a>
```cs
[Verify]
public static void VerifySvg(string written, string expected)
{
    Verify(written == expected);
}
```
<sup><a href='/samples/Messages/StringMessages.cs#L46-L52' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-string-lines' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-string-lines -->
```text
Verify failed: written == expected
  written  → "<svg>\n  <g class=\"title\">\n    <text>Orde"… (112 characters)
  expected → "<svg>\n  <g class=\"title\">\n    <text>Orde"… (112 characters)
  first difference at line 6, column 19
    4     </g>
    5     <g class="node">
  - 6       <rect width="80">
  + 6       <rect width="82">
    7     </g>
    8   </svg>
  at StringMessages.cs:50
```
<!-- endMessage -->

When both strings are on one line and either is longer than 40 characters, the message gives the index of the first difference and the text around it.

<!-- snippet: message-tier3-string-index -->
<a id='snippet-message-tier3-string-index'></a>
```cs
[Verify]
public static void VerifyTitle(string title, string expected)
{
    Verify(title == expected);
}
```
<sup><a href='/samples/Messages/StringMessages.cs#L54-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-string-index' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-string-index -->
```text
Verify failed: title == expected
  title    → "Order 7 for Ada Lovelace, shipped standa"… (56 characters)
  expected → "Order 7 for Ada Lovelace, shipped expres"… (55 characters)
  first difference at index 34
  - "Order 7 for Ada Lovelace, shipped standard on 2026-11-18"
  + "Order 7 for Ada Lovelace, shipped express on 2026-11-18"
  at StringMessages.cs:58
```
<!-- endMessage -->

A `StringComparison` that ignores case, such as `OrdinalIgnoreCase`, also applies to the lines. The first difference is the first one that is not only in case, and a line that differs only in case shows as the same on both sides.

<!-- snippet: message-tier3-string-case -->
<a id='snippet-message-tier3-string-case'></a>
```cs
[Verify]
public static void VerifyHeaders(string headers, string expected)
{
    Verify(string.Equals(headers, expected, StringComparison.OrdinalIgnoreCase));
}
```
<sup><a href='/samples/Messages/StringMessages.cs#L22-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-string-case' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-string-case -->
```text
Verify failed: string.Equals(headers, expected, StringComparison.OrdinalIgnoreCase)
  headers  → "Order-Id: 7\nShipping: EXPRESS"
  expected → "order-id: 7\nshipping: standard"
  first difference at line 2, column 11
    1   Order-Id: 7
  - 2   Shipping: EXPRESS
  + 2   shipping: standard
  at StringMessages.cs:26
```
<!-- endMessage -->

To ignore line endings, compare the strings after `ReplaceLineEndings("\n")`. It turns `\r\n`, `\r` and `\n` into `\n`. The values list each string before and after the replacement, and the lines show where the replaced strings differ:

<!-- snippet: message-tier3-string-line-endings -->
<a id='snippet-message-tier3-string-line-endings'></a>
```cs
[Verify]
public static void VerifyCsv(string written, string expected)
{
    Verify(written.ReplaceLineEndings("\n") == expected.ReplaceLineEndings("\n"));
}
```
<sup><a href='/samples/Messages/StringMessages.cs#L30-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-string-line-endings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-string-line-endings -->
```text
Verify failed: written.ReplaceLineEndings("\n") == expected.ReplaceLineEndings("\n")
  written.ReplaceLineEndings("\n")  → "id,total\n7,40\n8,35"
  written                           → "id,total\r\n7,40\r\n8,35"
  expected.ReplaceLineEndings("\n") → "id,total\n7,40\n8,30"
  expected                          → "id,total\n7,40\n8,30"
  first difference at line 3, column 4
    1   id,total
    2   7,40
  - 3   8,35
  + 3   8,30
  at StringMessages.cs:34
```
<!-- endMessage -->

To ignore differences in spaces and tabs, compare the strings after `Regex.Replace(text, "[ \t]+", " ")`. It turns each run of spaces and tabs into one space. Replace them with `""` to ignore spaces and tabs altogether. The lines show where the replaced strings differ:

<!-- snippet: message-tier3-string-white-space -->
<a id='snippet-message-tier3-string-white-space'></a>
```cs
[Verify]
public static void VerifyReceipt(string printed, string expected)
{
    Verify(Regex.Replace(printed, "[ \t]+", " ") == Regex.Replace(expected, "[ \t]+", " "));
}
```
<sup><a href='/samples/Messages/StringMessages.cs#L38-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-string-white-space' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-string-white-space -->
```text
Verify failed: Regex.Replace(printed, "[ \t]+", " ") == Regex.Replace(expected, "[ \t]+", " ")
  Regex.Replace(printed, "[ \t]+", " ")  → "Total: 40\nShipping: express"
  printed                                → "Total:   40\nShipping:\texpress"
  Regex.Replace(expected, "[ \t]+", " ") → "Total: 40\nShipping: standard"
  expected                               → "Total: 40\nShipping: standard"
  first difference at line 2, column 11
    1   Total: 40
  - 2   Shipping: express
  + 2   Shipping: standard
  at StringMessages.cs:42
```
<!-- endMessage -->

### Collections

A condition of the form `a.SequenceEqual(b)` adds lines before the values. They give the first index at which the items differ with the item each side has there, both lengths, and the items the longer side has past the end of the shorter. It works for the `Enumerable` and `MemoryExtensions` forms without a comparer.

<!-- snippet: message-tier3-sequence-equal -->
<a id='snippet-message-tier3-sequence-equal'></a>
```cs
[Verify]
public static void VerifyLines(int[] lines, int[] expected)
{
    Verify(lines.SequenceEqual(expected));
}
```
<sup><a href='/samples/Messages/CollectionMessages.cs#L24-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-sequence-equal' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-sequence-equal -->
```text
Verify failed: lines.SequenceEqual(expected)
  first difference at index 2: lines has 25, expected has 30
  lines has 3 items, expected has 4
  expected has 1 item past the end of lines: 40
  lines    → 3 items: 10, 20, 25
  expected → 4 items: 10, 20, 30, 40
  at CollectionMessages.cs:28
```
<!-- endMessage -->

A condition of the form `a.SetEquals(b)` adds a line for the items of `b` that `a` is missing and a line for the items of `a` that `b` does not have. Items match by the comparer of a `HashSet<T>`, and by the default comparer for any other set.

<!-- snippet: message-tier3-set-equals -->
<a id='snippet-message-tier3-set-equals'></a>
```cs
[Verify]
public static void VerifyTags(HashSet<string> tags, string[] expected)
{
    Verify(tags.SetEquals(expected));
}
```
<sup><a href='/samples/Messages/CollectionMessages.cs#L32-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-set-equals' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-set-equals -->
```text
Verify failed: tags.SetEquals(expected)
  tags is missing 1 item that expected has: "priority"
  tags has 2 items that expected does not: "fragile", "express"
  tags     → 3 items: "gift", "fragile", "express"
  expected → 2 items: "gift", "priority"
  at CollectionMessages.cs:36
```
<!-- endMessage -->

A comparison with `a.Count`, `a.Length` or `a.Count()` on either side lists the items of `a`. The row of `a` lists them, as [Collection values](#collection-values) says. When that row cannot list them, a line before the values does, and an empty `a` shows `a is empty`. The `Length` of a string gets no line.

<!-- snippet: message-tier3-count -->
<a id='snippet-message-tier3-count'></a>
```cs
[Verify]
public static void VerifyLineCount(List<int> lines)
{
    Verify(lines.Count == 3);
}
```
<sup><a href='/samples/Messages/CollectionMessages.cs#L40-L46' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-count' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-count -->
```text
Verify failed: lines.Count == 3
  lines.Count → 2
  lines       → 2 items: 10, 20
  at CollectionMessages.cs:44
```
<!-- endMessage -->

A condition of the form `a.All(x => ...)` adds a line with the index and value of the first item that fails. To find that item, the message runs the lambda again on the items up to it. The lambda runs again only when the check fails, and only to build the message. When it throws on that run, the message has no line for it.

<!-- snippet: message-tier3-all -->
<a id='snippet-message-tier3-all'></a>
```cs
[Verify]
public static void VerifyQuantities(int[] quantities)
{
    Verify(quantities.All(quantity => quantity > 0));
}
```
<sup><a href='/samples/Messages/CollectionMessages.cs#L48-L54' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-all' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-all -->
```text
Verify failed: quantities.All(quantity => quantity > 0)
  first item that fails at index 2: 0
  quantities → 4 items: 2, 5, 0, 3
  at CollectionMessages.cs:52
```
<!-- endMessage -->

A condition of the form `a.Any()`, `a.Any(x => ...)` or `a.Contains(x)` lists the items of `a` in the same way. The lambda in `Any` does not run again, because the list does not need it.

<!-- snippet: message-tier3-any -->
<a id='snippet-message-tier3-any'></a>
```cs
[Verify]
public static void VerifyBackorder(int[] quantities)
{
    Verify(quantities.Any(quantity => quantity > 10));
}
```
<sup><a href='/samples/Messages/CollectionMessages.cs#L56-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-any' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-any -->
```text
Verify failed: quantities.Any(quantity => quantity > 10)
  quantities → 3 items: 2, 5, 3
  at CollectionMessages.cs:60
```
<!-- endMessage -->

<!-- snippet: message-tier3-contains -->
<a id='snippet-message-tier3-contains'></a>
```cs
[Verify]
public static void VerifyExpress(string[] tags)
{
    Verify(tags.Contains("express"));
}
```
<sup><a href='/samples/Messages/CollectionMessages.cs#L64-L70' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-contains' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-contains -->
```text
Verify failed: tags.Contains("express")
  tags → 2 items: "gift", "fragile"
  at CollectionMessages.cs:68
```
<!-- endMessage -->

Items print the way values do, and a list of items stops after 10 with `…`. Each sequence the lines read must be a collection, such as an array, a list or a set. A lazy sequence, such as the result of `Select`, would run its code again when read, so it gets no lines. The lines come only when the condition is one of these calls or comparisons as a whole, so `a.Count == 3 && ok` gets none.

## Check

`Check` records each failure, and the scope lists them all when it ends. The [Check guide](check.md) shows how to open a scope.

### Tier 1

<!-- snippet: check-scope -->
<a id='snippet-check-scope'></a>
```cs
var order = new Order(7, 30, "standard");

using (VerifyScope.Begin())
{
    Check(order.Total == 40);
    Check(order.Shipping == "express");
    Check(order.Lines.Count == 2);
}
```
<sup><a href='/samples/Messages/CheckMessages.cs#L11-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-check-scope' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: check-tier1 -->
```text
2 checks failed

Check failed: order.Total == 40
  at CheckMessages.cs:16

Check failed: order.Shipping == "express"
  at CheckMessages.cs:17
```
<!-- endMessage -->

### Tier 3

<!-- snippet: check-tier3 -->
<a id='snippet-check-tier3'></a>
```cs
[Verify]
public static void CheckOrder(Order order)
{
    Check(order.Total == 40);
    Check(order.Shipping.Length > 8);
}
```
<sup><a href='/samples/Messages/CheckMessages.cs#L31-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-check-tier3' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: check-tier3 -->
```text
2 checks failed

Check failed: order.Total == 40
  order.Total → 30
  order       → order 7
  at CheckMessages.cs:35

Check failed: order.Shipping.Length > 8
  order.Shipping.Length → 8
  order.Shipping        → "standard"
  order                 → order 7
  at CheckMessages.cs:36
```
<!-- endMessage -->

### CheckEquivalent

`CheckEquivalent(actual, expected)` compares as `VerifyEquivalent` does and takes the same options. It records its failure in the scope like `Check`, so the calls after it still run:

<!-- snippet: check-equivalent -->
<a id='snippet-check-equivalent'></a>
```cs
var parsed = new Invoice(7, [new InvoiceLine("A-1", 1)], ["gift"]);
var expected = new Invoice(8, [new InvoiceLine("A-1", 2)], ["gift"]);

using (VerifyScope.Begin())
{
    CheckEquivalent(parsed, expected, options => options.Ignore(x => x.Id));
    CheckEquivalent(parsed.Tags, expected.Tags);
    Check(parsed.Lines.Count == 2);
}
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L101-L111' title='Snippet source file'>snippet source</a> | <a href='#snippet-check-equivalent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: check-equivalent -->
```text
2 checks failed

CheckEquivalent failed: parsed is not equivalent to expected
  Lines[0].Quantity: expected 2, found 1
  at EquivalentMessages.cs:107

Check failed: parsed.Lines.Count == 2
  at EquivalentMessages.cs:109
```
<!-- endMessage -->

## Allocations

`Allocated(() => ...)` returns the bytes that sync code allocates on the calling thread. It calls the code once to warm up, then measures it three times and returns the smallest run. Other threads that allocate at the same time do not change the result. Code that awaits can resume on another thread, so `Allocated` does not measure it. `AllocatedAsync` measures that code. [Measure allocations](measure-allocations.md) shows both and their limits.

### The bytes in the message

Put the call in a `[Verify]` method that tier 3 rewrites to list the bytes:

<!-- snippet: message-allocated-tier3 -->
<a id='snippet-message-allocated-tier3'></a>
```cs
[Verify]
public static void VerifyNoAllocation(string input)
{
    Verify(Allocated(() => input.ToCharArray()) == 0);
}
```
<sup><a href='/samples/Messages/AllocationMessages.cs#L11-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-allocated-tier3' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: allocated-tier3 -->
```text
Verify failed: Allocated(() => input.ToCharArray()) == 0
  Allocated(() => input.ToCharArray()) → 40
  at AllocationMessages.cs:15
```
<!-- endMessage -->

### Tier 1

In a method that tier 3 does not rewrite, the message gives the condition and not the bytes:

<!-- snippet: message-allocated-tier1 -->
<a id='snippet-message-allocated-tier1'></a>
```cs
var input = "12345";
Verify(Allocated(() => input.ToCharArray()) == 0);
```
<sup><a href='/samples/Messages/AllocationMessages.cs#L21-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-allocated-tier1' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: allocated-tier1 -->
```text
Verify failed: Allocated(() => input.ToCharArray()) == 0
  at AllocationMessages.cs:23
```
<!-- endMessage -->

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
<sup><a href='/samples/Messages/EventMessages.cs#L12-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-event-not-raised' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: event-not-raised -->
```text
NotRaised failed: shop.OrderPlaced
  expected no raise, but found 1 raise
    [0] order 7 from Shop
  at EventMessages.cs:15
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
<sup><a href='/samples/Messages/EventMessages.cs#L22-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-event-raised-once' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: event-raised-once -->
```text
RaisedOnce failed: shop.OrderPlaced
  expected 1 raise, but found 2 raises
    [0] order 7 from Shop
    [1] order 8 from Shop
  at EventMessages.cs:26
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
<sup><a href='/samples/Messages/EventMessages.cs#L44-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-event-raised' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: event-raised -->
```text
Raised failed: shop.OrderPlaced
  expected 2 raises, but found 1 raise
    [0] order 7 from Shop
  at EventMessages.cs:47
```
<!-- endMessage -->

### A monitor in a tier 3 check

A check in a `[Verify]` method that tier 3 rewrites lists the monitor as the event and its raises. This case places two orders and passes the monitor:

<!-- snippet: message-event-tier3 -->
<a id='snippet-message-event-tier3'></a>
```cs
[Verify]
public static void VerifyPlacedOnce(EventMonitor<Order> placed)
{
    Verify(placed.Count == 1);
}
```
<sup><a href='/samples/Messages/EventMessages.cs#L60-L66' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-event-tier3' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: event-tier3 -->
```text
Verify failed: placed.Count == 1
  placed.Count → 2
  placed       → shop.OrderPlaced, 2 raises: [0] order 7 from Shop, [1] order 8 from Shop
  at EventMessages.cs:64
```
<!-- endMessage -->

## Helpers: the lines that called them

A failure inside a method marked `[VerifyHelper]` gives the line of the failed call after `at`, then each line that called the helper after `called from`, the innermost first. The generator writes an interceptor at each call of the helper that adds its line, so the lines appear on the JIT and under Native AOT, with tier 3 off and in a tier 3 copy. The checks inside the helper need no generated code. The helper can be private. [VG0012](../diagnostics/VG0012.md) reports a call whose line the generator cannot add, such as a helper passed as a delegate.

In a tier 3 copy, a call whose value is used, such as `var total = Checked(35);`, adds no line when the call awaits, assigns, increments, declares a variable, passes an argument by `ref`, `out` or `in`, reads a ref local or a `ref struct`, or calls a local function that assigns a variable declared outside it. The copy keeps such a call as written, so it means the same as in the original.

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
    Verify(order.Total == expected);
}
```
<sup><a href='/samples/Messages/HelperMessages.cs#L9-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-helper-direct' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: helper-direct -->
```text
Verify failed: order.Total == expected
  at HelperMessages.cs:19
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
    Verify(order.Id > 0);
    VerifyTotal(order, 40);
}
```
<sup><a href='/samples/Messages/HelperMessages.cs#L23-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-helper-nested' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: helper-nested -->
```text
Verify failed: order.Total == expected
  at HelperMessages.cs:19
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
    Verify(order.Shipping == "express");
}
```
<sup><a href='/samples/Messages/HelperMessages.cs#L34-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-helper-async' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: helper-async -->
```text
Verify failed: order.Shipping == "express"
  at HelperMessages.cs:41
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
Verify failed: order.Total == expected
  at HelperMessages.cs:19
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
| `history` | For each value of a `TrackFully` call, each path whose value changed between checks, with the value and the line of each snapshot |
| `tracked` | Each value of a `Track` or `TrackFully` call, as it is when the test fails, after the line that tracked it |
| `class` | The fields and auto-properties of the test class, then its static ones marked `(shared)`. A `null` line names those that are null or default. |
| `params` | The test method's parameters, then the class constructor's. A service from a project the test project references is marked `(under test)` with the folder of that project. |
| `mocks` | Each `[Mock]` parameter, then each mock a field of the test class holds: each member it received calls on, and each call with its arguments and what it returned or threw |
| `fakes` | Each service that a `[Fake<TService>]` parameter replaced. A `TimeProvider` shows its current time. |
| `http` | In an app test of `VerificationGlue.Tests.AspNetCore`, each request the test's `HttpClient` sent: its method, path and query, and status, then the content type and the start of the request body and the response body |
| `cut` | The sections left out when the record reached 120 lines |
| `rerun` | The command that runs this test again |
| `hint` | One line of advice, when something was cut or the record has no `tracked` and no `class` section |

Paths are relative to the record root, the MSBuild property `VerificationGlueRecordRoot`. It defaults to the nearest folder above the test project that holds a `.git` entry.

The console keeps a record short. A string shows 200 characters, a collection 10 items, and a member of a mock its first call, a count and its last call after 4 calls. The `check` section shows 5 checks and an exception 8 frames. The `http` section shows the latest 3 requests and 200 characters of each body. The `tracked` section shows 5 values, the `class` section 20 fields and the `history` section 10 paths. Each cut says how much it left out, as in `... 4 more calls`. When anything was cut, the hint names the command that prints the whole record.

### The JSON file and the whole record

The runner also writes the whole record to `failures/<test ID>.json` under the results directory, and attaches the file to the test's result. The file holds an array with one record for each failed attempt, in order, with the sections of the console as JSON properties. Its limits are larger: 4,000 characters of a string, 100 items of a collection, 50 tracked values, 200 fields, 100 calls of a member of a mock, 50 frames of an exception, 20 requests and 4,000 characters of a body. A list that left out entries ends with `{ "$cut": 7 }`, and the record's `cut` object counts the entries each section left out. A record of more than 1 MiB drops sections from the end, and `cut` names each one with `"dropped"`. A test that passes deletes the file an earlier run wrote.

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
| `Verify failed: order.Total == 40`, and the first line of each other kind | `check`, with the call as written, such as `Verify(order.Total == 40)` |
| `at Tier1Messages.cs:15` | `at`, with the path from the record root in place of the file name |
| `actual` and `expected` of a fluent check | `actual`, with the subject's text before the value, and `expected` |
| The message the call passed, and `because` | `because` |
| The values of tier 3, the lines of `Throws`, `Single`, `Is`, the equivalence differences, the bytes of `Allocated`, the raises of an event monitor and each `called from` line of a helper | `detail`, or `actual` and `expected` for a fluent check |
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

    Verify(order.Total == 30, "a refund restores the total");
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderTests.cs#L12-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-check' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- record: A_refund_restores_the_total -->
```text
FAILED  A_refund_restores_the_total
  check     Verify(order.Total == 30)
  at        samples/FailureRecords/Orders.Tests/OrderTests.cs:24
  because   a refund restores the total
  detail    order.Total → 27.0
            order       → Orders.Order
  class     Nine (shared) = "2026-11-17T09:00:00.0000000+00:00"
  params    orders = OrderService (under test)    project samples/FailureRecords/Orders
            clock = mock of IClock
  mocks     clock  IClock.Now  2 calls
              1  returned "2026-11-17T09:00:00.0000000+00:00"
              2  returned "2026-11-17T09:00:00.0000000+00:00"
  rerun     dotnet run --project samples/FailureRecords/Orders.Tests -- --filter-uid "Orders.Tests.OrderTests.A_refund_restores_the_total(Orders.OrderService,Orders.IClock)"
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

    Verify(order.Total == 0);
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

`Track(order)` adds the order to the record, with the line that tracked it, and returns it. The record writes a reference type as it is when the test fails, and a value type as it was at the call. `TrackFully(order)` also writes the order after each of our checks, so the `history` section shows each path whose value changed and the line of the check that saw it. Each check writes each `TrackFully` value, so use it only for the values whose changes you need. A test calls both with no `using`, and both throw an `InvalidOperationException` when no test is running.

<!-- snippet: record-track -->
<a id='snippet-record-track'></a>
```cs
[VerifyTest]
public void A_refund_restores_the_discounted_total(OrderService orders, [Mock] IClock clock)
{
    var cart = new Cart();
    cart.Prices.AddRange([10, 20]);
    var order = orders.Create(cart);
    TrackFully(order);
    order.Total.Should().Be(30);

    orders.ApplyDiscount(order, 0.1m);
    orders.RefundDiscount(order);
    order.Total.Should().Be(30, "a refund restores the total");
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderHistoryTests.cs#L10-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-track' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- record: A_refund_restores_the_discounted_total -->
```text
FAILED  A_refund_restores_the_discounted_total
  check     order.Total.Should().Be(30)
  at        samples/FailureRecords/Orders.Tests/OrderHistoryTests.cs:22
  actual    order.Total = 27.0
  expected  30
  because   a refund restores the total
  detail    3.0 less than expected
  history   order.Total  30 at line 17, 27.0 at line 22
  tracked   order (line 17) = { "Id": 1, "Total": 27.0 }
  params    orders = OrderService (under test)    project samples/FailureRecords/Orders
            clock = mock of IClock
  mocks     clock  IClock.Now  2 calls
              1  returned "0001-01-01T00:00:00.0000000+00:00"
              2  returned "0001-01-01T00:00:00.0000000+00:00"
  rerun     dotnet run --project samples/FailureRecords/Orders.Tests -- --filter-uid "Orders.Tests.OrderHistoryTests.A_refund_restores_the_discounted_total(Orders.OrderService,Orders.IClock)"
```
<!-- endRecord -->

A failure shows the state of the test class with no annotation. A `partial` class gets a generated implementation that reads its fields directly, including a primary constructor parameter that a member uses. A class that is not `partial` is read through `[UnsafeAccessor]` methods. Such a class cannot show a primary constructor parameter, a field of a type that only the class can name, or, on .NET 8, a field of a generic base class. The `class` section names those as `not readable`. A field that holds a mock shows as `mock of IClock`, and the `mocks` section lists its calls.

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

        Verify(read.StatusCode == HttpStatusCode.OK);
    }
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderApiTests.cs#L12-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-http' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- record: A_new_order_can_be_read_at_its_location -->
```text
FAILED  A_new_order_can_be_read_at_its_location
  check     Verify(read.StatusCode == HttpStatusCode.OK)
  at        samples/FailureRecords/Orders.Tests/OrderApiTests.cs:22
  detail    read.StatusCode → NotFound
            read            → StatusCode: 404, ReasonPhrase: 'Not Found', Version: 1.1, Content: System.Net.Http.StreamContent, Headers:
            {
            }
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

The records are the real output of [`samples/FailureRecords`](../../samples/FailureRecords), whose tests fail on purpose. `test/Docs.Specs/FailureRecordPageSpecs.cs` runs them and fails when this page differs from a fresh run.
