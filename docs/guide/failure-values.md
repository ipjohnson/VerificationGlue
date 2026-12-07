# How a failure gets its values

This page explains where each value in a failed check comes from. After reading it you can tell which values a failure shows, get a value that it does not show, and know why the message is the same under every runner and under Native AOT.

## A fluent check holds both values

A fluent check such as `order.Total.Should().Be(30)` holds the subject and the expected value. When the check fails, it writes both into its message. No code is generated for the check, so the message is the same with the generator or without it.

```text
check     order.Total.Should().Be(40)
at        FluentMessages.cs:97
actual    order.Total = 30
expected  40
detail    10 less than expected
```

| Line | Where it comes from |
|---|---|
| `check` | The subject's source text, the name of the check and its written arguments |
| `at` | The file and line of the `Should()` call |
| `actual` | The subject, written by the value writers |
| `expected` | The argument of the check, or a description such as `greater than 0` |
| `because` | The `because` argument, with `becauseArgs` formatted into it |
| `detail` | Lines that explain the difference, such as the first index where two strings differ |

[Check values with Should()](fluent-checks.md) lists every check and what each one shows.

## The compiler passes the text, the file and the line

`Should()` takes `[CallerArgumentExpression]`, `[CallerFilePath]` and `[CallerLineNumber]` parameters. The compiler fills them in at the call, so the source text, the file and the line are fixed at compile time. Nothing reads a stack trace or a source file at run time. A Native AOT build reports the same message, although its stack traces carry no file or line.

The message is also the same under xunit, NUnit, MSTest, TUnit and `VerificationGlue.Tests`. Each runner shows the `VerifyException` that the check throws.

## A condition with no fluent call

A condition that no fluent call fits takes `Should().BeTrue()`. The failure shows the condition's text and its value, `false`. It does not show the values of the condition's parts:

```text
check     order.Shipping.Equals("EXPRESS", StringComparison.OrdinalIgnoreCase).Should().BeTrue()
at        FluentMessages.cs:108
actual    order.Shipping.Equals("EXPRESS", StringComparison.OrdinalIgnoreCase) = false
expected  true
```

When a part of the condition has a fluent call, check that part, so the failure shows its value. [What replaced the tier 2 shapes](messages.md#what-replaced-the-tier-2-shapes) gives the fluent call for each common shape.

## The other calls

`Throws`, `ThrowsAsync`, `ThrowsExactly`, `ThrowsExactlyAsync`, `Single`, `Is`, `IsExactly`, `NotNull`, `Fail` and `VerifyEquivalent` take the same caller-info parameters. Each shows the source text of its argument, the file and the line, and what it found:

- `Throws` and `ThrowsExactly` show the expected type and the exception that was thrown, or that none was.
- `Single` shows the count and the first items.
- `Is` and `IsExactly` show the actual type.
- `VerifyEquivalent` shows the path of each member that differs, with both values.

The [messages page](messages.md) shows the message of each one.

## What the failure record adds

Under `VerificationGlue.Tests`, a failed test gets a [failure record](messages.md#the-failure-record-in-verificationgluetests). The record starts with the check's lines and adds what the runner holds:

- each object the test named with `Track`, as it is when the test fails,
- for each `CaptureValue` that a `DiffValue` compared with, each path whose value changed,
- the fields of the test class,
- the parameters of the test and of the class constructor,
- each call that a mock received, with its arguments and what it returned,
- the requests of an app test.

These sections need no change to a check. A value that the test keeps in a field or a parameter appears in every failure of that test.

## A value nobody named

A failure shows the subject of the check and nothing else from the condition. `order.Total.Should().Be(30)` shows `order.Total`, not `order`. To see `order` in the failure, track it with `Track(order)` or keep it in a field of the test class. Outside `VerificationGlue.Tests`, check the member whose value you want to see.

## Earlier versions

Earlier versions had `Verify(condition)` and `Check(condition)`. The generator wrote a copy of each method marked `[Verify]`, and that copy listed the value of each part of a failed condition. The copy cost build time for each check, so it was removed with `Verify(bool)` and `Check(bool)`. Each of them becomes a fluent check, as the [release notes of 0.9.0-preview.1](https://github.com/ipjohnson/VerificationGlue/releases/tag/v0.9.0-preview.1) show.
