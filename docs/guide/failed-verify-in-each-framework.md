# A failed Verify in each test framework

After reading this page you know what xunit, NUnit, MSTest and TUnit report when a `Verify` fails. You also know which multiple-assertion scopes keep the `Verify` message.

## What each framework reports

Alone, a failed `Verify` fails the test in every framework, and the test result shows the whole `VerifyException` message. Inside the multiple-assertion scopes of xunit and NUnit, the message is listed with the other failures. Inside the scopes of MSTest and TUnit, the message is lost. Those two report only the failures the scope collected before the `Verify`.

The table comes from a run of the projects under [`samples/VerifyFailureReports`](../../samples/VerifyFailureReports). Each project has the same two tests. One calls `Verify(() => order.Total == 30)` on an order with a total of 40. The other opens the framework's scope and makes three checks that all fail: a framework assertion that `order.Id` is 8, the same `Verify`, and a framework assertion that `order.Total` is 30.

| Framework | Scope | A failed `Verify` alone | A failed `Verify` inside the scope |
|---|---|---|---|
| xunit v3 4.0.3 | `Assert.Multiple(...)` | The test fails with the `VerifyException` message. | `Assert.Multiple() Failure` lists all three failures. The `Verify` message is the second. |
| NUnit 4.6.1 | `Assert.EnterMultipleScope()` | The test fails with the `VerifyException` message. | `Multiple failures or warnings in test` lists two failures: `order.Id` and the `Verify` message. The assertion after the `Verify` does not run. |
| MSTest 4.5.3 | `Assert.Scope()` | The test fails with `threw exception:` and the `VerifyException` message. | The test fails with the `order.Id` failure only. The `Verify` message is not in the result, and the assertion after the `Verify` does not run. |
| TUnit 1.85.0 | `Assert.Multiple()` | The test fails with `[Test Failure] VerifyException:` and the message. | The test fails with the `order.Id` failure only. The `Verify` message is not in the result, and the assertion after the `Verify` does not run. |

`Verify` throws its `VerifyException`, so the code after it in the same block does not run. xunit runs each action of `Assert.Multiple` on its own, so the third check still runs. NUnit records the exception as one more failure of the scope. In MSTest and TUnit, the exception leaves the `using` block and the scope's `Dispose` throws the failures it collected. That exception replaces the `VerifyException`, and the stack trace of the result points at the end of the `using` block.

To see every failure in one result in any framework, use `Check` with a `VerifyScope`. [Soft checks with Check](check.md) shows how. In MSTest and TUnit, do not put a `Verify` inside `Assert.Scope()` or `Assert.Multiple()`.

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
<sup><a href='/samples/VerifyFailureReports/Xunit/FailureTests.cs#L9-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-failed-verify-in-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The run reports:

```text
VerifyFailureReports.Xunit.FailureTests.A_failed_Verify [FAIL]
  VerificationGlue.VerifyException : Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:15

VerifyFailureReports.Xunit.FailureTests.A_failed_Verify_in_Assert_Multiple [FAIL]
  Assert.Multiple() Failure: Multiple failures were encountered
  ---- Assert.Equal() Failure: Values differ
  Expected: 8
  Actual:   7
  ---- VerificationGlue.VerifyException : Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:25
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
<sup><a href='/samples/VerifyFailureReports/NUnit/FailureTests.cs#L10-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-failed-verify-in-nunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Is` in NUnit has the same name as `VerifySyntax.Is`, so the sample uses `ClassicAssert`. The run reports:

```text
failed A_failed_Verify
  VerificationGlue.VerifyException : Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:16

failed A_failed_Verify_in_EnterMultipleScope
  Multiple failures or warnings in test:
    1)   Assert.That(actual, Is.EqualTo(expected))
    Expected: 8
    But was:  7

    2) VerificationGlue.VerifyException : Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:27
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
<sup><a href='/samples/VerifyFailureReports/MSTest/FailureTests.cs#L10-L31' title='Snippet source file'>snippet source</a> | <a href='#snippet-failed-verify-in-mstest' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Scope()` is experimental in MSTest 4.5, so the sample project adds `MSTESTEXP` to `NoWarn`. The run reports:

```text
failed A_failed_Verify
  Test method VerifyFailureReports.MSTest.FailureTests.A_failed_Verify threw exception:
  VerificationGlue.VerifyException: Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:16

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
<sup><a href='/samples/VerifyFailureReports/TUnit/FailureTests.cs#L8-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-failed-verify-in-tunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The run reports:

```text
failed A_failed_Verify
  TUnit.Engine.Exceptions.TestFailedException: [Test Failure] VerifyException: Verify failed: order.Total == 30
    order.Total → 40
    order       → Order { Id = 7, Total = 40 }
    at FailureTests.cs:14

failed A_failed_Verify_in_Assert_Multiple
  TUnit.Engine.Exceptions.TestFailedException: [Test Failure] AssertionException: Expected to be 8
  but found 7
```

## How the table stays current

The projects under `samples/VerifyFailureReports` are not in `VerificationGlue.slnx`, because every test in them fails on purpose and `dotnet test` on the solution would run them. `test/Docs.Specs/FrameworkReportSpecs.cs` builds them and runs each one. It fails when a run does not show the `Verify` message where the table says it does, or shows it where the table says it does not. The output blocks on this page omit stack traces, durations and the run summary.
