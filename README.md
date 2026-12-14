<h1><img src="assets/logo/lockup-card.svg" alt="VerificationGlue" width="368" height="110"></h1>

[![CI](https://github.com/ipjohnson/VerificationGlue/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/ipjohnson/VerificationGlue/actions/workflows/ci.yml)

## Verify your code

Write a check with `Should()`. When it fails, see the actual value, the expected value and the line that failed.

Write `order.Total.Should().Be(30, "a refund restores the total")`, run it on an order whose total is 27, and you get:

```text
check     order.Total.Should().Be(30)
at        FluentMessages.cs:13
actual    order.Total = 27
expected  30
because   a refund restores the total
detail    3 less than expected
```

Use the checks in your existing test framework. The failure message has the same lines under Native AOT. [Write your first check](docs/guide/getting-started-verify.md) · [Read a failure message](docs/guide/messages.md) · [Check values with Should()](docs/guide/fluent-checks.md)

## Mock a dependency. Control what happens.

An order needs a timestamp. Create a clock with `var clock = Mock.Of<IClock>();` and set the time it reports with `clock.Now.Returns(now);`. Every read of `clock.Now` returns the instant you chose.

[Set up a generated mock](docs/guide/getting-started-mocks.md)

## Test with your container

How do you give that clock to an order service? Mark the test class with `[Container<ShopBootstrap>]` and give the test two parameters, `OrderService orders` and `[Mock] IClock clock`. The runner registers the mock before resolving the service. Set the clock, create an order, and the order carries the time you chose.

[See the container and test together](docs/guide/containers-and-scopes.md#replace-a-service-with-a-mock)

## Launch your app in a test

Send the order through your ASP.NET Core endpoint. Each test starts its own app, and the endpoint receives the same clock the test controls.

<!-- snippet: first-app-test -->
<a id='snippet-first-app-test'></a>
```cs
[WebApp<ShopApiEntry>]
public partial class OrderTests
{
    [VerifyTest]
    public async Task Post_stamps_the_order_with_the_clock(HttpClient client, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        response.IsSuccessStatusCode.Should().BeTrue();
        order!.Created.Should().Be(new DateTime(2026, 11, 17));
    }
}
```
<sup><a href='/samples/TestsAspNetCore/OrderTests.cs#L10-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-first-app-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

[Test your first endpoint](docs/guide/getting-started-aspnetcore.md)

## Choose your starting point

| Package | What it gives you | Get started |
| --- | --- | --- |
| `VerificationGlue` | Fluent checks with `Should()`, and `Throws` and `ThrowsAsync` for exceptions | [Write your first check](docs/guide/getting-started-verify.md) |
| `VerificationGlue.Mocks` | Mocks generated at build time, with typed setup and call checks | [Set up a mock](docs/guide/getting-started-mocks.md) |
| `VerificationGlue.Data` | Generated test data from a plan the build writes for each type, with a seed that gives the same values on any machine | [Generate test data](docs/guide/generate-test-data.md) |
| `VerificationGlue.Data.Locale.De` | German names, cities, streets, postal codes and phone numbers for generated data under a `de` culture | [Data in another language](docs/guide/generate-test-data.md#data-in-another-language) |
| `VerificationGlue.Tests` | Tests registered at build time with `[VerifyTest]` | [Run your first test](docs/guide/getting-started-tests.md) |
| `VerificationGlue.Tests.AspNetCore` | An ASP.NET Core app started for each test, with an `HttpClient` and the test's mocks | [Test an app](docs/guide/getting-started-aspnetcore.md) |
| `VerificationGlue.Tests.DependencyInjection` | A Microsoft.Extensions.DependencyInjection container for each test, with the test's mocks | [Give tests a service collection](docs/guide/service-collection.md) |
| `VerificationGlue.Tests.Playwright` | A Playwright page that opens the test's app, with a trace and a screenshot kept when the test fails | [Test an app in a browser](docs/guide/test-an-app-in-a-browser.md) |
| `VerificationGlue.Tests.Benchmarks` | A BenchmarkDotNet class run once from a test marked `[BenchmarkTest<T>]`, with checks on what each method allocates and whether one is faster than another | [Check a benchmark in a test](docs/guide/benchmark-tests.md) |
| `VerificationGlue.Generators.Testing` | An incremental source generator run over in-memory sources, the reason each tracked step ran again, and snapshots of its output | [Test a source generator](docs/guide/test-a-source-generator.md) |
| `VerificationGlue.Migrate` | Code fixes that move a test project to VerificationGlue, in a package you add for the move and remove after it | [Migrate from Shouldly](docs/guide/migrate-from-shouldly.md#move-a-project-in-three-commands) |

Verify and Mocks work with xunit, NUnit, MSTest, and TUnit. The Tests package includes both and VerificationGlue.Data, and runs on Microsoft.Testing.Platform.

> **Test runner:** VerificationGlue.Tests builds against MTP 2.5.3 from nuget.org and needs the runner setting in its [setup guide](docs/guide/getting-started-tests.md).

## Bring your existing tests

- [Migrate from xunit assertions](docs/guide/migrate-from-xunit-assert.md).
- [Migrate from FluentAssertions](docs/guide/migrate-from-fluentassertions.md).
- [Migrate from Shouldly](docs/guide/migrate-from-shouldly.md), with the code fixes of `VerificationGlue.Migrate`.
- [Migrate from xunit](docs/guide/migrate-from-xunit.md#move-with-verificationgluemigrate), with the code fix of `VerificationGlue.Migrate` for VGT0023.
- [Migrate from NUnit](docs/guide/migrate-from-nunit.md#move-with-verificationgluemigrate), with the code fix of `VerificationGlue.Migrate` for VGT0023.
- [Migrate from MSTest](docs/guide/migrate-from-mstest.md#move-with-verificationgluemigrate), with the code fix of `VerificationGlue.Migrate` for VGT0023.
- [Migrate from TUnit](docs/guide/migrate-from-tunit.md#move-with-verificationgluemigrate), with the code fix of `VerificationGlue.Migrate` for VGT0023.
- [Migrate from NSubstitute](docs/guide/migrate-from-nsubstitute.md).
- [Migrate from DependencyModules.xUnit](docs/guide/migrate-from-dependencymodules-xunit.md).
- [Migrate from WebApplicationFactory](docs/guide/migrate-from-webapplicationfactory.md).
- [Review differences from NSubstitute](docs/guide/nsubstitute-differences.md).
- [Review differences from FluentAssertions](docs/guide/fluentassertions-differences.md).

## Explore the documentation site

The documentation site at `https://ipjohnson.github.io/VerificationGlue/` brings the guides and diagnostic pages together with search, package navigation, and runnable sample code. Its source is in [`spikes/docs-site`](spikes/docs-site/README.md). To run it locally:

```sh
cd spikes/docs-site
npm ci
npm run dev
```

Open `http://localhost:5173/VerificationGlue/`. The `docs-pages.yml` workflow publishes the site when a change to `docs/`, `spikes/docs-site/` or this README reaches `main`.

## Build and contribute

The SDK and test runner are pinned in `global.json`. Every package restores from nuget.org.

```sh
dotnet build VerificationGlue.slnx -c Release
dotnet test --solution VerificationGlue.slnx -c Release --no-build
```

<details>
<summary><strong>Build checks and generator harnesses</strong></summary>

### Build, package, and benchmark

The SDK version and the test runner are pinned in `global.json`.

```
dotnet build VerificationGlue.slnx -c Release
dotnet test --solution VerificationGlue.slnx -c Release --no-build
dotnet run --project test/Generator.Benchmarks -c Release --no-build -- --filter '*' --job short --inProcess --artifacts artifacts/benchmarks
eng/pack-and-consume.sh --no-build
```

`eng/pack-and-consume.sh` packs the eleven packages into a local feed. It checks their layout, their shared version and their exact dependencies on each other, and publishes `samples/PackageConsumer`, `samples/VerifyAot`, `samples/VerifyAotWithoutGenerator`, `samples/MocksAot`, `samples/DataAot`, `samples/DataLibrariesAot` and `samples/ModulesConsumer` with Native AOT. `samples/DataAot` makes values from the plans that the `VerificationGlue.Data` generator writes, some of them under `de-DE` from `VerificationGlue.Data.Locale.De`. `samples/DataLibrariesAot` is an app that references two libraries with plans of their own, and checks the registration across assemblies and the providers that a library shares. `samples/VerifyAotWithoutGenerator` removes the VerificationGlue generator and checks that each failure still names its file and line. It runs the specs of `samples/GeneratorConsumer`, a generator outside the solution, on the packed `VerificationGlue.Generators.Testing`. `samples/ModulesConsumer` uses `VerificationGlue.Tests.DependencyInjection` with DependencyModules modules, and the script runs its tests from the published binary. `samples/PackageConsumer` is a `VerificationGlue.Tests` project, and the script runs its tests from the published binary and records how long they take. The script also checks that a mismatched `VerificationGlue` version fails with VGT0007, and that `dotnet test` without the `global.json` runner setting fails with VGT1001. CI runs the same four commands.

The samples under `samples/VerifyIn*` and `samples/MocksIn*` are test projects in xunit, NUnit, MSTest and TUnit. `samples/TestsGettingStarted` is a `VerificationGlue.Tests` project, and `samples/TestsAspNetCore` tests the app in `samples/ShopApi` with `VerificationGlue.Tests.AspNetCore`, and `samples/TestsPlaywright` opens its order page in Chromium with `VerificationGlue.Tests.Playwright`. `samples/TestsDependencyModules` tests the DependencyModules modules of `samples/ModulesShop` and its own modules with `VerificationGlue.Tests.DependencyInjection`. They are in the solution, so `dotnet test` runs them with the specs. `test/NSubstituteComparison.Specs` runs the NSubstitute comparison cases under both libraries. `test/FluentAssertionsComparison.Specs` runs the fluent check cases under VerificationGlue and FluentAssertions. `test/VerificationGlue.Tests.Specs` builds `test/VerificationGlue.Tests.Fixture` and runs it as a process. The fixture is not in the solution, because some of its tests fail on purpose.

### Generator harnesses

`src/VerificationGlue.Generators.Testing` holds the code that generator specs and benchmarks share, and ships as the `VerificationGlue.Generators.Testing` package. [Test a source generator](docs/guide/test-a-source-generator.md) shows it in a generator outside this repository. `test/Generator.Harness.Sample` is a small generator that shows each harness in use.

- `GeneratorDriverHarness` runs a generator over in-memory sources and keeps its driver between runs. After an edit and a second run, `StepReasons` returns the `IncrementalStepRunReason` of each output of a tracked step.
- `GeneratorSnapshot.Match` compares the diagnostics and generated files of a run with `Snapshots/{Specs}.{Spec}.verified.txt` in the specs project. On a difference it writes a `.received.txt` file next to it and fails. Run the specs with `VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1` to accept the received output.
- `test/Generator.Benchmarks` uses BenchmarkDotNet to time a cold generator run and a run after an unrelated edit. For the entry generator it also times a run after an edit to the app. CI uploads the reports as the `generator-benchmarks` artifact.
- `test/Generator.Budgets` holds benchmark tests that fail when the median time of a mock generator scenario is over its budget. It is not in the solution, so run it with `dotnet test --project test/Generator.Budgets -c Release`.


</details>

`eng/check-docs.sh` checks sample snippets, links, and writing style. See [Writing docs](docs/writing-docs.md) to contribute a guide or diagnostic page.

## License

VerificationGlue is licensed under the [MIT license](LICENSE).
