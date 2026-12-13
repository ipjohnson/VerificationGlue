# Pass values to a run with --test-parameter

At the end of this page you can pass named values to a test run on the command line, and read them in a test, a parameter, a skip condition, a shared fixture and a test in its own process.

The code on this page is in `samples/TestsRunParameters`, which `dotnet test` runs with the solution. `test/VerificationGlue.Tests.Specs/RunParametersSampleSpecs.cs` runs it again with `--test-parameter` and checks what each test reads.

## Pass a value

`--test-parameter key=value` passes one value. Give the option once for each value:

```sh
dotnet test --project tests/Shop.Tests --test-parameter region=eu --test-parameter shop-url=https://shop.test/
```

One option can also take several values, as in `--test-parameter region=eu shop-url=https://shop.test/`. MSTest, NUnit and TUnit take the same option on Microsoft.Testing.Platform, so a CI script that passes it to them works for VerificationGlue.Tests too.

- The text before the first `=` is the key, and the rest is the value. The value may be empty, and it may hold another `=`.
- Keys are compared with ordinal case, so `region` and `Region` are two keys.
- A key given twice takes the last value.
- An argument without `=`, or with nothing before it, fails the run before any test runs. `--test-parameter novalue` prints `The --test-parameter value 'novalue' is not valid: it must be <key>=<value> with a key that is not empty, such as region=eu.` and the run exits with code 5.

Run parameters and environment variables are separate. A run parameter never reads an environment variable of the same name, and an environment variable never reads a run parameter. The runner does not read `<TestRunParameters>` from a `.runsettings` file.

## Read the values in a test

`TestContext.RunParameters` holds the values by key. It is empty when the run passes none, so give a default where a value is optional:

<!-- snippet: run-parameters-context -->
<a id='snippet-run-parameters-context'></a>
```cs
public partial class RegionTests
{
    [VerifyTest]
    public void Prices_in_the_region_of_the_run(TestContext context)
    {
        var region = context.RunParameters.GetValueOrDefault("region", "us");

        Console.WriteLine($"Prices in {region}");
        (Prices.CurrencyOf(region) is "EUR" or "USD").Should().BeTrue();
    }
}
```
<sup><a href='/samples/TestsRunParameters/RegionTests.cs#L13-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-parameters-context' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`TestContext.Parameters` is a different list. It holds the parameters of the test method.

## Take a value as a parameter

`[RunParameter("region")]` on a `string` parameter supplies the value of `region`. When the run does not set `region`, the runner tries the parameter's next source, so a C# default value applies:

<!-- snippet: run-parameters-attribute -->
<a id='snippet-run-parameters-attribute'></a>
```cs
public partial class CheckoutTests
{
    [VerifyTest]
    public void Charges_in_the_currency_of_the_region([RunParameter("region")] string region = "us")
    {
        Console.WriteLine($"Charges in {Prices.CurrencyOf(region)}");
        Prices.CurrencyOf(region).Should().HaveLength(3);
    }
}
```
<sup><a href='/samples/TestsRunParameters/RegionTests.cs#L27-L37' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-parameters-attribute' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Without a default value, a run that does not set `region` fails the test. The message names the parameter and the missing run parameter:

```text
Test parameter 'region' of type System.String has no value. The providers tried were: [RunParameter("region")] on the parameter (the run has no --test-parameter region=<value>), the container (none, because no [Container<T>] applies), built-in values (CancellationToken, TestContext, ITestOutput). It has no default value.
```

`[RunParameter]` supplies only a `string`. On a parameter of another type, it fails the test with `[RunParameter("region")] supplies only a string parameter`. [Parameters and where they come from](test-parameters.md) lists every source in order.

## Skip a test on a run parameter

`RunParameterCondition` turns a run parameter into a skip condition in one line, as `EnvironmentVariableCondition` does for an environment variable. With a name alone, it answers true when the run sets the parameter to a value that is not empty. With a value, it answers true when the parameter equals the value with ordinal case:

<!-- snippet: run-parameters-condition -->
<a id='snippet-run-parameters-condition'></a>
```cs
public sealed class InEurope() : RunParameterCondition("region", "eu");

public partial class VatTests
{
    [VerifyTest]
    [RunWhen<InEurope>("VAT applies only in the eu region.")]
    public void Adds_vat() => Prices.WithVat(100m).Should().Be(120m);
}
```
<sup><a href='/samples/TestsRunParameters/RegionTests.cs#L39-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-parameters-condition' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Adds_vat` runs with `--test-parameter region=eu`. Without it, or with another region, the test is skipped with `VAT applies only in the eu region.` Without a reason, `[RunWhen<InEurope>]` reports `Runs only when InEurope is true.`, and `[SkipWhen<InEurope>]` reports the condition's description, `Skipped because the run parameter region is 'eu'.` [Skip a test](skip-a-test.md) shows every other form of `[RunWhen<T>]` and `[SkipWhen<T>]`, and `Skip.When<InEurope>()` works in a test body.

## Read the values outside a test

`TestRun.Parameters` is the same dictionary for code that does not run inside one test, such as a shared fixture, a container bootstrap, a scope listener or an ASP.NET Core app's setup. The runner sets it before the first test, fixture or scope listener runs. This fixture reads the address of the shop from the run:

<!-- snippet: run-parameters-fixture -->
<a id='snippet-run-parameters-fixture'></a>
```cs
public sealed class ShopEndpoint : ITestFixture<ShopEndpoint>
{
    private ShopEndpoint(Uri address) => Address = address;

    public Uri Address { get; }

    public static ValueTask<ShopEndpoint> StartAsync(TestFixtureContext context) =>
        new(new ShopEndpoint(new Uri(TestRun.Parameters.GetValueOrDefault("shop-url", "http://localhost:5000"))));

    public ValueTask DisposeAsync() => default;
}

[Fixture<ShopEndpoint>]
public partial class EndpointTests
{
    [VerifyTest]
    public void Calls_the_shop_that_the_run_names(ShopEndpoint shop)
    {
        Console.WriteLine($"Calls {shop.Address}");
        shop.Address.IsAbsoluteUri.Should().BeTrue();
    }
}
```
<sup><a href='/samples/TestsRunParameters/RegionTests.cs#L50-L73' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-parameters-fixture' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

[Share a fixture across tests](share-a-fixture-across-tests.md) shows fixtures and their scopes.

## A test in its own process

A test with [`[OwnProcess]`](run-a-test-in-its-own-process.md) runs in a child process of the test executable. The runner passes each run parameter to the child as a `--test-parameter`, so the child reads the same values as the runner:

<!-- snippet: run-parameters-own-process -->
<a id='snippet-run-parameters-own-process'></a>
```cs
public partial class IsolatedRegionTests
{
    [VerifyTest]
    [OwnProcess]
    public void Reads_the_region_in_its_own_process([RunParameter("region")] string region = "us") =>
        Console.WriteLine($"Process {Environment.ProcessId} reads {region}");
}
```
<sup><a href='/samples/TestsRunParameters/RegionTests.cs#L75-L83' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-parameters-own-process' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`test/VerificationGlue.Tests.Specs/RunParameterSpecs.cs` checks each rule on this page on the runner's test fixture.

## Next

- [Parameters and where they come from](test-parameters.md)
- [Skip a test](skip-a-test.md)
- [Run a test in its own process](run-a-test-in-its-own-process.md)
- [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md)
