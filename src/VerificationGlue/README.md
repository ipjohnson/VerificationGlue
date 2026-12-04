![VerificationGlue](https://raw.githubusercontent.com/ipjohnson/VerificationGlue/main/assets/logo/lockup-card.png)

# VerificationGlue

Checks for .NET tests whose failure messages name the condition, the file and the line, and with tier 3 on, the value of each part. They work under xunit, NUnit, MSTest, TUnit and plain application code, and give the same message under Native AOT.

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

Import the checks with `using static VerificationGlue.VerifySyntax;`:

<!-- snippet: verify-in-xunit -->
<a id='snippet-verify-in-xunit'></a>
```cs
[Fact]
public async Task Checkout_reports_an_empty_cart()
{
    var order = new Order(Id: 7, Total: 40);
    Verify(order.Total == 40);
    Verify(order.Id > 0, $"order {order.Id} has no id");

    var error = Throws<InvalidOperationException>(() => new Cart().Checkout());
    Verify(error.Message == "The cart is empty.");

    var exact = ThrowsExactly<InvalidOperationException>(() => new Cart().Checkout());
    Verify(exact.Message == "The cart is empty.");

    var timeout = await ThrowsAsync<TimeoutException>(() => new Client().GetAsync("/orders/7"));
    Verify(timeout.Message.Contains("/orders/7"));
}
```
<sup><a href='/samples/VerifyInXunit/OrderTests.cs#L10-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-verify-in-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A failed `Verify(order.Total == 30)` in a test gives the condition, the file and the line, in any test framework:

```text
Verify failed: order.Total == 30
  at OrderTests.cs:35
```

In a `[Verify]` method in a `partial` type, the failure lists the value of each part of the condition instead. Put the checks that need values in a `[Verify]` helper and call it from the test.

A source generator in the package writes the code that records the values at compile time. The compiler passes the file and line to each check, so a failure names them also when the generator does not run. Nothing is looked up at run time, so the message is the same under Native AOT.

`Check` records a failure and lets the test continue. A `VerifyScope` reports every recorded failure when it ends.

## Learn more

- [Getting started with Verify](../../docs/guide/getting-started-verify.md), with a section per test framework and every message shape.
- [How tiers work and how to get values](../../docs/guide/tiers.md) and [Soft checks in a VerifyScope](../../docs/guide/check.md).
- [Failure messages](../../docs/guide/messages.md), the real output of each kind of failure, including a failure inside a `[VerifyHelper]` method, which names each line that called it.
- [Check values with Should()](../../docs/guide/fluent-checks.md), with failures that show the actual and the expected value.
- [Compare two values with VerifyEquivalent](../../docs/guide/verify-equivalent.md), including arrays, lists, dictionaries and sets.
- [Observe the events of a real object](../../docs/guide/observe-events.md) with `MonitorEvent`, and check how often each event was raised and with what arguments.
- [Compare output with a reviewed snapshot](../../docs/guide/compare-with-a-snapshot.md) with `VerifySnapshot`, scrub values that change from run to run, and approve a change on purpose.
- [Migrate from xunit Assert](../../docs/guide/migrate-from-xunit-assert.md).
- [Migrate from FluentAssertions](../../docs/guide/migrate-from-fluentassertions.md) by changing the using directive.
- [Migrate from Shouldly](../../docs/guide/migrate-from-shouldly.md), with a code fix for the common calls.
- [Generated interceptors](../../docs/guide/generated/interceptors.md) and [generated tier 3 copies](../../docs/guide/generated/rewritten-methods.md), the code the generator writes.
- Diagnostics [VG0001](../../docs/diagnostics/VG0001.md) to [VG0013](../../docs/diagnostics/VG0013.md), and [VG0015](../../docs/diagnostics/VG0015.md).
