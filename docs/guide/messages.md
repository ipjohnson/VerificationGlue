# Failure messages

This page shows the message each kind of failure gives. After reading it you can tell from a message which tier produced it, and read the values a tier 3 message lists.

Every message here is the real output of a check in [`samples/Messages`](../../samples/Messages) that fails on purpose. `test/Docs.Specs/MessagePageSpecs.cs` runs them and fails when this page differs from a fresh run. The [tiers guide](tiers.md) explains when each tier applies.

## Tier 2: the shape of the condition

With the generator running, every call gets a message for the shape of its condition, plus the file and line. Paths are relative to the project.

### Equality

<!-- snippet: message-tier2-equal -->
<a id='snippet-message-tier2-equal'></a>
```cs
Verify(order.Total == 40);
```
<sup><a href='/samples/Messages/Tier2Messages.cs#L14-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-equal' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-equal -->
```text
Verify failed: order.Total == 40
  expected order.Total to equal 40
  at Tier2Messages.cs:15
```
<!-- endMessage -->

### Null checks

<!-- snippet: message-tier2-not-null -->
<a id='snippet-message-tier2-not-null'></a>
```cs
Verify(order is not null);
```
<sup><a href='/samples/Messages/Tier2Messages.cs#L22-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-not-null' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-not-null -->
```text
Verify failed: order is not null
  order can not be null
  at Tier2Messages.cs:23
```
<!-- endMessage -->

### Comparisons

<!-- snippet: message-tier2-relational -->
<a id='snippet-message-tier2-relational'></a>
```cs
Verify(order.Total >= 50);
```
<sup><a href='/samples/Messages/Tier2Messages.cs#L30-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-relational' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-relational -->
```text
Verify failed: order.Total >= 50
  expected order.Total to be at least 50
  at Tier2Messages.cs:31
```
<!-- endMessage -->

### A call that returns bool

<!-- snippet: message-tier2-bool-call -->
<a id='snippet-message-tier2-bool-call'></a>
```cs
Verify(order.Shipping.StartsWith("express"));
```
<sup><a href='/samples/Messages/Tier2Messages.cs#L38-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-bool-call' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-bool-call -->
```text
Verify failed: order.Shipping.StartsWith("express")
  expected order.Shipping.StartsWith("express") to return true
  at Tier2Messages.cs:39
```
<!-- endMessage -->

### Patterns

<!-- snippet: message-tier2-pattern -->
<a id='snippet-message-tier2-pattern'></a>
```cs
Verify(order is Order { Total: > 50 });
```
<sup><a href='/samples/Messages/Tier2Messages.cs#L46-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-pattern' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-pattern -->
```text
Verify failed: order is Order { Total: > 50 }
  expected order to match Order { Total: > 50 }
  at Tier2Messages.cs:47
```
<!-- endMessage -->

### An interpolated message

The holes of the message run only when the check fails.

<!-- snippet: message-tier2-with-message -->
<a id='snippet-message-tier2-with-message'></a>
```cs
Verify(order.Total == 40, $"order {order.Id} has the wrong total");
```
<sup><a href='/samples/Messages/Tier2Messages.cs#L54-L56' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-with-message' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-with-message -->
```text
Verify failed: order.Total == 40
  expected order.Total to equal 40
  order 7 has the wrong total
  at Tier2Messages.cs:55
```
<!-- endMessage -->

### Throws

<!-- snippet: message-tier2-throws -->
<a id='snippet-message-tier2-throws'></a>
```cs
Throws<InvalidOperationException>(() => new Cart().Add(1));
```
<sup><a href='/samples/Messages/Tier2Messages.cs#L61-L63' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-throws' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-throws -->
```text
Throws failed: () => new Cart().Add(1)
  expected new Cart().Add(1) to throw InvalidOperationException
  no exception was thrown
  at Tier2Messages.cs:62
```
<!-- endMessage -->

### ThrowsExactly

`ThrowsExactly<T>` fails for an exception derived from `T`. The message names the type that was thrown.

<!-- snippet: message-tier2-throws-exactly -->
<a id='snippet-message-tier2-throws-exactly'></a>
```cs
ThrowsExactly<ArgumentException>(() => throw new ArgumentNullException("item"));
```
<sup><a href='/samples/Messages/Tier2Messages.cs#L68-L70' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-throws-exactly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-throws-exactly -->
```text
ThrowsExactly failed: () => throw new ArgumentNullException("item")
  expected exactly ArgumentException, but ArgumentNullException was thrown
  at Tier2Messages.cs:69
```
<!-- endMessage -->

### Single

`Single` returns the only item. It fails when there are no items or more than one. The message gives the count, and lists up to 10 of the items when there is more than one.

<!-- snippet: message-tier2-single -->
<a id='snippet-message-tier2-single'></a>
```cs
var line = Single(order.Lines);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L13-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-single' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-single -->
```text
Single failed: order.Lines
  expected one item, but found 2: [10, 20]
  at ValueMessages.cs:14
```
<!-- endMessage -->

With a predicate, `Single` returns the only item that matches. The message gives the count of matches, and lists up to 10 of them when more than one matches.

<!-- snippet: message-tier2-single-match -->
<a id='snippet-message-tier2-single-match'></a>
```cs
var order = Single(orders, o => o.Total > 50);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L21-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-single-match' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-single-match -->
```text
Single failed: orders, o => o.Total > 50
  expected one match, but found 0
  at ValueMessages.cs:22
```
<!-- endMessage -->

### Is

`Is<T>` returns the value as a `T`. It fails when the value is null or not a `T`, and the message names the actual type.

<!-- snippet: message-tier2-is -->
<a id='snippet-message-tier2-is'></a>
```cs
var order = Is<Order>(item);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L29-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-is' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-is -->
```text
Is failed: item
  expected Order, but it was Cart
  at ValueMessages.cs:30
```
<!-- endMessage -->

### IsExactly

`IsExactly<T>` returns the value as a `T` when its type is exactly `T`. It fails when the value is null or of any other type, including a type derived from `T`. The message names the expected type and the actual type.

<!-- snippet: message-tier2-is-exactly -->
<a id='snippet-message-tier2-is-exactly'></a>
```cs
var argument = IsExactly<ArgumentException>(error);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L37-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-is-exactly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-is-exactly -->
```text
IsExactly failed: error
  expected exactly ArgumentException, but it was ArgumentNullException
  at ValueMessages.cs:38
```
<!-- endMessage -->

### NotNull

`NotNull` returns the value when it is not null. Its message has no line beyond the expression and the location.

<!-- snippet: message-tier2-not-null-value -->
<a id='snippet-message-tier2-not-null-value'></a>
```cs
var found = NotNull(order);
```
<sup><a href='/samples/Messages/ValueMessages.cs#L45-L47' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-not-null-value' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-not-null-value -->
```text
NotNull failed: order
  at ValueMessages.cs:46
```
<!-- endMessage -->

### VerifyEquivalent

`VerifyEquivalent(actual, expected)` compares two values member by member. The generator writes a comparer for the type at each call site, with no reflection. The message gives the path of each member that differs, with the expected and the found value. It lists up to 10 differences and counts the rest.

The comparer walks the public fields and properties of classes, structs and records, including those of base types. An array or a list compares its items in order, and the path gives the index of each item that differs. A dictionary compares its entries by key, and a set compares its items without order. Primitives, strings, enums, and types that implement `IEquatable<T>` and are not records compare with `Equals`. So do other collections, interfaces, types in `System` and `Microsoft` namespaces, types with no public field or property, and types the generated code cannot name, such as a private nested type. Null on one side is a difference at that path. The comparer does not follow a value that refers back to a value on its own path, and a cycle on one side only is a difference. [Compare two values with VerifyEquivalent](verify-equivalent.md) shows the messages for arrays, lists, dictionaries and sets.

<!-- snippet: message-tier2-equivalent -->
<a id='snippet-message-tier2-equivalent'></a>
```cs
var parsed = new Shipment(7, new Address("Ada", "London"), ShipmentStatus.Packed, null);
var expected = new Shipment(7, new Address("Ada", "Paris"), ShipmentStatus.Sent, new Address("Ada", "Paris"));
VerifyEquivalent(parsed, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L11-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-equivalent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-equivalent -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  To.City: expected "Paris", found "London"
  Status: expected Sent, found Packed
  ReturnTo: expected Address { Name = Ada, City = Paris }, found null
  at EquivalentMessages.cs:14
```
<!-- endMessage -->

A dictionary names the key of each value that differs, and lists each entry whose key only one side has as missing or extra. A set lists each item that only one side has:

<!-- snippet: message-tier2-equivalent-maps -->
<a id='snippet-message-tier2-equivalent-maps'></a>
```cs
var parsed = new Stock(new() { ["gift"] = 3, ["wrap"] = 1 }, ["fragile", "gift"]);
var expected = new Stock(new() { ["gift"] = 5, ["card"] = 2 }, ["gift", "express"]);
VerifyEquivalent(parsed, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L38-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier2-equivalent-maps' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier2-equivalent-maps -->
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
<sup><a href='/samples/Messages/Tier3Messages.cs#L21-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-values' title='Start of snippet'>anchor</a></sup>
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
  at Tier3Messages.cs:25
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
<sup><a href='/samples/Messages/Tier3Messages.cs#L29-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-skipped' title='Start of snippet'>anchor</a></sup>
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
  at Tier3Messages.cs:33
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
<sup><a href='/samples/Messages/Tier3Messages.cs#L37-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-because' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-because -->
```text
Verify failed: order.Total - Discount(order) == 25
  order.Total - Discount(order) → 30
  order.Total                   → 30
  order                         → order 7
  Discount(order)               → 0
  because orders over 20 get 10 off
  at Tier3Messages.cs:41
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
<sup><a href='/samples/Messages/Tier3Messages.cs#L45-L51' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-tier3-pattern' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: tier3-pattern -->
```text
Verify failed: order is { Total: > 50, Shipping: "express" }
  order          → order 7
  order.Total    → <unavailable>
  order.Shipping → <unavailable>
  at Tier3Messages.cs:49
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

## A lambda: values in any method

`Verify(() => ...)` and `Check(() => ...)` take the condition as a lambda. The generator writes a check for each call that reads the variables the lambda captured and runs the lambda's body once, keeping the value of each part. It works in any method, including a test body in xunit, NUnit, MSTest or TUnit. The method needs no `[Verify]`, its type needs no `partial`, and it works with `VerificationGlueRewrite` set to `false`.

A string after the lambda, such as `Verify(() => order.Total == 40, "the discount was not applied")`, is a message. The failure shows it on a line after the values.

### Values

<!-- snippet: message-lambda-values -->
<a id='snippet-message-lambda-values'></a>
```cs
var order = new Order(7, 30, "standard");
Verify(() => order.Shipping.StartsWith("express") && order.Lines.Count < 3);
```
<sup><a href='/samples/Messages/LambdaMessages.cs#L17-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-lambda-values' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: lambda-values -->
```text
Verify failed: order.Shipping.StartsWith("express") && order.Lines.Count < 3
  order.Shipping.StartsWith("express") → false
  order.Shipping                       → "standard"
  order                                → order 7
  order.Lines.Count < 3                → <not evaluated>
  order.Lines.Count                    → <not evaluated>
  order.Lines                          → <not evaluated>
  at LambdaMessages.cs:19
```
<!-- endMessage -->

### Collection values

A value that is a collection, such as an array, a list, a set, a queue or a dictionary, shows its count and its items. This holds for `Verify(() => ...)`, `Check(() => ...)` and tier 3. The items go on the same line when they fit, and one per line when they do not. The list stops after 10 items with `…`. A dictionary shows each key and its value. A collection inside a collection shows its items in brackets. A string shows as a string. The message reads the items when it is built, so a collection that the condition changed shows its items after the change.

<!-- snippet: message-lambda-collection -->
<a id='snippet-message-lambda-collection'></a>
```cs
var problems = new List<string> { "flowchart/a: box differs", "pie/b: missing label" };
Verify(() => problems.Count == 0);
```
<sup><a href='/samples/Messages/LambdaMessages.cs#L25-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-lambda-collection' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: lambda-collection -->
```text
Verify failed: problems.Count == 0
  problems.Count → 2
  problems       → 2 items
                     "flowchart/a: box differs"
                     "pie/b: missing label"
  at LambdaMessages.cs:27
```
<!-- endMessage -->

A sequence that is not a collection, such as the result of `Select` or a method that uses `yield`, is not read again, because reading it could run its code. It shows its type with a note. The runtime picks the type of a LINQ result, so the name can differ under Native AOT.

<!-- snippet: message-lambda-lazy -->
<a id='snippet-message-lambda-lazy'></a>
```cs
var totals = new[] { 30, 45 }.Select(total => total * 2);
Verify(() => totals.Count() == 0);
```
<sup><a href='/samples/Messages/LambdaMessages.cs#L33-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-lambda-lazy' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: lambda-lazy -->
```text
Verify failed: totals.Count() == 0
  totals.Count() → 2
  totals         → ArraySelectIterator<Int32, Int32> (not read again, because reading it could run its code)
  at LambdaMessages.cs:35
```
<!-- endMessage -->

### Recognised shapes

A failed `SequenceEqual`, `SetEquals`, `==` or `string.Equals` on two strings, or `Math.Abs(a - b) <= t` adds the same lines it adds at tier 3, as [Collections](#collections), [Strings](#strings) and [Tolerances](#tolerances) show. So do `Count`, `Any`, `Contains` and `All`. `Check(() => ...)` adds the same lines.

<!-- snippet: message-lambda-sequence -->
<a id='snippet-message-lambda-sequence'></a>
```cs
string[] a = ["x", "y", "z"];
string[] b = ["x", "q", "z"];
Verify(() => a.SequenceEqual(b));
```
<sup><a href='/samples/Messages/LambdaMessages.cs#L41-L45' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-lambda-sequence' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: lambda-sequence -->
```text
Verify failed: a.SequenceEqual(b)
  first difference at index 1: a has "y", b has "q"
  a has 3 items, b has 3
  a → 3 items: "x", "y", "z"
  b → 3 items: "x", "q", "z"
  at LambdaMessages.cs:44
```
<!-- endMessage -->

### Members of the type

The body can use the fields, properties and methods of the type it is in, including private ones.

<!-- snippet: message-lambda-members -->
<a id='snippet-message-lambda-members'></a>
```cs
private void VerifyTotal(int expected)
{
    Verify(() => _order.Total == expected);
}
```
<sup><a href='/samples/Messages/LambdaMessages.cs#L50-L55' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-lambda-members' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: lambda-members -->
```text
Verify failed: _order.Total == expected
  _order.Total → 30
  _order       → order 7
  expected     → 40
  at LambdaMessages.cs:53
```
<!-- endMessage -->

### When values are not captured

When the body uses something the generated check cannot reach, the call gives its tier 2 message. The body still runs once. This happens for a local function, a private nested type, a variable whose type is a type parameter or an anonymous type, a write to a captured variable, `base`, and a lambda with a block body.

<!-- snippet: message-lambda-fallback -->
<a id='snippet-message-lambda-fallback'></a>
```cs
var total = 30;
Verify(() => IsEven(total + 1));

static bool IsEven(int value) => value % 2 == 0;
```
<sup><a href='/samples/Messages/LambdaMessages.cs#L59-L64' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-lambda-fallback' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: lambda-fallback -->
```text
Verify failed: IsEven(total + 1)
  expected IsEven(total + 1) to return true
  at LambdaMessages.cs:61
```
<!-- endMessage -->

## Check

`Check` records each failure, and the scope lists them all when it ends. The [Check guide](check.md) shows how to open a scope.

### Tier 2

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

<!-- message: check-tier2 -->
```text
2 checks failed

Check failed: order.Total == 40
  expected order.Total to equal 40
  at CheckMessages.cs:16

Check failed: order.Shipping == "express"
  expected order.Shipping to equal "express"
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
  expected parsed.Lines.Count to equal 2
  at EquivalentMessages.cs:109
```
<!-- endMessage -->

## Allocations

`Allocated(() => ...)` returns the bytes that sync code allocates on the calling thread. It calls the code once to warm up, then measures it three times and returns the smallest run. Other threads that allocate at the same time do not change the result. Code that awaits can resume on another thread, so `Allocated` does not measure it. `AllocatedAsync` measures that code. [Measure allocations](measure-allocations.md) shows both and their limits.

### The bytes in the message

Put the call in a lambda, or in a `[Verify]` method that tier 3 rewrites, to list the bytes:

<!-- snippet: message-allocated-lambda -->
<a id='snippet-message-allocated-lambda'></a>
```cs
var input = "12345";
Verify(() => Allocated(() => input.ToCharArray()) == 0);
```
<sup><a href='/samples/Messages/AllocationMessages.cs#L10-L13' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-allocated-lambda' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: allocated-lambda -->
```text
Verify failed: Allocated(() => input.ToCharArray()) == 0
  Allocated(() => input.ToCharArray()) → 40
  at AllocationMessages.cs:12
```
<!-- endMessage -->

### Tier 2

Without the lambda, the message gives the shape of the condition and not the bytes:

<!-- snippet: message-allocated-tier2 -->
<a id='snippet-message-allocated-tier2'></a>
```cs
var input = "12345";
Verify(Allocated(() => input.ToCharArray()) == 0);
```
<sup><a href='/samples/Messages/AllocationMessages.cs#L18-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-allocated-tier2' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: allocated-tier2 -->
```text
Verify failed: Allocated(() => input.ToCharArray()) == 0
  expected Allocated(() => input.ToCharArray()) to equal 0
  at AllocationMessages.cs:20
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

### A monitor in a lambda

A lambda lists the monitor as the event and its raises:

<!-- snippet: message-event-lambda -->
<a id='snippet-message-event-lambda'></a>
```cs
using var placed = MonitorEvent<Order>(h => shop.OrderPlaced += h, h => shop.OrderPlaced -= h);
shop.Place(new Order(7, 30, "standard"));
shop.Place(new Order(8, 45, "express"));
Verify(() => placed.Count == 1);
```
<sup><a href='/samples/Messages/EventMessages.cs#L53-L58' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-event-lambda' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: event-lambda -->
```text
Verify failed: placed.Count == 1
  placed.Count → 2
  placed       → shop.OrderPlaced, 2 raises: [0] order 7 from Shop, [1] order 8 from Shop
  at EventMessages.cs:57
```
<!-- endMessage -->

## Helpers: the lines that called them

A failure inside a method marked `[VerifyHelper]` gives the line of the failed call after `at`, then each line that called the helper after `called from`, the innermost first. The generator adds the lines at each call, so they appear on the JIT and under Native AOT, at tier 2 and in a tier 3 copy. The helper can be private. [VG0012](../diagnostics/VG0012.md) reports a call whose line the generator cannot add, such as a helper passed as a delegate.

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
  expected order.Total to equal expected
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
  expected order.Total to equal expected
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
  expected order.Shipping to equal "express"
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
  expected order.Total to equal expected
  at HelperMessages.cs:19
  called from HelperMessages.cs:49
```
<!-- endMessage -->
