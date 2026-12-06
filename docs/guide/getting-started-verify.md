# Getting started with Verify

At the end of this page you can write fluent checks with `Should()`, and checks with `Throws`, `ThrowsExactly` and `ThrowsAsync`, in xunit, NUnit, MSTest or TUnit. You can also read the message a failed check gives, including under Native AOT.

[Check values with Should()](fluent-checks.md) lists every fluent check, and [Soft checks in a VerifyScope](check.md) covers the soft form.

## Install

The package supports projects that target `net10.0` or `net8.0`. Build either one with the .NET 10 SDK, version 10.0.403 or a later patch. A `net8.0` project then runs on the .NET 8 runtime and compiles with C# 12. The .NET 8 SDK cannot build it, because the package's generator needs the Roslyn 4.14 compiler.

Add the `VerificationGlue` package to the test project:

<!-- snippet: install-verificationglue -->
<a id='snippet-install-verificationglue'></a>
```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```
<sup><a href='/samples/VerifyAot/VerifyAot.csproj#L16-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-install-verificationglue' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The sample sets `VerificationGlueVersion` to the version it tests. A project writes the version number there.

The package adds a source generator and needs no other setup. Its `buildTransitive/VerificationGlue.props` adds `VerificationGlue.Generated` to `InterceptorsNamespaces`, which the generated code needs.

## Write checks

Import the fluent checks with `using VerificationGlue.Fluent;`, and the other calls with `using static VerificationGlue.VerifySyntax;`. The checks are the same in every test framework. Only the test attribute changes.

| Call | What it does |
|---|---|
| `value.Should().Be(expected)` | Throws a `VerifyException` when `value` is not `expected`. The message gives the source text of the check, the file and line, and both values. Each subject type has its own checks, such as `BeGreaterThan` for a number, `StartWith` for a string and `Contain` for a collection. [Check values with Should()](fluent-checks.md) lists them. |
| `value.Should().Be(expected, "...")` | Adds the reason to the failure, on a `because` line. |
| `condition.Should().BeTrue()` | Checks a condition that no fluent call fits. The message gives the condition's text and its value. |
| `Throws<T>(action)` | Returns the exception that `action` throws. Fails when it throws nothing, or throws an exception that is not a `T` or derived from `T`. |
| `ThrowsAsync<T>(action)` | Awaits `action` and does the same as `Throws<T>`. |
| `ThrowsExactly<T>(action)` | Returns the exception that `action` throws. Fails unless its type is exactly `T`, so an exception derived from `T` fails. |
| `ThrowsExactlyAsync<T>(action)` | Awaits `action` and does the same as `ThrowsExactly<T>`. |
| `Single(items)` | Returns the only item. Fails when there are no items or more than one. |
| `Single(items, predicate)` | Returns the only item that matches `predicate`. Fails when none or more than one match. |
| `Is<T>(value)` | Returns `value` as a `T`. Fails when `value` is null or not a `T`. |
| `IsExactly<T>(value)` | Returns `value` as a `T`. Fails unless its type is exactly `T`, so a value of a type derived from `T` fails. |
| `NotNull(value)` | Returns `value` when it is not null. Nullable analysis treats the result as non-null. |
| `VerifyEquivalent(actual, expected)` | Compares the two values member by member, and arrays and lists item by item. Fails with the path of each member that differs. [Compare two values with VerifyEquivalent](verify-equivalent.md) has the details. |
| `Allocated(action)` | Returns the bytes that `action` allocates on the calling thread. [Measure allocations](measure-allocations.md) has the details. |
| `AllocatedAsync(func)` | Awaits `func` and returns the bytes that its async flow allocates on every thread it runs on. |
| `MonitorEvent<TArgs>(subscribe, unsubscribe)` | Records each raise of an event of a real object until it is disposed. Its `NotRaised`, `RaisedOnce` and `Raised` checks name the event and list each raise. [Observe the events of a real object](observe-events.md) has the details. |
| `VerifySnapshot(text)` | Compares the text with the reviewed file `Snapshots/{Class}.{Method}.verified.txt` in the test project. A missing or different file fails, writes the text to a received file and shows the lines that differ. `CheckSnapshot` is its `Check` form. [Compare output with a reviewed snapshot](compare-with-a-snapshot.md) has the details. |

`Throws`, `Single`, `Is`, `IsExactly` and `NotNull` return a value, so they throw on failure also inside a `VerifyScope`. `VerifyEquivalent` throws there too. The [messages page](messages.md#single) shows what each one reports.

`NotNull(value)` tells the compiler that the value is not null, so `var found = NotNull(order);` lets the next lines use `found` without a null check.

### xunit

<!-- snippet: verify-in-xunit -->
<a id='snippet-verify-in-xunit'></a>
```cs
[Fact]
public async Task Checkout_reports_an_empty_cart()
{
    var order = new Order(Id: 7, Total: 40);
    order.Total.Should().Be(40);
    order.Id.Should().BeGreaterThan(0, $"order {order.Id} has no id");

    var error = Throws<InvalidOperationException>(() => new Cart().Checkout());
    error.Message.Should().Be("The cart is empty.");

    var exact = ThrowsExactly<InvalidOperationException>(() => new Cart().Checkout());
    exact.Message.Should().Be("The cart is empty.");

    var timeout = await ThrowsAsync<TimeoutException>(() => new Client().GetAsync("/orders/7"));
    timeout.Message.Should().Contain("/orders/7");
}
```
<sup><a href='/samples/VerifyInXunit/OrderTests.cs#L11-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-in-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

To make several checks and see every failure, put the fluent checks in a `VerifyScope` in place of xunit's `Assert.Multiple`. The test fails when the scope ends, with one message that lists each failed check:

<!-- snippet: check-in-xunit -->
<a id='snippet-check-in-xunit'></a>
```cs
[Fact]
public void Failed_checks_in_a_VerifyScope()
{
    var order = new Order(Id: 7, Total: 40);

    using (VerifyScope.Begin())
    {
        order.Id.Should().Be(8);
        order.Total.Should().Be(35);
    }
}
```
<sup><a href='/samples/VerifyFailureReports/Xunit/FailureTests.cs#L31-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-check-in-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### NUnit

<!-- snippet: verify-in-nunit -->
<a id='snippet-verify-in-nunit'></a>
```cs
[Test]
public async Task Checkout_reports_an_empty_cart()
{
    var order = new Order(Id: 7, Total: 40);
    order.Total.Should().Be(40);
    order.Id.Should().BeGreaterThan(0, $"order {order.Id} has no id");

    var error = Throws<InvalidOperationException>(() => new Cart().Checkout());
    error.Message.Should().Be("The cart is empty.");

    var exact = ThrowsExactly<InvalidOperationException>(() => new Cart().Checkout());
    exact.Message.Should().Be("The cart is empty.");

    var timeout = await ThrowsAsync<TimeoutException>(() => new Client().GetAsync("/orders/7"));
    timeout.Message.Should().Contain("/orders/7");
}
```
<sup><a href='/samples/VerifyInNUnit/OrderTests.cs#L11-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-in-nunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

To make several checks and see every failure, put the fluent checks in a `VerifyScope` in place of NUnit's `Assert.EnterMultipleScope()`. The test fails when the scope ends, with one message that lists each failed check:

<!-- snippet: check-in-nunit -->
<a id='snippet-check-in-nunit'></a>
```cs
[Test]
public void Failed_checks_in_a_VerifyScope()
{
    var order = new Order(Id: 7, Total: 40);

    using (VerifyScope.Begin())
    {
        order.Id.Should().Be(8);
        order.Total.Should().Be(35);
    }
}
```
<sup><a href='/samples/VerifyFailureReports/NUnit/FailureTests.cs#L34-L46' title='Snippet source file'>snippet source</a> | <a href='#snippet-check-in-nunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### MSTest

<!-- snippet: verify-in-mstest -->
<a id='snippet-verify-in-mstest'></a>
```cs
[TestMethod]
public async Task Checkout_reports_an_empty_cart()
{
    var order = new Order(Id: 7, Total: 40);
    order.Total.Should().Be(40);
    order.Id.Should().BeGreaterThan(0, $"order {order.Id} has no id");

    var error = Throws<InvalidOperationException>(() => new Cart().Checkout());
    error.Message.Should().Be("The cart is empty.");

    var exact = ThrowsExactly<InvalidOperationException>(() => new Cart().Checkout());
    exact.Message.Should().Be("The cart is empty.");

    var timeout = await ThrowsAsync<TimeoutException>(() => new Client().GetAsync("/orders/7"));
    timeout.Message.Should().Contain("/orders/7");
}
```
<sup><a href='/samples/VerifyInMSTest/OrderTests.cs#L12-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-in-mstest' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

To make several checks and see every failure, put the fluent checks in a `VerifyScope` in place of MSTest's `Assert.Scope()`. A fluent check inside `Assert.Scope()` loses its message. The test fails when the scope ends, with one message that lists each failed check:

<!-- snippet: check-in-mstest -->
<a id='snippet-check-in-mstest'></a>
```cs
[TestMethod]
public void Failed_checks_in_a_VerifyScope()
{
    var order = new Order(Id: 7, Total: 40);

    using (VerifyScope.Begin())
    {
        order.Id.Should().Be(8);
        order.Total.Should().Be(35);
    }
}
```
<sup><a href='/samples/VerifyFailureReports/MSTest/FailureTests.cs#L34-L46' title='Snippet source file'>snippet source</a> | <a href='#snippet-check-in-mstest' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### TUnit

<!-- snippet: verify-in-tunit -->
<a id='snippet-verify-in-tunit'></a>
```cs
[Test]
public async Task Checkout_reports_an_empty_cart()
{
    var order = new Order(Id: 7, Total: 40);
    order.Total.Should().Be(40);
    order.Id.Should().BeGreaterThan(0, $"order {order.Id} has no id");

    var error = Throws<InvalidOperationException>(() => new Cart().Checkout());
    error.Message.Should().Be("The cart is empty.");

    var exact = ThrowsExactly<InvalidOperationException>(() => new Cart().Checkout());
    exact.Message.Should().Be("The cart is empty.");

    var timeout = await ThrowsAsync<TimeoutException>(() => new Client().GetAsync("/orders/7"));
    timeout.Message.Should().Contain("/orders/7");
}
```
<sup><a href='/samples/VerifyInTUnit/OrderTests.cs#L11-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-in-tunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

To make several checks and see every failure, put the fluent checks in a `VerifyScope` in place of TUnit's `Assert.Multiple()`. A fluent check inside `Assert.Multiple()` loses its message. The test fails when the scope ends, with one message that lists each failed check:

<!-- snippet: check-in-tunit -->
<a id='snippet-check-in-tunit'></a>
```cs
[Test]
public void Failed_checks_in_a_VerifyScope()
{
    var order = new Order(Id: 7, Total: 40);

    using (VerifyScope.Begin())
    {
        order.Id.Should().Be(8);
        order.Total.Should().Be(35);
    }
}
```
<sup><a href='/samples/VerifyFailureReports/TUnit/FailureTests.cs#L32-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-check-in-tunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The first sample of each framework runs in CI with the framework's own runner. The scope samples fail on purpose. `test/Docs.Specs` runs them and checks that each result lists both failures.

[A failed check in each test framework](failed-verify-in-each-framework.md) shows what each framework reports when a check fails, alone and inside the framework's multiple-assertion scope or a `VerifyScope`. TUnit counts the failure as an error, and the other three count it as a failed assertion.

[Soft checks in a VerifyScope](check.md) covers `VerifyScope` in detail.

## Read a failure

This test makes a check fail on purpose and checks its message:

<!-- snippet: failure-in-xunit -->
<a id='snippet-failure-in-xunit'></a>
```cs
[Fact]
public void A_failure_names_the_text_file_and_line()
{
    var order = new Order(Id: 7, Total: 40);

    var failure = Throws<VerifyException>(() => order.Total.Should().Be(30));

    failure.Message.Should().Be("""
        check     order.Total.Should().Be(30)
        at        OrderTests.cs:36
        actual    order.Total = 40
        expected  30
        detail    10 more than expected
        """);
}
```
<sup><a href='/samples/VerifyInXunit/OrderTests.cs#L30-L46' title='Snippet source file'>snippet source</a> | <a href='#snippet-failure-in-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The `check` line shows the source text of the check, and the `at` line gives the file name and the line of the call. The `actual` and `expected` lines give both values, and the `detail` line says how they differ. A check with a reason adds a `because` line. A call written on several lines reports the line where it starts. The compiler passes the text, the file and the line through `[CallerArgumentExpression]`, `[CallerFilePath]` and `[CallerLineNumber]`, so no code is generated for the call.

A `Throws`, `ThrowsAsync`, `ThrowsExactly` or `ThrowsExactlyAsync` failure adds the expected type, such as `expected InvalidOperationException`, and a line that says what happened: `no exception was thrown`, or the type and message of the exception that was thrown. That exception is also the `InnerException` of the `VerifyException`. `ThrowsExactly<T>` names both types when the call throws a type derived from `T`: `expected exactly T, but U was thrown`.

[`VerifySyntaxSpecs.cs`](../../test/VerificationGlue.Specs/VerifySyntaxSpecs.cs) checks the message of each kind of call. The [messages page](messages.md#what-replaced-the-tier-2-shapes) lists the lines that earlier versions added for the shape of a condition, and what replaced each one.

## Native AOT

The compiler fixes the text, the file and the line at compile time, so a Native AOT build reports the same message. This holds even though stack traces under Native AOT carry no file or line.

<!-- snippet: verify-under-native-aot -->
<a id='snippet-verify-under-native-aot'></a>
```cs
var total = 40;
var failure = Throws<VerifyException>(() => total.Should().Be(30, "a refund restores the total"));
Console.WriteLine(failure.Message);
```
<sup><a href='/samples/VerifyAot/Program.cs#L5-L9' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-under-native-aot' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`eng/pack-and-consume.sh` publishes this sample with Native AOT and warnings as errors, runs it, and checks each message it prints.

## Without the generator

When the generator does not run, a fluent check gives the same message as with it, because the message needs no generated code. `samples/VerifyAotWithoutGenerator` removes the generator, and `eng/pack-and-consume.sh` checks its messages on Native AOT and the JIT.

`VerifyEquivalent` without the generator compares the two values with `Equals`, so a record compares member by member and a class compares by reference. Its message gives both values and says that the generator registered no comparer for these types. The [messages page](messages.md#verifyequivalent) shows the message with the generator.

## Build warnings

The package reports a `VerifyEquivalent` option that the comparer cannot apply, and a type that it cannot walk:

- [VG0010](../diagnostics/VG0010.md): an `Unordered` or `Ignore` lambda that is not a chain of member accesses, or that names a member the comparer does not read.
- [VG0011](../diagnostics/VG0011.md): a type that the comparer compares by reference or with `ValueType.Equals`, because it has no public field or property or the generated code cannot name it.
- [VG0016](../diagnostics/VG0016.md): a call whose type is or contains a type parameter, such as `T` in a generic helper.

It reports a call of a `[VerifyHelper]` method whose line a failure cannot name:

- [VG0012](../diagnostics/VG0012.md): a helper passed as a delegate, or a call that generated code cannot reach.

It reports a `CheckEquivalent` call where no `VerifyScope` can be open:

- [VG0007](../diagnostics/VG0007.md): a `CheckEquivalent` call in a static constructor, a finalizer or a module initializer.

VG0001 to VG0006, VG0008 and VG0013 were removed with `Verify(bool)` and `Check(bool)`. [How a failure gets its values](failure-values.md) explains where the values of a failed check come from now.
