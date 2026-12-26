# Check values with Should()

At the end of this page you can write fluent checks with `Should()` for values, nulls, numbers, dates, strings, collections, dictionaries, types and exceptions, and read the failure each one gives. A failure shows the actual value, the expected value, the check's text, its file and its line.

The checks take the names of FluentAssertions: `Should()`, the check methods, their `because` and `becauseArgs` parameters, `And` and `Which`. No code is generated for a check. `Should()` takes the subject's source text, file and line from the compiler, so a failure has them under every test framework and under Native AOT.

[Fluent checks](../design/fluent-checks.md) is the design. A condition that has no fluent call takes `Should().BeTrue()`, as [the messages page](messages.md#a-condition-with-no-fluent-call) shows.

## Add the namespace

The checks are in the `VerificationGlue` package, in the `VerificationGlue.Fluent` namespace:

<!-- snippet: fluent-using -->
<a id='snippet-fluent-using'></a>
```cs
using VerificationGlue.Fluent;
```
<sup><a href='/samples/TestsGettingStarted/FluentCartTests.cs#L1-L3' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluent-using' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test that uses FluentAssertions moves by changing its `using` from `FluentAssertions` to `VerificationGlue.Fluent`, for the calls this page lists. [Known differences from FluentAssertions](fluentassertions-differences.md) lists each case where a call behaves differently, and why.

## Check a value

`Should()` returns the checks that fit the subject's type. Each check returns a value whose `And` continues with the same subject. The `because` argument says why the check must pass, and `becauseArgs` are formatted into it:

<!-- snippet: fluent-values -->
<a id='snippet-fluent-values'></a>
```cs
cart.Total.Should().Be(6, "two apples cost 3 each");
cart.Total.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(10);
(cart.Total / 4.0).Should().BeApproximately(1.5, 0.01);
cart.Should().NotBeNull();
```
<sup><a href='/samples/TestsGettingStarted/FluentCartTests.cs#L20-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluent-values' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A failed check gives a `VerifyException`. It throws the exception, or records it in the open `VerifyScope`, as [See every failure of a test at once](#see-every-failure-of-a-test-at-once) describes. Its message has one labelled line for each part:

<!-- snippet: message-fluent-value -->
<a id='snippet-message-fluent-value'></a>
```cs
order.Total.Should().Be(30, "a refund restores the total");
```
<sup><a href='/samples/Messages/FluentMessages.cs#L12-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-value' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-value -->
```text
check     order.Total.Should().Be(30)
at        FluentMessages.cs:13
actual    order.Total = 27
expected  30
because   a refund restores the total
detail    3 less than expected
```
<!-- endMessage -->

The `detail` line explains the difference. For a number it gives how far the value is from the expected one.

The same lines are on the exception's `Check` property, a `CheckFailure`. Its `Text`, `File`, `Line`, `SubjectText`, `Actual`, `Expected`, `Because` and `Detail` hold them, so a tool reads the failure without parsing the message. Under `VerificationGlue.Tests`, the lines open the [failure record](messages.md#the-failure-record-in-verificationgluetests) of the test.

A check that names a relation shows the relation as the expected value:

<!-- snippet: message-fluent-relation -->
<a id='snippet-message-fluent-relation'></a>
```cs
order.Total.Should().BeInRange(30, 50);
```
<sup><a href='/samples/Messages/FluentMessages.cs#L20-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-relation' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-relation -->
```text
check     order.Total.Should().BeInRange(30, 50)
at        FluentMessages.cs:21
actual    order.Total = 27
expected  between 30 and 50
```
<!-- endMessage -->

`BeApproximately` compares a `float`, a `double` or a `decimal` within a precision, and gives the difference:

<!-- snippet: message-fluent-approximately -->
<a id='snippet-message-fluent-approximately'></a>
```cs
rate.Should().BeApproximately(0.2, 0.001);
```
<sup><a href='/samples/Messages/FluentMessages.cs#L28-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-approximately' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-approximately -->
```text
check     rate.Should().BeApproximately(0.2, 0.001)
at        FluentMessages.cs:29
actual    rate = 0.205
expected  0.2 within 0.001
detail    differs by 0.005
```
<!-- endMessage -->

## The calls by subject type

| Subject | Calls |
|---|---|
| Any type | `Be`, `NotBe`, `BeNull`, `NotBeNull`, `BeSameAs`, `NotBeSameAs`, `BeOfType<T>`, `BeAssignableTo<T>` |
| `bool` | `BeTrue`, `BeFalse`, `Be` |
| `bool?` | `BeTrue`, `BeFalse`, `Be`, `BeNull`, `NotBeNull`, `HaveValue`, `NotHaveValue` |
| `int`, `long`, `short`, `byte`, `sbyte`, `ushort`, `uint`, `ulong`, `float`, `double`, `decimal` and each as nullable | `Be`, `NotBe`, `BeGreaterThan`, `BeGreaterThanOrEqualTo`, `BeLessThan`, `BeLessThanOrEqualTo`, `BeInRange`, `BePositive`, `BeNegative` |
| `float`, `double`, `decimal` and each as nullable | `BeApproximately(expected, precision)` |
| A nullable number | `BeNull`, `NotBeNull`, `HaveValue`, `NotHaveValue` |
| A type that implements `IComparable<T>`, such as `DateTime`, `DateTimeOffset`, `TimeSpan`, `DateOnly`, `TimeOnly`, `Guid` or `Version`, and each value type as nullable | The calls for any type, and `BeGreaterThan`, `BeGreaterThanOrEqualTo`, `BeLessThan`, `BeLessThanOrEqualTo`, `BeInRange` |
| `string` | `Be`, `NotBe`, `BeNull`, `NotBeNull`, `BeEmpty`, `NotBeEmpty`, `BeNullOrEmpty`, `NotBeNullOrEmpty`, `BeNullOrWhiteSpace`, `NotBeNullOrWhiteSpace`, `StartWith`, `EndWith`, `Contain`, `NotContain`, `HaveLength` |
| `T[]`, `List<T>`, `IList<T>`, `IReadOnlyList<T>`, `ICollection<T>`, `IReadOnlyCollection<T>`, `IEnumerable<T>` | `HaveCount`, `BeEmpty`, `NotBeEmpty`, `Contain`, `NotContain`, `ContainSingle`, `Equal`, `BeNull`, `NotBeNull`, `BeSameAs`, `NotBeSameAs`, `OnlyContain(predicate)`, `Contain(predicate)` |
| `Dictionary<TKey, TValue>`, `IDictionary<TKey, TValue>`, `IReadOnlyDictionary<TKey, TValue>` | The collection calls but `OnlyContain` and `Contain(predicate)`, and `ContainKey`, `NotContainKey` |
| `Action` | `Throw<T>`, `ThrowExactly<T>`, `NotThrow` |
| `Func<Task>` | `ThrowAsync<T>`, `ThrowExactlyAsync<T>`, `NotThrowAsync` |
| The result of a `Throw` call | `WithMessage`, `WithInnerException<T>`, `Which` |

The ordering checks of a comparable type compare with `CompareTo`, and fail on a null subject. A failure shows the value and the relation as for a number, such as `between 12/01/2026 00:00:00 and 12/02/2026 00:00:00`. `BeCloseTo` and the other date checks do not exist yet.

A subject whose static type is a collection type not in the table, such as `HashSet<T>`, `IOrderedEnumerable<T>` or your own collection, gets the collection calls. A dictionary type not in the table, such as `SortedDictionary<TKey, TValue>`, gets the dictionary calls. A collection does not get `BeOfType<T>` or `BeAssignableTo<T>`, so write `((object)items).Should().BeOfType<List<int>>()` to check its type.

The calls are typed. `Be` on an `int` takes an `int`, so `count.Should().Be("3")` is error CS1503 at build time. `test/VerificationGlue.Specs/FluentTypingSpecs.cs` compiles that line and checks the error.

## Check a string

Every string comparison is ordinal:

<!-- snippet: fluent-strings -->
<a id='snippet-fluent-strings'></a>
```cs
var sku = "apple-7";
sku.Should().StartWith("apple").And.EndWith("-7").And.HaveLength(7);
sku.Should().Contain("le-").And.NotContain(" ");
```
<sup><a href='/samples/TestsGettingStarted/FluentCartTests.cs#L31-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluent-strings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Be` gives the first index where the two strings differ:

<!-- snippet: message-fluent-string -->
<a id='snippet-message-fluent-string'></a>
```cs
order.Shipping.Should().Be("standart");
```
<sup><a href='/samples/Messages/FluentMessages.cs#L36-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-string' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-string -->
```text
check     order.Shipping.Should().Be("standart")
at        FluentMessages.cs:37
actual    order.Shipping = "standard"
expected  "standart"
detail    first difference at index 7: 'd' in actual, 't' in expected
```
<!-- endMessage -->

## Check null and types

`NotBeNull` shows `null` as the actual value:

<!-- snippet: message-fluent-null -->
<a id='snippet-message-fluent-null'></a>
```cs
order.Should().NotBeNull();
```
<sup><a href='/samples/Messages/FluentMessages.cs#L44-L46' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-null' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-null -->
```text
check     order.Should().NotBeNull()
at        FluentMessages.cs:45
actual    order = null
expected  not null
```
<!-- endMessage -->

`BeOfType<T>` and `BeAssignableTo<T>` return the subject as a `T` in `Which`:

<!-- snippet: fluent-types -->
<a id='snippet-fluent-types'></a>
```cs
object prices = Mock.Of<IPrices>();
prices.Should().BeAssignableTo<IPrices>().Which.PriceOf("apple").Should().Be(0);
```
<sup><a href='/samples/TestsGettingStarted/FluentCartTests.cs#L54-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluent-types' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A failed type check shows the run-time type and the expected type:

<!-- snippet: message-fluent-type -->
<a id='snippet-message-fluent-type'></a>
```cs
item.Should().BeOfType<Order>();
```
<sup><a href='/samples/Messages/FluentMessages.cs#L52-L54' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-type' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-type -->
```text
check     item.Should().BeOfType<Order>()
at        FluentMessages.cs:53
actual    Cart
expected  Order
```
<!-- endMessage -->

## Check a collection

`ContainSingle` returns the one item in `Which`. A sequence that is not an array or a list is read once for a check, so a LINQ query runs its code once for the check and its failure:

<!-- snippet: fluent-collections -->
<a id='snippet-fluent-collections'></a>
```cs
List<string> skus = ["apple", "pear"];
skus.Should().HaveCount(2).And.Contain("pear").And.Equal(["apple", "pear"]);
skus.Where(sku => sku.StartsWith('p')).Should().ContainSingle().Which.Should().Be("pear");

var stock = new Dictionary<string, int> { ["apple"] = 4 };
stock.Should().ContainKey("apple").And.NotContainKey("plum");
```
<sup><a href='/samples/TestsGettingStarted/FluentCartTests.cs#L41-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluent-collections' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A failure shows up to 10 items. `Equal` gives the first index that differs, or the difference in length:

<!-- snippet: message-fluent-equal -->
<a id='snippet-message-fluent-equal'></a>
```cs
order.Lines.Should().Equal([10, 25]);
```
<sup><a href='/samples/Messages/FluentMessages.cs#L60-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-equal' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-equal -->
```text
check     order.Lines.Should().Equal([10, 25])
at        FluentMessages.cs:61
actual    order.Lines = [10, 20]
expected  [10, 25]
detail    first difference at index 1: 20 in actual, 25 in expected
```
<!-- endMessage -->

`OnlyContain` checks that the collection has items and that every item matches a predicate. `Contain` with a predicate checks that one item matches. Each failure shows the predicate's source text, as you wrote it. `OnlyContain` adds the index and value of the first item that does not match:

<!-- snippet: message-fluent-only-contain -->
<a id='snippet-message-fluent-only-contain'></a>
```cs
order.Lines.Should().OnlyContain(line => line < 15);
```
<sup><a href='/samples/Messages/FluentMessages.cs#L123-L125' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-only-contain' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-only-contain -->
```text
check     order.Lines.Should().OnlyContain(line => line < 15)
at        FluentMessages.cs:124
actual    order.Lines = [10, 20]
expected  only items matching line => line < 15
detail    item at index 1 does not match: 20
```
<!-- endMessage -->

The failure of `Contain` with a predicate shows the items, up to 10. A null collection fails both checks, and so does an empty one. These two checks take `because` but no `becauseArgs`, because their third parameter takes the predicate's text. Write the reason as an interpolated string, such as `$"order {order.Id} has no free line"`.

`Equal` on a dictionary compares the entries in any order, and its failure gives the first key that differs. `ContainKey` uses the dictionary's own comparer, and its failure shows the keys the dictionary holds:

<!-- snippet: message-fluent-key -->
<a id='snippet-message-fluent-key'></a>
```cs
stock.Should().ContainKey("C-3");
```
<sup><a href='/samples/Messages/FluentMessages.cs#L68-L70' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-key' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-key -->
```text
check     stock.Should().ContainKey("C-3")
at        FluentMessages.cs:69
actual    stock.Keys = ["A-1", "B-2"]
expected  contains key "C-3"
```
<!-- endMessage -->

## Check an exception

`Throw<T>` runs an `Action` and passes when it throws a `T` or a type derived from it. `ThrowExactly<T>` passes only for a `T`. `WithMessage` matches the message with a pattern where `*` matches any text and `?` one character. The match is ordinal, and a `\r\n` line break matches a `\n`. `ThrowAsync<T>` awaits a `Func<Task>`, and an exception thrown before the task is returned counts as thrown by the task:

<!-- snippet: fluent-exceptions -->
<a id='snippet-fluent-exceptions'></a>
```cs
Action add = () => cart.Add(null!, 1);
add.Should().NotThrow();

Action parse = () => int.Parse("seven");
parse.Should().Throw<FormatException>().WithMessage("*seven*");

using var cancelled = new CancellationTokenSource();
cancelled.Cancel();
Func<Task> checkout = () => cart.CheckoutAsync(cancelled.Token);
await checkout.Should().ThrowAsync<OperationCanceledException>();
```
<sup><a href='/samples/TestsGettingStarted/FluentCartTests.cs#L65-L76' title='Snippet source file'>snippet source</a> | <a href='#snippet-fluent-exceptions' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A failure shows the type and message of the exception thrown, or `nothing thrown`. The exception thrown is the `InnerException` of the failure:

<!-- snippet: message-fluent-throw -->
<a id='snippet-message-fluent-throw'></a>
```cs
Action refund = () => throw new InvalidOperationException($"Order {order.Id} has no line 9.");
refund.Should().Throw<ArgumentOutOfRangeException>();
```
<sup><a href='/samples/Messages/FluentMessages.cs#L76-L79' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-throw' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-throw -->
```text
check     refund.Should().Throw<ArgumentOutOfRangeException>()
at        FluentMessages.cs:78
actual    InvalidOperationException: Order 7 has no line 9.
expected  ArgumentOutOfRangeException
```
<!-- endMessage -->

<!-- snippet: message-fluent-with-message -->
<a id='snippet-message-fluent-with-message'></a>
```cs
Action refund = () => throw new ArgumentOutOfRangeException("line", "Line 9 is not on the order.");
refund.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*quantity*");
```
<sup><a href='/samples/Messages/FluentMessages.cs#L84-L87' title='Snippet source file'>snippet source</a> | <a href='#snippet-message-fluent-with-message' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- message: fluent-with-message -->
```text
check     refund.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*quantity*")
at        FluentMessages.cs:86
actual    "Line 9 is not on the order. (Parameter 'line')"
expected  "*quantity*"
```
<!-- endMessage -->

## See every failure of a test at once

Inside a `VerifyScope`, a failed fluent check records its failure and the test goes on. The scope fails the test with every failure when it ends, as `AssertionScope` does in FluentAssertions. Under any framework, `VerificationGlue.Tests` included, a check throws at once unless the test opens a scope. In `VerificationGlue.Tests`, `[SoftChecks]` on a test, a class or the assembly makes its checks record in the runner's scope instead. [Soft checks in a VerifyScope](check.md) shows both.

## What the checks do not cover yet

`BeEquivalentTo`, the predicate checks `Match`, `AllSatisfy` and `Satisfy`, and the checks of dates, order, events, XML and JSON are not in the first set. [Not in the first set](../design/fluent-checks.md#not-in-the-first-set) gives the reason for each. Until they come, use `VerifyEquivalent`, a `foreach` with a check for each item, or `Should().BeTrue()` on the condition.
