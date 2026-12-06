# Compare two values with VerifyEquivalent

At the end of this page you can compare two records or objects with `VerifyEquivalent`, including their arrays, lists, dictionaries and sets, compare a value with an anonymous object or another type, compare a list without order, skip a member or a member of each item of a list, compare a number or a date within a tolerance, and read the path of each difference in its message. You can also collect the failures of several comparisons in one `VerifyScope` with `CheckEquivalent`.

`VerifyEquivalent(actual, expected)` compares two values member by member. The generator writes a comparer for the type at each call site, with no reflection. The message lists the path of each difference, with the expected and the found value. It lists up to 10 differences and counts the rest.

A third argument sets options for the comparison. Each option names a member with a lambda:

| Option | What it does | Section |
|---|---|---|
| `Unordered(x => x.Lines)` | Compares the items of an array or a list without order | [Unordered and Ignore](#unordered-and-ignore) |
| `Ignore(x => x.Id)` | Skips a member | [Unordered and Ignore](#unordered-and-ignore) |
| `IgnoreEach(x => x.Lines, line => line.Id)` | Skips a member of each item of an array or a list | [Ignore a member of each item](#ignore-a-member-of-each-item) |
| `Tolerance(x => x.Total, 0.01m)` | Compares a number, a `TimeSpan`, a `DateTime` or a `DateTimeOffset` within a tolerance | [Compare a number or a date within a tolerance](#compare-a-number-or-a-date-within-a-tolerance) |

## What each type compares

| Type | How it compares |
|---|---|
| A class, a struct or a record | Each public field and property, including those of base types |
| A one-dimensional array, or a class or interface that implements `IList<T>` or `IReadOnlyList<T>` | The number of items, then each item in order, or each item without order when `Unordered` names it |
| A class or interface that implements `IDictionary<TKey, TValue>` or `IReadOnlyDictionary<TKey, TValue>` | The value at each key, then the keys that only one side has |
| A class or interface that implements `ISet<T>` or `IReadOnlySet<T>` | The items, without order |
| A primitive, a string or an enum | `Equals` |
| A type that implements `IEquatable<T>` and is not a record | `Equals` |
| Any other collection, an interface, or a type in a `System` or `Microsoft` namespace | `Equals` |
| A type with no public field or property, or a type the generated code cannot name, such as a private nested type | `Equals` |
| An open generic type, such as `T` in a generic helper | `Equals` |

A type with no public field or property, or one the generated code cannot name, compares by reference when it has no `Equals` of its own, so the build warns with [VG0011](../diagnostics/VG0011.md) at the call. A call whose type is an open generic type warns with [VG0016](../diagnostics/VG0016.md).

Null on one side is a difference at that path. The [messages page](messages.md#verifyequivalent) shows a failure for members of records.

## Cycles

A value that refers back to a value on its own path, such as a child that points to its parent, is a cycle. The comparer does not follow it. When both sides refer back to the same depth of the path, the cycle is not a difference. When only one side has a cycle there, or the two refer back to different depths, the message names the value that the cycle goes back to:

```text
  Next: expected no cycle, found a cycle back to the root
  Child.Parent: expected a cycle back to Child, found a cycle back to the root
```

A value that two members share is not a cycle. Each other pair of references compares once, at the first path that reaches it.

These records hold the values in the examples below:

<!-- snippet: verify-equivalent-types -->
<a id='snippet-verify-equivalent-types'></a>
```cs
public sealed record InvoiceLine(string Sku, int Quantity);

public sealed record Invoice(int Id, List<InvoiceLine> Lines, string[] Tags);

public sealed record Stock(Dictionary<string, int> Levels, HashSet<string> Tags);

public sealed record OrderLine(int Id, string Sku, int Quantity);

public sealed record PurchaseOrder(int Id, List<OrderLine> Lines, List<OrderLine> Returns);

public sealed record OrderDto(int Id, string Customer, decimal Total, DateTime PlacedAt, List<InvoiceLine> Lines);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L116-L128' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-equivalent-types' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Arrays and lists

An array or a list compares its items in order. The path of an item gives its index, and an item that is a record compares member by member:

<!-- snippet: verify-equivalent-items -->
<a id='snippet-verify-equivalent-items'></a>
```cs
var parsed = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 1)], ["gift"]);
var expected = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 3)], ["gift"]);
VerifyEquivalent(parsed, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L21-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-equivalent-items' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: equivalent-items -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  Lines[1].Quantity: expected 3, found 1
  at EquivalentMessages.cs:24
```
<!-- endMessage -->

When the two have a different number of items, the message gives both counts. The items at the indexes both have still compare, so the first item that differs is listed too:

<!-- snippet: verify-equivalent-counts -->
<a id='snippet-verify-equivalent-counts'></a>
```cs
var parsed = new Invoice(7, [new InvoiceLine("A-1", 1)], ["gift", "fragile"]);
var expected = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 3)], ["gift"]);
VerifyEquivalent(parsed, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L30-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-equivalent-counts' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: equivalent-counts -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  Lines: expected 2 items, found 1 item
  Lines[0].Quantity: expected 2, found 1
  Tags: expected 1 item, found 2 items
  at EquivalentMessages.cs:33
```
<!-- endMessage -->

## Unordered and Ignore

A third argument changes the comparison for the members it names. `Unordered` compares the items of an array or a list without order. `Ignore` skips a member. Each takes a lambda that names the member by a chain of member accesses, such as `x => x.Customer.Address`, and `x => x` names the value itself for `Unordered`. The options lambda runs once before the comparison and records each option. Each option reads its member from the source text of its lambda, which the compiler passes, so the member lambdas never run. The comparer that the generator registered for the type asks the recorded options at each member:

<!-- snippet: verify-equivalent-options -->
<a id='snippet-verify-equivalent-options'></a>
```cs
var parsed = new Invoice(8, [new InvoiceLine("B-2", 3), new InvoiceLine("A-1", 2)], ["gift", "gift"]);
var expected = new Invoice(7, [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 3)], ["fragile", "gift"]);
VerifyEquivalent(parsed, expected, options => options.Unordered(x => x.Lines).Unordered(x => x.Tags).Ignore(x => x.Id));
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L66-L70' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-equivalent-options' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An unordered list matches each expected item with an actual item that is equivalent to it, each item once, so duplicates count. The message lists each expected item with no match as missing, and each actual item with no match as extra:

<!-- message: equivalent-options -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  Tags: missing "fragile"
  Tags: extra "gift"
  at EquivalentMessages.cs:69
```
<!-- endMessage -->

An option applies only to the call that has it. Other calls that compare the same types still compare in order and read every member. A lambda that the generator cannot read, or that names a member the comparer does not read, is build error [VG0010](../diagnostics/VG0010.md). `Ignore`, `Unordered` and `Tolerance` cannot name a member of the items of an array, a list, a dictionary or a set. `IgnoreEach` skips a member of each item of an array or a list. A set already compares without order, so `Unordered` names only an array or a list.

## Ignore a member of each item

`IgnoreEach` takes two lambdas. The first names an array or a list, and the second names a member of its items, such as `options.IgnoreEach(x => x.Lines, line => line.Id)`. Each item of that array or list then compares every member except that one. Another array or list with the same item type still compares the member, and so does an array or list at another path:

<!-- snippet: verify-equivalent-ignore-each -->
<a id='snippet-verify-equivalent-ignore-each'></a>
```cs
var parsed = new PurchaseOrder(7, [new OrderLine(101, "A-1", 2), new OrderLine(102, "B-2", 1)], [new OrderLine(103, "C-3", 1)]);
var expected = new PurchaseOrder(7, [new OrderLine(1, "A-1", 2), new OrderLine(2, "B-2", 3)], [new OrderLine(3, "C-3", 1)]);
VerifyEquivalent(parsed, expected, options => options.IgnoreEach(x => x.Lines, line => line.Id));
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L75-L79' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-equivalent-ignore-each' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Lines` skips `Id` on each line and still compares `Quantity`. `Returns` holds the same item type and still compares `Id`:

<!-- message: equivalent-ignore-each -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  Lines[1].Quantity: expected 3, found 1
  Returns[0].Id: expected 3, found 103
  at EquivalentMessages.cs:78
```
<!-- endMessage -->

The second lambda can name a chain of members, such as `line => line.Product.Id`. With `Unordered` on the same array or list, each expected item matches an actual item that is equivalent to it without the member, each item once, so duplicates still count. When one pair of items appears in both lists, the list without the option still compares the member for that pair.

## Compare a number or a date within a tolerance

`Tolerance` takes a lambda that names a member and the largest difference that still counts as equal. A number takes a tolerance of its own type, such as `options.Tolerance(x => x.Total, 0.01m)` for a `decimal`. A `TimeSpan`, a `DateTime` or a `DateTimeOffset` takes a `TimeSpan`, such as `options.Tolerance(x => x.PlacedAt, TimeSpan.FromSeconds(1))`. A nullable member works too, and null on both sides is equal. Other members still compare with `Equals`:

<!-- snippet: verify-equivalent-tolerance -->
<a id='snippet-verify-equivalent-tolerance'></a>
```cs
var order = new OrderDto(7, "Ada", 30.004m, new DateTime(2026, 11, 17, 9, 30, 0), [new InvoiceLine("A-1", 2)]);
var expected = new { Total = 30m, PlacedAt = new DateTime(2026, 11, 17, 9, 30, 5) };
VerifyEquivalent(order, expected, options => options.Tolerance(x => x.Total, 0.01m).Tolerance(x => x.PlacedAt, TimeSpan.FromSeconds(1)));
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L93-L97' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-equivalent-tolerance' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Total` differs by 0.004, which is within 0.01. `PlacedAt` differs by 5 seconds, so the message gives the tolerance with the expected value:

<!-- message: equivalent-tolerance -->
```text
VerifyEquivalent failed: order is not equivalent to expected
  PlacedAt: expected 11/17/2026 09:30:05 within 00:00:01, found 11/17/2026 09:30:00
  at EquivalentMessages.cs:96
```
<!-- endMessage -->

The options lambda runs once before the comparison to record each option with its tolerance, so the tolerance can be any expression, such as a variable. The member lambdas still never run. A `DateTime` compares its ticks and ignores its `Kind`. A `DateTimeOffset` compares the instant, so two values with different offsets for the same instant are equal.

## Dictionaries and sets

A dictionary compares by key. For each key that both have, the values compare, and the path names the key. A value that is a record compares member by member. Each entry whose key only the expected dictionary has is missing, and each entry whose key only the actual dictionary has is extra. Each dictionary looks up keys with its own key comparer, so a dictionary built with `StringComparer.OrdinalIgnoreCase` matches keys without case:

<!-- snippet: verify-equivalent-dictionary -->
<a id='snippet-verify-equivalent-dictionary'></a>
```cs
var parsed = new Stock(new() { ["gift"] = 3, ["wrap"] = 1 }, ["gift"]);
var expected = new Stock(new() { ["gift"] = 5, ["card"] = 2 }, ["gift"]);
VerifyEquivalent(parsed, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L48-L52' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-equivalent-dictionary' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: equivalent-dictionary -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  Levels["gift"]: expected 5, found 3
  Levels: missing "card": 2
  Levels: extra "wrap": 1
  at EquivalentMessages.cs:51
```
<!-- endMessage -->

A set compares its items without order. An item that the comparer does not walk, such as a string, is looked up with the set's own `Contains`. An item that it walks, such as a record, matches an item of the other set that is equivalent to it, as in an unordered list. The message lists each expected item with no match as missing, and each actual item with no match as extra:

<!-- snippet: verify-equivalent-set -->
<a id='snippet-verify-equivalent-set'></a>
```cs
var parsed = new Stock(new() { ["gift"] = 3 }, ["fragile", "gift"]);
var expected = new Stock(new() { ["gift"] = 3 }, ["gift", "express"]);
VerifyEquivalent(parsed, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L57-L61' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-equivalent-set' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: equivalent-set -->
```text
VerifyEquivalent failed: parsed is not equivalent to expected
  Tags: missing "express"
  Tags: extra "fragile"
  at EquivalentMessages.cs:60
```
<!-- endMessage -->

## Compare with a value of another type

The expected value can have another type than the actual one, such as an anonymous object that holds only the members the test cares about. Each public field and property of the expected value compares with the member of the same name in the actual value. A member that only the actual value has is not compared. A member that only the expected value has is a difference. A member that is an object, an array or a list compares the same way, so an anonymous object can hold another anonymous object or an array of them:

<!-- snippet: verify-equivalent-other-type -->
<a id='snippet-verify-equivalent-other-type'></a>
```cs
var order = new OrderDto(7, "Ada", 30.004m, new DateTime(2026, 11, 17, 9, 30, 0), [new InvoiceLine("A-1", 2), new InvoiceLine("B-2", 1)]);
var expected = new { Id = 7, Customer = "Bo", Lines = new[] { new { Sku = "A-1", Quantity = 2 }, new { Sku = "B-2", Quantity = 3 } }, Email = "ada@example.com" };
VerifyEquivalent(order, expected);
```
<sup><a href='/samples/Messages/EquivalentMessages.cs#L84-L88' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-equivalent-other-type' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`OrderDto` has no `Email`, so the message says that the member is missing. It does not compare `Total` or `PlacedAt`, because the anonymous object does not have them:

<!-- message: equivalent-other-type -->
```text
VerifyEquivalent failed: order is not equivalent to expected
  Customer: expected "Bo", found "Ada"
  Lines[1].Quantity: expected 3, found 1
  Email: expected "ada@example.com", found no member
  at EquivalentMessages.cs:87
```
<!-- endMessage -->

Two members whose types convert to one another compare as the wider type, so an `int` of 30 in the anonymous object equals a `decimal` of 30 in the DTO. Two arrays or lists compare their items in pairs, and so do two sets. Two dictionaries with the same key type compare the values at each key. Two members of other types that neither convert compare with `Equals`, which is false unless one type defines it for the other. A call whose two values convert to one type, such as a derived record against its base record, compares them as that type.

The option lambdas name members of the expected value, so `options => options.Ignore(x => x.Email)` skips the `Email` that only the expected value has. Every option works with two types. A lambda that names a member the actual value lacks is build error [VG0010](../diagnostics/VG0010.md), except an `Ignore` of that member.

The comparer of an anonymous type takes the value as `object` and casts it to an anonymous type that the generator writes with the same member names and types. C# gives both the same type, so the comparer needs no reflection.

## Collect failures with CheckEquivalent

`VerifyEquivalent` throws at the first call that finds a difference, also inside a `VerifyScope`. `CheckEquivalent` takes the same arguments and options and compares the same way. It records its failure in the current `VerifyScope` and returns, so the calls after it still run. When the scope ends, it throws one `VerifyException` that lists every failure:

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

The scope lists the failure of the first call and of the `HaveCount` check. The second call finds no difference, so it records nothing. The [messages page](messages.md#checkequivalent) shows the output from a real run.

With no open scope, `CheckEquivalent` throws at once, as `VerifyEquivalent` does. [Soft checks in a VerifyScope](check.md) shows how to open a scope in each test framework.

## Without the generator

Without the generator, `VerifyEquivalent` and `CheckEquivalent` compare the two values with `Equals`, and the options do not run. A record then still compares member by member, but a class compares by reference, and so does a list. The message gives both values and says that the generator registered no comparer for these types. A type that the generated code cannot name, such as a private nested type, compares the same way with the generator, and the build reports it as [VG0011](../diagnostics/VG0011.md).

Two values of different types compare with `object.Equals`, also when one converts to the other. A call such as `VerifyEquivalent(1, 1L)` binds to the overload with two types, so without the generator it fails with `expected 1, found 1`. Before the overload with two types existed, that call converted both values to `long` and passed. A value of another type, such as an anonymous object, is not equal unless its type defines `Equals` for the other type. With the generator, both calls compare as described above.

## Under Native AOT

The comparer is generated code, so `VerifyEquivalent` and `CheckEquivalent` run under Native AOT and give the same message as on the JIT. `samples/VerifyAot` checks a `VerifyEquivalent` failure and a `CheckEquivalent` failure in a scope under Native AOT and on the JIT, with and without `IgnoreEach`. It also compares a record with anonymous objects, with a `Tolerance` for a `decimal` and a `DateTime`. [Run tests under Native AOT](run-tests-under-native-aot.md) shows how to publish a test project.
