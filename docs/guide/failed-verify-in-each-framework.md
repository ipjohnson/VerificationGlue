# A failed Verify in each test framework

After reading this page you know what xunit, NUnit, MSTest and TUnit report when a `Verify` fails, and whether each one counts it as a failure or an error. You also know which multiple-assertion scopes keep the `Verify` message, and how `Check` with a `VerifyScope` reports every failure in each framework.

## What each framework reports

Alone, a failed `Verify` fails the test in every framework, and the test result shows the whole `VerifyException` message. Inside the multiple-assertion scopes of xunit and NUnit, the message is listed with the other failures. Inside the scopes of MSTest and TUnit, the message is lost. Those two report only the failures the scope collected before the `Verify`.

The table comes from a run of the projects under [`samples/VerifyFailureReports`](../../samples/VerifyFailureReports). Each project has the same three tests, and the table covers the first two. One calls `Verify(() => order.Total == 30)` on an order with a total of 40. The other opens the framework's scope and makes three checks that all fail: a framework assertion that `order.Id` is 8, the same `Verify`, and a framework assertion that `order.Total` is 30.

| Framework | Scope | A failed `Verify` alone | A failed `Verify` inside the scope |
|---|---|---|---|
| xunit v3 4.0.3 | `Assert.Multiple(...)` | The test fails with the `VerifyException` message. | `Assert.Multiple() Failure` lists all three failures. The `Verify` message is the second. |
| NUnit 4.6.1 | `Assert.EnterMultipleScope()` | The test fails with the `VerifyException` message. | `Multiple failures or warnings in test` lists two failures: `order.Id` and the `Verify` message. The assertion after the `Verify` does not run. |
| MSTest 4.5.3 | `Assert.Scope()` | The test fails with `threw exception:` and the `VerifyException` message. | The test fails with the `order.Id` failure only. The `Verify` message is not in the result, and the assertion after the `Verify` does not run. |
| TUnit 1.85.0 | `Assert.Multiple()` | The test fails with `[Test Failure] VerifyException:` and the message. | The test fails with the `order.Id` failure only. The `Verify` message is not in the result, and the assertion after the `Verify` does not run. |

`Verify` throws its `VerifyException`, so the code after it in the same block does not run. xunit runs each action of `Assert.Multiple` on its own, so the third check still runs. NUnit records the exception as one more failure of the scope. In MSTest and TUnit, the exception leaves the `using` block and the scope's `Dispose` throws the failures it collected. That exception replaces the `VerifyException`, and the stack trace of the result points at the end of the `using` block.

To see every failure in one result in any framework, use `Check` with a `VerifyScope`, as [Check in a VerifyScope](#check-in-a-verifyscope) shows. In MSTest and TUnit, do not put a `Verify` inside `Assert.Scope()` or `Assert.Multiple()`. Both scopes are internal types that collect only the framework's own assertion exception, so `VerificationGlue` cannot add the `Verify` message to them.

## Failure or error

The Microsoft Testing Platform has two states for a test that did not pass: `failed` for a failed assertion and `error` for an unexpected exception. Visual Studio and C# Dev Kit get the state through MTP server mode. `dotnet test` and the test executable print `failed` for both.

| Framework | State of a failed `Verify` | Why |
|---|---|---|
| xunit v3 4.0.3 | `failed` | xunit counts an exception as an assertion failure when it implements an interface named `IAssertionException`, in any namespace. `VerifyException` implements an internal interface with that name. |
| NUnit 4.6.1 | `failed` | NUnit records an exception that is not its own as `ResultState.Error`. That result has the status `Failed` and the label `Error`, and the NUnit adapter reports the status. |
| MSTest 4.5.3 | `failed` | MSTest reports the exception with `threw exception:` and the state `failed`. |
| TUnit 1.85.0 | `error` | TUnit counts an exception as an assertion failure only when the name of its type contains `Assert`. It reports a `VerifyException` as an error, labelled `[Test Failure]`. |

The TUnit difference stays. Removing it would take a new public name for `VerifyException`. The test still fails in every framework with the whole message, so only the state differs. A `VerifyScope` throws a `VerifyException` too, so a failed `Check` has the same state as a failed `Verify`.

[`result_states.py`](../../samples/VerifyFailureReports/result_states.py) runs a test executable in server mode and prints the state of each test. The table comes from a run of it on each project under `samples/VerifyFailureReports`.

## Check in a VerifyScope

The third test in each project makes two failed `Check` calls in a `VerifyScope`. The [getting-started page](getting-started-verify.md#xunit) shows it for each framework. In all four, the result lists both failures:

```text
VerifyFailureReports.Xunit.FailureTests.Failed_checks_in_a_VerifyScope [FAIL]
  VerificationGlue.VerifyException : 2 checks failed

  Check failed: order.Id == 8
    order.Id → 7
    order    → Order { Id = 7, Total = 40 }
    at FailureTests.cs:39

  Check failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:40
```

The other frameworks print the message as they print a failed `Verify` alone. MSTest puts its `threw exception:` line before it, and TUnit puts `[Test Failure] VerifyException:` before it.

## xunit

<!-- snippet: failed-verify-in-xunit -->
<a id='snippet-failed-verify-in-xunit'></a>
```cs
[Fact]
public void A_failed_Verify()
{
    var order = new Order(Id: 7, Total: 40);

    Verify(() => order.Total == 30);
}

[Fact]
public void A_failed_Verify_in_Assert_Multiple()
{
    var order = new Order(Id: 7, Total: 40);

    Assert.Multiple(
        () => Assert.Equal(8, order.Id),
        () => Verify(() => order.Total == 30),
        () => Assert.Equal(30, order.Total));
}
```
<sup><a href='/samples/VerifyFailureReports/Xunit/FailureTests.cs#L10-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-failed-verify-in-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The run reports:

```text
VerifyFailureReports.Xunit.FailureTests.A_failed_Verify [FAIL]
  VerificationGlue.VerifyException : Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:16

VerifyFailureReports.Xunit.FailureTests.A_failed_Verify_in_Assert_Multiple [FAIL]
  Assert.Multiple() Failure: Multiple failures were encountered
  ---- Assert.Equal() Failure: Values differ
  Expected: 8
  Actual:   7
  ---- VerificationGlue.VerifyException : Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:26
  ---- Assert.Equal() Failure: Values differ
  Expected: 30
  Actual:   40
```

## NUnit

<!-- snippet: failed-verify-in-nunit -->
<a id='snippet-failed-verify-in-nunit'></a>
```cs
[Test]
public void A_failed_Verify()
{
    var order = new Order(Id: 7, Total: 40);

    Verify(() => order.Total == 30);
}

[Test]
public void A_failed_Verify_in_EnterMultipleScope()
{
    var order = new Order(Id: 7, Total: 40);

    using (Assert.EnterMultipleScope())
    {
        ClassicAssert.AreEqual(8, order.Id);
        Verify(() => order.Total == 30);
        ClassicAssert.AreEqual(30, order.Total);
    }
}
```
<sup><a href='/samples/VerifyFailureReports/NUnit/FailureTests.cs#L11-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-failed-verify-in-nunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Is` in NUnit has the same name as `VerifySyntax.Is`, so the sample uses `ClassicAssert`. The run reports:

```text
failed A_failed_Verify
  VerificationGlue.VerifyException : Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:17

failed A_failed_Verify_in_EnterMultipleScope
  Multiple failures or warnings in test:
    1)   Assert.That(actual, Is.EqualTo(expected))
    Expected: 8
    But was:  7

    2) VerificationGlue.VerifyException : Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:28
```

## MSTest

<!-- snippet: failed-verify-in-mstest -->
<a id='snippet-failed-verify-in-mstest'></a>
```cs
[TestMethod]
public void A_failed_Verify()
{
    var order = new Order(Id: 7, Total: 40);

    Verify(() => order.Total == 30);
}

[TestMethod]
public void A_failed_Verify_in_Assert_Scope()
{
    var order = new Order(Id: 7, Total: 40);

    using (Assert.Scope())
    {
        Assert.AreEqual(8, order.Id);
        Verify(() => order.Total == 30);
        Assert.AreEqual(30, order.Total);
    }
}
```
<sup><a href='/samples/VerifyFailureReports/MSTest/FailureTests.cs#L11-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-failed-verify-in-mstest' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Scope()` is experimental in MSTest 4.5, so the sample project adds `MSTESTEXP` to `NoWarn`. The run reports:

```text
failed A_failed_Verify
  Test method VerifyFailureReports.MSTest.FailureTests.A_failed_Verify threw exception:
  VerificationGlue.VerifyException: Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:17

failed A_failed_Verify_in_Assert_Scope
  Assertion failed. Expected values to be equal.

  expected: 8
  actual:   7

  Assert.AreEqual(8, order.Id)
  Expected
    8
  Actual
    7
```

## TUnit

<!-- snippet: failed-verify-in-tunit -->
<a id='snippet-failed-verify-in-tunit'></a>
```cs
[Test]
public void A_failed_Verify()
{
    var order = new Order(Id: 7, Total: 40);

    Verify(() => order.Total == 30);
}

[Test]
public async Task A_failed_Verify_in_Assert_Multiple()
{
    var order = new Order(Id: 7, Total: 40);

    using (Assert.Multiple())
    {
        await Assert.That(order.Id).IsEqualTo(8);
        Verify(() => order.Total == 30);
        await Assert.That(order.Total).IsEqualTo(30);
    }
}
```
<sup><a href='/samples/VerifyFailureReports/TUnit/FailureTests.cs#L9-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-failed-verify-in-tunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The run reports:

```text
failed A_failed_Verify
  TUnit.Engine.Exceptions.TestFailedException: [Test Failure] VerifyException: Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:15

failed A_failed_Verify_in_Assert_Multiple
  TUnit.Engine.Exceptions.TestFailedException: [Test Failure] AssertionException: Expected to be 8
  but found 7
```

## How the table stays current

The projects under `samples/VerifyFailureReports` are not in `VerificationGlue.slnx`, because every test in them fails on purpose and `dotnet test` on the solution would run them. `test/Docs.Specs/FrameworkReportSpecs.cs` builds them and runs each one. It fails when a run does not show the `Verify` message where the table says it does, or shows it where the table says it does not. It also fails when a run does not list both `Check` failures. The specs do not check the [Failure or error](#failure-or-error) table. Run `result_states.py` on each project to check it. `test/VerificationGlue.Specs/VerifyExceptionSpecs.cs` checks that `VerifyException` keeps the interface name xunit looks for. The output blocks on this page omit stack traces, durations and the run summary.
