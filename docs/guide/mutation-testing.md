# Run mutation testing with Stryker

At the end of this page you can run [Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/) on a VerificationGlue.Tests project and read its mutation score. The page was checked with Stryker.NET 5.2.0. CI runs the same command with that version on [`samples/TestsMutation`](../../samples/TestsMutation), which tests [`samples/MutationShop`](../../samples/MutationShop).

## Install Stryker

Install the tool in the repository's tool manifest:

```sh
dotnet new tool-manifest
dotnet tool install dotnet-stryker --version 5.2.0
```

Skip `dotnet new tool-manifest` when the repository already has a `dotnet-tools.json`.

## Select the Microsoft.Testing.Platform runner

A VerificationGlue.Tests project runs on Microsoft.Testing.Platform and has no VSTest adapter. Stryker uses VSTest unless you select its `mtp` runner. With VSTest, test discovery fails and Stryker stops. Put a `stryker-config.json` next to the test project:

<!-- snippet: samples/TestsMutation/stryker-config.json -->
<a id='snippet-samples/TestsMutation/stryker-config.json'></a>
```json
{
  "stryker-config": {
    "test-runner": "mtp",
    "project": "MutationShop.csproj",
    "break-on-initial-test-failure": true
  }
}
```
<sup><a href='/samples/TestsMutation/stryker-config.json#L1-L7' title='Snippet source file'>snippet source</a> | <a href='#snippet-samples/TestsMutation/stryker-config.json' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`test-runner` selects the runner. On the command line it is `--test-runner mtp`.

`project` names the project that Stryker mutates. Stryker needs it when the test project references more than one project.

`break-on-initial-test-failure` stops the run when a test fails before Stryker turns on any mutant. Without it Stryker logs a warning, goes on, and still reports a score.

## Run it

Run the tool from the test project's folder:

```sh
dotnet stryker
```

Stryker builds the test project, runs each test once, and then runs the tests that reach each mutant. The run of `samples/TestsMutation` ends with:

```text
Killed:   12
Survived:  0
Timeout:   0
Errors:   0
The final mutation score is 100.00 %
```

Stryker also logs that its Microsoft.Testing.Platform runner is in preview. The HTML report is in `StrykerOutput/<time>/reports/mutation-report.html`. It lists each mutant and the tests that killed it.

## What works

Each feature in this table was checked with Stryker.NET 5.2.0. [`eng/run-stryker.sh`](../../eng/run-stryker.sh) runs Stryker on `samples/TestsMutation` in CI. The script fails when Stryker fails, finds no test, kills no mutant, or leaves a mutant alive.

| Feature | Test in `samples/TestsMutation` | Result |
|---|---|---|
| Data rows | `PricingTests` | Works. Each row is a test of its own, and the report names the row that killed a mutant, such as `Discounts(System.String,System.Int32)#row(System.String:"HALF",System.Int32:50)`. |
| Fluent checks | `OrderRulesTests` and every `[VerifyTest]` | Works in the test project and in the mutated project. |
| `[ServiceCollection<T>]` | `OrderServiceTests` | Works, with a `[Mock]` parameter that replaces a registered service. |
| DependencyModules | `ModuleTests` | Works. The test gets the services of `ShopModule`, which `samples/MutationShop` declares. |

Stryker compiles the mutated project again with its source generators, so the DependencyModules generator writes the module's registrations in the mutated project. A fluent check needs no generated code, so a check in the mutated project gives the same message. `MutationShop` has this method:

<!-- snippet: mutation-order-rules -->
<a id='snippet-mutation-order-rules'></a>
```cs
public static partial class OrderRules
{
    public static void Valid(Order order)
    {
        // A failed check throws when this scope ends, also when the caller is a test with its own scope.
        using var scope = VerifyScope.Begin();
        order.Total.Should().BeGreaterThanOrEqualTo(order.Price);
    }
}
```
<sup><a href='/samples/MutationShop/Shop.cs#L54-L64' title='Snippet source file'>snippet source</a> | <a href='#snippet-mutation-order-rules' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

This test passes only when the message of the failed check gives the actual and the expected value. Stryker runs it against the mutated build:

<!-- snippet: mutation-rule-test -->
<a id='snippet-mutation-rule-test'></a>
```cs
[VerifyTest]
public void A_failed_rule_reports_the_values()
{
    var failure = Throws<VerifyException>(() => OrderRules.Valid(new Order(Quantity: 0, Price: 5, default)));

    failure.Message.Should().Contain("actual    order.Total = 0");
    failure.Message.Should().Contain("expected  greater than or equal to 5");
}
```
<sup><a href='/samples/TestsMutation/OrderRulesTests.cs#L11-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-mutation-rule-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

No defect was found, so no issue was filed.
