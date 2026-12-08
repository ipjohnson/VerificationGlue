# Soft checks in a VerifyScope

This guide shows how to check several things in one test and see every failure at once. After reading it you can collect the failures of fluent checks in a `VerifyScope` in any test framework.

## A failed check records its failure and the test goes on

Inside a `VerifyScope`, a fluent check that fails records its failure in the scope and returns. The checks after it run. When the scope ends, it throws one `VerifyException` that lists every failure:

<!-- snippet: check-fluent-scope -->
<a id='snippet-check-fluent-scope'></a>
```cs
var order = new Order(7, 30, "standard");

using (VerifyScope.Begin())
{
    order.Total.Should().Be(40);
    order.Shipping.Should().Be("express");
    order.Lines.Should().HaveCount(2);
}
```
<sup><a href='/samples/Messages/FluentMessages.cs#L92-L101' title='Snippet source file'>snippet source</a> | <a href='#snippet-check-fluent-scope' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The scope ends with:

<!-- message: check-fluent-scope -->
```text
2 checks failed

check     order.Total.Should().Be(40)
at        FluentMessages.cs:97
actual    order.Total = 30
expected  40
detail    10 less than expected

check     order.Shipping.Should().Be("express")
at        FluentMessages.cs:98
actual    order.Shipping = "standard"
expected  "express"
detail    first difference at index 0: 's' in actual, 'e' in expected
```
<!-- endMessage -->

Each failure has the check's text, its file and line, and both values, as a failed check has on its own. The exception's `Failures` property holds one `VerifyException` for each failure, in the order the checks failed, and the `Check` property of each holds the parts as a `CheckFailure`.

A fluent check is the soft form. `Check(bool)` was removed, so a test that used it writes the fluent check for its condition, as [What replaced the tier 2 shapes](messages.md#what-replaced-the-tier-2-shapes) lists. `AssertionScope` in FluentAssertions works the same way. [Migrate from FluentAssertions](migrate-from-fluentassertions.md#several-checks-at-once) shows the change.

## Open a scope

Open the scope with `VerifyScope.Begin()` and end it with `using`, as the example above does. This holds in `VerificationGlue.Tests`, xunit, NUnit, MSTest and TUnit. A `using` declaration ends the scope at the end of the test method:

```csharp
using var scope = VerifyScope.Begin();
order.Total.Should().Be(40);
order.Shipping.Should().Be("express");
```

The scope flows with `async` and `await`. A check in a method that the test awaits reports to the test's scope. A scope begun inside another reports its own failures when it ends, and the outer scope becomes current again.

Tasks and threads that the test starts inside the scope report to it too. When they run in parallel, the scope keeps every failure, but their order in the message can change from run to run.

## A check with no scope

With no open scope, a fluent check throws its `VerifyException` at once, so a failure is never lost and the test stops there.

`VerificationGlue.Tests` opens its own scope for each attempt of a test, for `CheckEquivalent` and `CheckSnapshot`. A fluent check does not record in that scope. It throws at once unless the test opened a scope itself or has `[SoftChecks]`. A test with `[Retry]` or `[Repeat]` gets a new scope for each attempt, and an attempt's failures are reported with that attempt only.

## Soft checks for every test of a class or assembly

In `VerificationGlue.Tests`, `[SoftChecks]` makes the fluent checks of a test record in the runner's scope, so the test needs no `using` line. It applies to a test, a class or an assembly:

```csharp
[assembly: SoftChecks]

[SoftChecks]
public partial class OrderTests { ... }

[VerifyTest, SoftChecks]
public void Totals_match() { ... }
```

The attribute nearest the test wins: the test's, then its class's, then its assembly's. `[SoftChecks(false)]` makes the checks throw at once again below a wider attribute.

When a test under `[SoftChecks]` fails a check and then throws, the failure record lists the failed checks and then the exception in its `error` section. This holds under Native AOT too. A scope the test opens with `VerifyScope.Begin()` keeps the exception as its `InnerException`, and the record lists it on the JIT but not under Native AOT.

## Checks that give a value

`ContainSingle`, `BeOfType` and `BeAssignableTo` give a value as `Which`, and `Throw` gives the exception. When one of them fails inside a scope, `Which` is the default of its type, which is null for a class. `And` still continues with the same subject.

The checks on the exception of a failed `Throw`, such as `WithMessage`, pass without looking, because there is no exception. The scope reports the `Throw` failure, which explains the rest.

Code that reads a member of a null `Which` throws a `NullReferenceException`. The scope then reports the recorded failures with that exception, as [When the test throws](#when-the-test-throws) describes.

`Throws`, `ThrowsAsync`, `Single`, `Is`, `IsExactly`, `NotNull`, `Fail` and `VerifyEquivalent` throw inside a scope as well, and record nothing in it.

## CheckEquivalent

`CheckEquivalent(actual, expected)` compares two values member by member as `VerifyEquivalent` does, and records its failure in the scope. [Compare two values with VerifyEquivalent](verify-equivalent.md#collect-failures-with-checkequivalent) shows an example.

## When the test throws

The scope ends when the `using` block exits, also when the test throws. If checks have failed by then, the scope throws its `VerifyException`, and the exception the test threw is its `InnerException`. Under Native AOT the scope cannot see the test's exception, so its `VerifyException` has no `InnerException` there. `VerificationGlue.Tests` lists the scope's failed checks and then the `InnerException` as an `error`. Under Native AOT it lists only the failed checks.
