# Getting started with VerificationGlue.Tests

At the end of this page you can write `[VerifyTest]` methods, run them with `dotnet test` or `dotnet run`, select tests by ID and write a TRX report.

`VerificationGlue.Tests` is a test framework on Microsoft.Testing.Platform (MTP). It builds against the MTP 3 preview, so the package ships as a preview.

## Install

The package supports projects that target `net10.0` or `net8.0`. Build either one with the .NET 10 SDK, version 10.0.403 or a later patch. A `net8.0` project then runs on the .NET 8 runtime. The .NET 8 SDK cannot build it, because the package's generator needs the Roslyn 4.14 compiler and `dotnet test` reads the test runner from `global.json` only from the .NET 10 SDK on.

Add the `VerificationGlue.Tests` package to the test project:

<!-- snippet: reference-verificationglue-tests -->
<a id='snippet-reference-verificationglue-tests'></a>
```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Tests" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```
<sup><a href='/samples/PackageConsumer/PackageConsumer.csproj#L20-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-verificationglue-tests' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The sample sets `VerificationGlueVersion` to the version it tests. A project writes the version number there.

The package depends on the same version of `VerificationGlue` and `VerificationGlue.Mocks`, so `Verify`, `Check` and `Mock.Of<T>()` need no other reference. Its `build/VerificationGlue.Tests.props` makes the project an executable test application. The entry point is generated, so the project has no `Main`.

The package depends on the MTP 3 previews. They are published on the `test-tools` feed, not on nuget.org, so a restore from nuget.org alone fails with NU1102. Put this `NuGet.config` next to the solution:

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

`samples/PackageConsumer` restores with this file. The mapping takes `Microsoft.Testing.*` packages from either feed and every other package from nuget.org. If the solution already has a `NuGet.config`, add the `test-tools` source and its `packageSource` entry to it.

`dotnet test` needs one more line. Add the test runner to the `global.json` next to the solution:

```json
{
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

Without it, `dotnet test` fails with [VGT1001](../diagnostics/VGT1001.md). `dotnet build`, `dotnet run` and `dotnet publish` work without it.

## Write a test

A public method marked `[VerifyTest]` is a test. Check results with `Verify` from `VerificationGlue`:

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

        Verify(cart.Total == 10);
    }

    [VerifyTest]
    public async Task Checkout_empties_the_cart(CancellationToken cancellationToken)
    {
        var cart = new Cart(Mock.Of<IPrices>());
        cart.Add("apple", 1);

        await cart.CheckoutAsync(cancellationToken);

        Verify(cart.Total == 0);
    }
}
```
<sup><a href='/samples/TestsGettingStarted/CartTests.cs#L27-L55' title='Snippet source file'>snippet source</a> | <a href='#snippet-first-verify-tests' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test method returns `void`, `Task` or `ValueTask`. It can be static. For an instance method, the runner creates the class and disposes it after the test when it implements `IDisposable` or `IAsyncDisposable`.

A test can take a `CancellationToken`, which is cancelled when the run is cancelled, and a `TestContext`, which holds the test ID and the attributes of the test. With a container, it can also take services and `[Mock]` parameters. [Containers and scopes](containers-and-scopes.md) shows how, and [Parameters and where they come from](test-parameters.md) lists every source. A parameter that no source supplies fails the test with a message that names the parameter.

A method the runner cannot call, such as a non-public method or a generic method that no `[Row]` closes, reports [VGT0004](../diagnostics/VGT0004.md) and is not registered.

## Run the tests

`dotnet test` runs every test project in the solution:

```sh
dotnet test
```

The test project is an executable, so `dotnet run` runs its tests too, and so does the built executable:

```sh
dotnet run --project tests/Shop.Tests
```

Both take the MTP options. `--list-tests` lists the tests, and `--filter-uid` runs the tests with the given IDs. A test ID is the full name of the class, the method name and the parameter types:

```sh
dotnet run --project tests/Shop.Tests -- --filter-uid "Shop.CartTests.Checkout_empties_the_cart(System.Threading.CancellationToken)"
```

The ID does not change when the display name or the order of methods changes, so filters, retries and IDE history keep working. Two tests with the same ID report [VGT0001](../diagnostics/VGT0001.md).

## Write a TRX report

Add the MTP TRX extension to the test project:

<!-- snippet: reference-trx-report -->
<a id='snippet-reference-trx-report'></a>
```csproj
<ItemGroup>
  <PackageReference Include="Microsoft.Testing.Extensions.TrxReport" Version="3.0.0-preview.26566.9" />
</ItemGroup>
```
<sup><a href='/samples/PackageConsumer/PackageConsumer.csproj#L26-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-trx-report' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Then pass `--report-trx`. The report goes to the `TestResults` folder, or to the folder given with `--results-directory`:

```sh
dotnet test --report-trx
```

[CI setup with TRX and retries](ci-setup-with-trx-and-retries.md) adds retries and `--vg-filter` to this command in a CI job.

## Messages with values

A failed `Verify` in an eligible test shows the value of each part of the condition. Tier 3 is on by default, so the generator writes a `{Name}__Verified` copy of each eligible test, and the runner calls the copy. An eligible test is in a `partial` class and is not virtual or generic. [Tiers](tiers.md) lists the rules, and [Generated test registrations](generated/test-registrations.md) shows the call. Set `VerificationGlueRewrite` to `false` to turn tier 3 off, as [Tiers](tiers.md#turn-tier-3-off) shows.

## IDE setup

Rider 2026.2 discovers, runs, opens and debugs the tests on the MTP 3 preview. Turn on Testing Platform support under Settings > Build, Execution, Deployment > Unit Testing > Testing Platform. Rider ships with it turned off.

| IDE | Discover, run, run one test, open | Debug |
|---|---|---|
| Rider 2026.2 | Supported | Supported |
| Visual Studio | Not checked. Use `dotnet test`, `dotnet run` or the test executable. | Not checked. Build with `-p:VerificationGlueRewrite=false`. |
| VS Code with C# Dev Kit | Not checked. Use `dotnet test`, `dotnet run` or the test executable in the terminal. | Not checked. Build with `-p:VerificationGlueRewrite=false`. |

Test Explorer in Visual Studio and the Testing view in VS Code are not supported until they pass the checks in [the IDE report](../research/ide-report.md#product-results). The framework reports each test's file, line and method, which both IDEs read for discovery and navigation, so the views may work. Nobody has run them on this framework yet. With `VerificationGlueRewrite` set to `false`, the runner calls your method and not its `__Verified` copy, so a debugger stops in the code you wrote. To debug without the test view, start the test executable under the debugger and pass `--filter-uid` with the test ID. In Visual Studio, set the test project as the startup project and put the option in its launch profile's command line arguments. In VS Code, add a `launch.json` entry that starts the test executable with the option in its `args`.

With tier 3 on, a debugger that stops on a `Verify` line may highlight from the `Verify` to the end of the line, not only the statement.

## Next

- [Containers and scopes](containers-and-scopes.md)
- [Parameters and where they come from](test-parameters.md)
- [Pass values to a run with --test-parameter](pass-values-to-a-run.md)
- [Test lifecycle](test-lifecycle.md)
- [Skip a test](skip-a-test.md)
- [Run a test under a culture](run-a-test-under-a-culture.md)
- [Run a test in its own process](run-a-test-in-its-own-process.md)
- [Scheduling groups and resources](scheduling-groups-and-resources.md)
- [Extending VerificationGlue.Tests](extending.md)
- [Run tests under Native AOT](run-tests-under-native-aot.md)
- [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md)
- [Generated test registrations](generated/test-registrations.md)
