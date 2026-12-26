# Fluent checks

Status: design, 2026-12-03. Parent: [Goal 1 of the next star](../next-star.md#goal-1-failures-an-agent-can-act-on), parts 1 to 3. Companion: [failure-record.md](failure-record.md), which writes the values of a failed check and the record around it. Evidence: [What generating code for each Verify call costs](../research/verify-build-cost.md).

A fluent check shows its actual value, its expected value, its source text, its file and its line, with no code generated for it. The checks take the names of FluentAssertions, `Should()` and its calls, as the owner decided on 2026-12-03. A condition that has no fluent call takes `Should().BeTrue()`. `Verify(() => ...)` and `Check(() => ...)` are removed, by the owner's decision of the same day. `Verify(bool)` and `Check(bool)` are removed with tier 3, by the owner's decision of 2026-12-04, and each becomes a fluent check.

Inside a `VerifyScope`, a failed fluent check records its failure and the test goes on, and the scope fails the test with every failure when it ends, as `AssertionScope` does in FluentAssertions. This replaces `Check(condition)` as the soft form, by the owner's decision of 2026-12-04. [Soft checks in a scope](#soft-checks-in-a-scope) gives the rules.

This page also replaces three parts of [verification-glue.md](verification-glue.md) whose plan was cancelled on 2026-12-03 because the generator bound them to each call site: `[VerifyFormatter]`, `Eventually` and `VerifyOutcome`. Formatting is in [failure-record.md](failure-record.md#values-the-json-writers). `Eventually` and custom checks are below.

## What the user gets

```csharp
using VerificationGlue.Fluent;

order.Total.Should().Be(30, "a refund restores the total");
order.Name.Should().StartWith("order").And.HaveLength(7);
order.Lines.Should().ContainSingle().Which.Sku.Should().Be("A-1");
order.Total.Should().Be("30");                                              // build error: CS1503, a decimal is not compared with a string
var refund = () => orders.Refund(order, line: 9);
refund.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*line*");
await Eventually(() => queue.Count.Should().Be(3), TimeSpan.FromSeconds(2));
order.Lines.All(line => line.Quantity > 0).Should().BeTrue();               // no fluent call fits, so the condition's value
```

Under any test framework, a failed check gives a `VerifyException` whose message is the `check` section of the record. With no open scope the check throws it:

```text
check     order.Total.Should().Be(30)
at        tests/Shop.Tests/OrderTests.cs:14
actual    order.Total = 27
expected  30
because   a refund restores the total
```

Under `VerificationGlue.Tests` the same lines open the [failure record](failure-record.md#what-the-user-gets), and the record adds the tracked objects, the class state, the parameters and the mock calls.

## Names, not code

The surface takes the public names that a test writes with FluentAssertions: `Should()`, the check methods, their `because` and `becauseArgs` parameters, `And`, `Which`, `Subject` and `WithMessage`. A test written with those names moves by changing its `using` from `FluentAssertions` to `VerificationGlue.Fluent`, for the calls this page covers.

Nothing else is taken.

- No FluentAssertions code, documentation, XML comment, failure message or guide is copied, translated or adapted. Our implementation, our comments, our messages and our guides are written from this page.
- The types that `Should()` returns have names of our own. A test does not write them. A custom check does, and a FluentAssertions custom check is written against an API we do not offer, so it is rewritten either way.
- Our failure text is the record's `check` section and differs from FluentAssertions' messages.
- The comparison suite of the next star's acceptance list references FluentAssertions as a package, in a test project that does not ship. It pins a 7.x version, which is under the Apache 2.0 licence. Version 8 moved to a licence from Xceed that requires a paid licence for commercial use ([InfoQ, January 2025](https://www.infoq.com/news/2025/01/fluent-assertions-v8-license)). The suite runs the same cases against both libraries and records each difference in outcome.

## How a check holds both values

`Should()` is an extension method with one overload for each family of subject types. Each overload takes caller-info parameters after the subject:

```csharp
public static NumericShould<int> Should(
    this int subject,
    [CallerArgumentExpression(nameof(subject))] string? subjectText = null,
    [CallerFilePath] string file = "",
    [CallerLineNumber] int line = 0)
```

It returns a `readonly struct` that holds the subject, its source text, the file and the line. Each check method on the struct compares the subject with its argument. When the comparison fails, it builds a `CheckFailure` from the subject, the argument and the caller info it holds. It records the failure in the current `VerifyScope`, or throws it when no scope is open.

- **The actual value** is the subject. **The expected value** is the argument of the check, or a description such as `greater than 0` for a check that names a relation. [The first set of calls](#the-first-set-of-calls) gives each one.
- **The source text** of the subject comes from `[CallerArgumentExpression]` on `Should()`. The check's text, such as `order.Total.Should().Be(30)`, is built from the subject's text, the check's name and its written arguments.
- **The expected argument's source text is not captured.** Every check ends with `string because = "", params object[] becauseArgs`, as in FluentAssertions, and a `params` parameter must be the last one. A `[CallerArgumentExpression]` parameter before `because` would bind to a string the user passed as the reason. So `Be(expectedTotal)` is shown as `Be(30)`, and the file and line take a reader to the source. `OnlyContain` and `Contain(predicate)` are the exceptions, as [Checks that take a predicate](#checks-that-take-a-predicate) sets out.
- **The file and line** are those of the `Should()` call. In a chain over several lines, that is the line of `Should()`.
- **The check line is the same under Native AOT,** because no part of it comes from a stack trace or a source file at run time.

A passing check allocates nothing. The struct lives on the stack, `Be` compares with `EqualityComparer<T>.Default`, and an empty `params` array is `Array.Empty<object>()`. Values are written only when a check fails. A passing check reports its file and line to `CheckReports.Listener`, the hook that Goal 3 uses, which costs one `AsyncLocal` read when no runner set it. `CaptureValue` and `DiffValue` of [the failure record](failure-record.md#track-capturevalue-and-diffvalue) do not use the hook. A test writes a value when it calls them, not at each check.

The surface is typed. `Be` on a `NumericShould<int>` takes an `int`, so `count.Should().Be("3")` is error CS1503 at build time.

### The failure a check gives

`VerifyException` gets a `Check` property of type `CheckFailure`, null for an exception that did not come from a check. `CheckFailure` holds:

| Member | Holds |
|---|---|
| `Text` | The check's text, such as `order.Total.Should().Be(30)` |
| `File`, `Line` | The caller info of `Should()`, or of the `VerifySyntax` call |
| `SubjectText` | The subject's source text, such as `order.Total` |
| `Actual` | The subject, written by the value writers of [failure-record.md](failure-record.md#how-a-value-appears-in-a-failure) |
| `Expected` | The argument or the description |
| `Because` | The reason, with `becauseArgs` formatted into it, or null |
| `Detail` | Lines that explain the difference, such as the first index where two strings differ, or none |

The exception's message is the `check` section written from these members. `VerifyException` keeps `IAssertionException`, so xunit reports the failure as an assertion failure. The runner reads `Check` to build the record, so the record does not parse a message.

## The first set of calls

The first set holds the calls that need no generator. It covers the ten condition shapes of `test/ColdBuild`, the examples of the next star and the checks of our samples. The sweep of fluent checks in Goal 4 of the next star counts which calls real projects use, and that count picks the next set. Every call takes `because` and returns a value with `And`, which continues the chain on the same subject. Every call but `OnlyContain` and `Contain(predicate)` also takes `becauseArgs`.

| Subject | Calls | Actual and expected in a failure |
|---|---|---|
| Any type `T`, through `ObjectShould<T>` | `Be`, `NotBe`, `BeNull`, `NotBeNull`, `BeSameAs`, `NotBeSameAs`, `BeOfType<TExpected>`, `BeAssignableTo<TExpected>` | The value and the argument. `null` and `not null`. For a type check, the run-time type's name and the expected type's name. `BeOfType` and `BeAssignableTo` return `Which` as the subject cast to the type. |
| `bool` | `BeTrue`, `BeFalse`, `Be` | The value and `true` or `false` |
| `bool?`, through `NullableBooleanShould` | `BeTrue`, `BeFalse`, `Be`, `BeNull`, `NotBeNull`, `HaveValue`, `NotHaveValue` | The value or `null`, and `true`, `false`, `null`, `not null` or `a value` |
| `int`, `long`, `short`, `byte`, `sbyte`, `ushort`, `uint`, `ulong`, `float`, `double`, `decimal`, and each as nullable | `Be`, `NotBe`, `BeGreaterThan`, `BeGreaterThanOrEqualTo`, `BeLessThan`, `BeLessThanOrEqualTo`, `BeInRange`, `BePositive`, `BeNegative` | The value, and the argument or a relation such as `greater than or equal to 0` or `between 1 and 5`. `Be` adds a `detail` line with the difference. |
| `float`, `double`, `decimal` | `BeApproximately(expected, precision)` | The value, `30 within 0.01`, and the difference as `detail` |
| A nullable number | `BeNull`, `NotBeNull`, `HaveValue`, `NotHaveValue` | The value or `null`, and `null`, `not null` or `a value` |
| A type that implements `IComparable<T>` and gets `ObjectShould<T>`, such as `DateTime`, `DateTimeOffset`, `TimeSpan`, `DateOnly`, `TimeOnly`, `Guid` and `Version`, and the nullable form of such a value type, through `ComparableShouldExtensions` | The calls of any type, and `BeGreaterThan`, `BeGreaterThanOrEqualTo`, `BeLessThan`, `BeLessThanOrEqualTo`, `BeInRange`, which compare with `CompareTo` | As for a number: the value, and a relation such as `greater than 00:00:02` or `between 12/01/2026 00:00:00 and 12/02/2026 00:00:00`. A null subject fails with the actual value `null`. |
| `string` | `Be`, `NotBe`, `BeNull`, `NotBeNull`, `BeEmpty`, `NotBeEmpty`, `BeNullOrEmpty`, `NotBeNullOrEmpty`, `BeNullOrWhiteSpace`, `NotBeNullOrWhiteSpace`, `StartWith`, `EndWith`, `Contain`, `NotContain`, `HaveLength` | The quoted string and the argument. `Be` adds the first index where the two differ and the character of each as `detail`. `HaveLength` shows both lengths. |
| `T[]`, `List<T>`, `IList<T>`, `IReadOnlyList<T>`, `ICollection<T>`, `IReadOnlyCollection<T>`, `IEnumerable<T>`, through `CollectionShould<T>` | `HaveCount`, `BeEmpty`, `NotBeEmpty`, `Contain(T)`, `NotContain(T)`, `ContainSingle()`, `Equal(IEnumerable<T>)`, `BeNull`, `NotBeNull`, `BeSameAs`, `NotBeSameAs`, `OnlyContain(predicate)`, `Contain(predicate)` | The items, up to the collection limit, and the argument. `BeSameAs` and `NotBeSameAs` compare references and give the failure of the calls of any type. `HaveCount` shows both counts. `Equal` adds the first index that differs with both items, or the difference in length. `ContainSingle` returns `Which` as the one item. `OnlyContain` and `Contain(predicate)` show the predicate's source text. `OnlyContain` adds the index and value of the first item that does not match, and fails on an empty collection. |
| `Dictionary<TKey, TValue>`, `IDictionary<TKey, TValue>`, `IReadOnlyDictionary<TKey, TValue>` | The collection calls but `OnlyContain` and `Contain(predicate)`, and `ContainKey`, `NotContainKey`. `Equal` compares the entries in any order. | The key, and up to 10 keys the dictionary holds. `Equal` adds the first key that is missing, has another value, or is not expected. |
| `Action` | `Throw<TException>()`, `ThrowExactly<TException>()`, `NotThrow()` | The type and message of the exception thrown, or `nothing thrown`, and the expected type |
| `Func<Task>` | `ThrowAsync<TException>()`, `ThrowExactlyAsync<TException>()`, `NotThrowAsync()` | As for `Action`. An exception thrown before the task is returned counts as thrown by the task. |
| The result of a `Throw` call | `WithMessage(pattern)`, `WithInnerException<TInner>()`, `Which` | The message and the pattern, where `*` matches any text and `?` one character. The inner exception's type and the expected type. `Which` is the exception. |

A subject whose static type is a collection type not in the table gets the calls of the row its type implements. A `HashSet<T>`, an `IOrderedEnumerable<T>`, an `ImmutableArray<T>` or a user's own collection gets the collection calls. A `SortedDictionary<TKey, TValue>` or a `ConcurrentDictionary<TKey, TValue>` gets the dictionary calls. C# prefers `Should<T>(this T)`, whose conversion is the identity, over an overload that converts to `IEnumerable<T>`. So each overload carries `[OverloadResolutionPriority]`, which the compiler applies before it compares conversions. The dictionary overloads rank above the collection overloads, and `string` ranks above both. Two interfaces that one type can implement, such as `IList<T>` and `IReadOnlyList<T>`, rank apart, so a type with both is not ambiguous. `Should<T>(this T)` and the other overloads rank 0. The net8.0 build declares the attribute internally, because .NET 8 does not have it. The compiler applies the attribute only on C# 13 and later. On C# 12, such as the net8.0 samples, a collection type not in the table gets `Should<T>(this T)` and the checks of any value. A collection does not get the calls for any type. The collection and dictionary rows have their own `BeSameAs` and `NotBeSameAs`, but no `BeOfType` or `BeAssignableTo`. FluentAssertions keeps those on a collection, and [Known differences from FluentAssertions](../guide/fluentassertions-differences.md) records it.

A `Should<T>(this T) where T : IComparable<T>` overload cannot exist, because a constraint is not part of a signature and `Should<T>(this T)` has the same one. So the ordering checks of a comparable type are extension methods of `ComparableShouldExtensions`, one set on `ObjectShould<T>` and one on `ObjectShould<T?>`, as `BeApproximately` is on `NumericShould<T>`. A number keeps `NumericShould<T>`, and a nullable number keeps `NullableNumericShould<T>`.

### Not in the first set

| Calls | Why they wait |
|---|---|
| `BeEquivalentTo` and `NotBeEquivalentTo` | They are not written yet. The library now finds the comparers of `VerifyEquivalent` by type alone, through `EquivalenceComparers`, so these calls can use them. A call needs no interceptor, and its options run at run time as `VerifyEquivalent`'s do. The generator writes a comparer only for a pair of types that a `VerifyEquivalent` or `CheckEquivalent` call compares, so it must also find the types of these calls. |
| `Match`, `AllSatisfy`, `Satisfy` | They take a predicate or an action. They can take the shape of [Checks that take a predicate](#checks-that-take-a-predicate), which the owner chose on 2026-12-07 for `OnlyContain` and `Contain(predicate)`. |
| Date and time checks other than the ordering checks, such as `BeCloseTo`, `BeSameDateAs` and `HaveYear`, order checks, `Monitor` and `Raise`, execution time, XML and JSON checks | The sweep decides. A date or a time already has `BeGreaterThan`, `BeLessThan` and the other ordering checks of `ComparableShouldExtensions`, which take the place of `BeAfter`, `BeBefore`, `BeOnOrAfter` and `BeOnOrBefore`. Events already have `MonitorEvent`. |

`AssertionScope` itself is not a call of ours. `VerifyScope` takes its place, as [Soft checks in a scope](#soft-checks-in-a-scope) sets out.

### Checks that take a predicate

`OnlyContain` and `Contain(predicate)` joined the first set by the owner's decision of 2026-12-07, for issue #424. They waited because a check that ends in `params object[] becauseArgs` cannot capture its predicate's source text, and a failure with no text for the rule does not say what failed. The owner chose this shape:

```csharp
public ShouldResult<CollectionShould<T>> OnlyContain(
    Func<T, bool> predicate,
    string because = "",
    [CallerArgumentExpression(nameof(predicate))] string? predicateText = null)
```

`Contain(predicate)` has the same parameters. The two calls give up `becauseArgs` in exchange for the predicate's text. `because` is shown as written and is not a format string.

FluentAssertions 7.2.2 and AwesomeAssertions 9.6.0 both take an `Expression<Func<T, bool>>` with `because` and `becauseArgs`. That shape was rejected for two reasons. The expression tree is built and allocates on every call, so a passing check would not allocate nothing. Its text shows a captured local as `value(Program+<>c__DisplayClass0_0).limit`, where `[CallerArgumentExpression]` gives `limit` as written.

| Call | Fails when | `actual` | `expected` | `detail` |
|---|---|---|---|---|
| `names.Should().OnlyContain(name => name.Length == 1)` | The subject is null or empty, or an item does not match | The items, or `null` | `only items matching name => name.Length == 1` | `item at index 1 does not match: "bob"` |
| `names.Should().Contain(name => name.StartsWith("z"))` | The subject is null, or no item matches | The items, or `null` | `an item matching name => name.StartsWith("z")` | None |

`OnlyContain` fails on an empty collection, as it does in FluentAssertions, so the check does not pass on a query that found nothing. `Contain(T)` and `Contain(predicate)` do not clash. A lambda converts only to the `Func<T, bool>`, and an item converts only to `T` unless `T` is `object`. For a `Func<object, bool>` argument with `T` as `object`, the `Func<T, bool>` overload is the better conversion. `null` converts to both when `T` is a nullable type. `Contain(T)` and `Contain(T, because)` have no `params` array, and the compiler prefers an overload that has an argument for each of its parameters. So `lengths.Should().Contain(null)` on a `List<int?>` checks for a null item under every C# version. An `[OverloadResolutionPriority]` on the `params` form was rejected. A compiler before C# 13 ignores it, and that includes the C# 12 default of a net8.0 project. From C# 13 on, it sent `Contain((object? item) => item == null)` and a `Func<object, bool>` variable to the item check. Two cases still bind to the other overload. On a `List<object?>`, `Contain(null)` binds to the predicate, because the `Func<object, bool>` is the better conversion for `null`. It throws `ArgumentNullException`, so write `Contain((object?)null)`. On a collection of a delegate type, a lambda that also converts to the item type, such as `x => x == null` on a `List<Func<int?, bool>>`, binds to the item check. The compiler ranks such a lambda the same as `null`, so no overload can tell them apart. A string after the predicate binds to `because`. A third argument binds to `predicateText`, so a FluentAssertions call that passes `becauseArgs` does not compile, or shows a string argument as the predicate. [Known differences from FluentAssertions](../guide/fluentassertions-differences.md#differences-at-build-time) records both.

## Soft checks in a scope

A failed fluent check passes its `VerifyException` to `VerifyScope`. When a scope is open in the current async flow, the scope records the failure and the check returns, so the code after it runs. When the scope ends, it throws one `VerifyException` whose message gives the count and the `check` section of each failure, and whose `Failures` holds each failure in the order the checks failed. With no open scope, the check throws its failure at once, as before.

The scope is the one that `Check(bool)` reported to before its removal, so the rules of `VerifyScope` hold unchanged:

- The scope flows with `async` and `await`, and with the tasks and threads that start inside it.
- A scope begun inside another reports its own failures when it ends, by throwing, and the outer scope becomes current again. The inner scope's failures do not move to the outer one.
- When the code in the scope throws after a failure was recorded, the scope's exception keeps that exception as its `InnerException`, except under Native AOT.
- `VerificationGlue.Tests` opens one scope for each attempt of a test with `VerifyScope.BeginForRunner()` and ends it after the attempt's cleanup. That scope records `CheckEquivalent` and `CheckSnapshot` failures. A fluent check throws through it, so a test in our runner stops at its first failed fluent check unless the test opens a scope with `VerifyScope.Begin()`. The owner decided this on 2026-12-07. `[SoftChecks]` on the test, its class or its assembly makes the runner call `RecordFluentFailures()` on that scope before the middleware runs, so its fluent checks record there. The failure record then keeps a later exception as its own `error` section, also under Native AOT, which a nested scope from `VerifyScope.Begin()` cannot do. The nearest attribute wins, and `[SoftChecks(false)]` turns it off below a wider one. A test with `[Retry]` or `[Repeat]` gets a new scope for each attempt, so an attempt reports only its own failures. The failure record reads the checks from the scope's `Failures`, so a soft failure gets the same `check` section as a thrown one.

A check that returns after a failure must leave the chain usable:

| Check | After a failure that a scope recorded |
|---|---|
| Any check that returns `ShouldResult<TShould>` | `And` continues with the same subject. |
| `ContainSingle`, `BeOfType`, `BeAssignableTo` | `And` continues with the same subject. `Which` is the default of its type, null for a class, so code that reads a member of it throws `NullReferenceException`. FluentAssertions does the same. |
| `Throw`, `ThrowExactly`, `ThrowAsync`, `ThrowExactlyAsync`, `WithInnerException` | `Which` is null. `WithMessage` and `WithInnerException` on it pass without looking, so one missing exception gives one failure. |
| A check on a null `Action` or `Func<Task>` | One failure with the actual value `null`. |

`Throws`, `ThrowsAsync`, `Single`, `Is`, `IsExactly`, `NotNull`, `Fail` and `VerifyEquivalent` still throw inside a scope. Each of them is either the form a test writes to stop at the first failure, or returns a value that the test uses next.

`Check(bool)` is removed by the owner's decision of 2026-12-04, because a fluent check is now the soft form. [What the other calls keep](#what-the-other-calls-keep) lists it with the calls that go. `CheckEquivalent` stays until `BeEquivalentTo` joins the fluent checks.

## What the other calls keep

| | Calls |
|---|---|
| **Stays** | `Throws`, `ThrowsAsync`, `ThrowsExactly`, `ThrowsExactlyAsync`, `Single`, `Is`, `IsExactly`, `NotNull`, `Fail`, `VerifyEquivalent`, `CheckEquivalent`, `VerifySnapshot`, `CheckSnapshot`, `Allocated`, `AllocatedAsync`, `MonitorEvent` and `VerifyScope`. |
| **Gains** | `[CallerFilePath]` and `[CallerLineNumber]` on each of them, after the parameters they have today, so the file and line are in the message under every host with no generated code. |
| **Shows** | The argument's source text, the file, the line and what the call found, as the `check` section of the record. Under `VerificationGlue.Tests` the record around it holds the tracked objects, the class state and the parameters. |
| **Went with tier 2** | The message for the shape of a condition, such as `x can not be null`, which an interceptor on each call wrote. Removed with tier 2 by the owner's decision of 2026-12-03. [The messages page](../guide/messages.md#what-replaced-the-tier-2-shapes) gives what replaced each shape. |
| **Went with tier 3** | `Verify(bool, string? message)`, its interpolated message form with `VerifyMessageHandler`, `Check(bool, string? message)`, and `VerifyResult` with `.Because` and `.WithMessage`. Removed with tier 3 by the owner's decision of 2026-12-04. Without tier 3, `Verify(bool)` showed only the condition's text, and `Should().BeTrue()` on the condition shows that text and its value. A fluent check inside a `VerifyScope` is the soft form that `Check(bool)` was. `[Verify]`, `[VerifyRewrite]`, `VerificationGlueRewrite`, `VerificationGlueTierSeverity` and the analyzers VG0001 to VG0006, VG0008 and VG0013 went with them. The [release notes of 0.9.0-preview.1](https://github.com/ipjohnson/VerificationGlue/releases/tag/v0.9.0-preview.1) give the fluent check for each form. |
| **Removed** | `Verify(Func<bool>)` and `Check(Func<bool>)`, by the owner's decision of 2026-12-03. Their values came from an interceptor on each call. VG0009, which suggests the lambda form, and the lambda code fix of VG0013 go with them. |

`Approx` of verification-glue.md was never built. `BeApproximately` takes its place.

## Polling: Eventually

`Eventually` runs a check again until it passes or a time limit ends. It lives in `VerifySyntax`, so it works under any test framework.

| Member | Behaviour |
|---|---|
| `Task Eventually(Action check, TimeSpan limit, TimeSpan? interval = null, TimeProvider? time = null, CancellationToken cancellationToken = default, [CallerArgumentExpression(nameof(check))] string? expression = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)` | Runs `check`. When it throws a `VerifyException`, waits `interval`, 100 ms by default, and runs it again, until it passes or `limit` has passed. |
| `Task Eventually(Func<Task> check, ...)` with the same parameters | The same for a check that awaits. |
| `Task Eventually(Func<bool> condition, ...)` with the same parameters | The same for a plain condition, which shows its text and no values. |

Rules:

1. Only a `VerifyException` starts another attempt. Any other exception ends the poll at once and surfaces unchanged, because an error in the code under test does not go away by waiting.
2. Each attempt runs in its own `VerifyScope`. A fluent check that fails inside it records its failure there and does not reach the test's scope. The attempt fails when its scope ends with a failure, which throws the `VerifyException` that rule 1 waits for.
3. When the limit passes, `Eventually` throws the last attempt's failure with one more line, `polled    for 2 s; first attempt: queue.Count = 0`. That line holds the actual value of the first failed attempt, so a reader sees whether the value moved. It does not hold the number of attempts, which changes between runs.
4. Time comes from `time`, or from `TimeProvider.System` when it is null. A test with `[Fake<TimeProvider>]` that wants the poll on fake time passes the fake and advances it.
5. `cancellationToken` ends the poll with `OperationCanceledException`.
6. Only the last attempt reports to the check hook, so a listener hears one check for the poll.

The check inside the lambda holds its own values, so a polled fluent check shows both values with no generated code. The old `Eventually(Func<bool>, TimeSpan)` showed only the condition's text.

## Custom checks

A user adds a check as an extension method on one of the structs that `Should()` returns. This replaces `VerifyOutcome`.

```csharp
public static class PriceChecks
{
    public static ShouldResult<CollectionShould<decimal>> BeInAscendingPriceOrder(
        this CollectionShould<decimal> should, string because = "", params object[] becauseArgs)
    {
        var prices = should.Subject.ToList();
        for (var index = 1; index < prices.Count; index++)
        {
            if (prices[index] < prices[index - 1])
            {
                should.Fail("in ascending order", $"item {index} is less than item {index - 1}", because, becauseArgs);
                break;
            }
        }

        return new(should);
    }
}
```

`Fail(string expected, string? detail = null, string because = "", object[]? becauseArgs = null, [CallerMemberName] string check = "")` is a member of every struct that `Should()` returns. It gives a `VerifyException` as a built-in check does: it records it in the open `VerifyScope` and returns, or throws it when no scope is open. So it is not marked `[DoesNotReturn]`, and a custom check stops itself after a failure, as the `break` above does. The `CheckFailure` of the exception has the subject's text, file and line from `Should()`, the subject as the actual value, and `expected` and `detail` as given. The check's text is the subject's text and the name of the calling method, from `[CallerMemberName]`, such as `prices.Should().BeInAscendingPriceOrder()`.

The caller info was taken at the user's `Should()` call and travels in the struct, so a custom check reports the test's line, not a line inside the check.

A package whose subject type has checks of its own, such as `VerificationGlue.Tests.Benchmarks`, writes its own `Should()` with the caller-info parameters and keeps a `ShouldSite`. `ShouldSite` is public, with a constructor that takes the subject's text, the file and the line and reports the check to the runner, as each built-in `Should()` does. `site.Fail(call, actual, expected, because, becauseArgs, detail)` gives the failure of a built-in check: it records it in the open scope or throws it. `site.WithDetail(lines)` gives a site whose failures each add those lines after the check's own `detail`, and `new NumericShould<T>(value, site)` gives the numeric checks on such a site. That is how `parse.Allocated.Should().Be(0)` adds BenchmarkDotNet's numbers to a numeric check. The `Fail` member above, on each struct that `Should()` returns, is not built.

A helper that is not an extension, such as `static void VerifyOrder(Order order)`, reports the lines of the checks inside it. A helper that should name the line that called it takes `[CallerFilePath]` and `[CallerLineNumber]` parameters and wraps its body in `using (VerifyHelperCall.Enter(file, line))`, which adds a `called from` line to each failure inside it. That needs no generated code.

## Analyzers

| ID | Severity | Reports |
|---|---|---|
| VG0014 | Warning | A `Should()` call whose result is discarded with no check called on it, such as `order.Total.Should();`, which checks nothing |

VG0014 looks at syntax only: an expression statement that ends in a call named `Should` with no arguments. It binds the call only when that shape matches.

## Cold-build cost

The figures are CPU seconds added to one assembly of `test/ColdBuild`, 3,334 tests with 37,342 checks, the unit of the [build-cost report](../research/verify-build-cost.md#how-to-read-this). A plain build of that assembly costs about 26 CPU seconds, and tier 3 adds about 125. The benchmark's 10,000 tests are three such assemblies.

| Part | Code generated | Added CPU seconds, one assembly | Measured or estimated |
|---|---|---:|---|
| Fluent checks and `Track` calls, in the stand-in's call shape | None | 6 | Measured ([section 7 of the report](../research/verify-build-cost.md#fluent-checks-and-track)) for 37,008 checks and 3,334 `Track` calls in one build. The checks had the shape `That(order.Id).Is(1)`: a static method that takes the subject, then a check method. A stand-in class of about 40 lines supplied them, with caller-info attributes and no real messages. The 6 seconds include the `Track` calls, which [failure-record.md](failure-record.md#cold-build-cost) does not count again. |
| `Should()` as an extension method and every overload of the first set | None | up to 10 for the checks and `Track` together | Estimated. No build has measured the `Should()` shape. Each `Should()` call is an extension method lookup among about 35 overloads in place of the stand-in's static method, which costs more binding for each call. |
| The `VerifySyntax` calls that stay, with caller info | None | 0 | Estimated. The report's generator-off build compiles them today. Two more caller-info parameters add constants to each call. |
| `Eventually` | None | 0 | Estimated. A call compiles as any method call, and the benchmark has none. |
| Custom checks | None | 0 | Estimated. A custom check is the user's own method. |
| VG0014 | None | under 0.5 | Estimated. The report measured 0.3 to 0.5 seconds for `VerifyAnalyzer`, which binds every `Verify` call. VG0014 binds only a call that matches its syntax. |

The fluent checks and the `Track` calls add 6 CPU seconds measured in the stand-in's call shape, and up to 10 estimated in the `Should()` shape, against 125 for tier 3. The rest of the record adds about 1.5 more, estimated, as [failure-record.md](failure-record.md#cold-build-cost) states.

## Delivery

The fluent checks are step 5 of the next star's [order of work](../next-star.md#order-of-work). `CheckFailure`, `VerifyException.Check` and the caller info of the `VerifySyntax` calls come first, in step 3, because the record's `check` section reads them.

Acceptance, beyond the next star's list for Goal 1:

- The comparison suite runs each call of the first set against FluentAssertions 7.x on the same cases and records each difference in outcome. `test/FluentAssertionsComparison.Specs` is that suite, and [Known differences from FluentAssertions](../guide/fluentassertions-differences.md) lists its differences.
- `test/ColdBuild` gets a configuration with fluent checks in place of `Verify` calls, built with no generator for the checks, and the CI job holds it to a budget set as open decision 8 says.
- A spec checks that a passing check of each family allocates nothing.
- `docs/guide/messages.md` gets a failing sample for each row of the first set.

## Open questions

- The namespace `VerificationGlue.Fluent` and the names of the structs, `ObjectShould<T>`, `NumericShould<T>`, `StringShould`, `CollectionShould<T>`, `ShouldResult<TShould>` and the others, are proposals of this page.
- Whether `VerificationGlue.Tests` adds `VerificationGlue.Fluent` as a global using. It would save a line in each file. It would also make `Should()` ambiguous in a file that still uses FluentAssertions during a move.
- Tier 2 and `Verify(bool)` are removed, so `Should().BeTrue()` on a condition gives no message for the shape of the condition. Whether it gets one, built from the condition's text when it fails, is open. The build-cost report notes that this needs no generated code.
