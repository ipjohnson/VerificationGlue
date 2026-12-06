![VerificationGlue](https://raw.githubusercontent.com/ipjohnson/VerificationGlue/main/assets/logo/lockup-card.png)

# VerificationGlue

Checks for .NET tests whose failure messages name the check, the file and the line, the actual value and the expected value. They work under xunit, NUnit, MSTest, TUnit and plain application code, and give the same message under Native AOT.

## Install

<!-- snippet: install-verificationglue -->
<a id='snippet-install-verificationglue'></a>
```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```
<sup><a href='/samples/VerifyAot/VerifyAot.csproj#L16-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-install-verificationglue' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Use

Import the fluent checks with `using VerificationGlue.Fluent;`, and `Throws` and the other calls that return a value with `using static VerificationGlue.VerifySyntax;`:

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

A failed `order.Total.Should().Be(30)` gives the check, the file and the line, and both values, in any test framework:

```text
check     order.Total.Should().Be(30)
at        OrderTests.cs:36
actual    order.Total = 40
expected  30
detail    10 more than expected
```

No code is generated for a check. The compiler passes the check's text, file and line to it, so the message is the same with the generator or without it, and under Native AOT.

Inside a `VerifyScope`, a failed check records its failure and the test continues. The scope reports every recorded failure when it ends.

## Learn more

- [Getting started with Verify](../../docs/guide/getting-started-verify.md), with a section per test framework and every message shape.
- [Check values with Should()](../../docs/guide/fluent-checks.md), with failures that show the actual and the expected value.
- [Soft checks in a VerifyScope](../../docs/guide/check.md).
- [Failure messages](../../docs/guide/messages.md), the real output of each kind of failure, including a failure inside a `[VerifyHelper]` method, which names each line that called it.
- [Compare two values with VerifyEquivalent](../../docs/guide/verify-equivalent.md), including arrays, lists, dictionaries and sets.
- [Observe the events of a real object](../../docs/guide/observe-events.md) with `MonitorEvent`, and check how often each event was raised and with what arguments.
- [Compare output with a reviewed snapshot](../../docs/guide/compare-with-a-snapshot.md) with `VerifySnapshot`, scrub values that change from run to run, and approve a change on purpose.
- [Migrate from xunit Assert](../../docs/guide/migrate-from-xunit-assert.md).
- [Migrate from FluentAssertions](../../docs/guide/migrate-from-fluentassertions.md) by changing the using directive.
- [Migrate from Shouldly](../../docs/guide/migrate-from-shouldly.md), with a code fix for the common calls.
- [Generated interceptors](../../docs/guide/generated/interceptors.md), the code the generator writes.
- [How a failure gets its values](../../docs/guide/failure-values.md), where each line of a failed check comes from.
- Diagnostics [VG0007](../../docs/diagnostics/VG0007.md), [VG0010](../../docs/diagnostics/VG0010.md), [VG0011](../../docs/diagnostics/VG0011.md), [VG0012](../../docs/diagnostics/VG0012.md), [VG0015](../../docs/diagnostics/VG0015.md) and [VG0016](../../docs/diagnostics/VG0016.md). The pages of the removed diagnostics VG0001 to VG0006, VG0008, VG0009 and VG0013 say what replaced each one.
