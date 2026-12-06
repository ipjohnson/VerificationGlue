![VerificationGlue](https://raw.githubusercontent.com/ipjohnson/VerificationGlue/main/assets/logo/lockup-card.png)

# VerificationGlue.Tests

A test framework on Microsoft.Testing.Platform (MTP). A method marked `[VerifyTest]` is a test. The generator registers each test at build time, so discovery does no scanning and the test project publishes with Native AOT. The package builds against the MTP 3 preview and ships as a preview.

## Install

Reference the package. It brings `VerificationGlue` and `VerificationGlue.Mocks` at the same version, and makes the project a test application.

<!-- snippet: reference-verificationglue-tests -->
<a id='snippet-reference-verificationglue-tests'></a>
```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Tests" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```
<sup><a href='/samples/PackageConsumer/PackageConsumer.csproj#L20-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-verificationglue-tests' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The package depends on the MTP 3 previews, which are published on the `test-tools` feed and not on nuget.org. Put this `NuGet.config` next to the solution:

<!-- snippet: verificationglue-tests-nuget-config -->
<a id='snippet-verificationglue-tests-nuget-config'></a>
```config
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <!-- The MTP 3 previews that VerificationGlue.Tests depends on are published only on this feed. -->
    <add key="test-tools" value="https://pkgs.dev.azure.com/dnceng/public/_packaging/test-tools/nuget/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="nuget.org">
      <package pattern="*" />
      <package pattern="Microsoft.Testing.*" />
    </packageSource>
    <packageSource key="test-tools">
      <package pattern="Microsoft.Testing.*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```
<sup><a href='/samples/PackageConsumer/NuGet.config#L1-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-verificationglue-tests-nuget-config' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`dotnet test` needs one line in the `global.json` next to the solution. `dotnet run` and `dotnet build` work without it.

```json
{
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

## Use

<!-- snippet: first-verify-tests -->
<a id='snippet-first-verify-tests'></a>
```cs
public partial class CartTests
{
    [VerifyTest]
    public void Total_adds_the_line_prices()
    {
        var prices = Mock.Of<IPrices>();
        prices.PriceOf("apple").Returns(3);
        prices.PriceOf("pear").Returns(4);
        var cart = new Cart(prices);

        cart.Add("apple", 2);
        cart.Add("pear", 1);

        cart.Total.Should().Be(10);
    }

    [VerifyTest]
    public async Task Checkout_empties_the_cart(CancellationToken cancellationToken)
    {
        var cart = new Cart(Mock.Of<IPrices>());
        cart.Add("apple", 1);

        await cart.CheckoutAsync(cancellationToken);

        cart.Total.Should().Be(0);
    }
}
```
<sup><a href='/samples/TestsGettingStarted/CartTests.cs#L27-L55' title='Snippet source file'>snippet source</a> | <a href='#snippet-first-verify-tests' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Run the tests with `dotnet test`, or with `dotnet run` on the test project. Select tests by ID with `--filter-uid`. Select them by name or trait with `--filter`, which takes the VSTest filter syntax that xunit.v3 takes, or with `--vg-filter`, which also selects schedule groups. With both, a test runs only when it matches both. [CI setup with TRX and retries](../../docs/guide/ci-setup-with-trx-and-retries.md#select-tests-with---filter) lists what `--filter` does not support. Add `Microsoft.Testing.Extensions.TrxReport` for `--report-trx`.

Tests run in parallel, including the tests of one class. `[Resource]` keeps tests that share something apart, `[ScheduleGroup]` with `MaxParallel` limits a group, `Exclusive = true` runs a group with no other test beside it, and `[assembly: RunClassTestsOneAtATime]` runs the tests of each class one at a time, as xunit does. [Scheduling groups and resources](../../docs/guide/scheduling-groups-and-resources.md) shows each.

`Skip.When`, `Skip.Unless` and `Skip.Test` stop a test and report it as skipped with a reason. A failed check or a cleanup failure still reports the test as failed. [Test lifecycle](../../docs/guide/test-lifecycle.md#skip-a-test) gives the rules.

`[Skip(reason)]` always skips, and `[SkipWhen<T>]` skips when the condition type `T` answers true. `T` is any class with a member named `Skip`, and `[SkipWhen<Not<T>>]` skips when it answers false. `OnWindows`, `OnLinux`, `OnMacOS`, `NativeAot`, `EnvironmentVariableCondition` and `RunParameterCondition` ship in the package. A condition that takes nothing is asked before any scope is created. [Skip a test](../../docs/guide/skip-a-test.md) shows each form.

`[Explicit]` on a method or a class keeps the test out of a run with no filter. It runs when `--filter-uid`, an IDE, or a filter term without a wildcard names it. [Explicit tests](../../docs/guide/ci-setup-with-trx-and-retries.md#explicit-tests) lists the terms that name a test.

`[Culture("de-DE")]` on a method, a class or the assembly runs the test under that culture, and the narrowest attribute wins. The runner restores the culture after the test, also when it fails. A test that runs at the same time keeps its own culture. [Run a test under a culture](../../docs/guide/run-a-test-under-a-culture.md) shows each form.

`[OwnProcess]` on a method or a class runs each test in a child process of the test executable, so a change it makes to an environment variable or a static field does not reach another test. Its result, output and failure message appear under the test as for any other. `[EnvironmentVariable("SHOP_REGION", "eu-west")]` starts the child with a variable set, so code that reads it once sees it. An attribute that implements `IOwnProcessMiddleware` runs in the runner's process before the child starts and after it exits, such as to create a folder for the child and delete it. [Run a test in its own process](../../docs/guide/run-a-test-in-its-own-process.md) shows when to use it and what it costs.

## Docs

- [Getting started with VerificationGlue.Tests](../../docs/guide/getting-started-tests.md)
- [Migrate from xunit](../../docs/guide/migrate-from-xunit.md)
- [Test a DependencyModules application](../../docs/guide/dependency-modules.md)
- [Migrate from DependencyModules.xUnit](../../docs/guide/migrate-from-dependencymodules-xunit.md)
- [Containers and scopes](../../docs/guide/containers-and-scopes.md)
- [Parameters and where they come from](../../docs/guide/test-parameters.md)
- [Pass values to a run with --test-parameter](../../docs/guide/pass-values-to-a-run.md)
- [Data rows](../../docs/guide/data-rows.md)
- [Test lifecycle](../../docs/guide/test-lifecycle.md)
- [Skip a test](../../docs/guide/skip-a-test.md)
- [Run a test under a culture](../../docs/guide/run-a-test-under-a-culture.md)
- [Run a test in its own process](../../docs/guide/run-a-test-in-its-own-process.md)
- [Scheduling groups and resources](../../docs/guide/scheduling-groups-and-resources.md)
- [CI setup with TRX and retries](../../docs/guide/ci-setup-with-trx-and-retries.md)
- [Run mutation testing with Stryker](../../docs/guide/mutation-testing.md)
- [Extending VerificationGlue.Tests](../../docs/guide/extending.md)
- [Run tests under Native AOT](../../docs/guide/run-tests-under-native-aot.md)
- [Generated test registrations](../../docs/guide/generated/test-registrations.md)
