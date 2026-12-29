# Migrate from TUnit

At the end of this page you can move a TUnit project to `VerificationGlue.Tests`. Each test keeps its name, its data and its checks, and runs with `dotnet test` as before.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromTUnit/Before`](../../samples/MigrateFromTUnit/Before), which uses TUnit, and [`samples/MigrateFromTUnit/After`](../../samples/MigrateFromTUnit/After), which uses `VerificationGlue.Tests`. [Move with VerificationGlue.Migrate](#move-with-verificationgluemigrate) shows a code fix that writes the test attributes for you.

## Change the project

Remove the `TUnit` reference and the `OutputType`:

<!-- snippet: migrate-from-tunit-project-before -->
<a id='snippet-migrate-from-tunit-project-before'></a>
```csproj
<PropertyGroup>
  <OutputType>Exe</OutputType>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="TUnit" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromTUnit/Before/MigrateFromTUnit.Before.csproj#L3-L10' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-project-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Reference `VerificationGlue.Tests` instead:

<!-- snippet: reference-verificationglue-tests -->
<a id='snippet-reference-verificationglue-tests'></a>
```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Tests" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```
<sup><a href='/samples/PackageConsumer/PackageConsumer.csproj#L20-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-reference-verificationglue-tests' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The package makes the project a test application, so the project needs no `OutputType`. `dotnet test` does not run a project that references both the `TUnit` package and `VerificationGlue.Tests`. Each registers a test framework with Microsoft.Testing.Platform, so the test application stops at start with `The test framework adapter factory has already been registered`. The `TUnit` package brings `TUnit.Engine`, which runs the tests, and `TUnit.Assertions`, which holds `Assert.That`. A project can keep `TUnit.Core` for the attributes while you convert, as [Move with VerificationGlue.Migrate](#move-with-verificationgluemigrate) shows. VerificationGlue.Tests does not run a `[Test]` method. The build warns about each such method that has no `[VerifyTest]` with [VGT0023](../diagnostics/VGT0023.md).

`dotnet test` needs this line in the `global.json` next to the solution, as it does for TUnit:

```json
{
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

## What changes

| TUnit | VerificationGlue.Tests |
|---|---|
| `[Test]` | `[VerifyTest]` |
| `[Test]` with `[Arguments]` | `[VerifyTest]` with `[Row]` |
| `[Arguments(..., DisplayName = name, Skip = reason)]` | `[Row(..., DisplayName = name, Skip = reason)]` |
| `Categories = ["A"]` on `[Arguments]` | `Categories = ["A"]` on `[Row]` |
| `[Arguments("a", "b")]` for a `params string[]` parameter | `[Row(new object[] { new string[] { "a", "b" } })]` |
| `[MethodDataSource(nameof(member))]` | `[RowSource(nameof(member))]` |
| `[MethodDataSource(typeof(T), nameof(member), Arguments = [values])]` | `[RowSource(nameof(member), values, MemberType = typeof(T))]` |
| a member that returns `IEnumerable<Func<T>>` | a member that returns `IEnumerable<T>` |
| `[MatrixDataSource]` with `[Matrix(values)]` on each parameter | `[Values(values)]` on each parameter |
| `[ClassDataSource<T>(Shared = SharedType.PerClass)]` | `[Fixture<T>]` on the class, where `T` implements `ITestFixture<T>` |
| `[ClassDataSource<T>(Shared = SharedType.PerTestSession)]` | `[assembly: Fixture<T>]` |
| `[Before(Test)]` | the constructor, or `IAsyncInitializer.InitializeAsync` for async setup |
| `[After(Test)]` | `Dispose`, or `IAsyncDisposable.DisposeAsync` for async cleanup |
| `[Before(Class)]` and `[After(Class)]` | `StartAsync` and `DisposeAsync` of a fixture, with `[Fixture<T>]` on the class |
| `[Before(Assembly)]` and `[After(Assembly)]` | `StartAsync` and `DisposeAsync` of a fixture, with `[assembly: Fixture<T>]` |
| `TUnit.Core.Interfaces.IAsyncInitializer` on a test class | `VerificationGlue.Tests.IAsyncInitializer`, whose `InitializeAsync` returns `ValueTask` |
| `[Skip(reason)]` | `[Skip(reason)]` |
| `[ExcludeOn(OS.Windows)]` | `[SkipWhen<OnWindows>]` |
| `[RunOn(OS.Linux)]` | `[RunWhen<OnLinux>]` |
| `Skip.Test`, `Skip.When` and `Skip.Unless` | the calls of the same name on `VerificationGlue.Tests.Skip` |
| `[Category(name)]` | `[Category(name)]` |
| `[Property(name, value)]` | `[Trait(name, value)]` |
| `[Timeout(n)]` | [`[TimeLimit(n)]`](test-lifecycle.md#time-limits) |
| `[DependsOn(nameof(test))]` | `[RunAfter(group)]` between the schedule groups of two classes |
| `[NotInParallel]` | `[NotInParallel]` |
| `[NotInParallel("key")]` and `[NotInParallel(new[] { "a", "b" })]` | `[NotInParallel("key")]` and `[NotInParallel("a", "b")]` |
| a `CancellationToken` parameter | a `CancellationToken` parameter |
| `TestContext.Current` | a `TestContext` parameter, or `TestContext.Current` of VerificationGlue.Tests |

Put `using VerificationGlue.Tests;` in each test file, or add it as a global using.

## Tests

<!-- snippet: migrate-from-tunit-test-before -->
<a id='snippet-migrate-from-tunit-test-before'></a>
```cs
[Test]
public async Task Total_multiplies_quantity_and_price()
{
    await Assert.That(Pricing.Total(2, 10)).IsEqualTo(20);
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L8-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-test-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-test-after -->
<a id='snippet-migrate-from-tunit-test-after'></a>
```cs
[VerifyTest]
public void Total_multiplies_quantity_and_price()
{
    Pricing.Total(2, 10).Should().Be(20);
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L9-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-test-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

TUnit and VerificationGlue.Tests both create the class for each test and find each test without a class attribute.

The checks in the samples also move from `await Assert.That(...)` to fluent checks with `Should()`. A fluent check returns nothing to await, so a test that only checks becomes a `void` method. That step is optional. [Keep TUnit.Assertions](#keep-tunitassertions) shows how to leave the checks as they are.

## Rows with Arguments

<!-- snippet: migrate-from-tunit-arguments-before -->
<a id='snippet-migrate-from-tunit-arguments-before'></a>
```cs
[Test]
[Arguments(2, 10, 20)]
[Arguments(3, 5, 15, DisplayName = "Three at five")]
public async Task Totals(int qty, int price, int expected)
{
    await Assert.That(Pricing.Total(qty, price)).IsEqualTo(expected);
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L16-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-arguments-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-arguments-after -->
<a id='snippet-migrate-from-tunit-arguments-after'></a>
```cs
[VerifyTest]
[Row(2, 10, 20)]
[Row(3, 5, 15, DisplayName = "Three at five")]
public void Totals(int qty, int price, int expected)
{
    Pricing.Total(qty, price).Should().Be(expected);
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L17-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-arguments-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each row is its own test, with its own ID and result. `DisplayName` keeps its meaning, so both runners show the second row as `Three at five`. A row without a `DisplayName` gets a different name in each runner. TUnit shows `Totals(2, 10, 20)`, and VerificationGlue.Tests shows `Totals(qty: 2, price: 10, expected: 20)`. `Skip` on an `[Arguments]` stays `Skip` on the `[Row]`. [Data rows](data-rows.md) describes the IDs and the value types a row takes.

TUnit collects the last values into a `params` array parameter, such as `[Arguments("a", "b")]` for a `params string[] options` parameter. `[Row]` passes one value to each parameter, so write the array as one value. `[Row(new object[] { new string[] { "a", "b" } })]` passes `["a", "b"]` to `options`, and `[Row(new object[] { new string[0] })]` passes an empty array. The `new object[] { ... }` holds the row's values, so the array is the one value. With a value before the array, write `[Row(1, new string[] { "a", "b" })]`.

## Data sources

`[MethodDataSource]` becomes `[RowSource]`. A member that returns tuples moves unchanged:

<!-- snippet: migrate-from-tunit-method-data-source-before -->
<a id='snippet-migrate-from-tunit-method-data-source-before'></a>
```cs
public static IEnumerable<(string Code, int Expected)> Codes()
{
    yield return ("SAVE10", 90);
    yield return ("HALF", 50);
}

[Test]
[MethodDataSource(nameof(Codes))]
public async Task Discounts(string code, int expected)
{
    await Assert.That(Pricing.Discounted(100, code)).IsEqualTo(expected);
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L26-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-method-data-source-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-method-data-source-after -->
<a id='snippet-migrate-from-tunit-method-data-source-after'></a>
```cs
public static IEnumerable<(string Code, int Expected)> Codes()
{
    yield return ("SAVE10", 90);
    yield return ("HALF", 50);
}

[VerifyTest]
[RowSource(nameof(Codes))]
public void Discounts(string code, int expected)
{
    Pricing.Discounted(100, code).Should().Be(expected);
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L27-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-method-data-source-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[RowSource]` takes a static method, property or field. It returns `IEnumerable<T>` where `T` is a tuple of the row's values, or a single value when the method takes one. VerificationGlue.Tests writes a typed call to it, so a missing member or rows of the wrong shape fail the build with [VGT0005](../diagnostics/VGT0005.md). [Rows from a member](data-rows.md#rows-from-a-member) gives the rules, including `MemberType` for a member of another type. `[MethodDataSource(typeof(T), nameof(member))]` becomes `[RowSource(nameof(member), MemberType = typeof(T))]`, and TUnit's `Arguments = [values]` become the arguments after the member name.

TUnit recommends a member that returns `IEnumerable<Func<T>>`, so that each test gets an object of its own. `[RowSource]` takes the rows themselves, and a member of functions fails the build with VGT0005. Return the values instead:

```cs
// TUnit
public static IEnumerable<Func<string>> Diagrams() => [() => Flowchart, () => State];

// VerificationGlue.Tests
public static IEnumerable<string> Diagrams() => [Flowchart, State];
```

The runner reads the member when it lists the tests, and each row is its own test. A row of strings, primitives, decimals or enums needs nothing more. When a row holds another object, such as a record or a `Guid`, set `DeterministicReplay = true` on `[RowSource]` if the member returns the same rows in the same order in every process. Otherwise replace `[RowSource]` with an attribute that implements [`ITestDataSource`](data-rows.md#rows-from-a-data-source-attribute) and sets `TestRow.Key` on each row, because a `[RowSource]` member cannot set a key. The build warns about a source that needs one of these with [VGT0026](../diagnostics/VGT0026.md). [Test IDs of runtime rows](data-rows.md#test-ids-of-runtime-rows) gives the rules.

`[MatrixDataSource]` with `[Matrix]` on the parameters becomes `[Values]` on the same parameters:

<!-- snippet: migrate-from-tunit-matrix-before -->
<a id='snippet-migrate-from-tunit-matrix-before'></a>
```cs
[Test]
[MatrixDataSource]
public async Task Unknown_codes_keep_the_total([Matrix(100, 250)] int total, [Matrix("NONE", "save10")] string code)
{
    await Assert.That(Pricing.Discounted(total, code)).IsEqualTo(total);
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L41-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-matrix-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-matrix-after -->
<a id='snippet-migrate-from-tunit-matrix-after'></a>
```cs
[VerifyTest]
public void Unknown_codes_keep_the_total([Values(100, 250)] int total, [Values("NONE", "save10")] string code)
{
    Pricing.Discounted(total, code).Should().Be(total);
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L42-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-matrix-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Both runners make one test for each combination of the values, four here. The parameters with `[Values]` must be the method's first parameters. Without values, `[Values]` gives a `bool` parameter `false` and `true` and an enum parameter each of its values.

`[ClassDataSource<T>]` with `Shared = SharedType.PerClass` creates one `T` for the class and passes it to the constructor. That `T` becomes a fixture. `StartAsync` holds the code of `InitializeAsync`, and `[Fixture<T>]` on the class starts the fixture once for the class. The constructor keeps its parameter:

<!-- snippet: migrate-from-tunit-class-data-source-before -->
<a id='snippet-migrate-from-tunit-class-data-source-before'></a>
```cs
public sealed class LoadedPrices : TUnit.Core.Interfaces.IAsyncInitializer, IAsyncDisposable
{
    public PriceList Prices { get; private set; } = null!;

    public async Task InitializeAsync() => Prices = await PriceList.LoadAsync();

    public ValueTask DisposeAsync() => Prices.DisposeAsync();
}

[ClassDataSource<LoadedPrices>(Shared = SharedType.PerClass)]
public class SharedPriceListTests(LoadedPrices loaded)
{
    [Test]
    public async Task Pen_costs_two()
    {
        await Assert.That(loaded.Prices["pen"]).IsEqualTo(2);
    }

    [Test]
    public async Task Ink_costs_five()
    {
        await Assert.That(loaded.Prices["ink"]).IsEqualTo(5);
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L61-L86' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-class-data-source-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-class-data-source-after -->
<a id='snippet-migrate-from-tunit-class-data-source-after'></a>
```cs
public sealed class LoadedPrices : ITestFixture<LoadedPrices>
{
    private LoadedPrices(PriceList prices) => Prices = prices;

    public PriceList Prices { get; }

    public static async ValueTask<LoadedPrices> StartAsync(TestFixtureContext context) => new(await PriceList.LoadAsync());

    public ValueTask DisposeAsync() => Prices.DisposeAsync();
}

[Fixture<LoadedPrices>]
public partial class SharedPriceListTests(LoadedPrices loaded)
{
    [VerifyTest]
    public void Pen_costs_two()
    {
        loaded.Prices["pen"].Should().Be(2);
    }

    [VerifyTest]
    public void Ink_costs_five()
    {
        loaded.Prices["ink"].Should().Be(5);
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L61-L88' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-class-data-source-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test method can take the fixture as a parameter too. For `SharedType.PerTestSession`, put `[assembly: Fixture<T>]` on the assembly instead, as [Class and assembly hooks](#class-and-assembly-hooks) shows. [Share a fixture across tests](share-a-fixture-across-tests.md#choose-the-scope) lists the scopes a fixture can have.

## Test hooks

TUnit creates the class for each test, and so does VerificationGlue.Tests. So the code of a `[Before(Test)]` method moves to the constructor:

<!-- snippet: migrate-from-tunit-before-test-before -->
<a id='snippet-migrate-from-tunit-before-test-before'></a>
```cs
public class ReceiptTests
{
    private Receipts _receipts = null!;

    [Before(Test)]
    public void CreateReceipts() => _receipts = new Receipts();

    [Test]
    public async Task Prints_the_total(CancellationToken cancellationToken)
    {
        await Assert.That(await _receipts.PrintAsync(20, cancellationToken)).IsEqualTo("Total: 20");
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L88-L102' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-before-test-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-before-test-after -->
<a id='snippet-migrate-from-tunit-before-test-after'></a>
```cs
public partial class ReceiptTests
{
    private readonly Receipts _receipts;

    public ReceiptTests() => _receipts = new Receipts();

    [VerifyTest]
    public async Task Prints_the_total(CancellationToken cancellationToken)
    {
        (await _receipts.PrintAsync(20, cancellationToken)).Should().Be("Total: 20");
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L90-L103' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-before-test-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A `[Before(Test)]` method that awaits moves to `IAsyncInitializer.InitializeAsync`, and an `[After(Test)]` method moves to `IAsyncDisposable.DisposeAsync`:

<!-- snippet: migrate-from-tunit-async-hooks-before -->
<a id='snippet-migrate-from-tunit-async-hooks-before'></a>
```cs
public class PriceListTests
{
    private PriceList _prices = null!;

    [Before(Test)]
    public async Task LoadPrices() => _prices = await PriceList.LoadAsync();

    [After(Test)]
    public async Task ReleasePrices() => await _prices.DisposeAsync();

    [Test]
    public async Task Pen_costs_two()
    {
        await Assert.That(_prices["pen"]).IsEqualTo(2);
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L104-L121' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-async-hooks-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-async-hooks-after -->
<a id='snippet-migrate-from-tunit-async-hooks-after'></a>
```cs
public sealed partial class PriceListTests : IAsyncInitializer, IAsyncDisposable
{
    private PriceList _prices = null!;

    public async ValueTask InitializeAsync() => _prices = await PriceList.LoadAsync();

    public ValueTask DisposeAsync() => _prices.DisposeAsync();

    [VerifyTest]
    public void Pen_costs_two()
    {
        _prices["pen"].Should().Be(2);
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L105-L120' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-async-hooks-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The runner awaits `InitializeAsync` after it creates the class and before each test. After the test it disposes the instance it created, with `Dispose` when the class implements `IDisposable` and with `DisposeAsync` when it implements `IAsyncDisposable`. When `InitializeAsync` throws, the test fails with that exception and the runner still disposes the instance. A test class that implements TUnit's `IAsyncInitializer` implements the one of VerificationGlue.Tests instead, and its `InitializeAsync` returns `ValueTask` in place of `Task`. [Test lifecycle](test-lifecycle.md#async-setup) shows where the setup runs among the other steps.

## Class and assembly hooks

A `[Before(Class)]` method runs once before the first test of its class, and `[After(Class)]` runs after the last one. The two methods share state through a static field:

<!-- snippet: migrate-from-tunit-class-hooks-before -->
<a id='snippet-migrate-from-tunit-class-hooks-before'></a>
```cs
public class ClassPriceListTests
{
    private static PriceList s_prices = null!;

    [Before(Class)]
    public static async Task LoadPrices() => s_prices = await PriceList.LoadAsync();

    [After(Class)]
    public static async Task ReleasePrices() => await s_prices.DisposeAsync();

    [Test]
    public async Task Pen_costs_two()
    {
        await Assert.That(s_prices["pen"]).IsEqualTo(2);
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L123-L140' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-class-hooks-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

That state becomes a fixture, the `LoadedPrices` of [Data sources](#data-sources). `[Fixture<T>]` on the class starts it once for the class, and the test takes it as a parameter:

<!-- snippet: migrate-from-tunit-class-hooks-after -->
<a id='snippet-migrate-from-tunit-class-hooks-after'></a>
```cs
[Fixture<LoadedPrices>]
public partial class ClassPriceListTests
{
    [VerifyTest]
    public void Pen_costs_two(LoadedPrices loaded)
    {
        loaded.Prices["pen"].Should().Be(2);
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L122-L132' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-class-hooks-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[Before(Assembly)]` and `[After(Assembly)]` become a fixture that the assembly names. The fixture starts when the first selected test starts and is disposed after the last test of the run:

<!-- snippet: migrate-from-tunit-assembly-hooks-before -->
<a id='snippet-migrate-from-tunit-assembly-hooks-before'></a>
```cs
public static class TaxSetup
{
    [Before(Assembly)]
    public static void SetTheTaxRate() => TaxRate.Percent = 20;

    [After(Assembly)]
    public static void ResetTheTaxRate() => TaxRate.Percent = 0;
}

public class TaxTests
{
    [Test]
    public async Task Adds_the_tax_rate()
    {
        await Assert.That(TaxRate.WithTax(100)).IsEqualTo(120);
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L142-L160' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-assembly-hooks-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-assembly-hooks-after -->
<a id='snippet-migrate-from-tunit-assembly-hooks-after'></a>
```cs
[assembly: Fixture<MigrateFromTUnit.TwentyPercentTax>]

namespace MigrateFromTUnit;

public sealed class TwentyPercentTax : ITestFixture<TwentyPercentTax>
{
    public static ValueTask<TwentyPercentTax> StartAsync(TestFixtureContext context)
    {
        TaxRate.Percent = 20;
        return new(new TwentyPercentTax());
    }

    public ValueTask DisposeAsync()
    {
        TaxRate.Percent = 0;
        return default;
    }
}

public partial class TaxTests
{
    [VerifyTest]
    public void Adds_the_tax_rate()
    {
        TaxRate.WithTax(100).Should().Be(120);
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/After/TaxTests.cs#L5-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-assembly-hooks-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An assembly attribute comes before the namespace declaration, so it names the fixture with its namespace. `TaxTests` takes nothing from the fixture, and still runs after `StartAsync` has set the tax rate. No static field holds a fixture. `[Before(TestSession)]` and `[After(TestSession)]` move to an assembly fixture in the same way. [Share a fixture across tests](share-a-fixture-across-tests.md) describes the scopes, the order in which fixtures start and how a container reads one.

VerificationGlue.Tests does not call a `[BeforeEvery]` or `[AfterEvery]` method. A fixture with `[assembly: Fixture<T>(Scope = TestScopeKind.Test)]` starts once for each test and is disposed after it, so it can hold the code of `[BeforeEvery(Test)]` and `[AfterEvery(Test)]`.

## Skipped tests

`[Skip(reason)]` keeps its name:

<!-- snippet: migrate-from-tunit-skip-before -->
<a id='snippet-migrate-from-tunit-skip-before'></a>
```cs
[Test]
[Skip("Gift cards are not supported yet.")]
public void Pays_with_a_gift_card()
{
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L164-L170' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-skip-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-skip-after -->
<a id='snippet-migrate-from-tunit-skip-after'></a>
```cs
[VerifyTest]
[Skip("Gift cards are not supported yet.")]
public void Pays_with_a_gift_card()
{
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L136-L142' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-skip-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[ExcludeOn]` and `[RunOn]` become `[SkipWhen<T>]` and `[RunWhen<T>]` with a shipped condition such as `OnWindows`. `[ExcludeOn(OS.Windows)]` skips on Windows, so it becomes `[SkipWhen<OnWindows>]`. `[RunOn(OS.Linux)]` runs only on Linux, so it becomes `[RunWhen<OnLinux>]`:

<!-- snippet: migrate-from-tunit-exclude-on-before -->
<a id='snippet-migrate-from-tunit-exclude-on-before'></a>
```cs
[Test]
[ExcludeOn(OS.Windows)]
public async Task Writes_unix_line_endings()
{
    await Assert.That(Environment.NewLine).IsEqualTo("\n");
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L172-L179' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-exclude-on-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-exclude-on-after -->
<a id='snippet-migrate-from-tunit-exclude-on-after'></a>
```cs
[VerifyTest]
[SkipWhen<OnWindows>]
public void Writes_unix_line_endings()
{
    Environment.NewLine.Should().Be("\n");
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L144-L151' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-exclude-on-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[SkipWhen<T>]` and `[RunWhen<T>]` take a reason as well. Without one, the result shows the condition's description, or a sentence such as `Runs only when OnLinux is true.`

TUnit's `Skip.Test`, `Skip.When` and `Skip.Unless` have the same names and parameters in VerificationGlue.Tests, so the call stays as it is:

<!-- snippet: migrate-from-tunit-skip-unless-before -->
<a id='snippet-migrate-from-tunit-skip-unless-before'></a>
```cs
[Test]
public async Task Refunds_through_the_sandbox()
{
    var url = Sandbox.Url;
    Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");

    await Assert.That(url).StartsWith("https://");
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L181-L190' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-skip-unless-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-skip-unless-after -->
<a id='snippet-migrate-from-tunit-skip-unless-after'></a>
```cs
[VerifyTest]
public void Refunds_through_the_sandbox()
{
    var url = Sandbox.Url;
    Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");

    url.Should().StartWith("https://");
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L153-L162' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-skip-unless-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Skip.Unless` of VerificationGlue.Tests tells the compiler that the condition holds after the call, so `url` is not null on the next line. [Skip a test](skip-a-test.md) shows every form.

## Properties and categories

<!-- snippet: migrate-from-tunit-category-before -->
<a id='snippet-migrate-from-tunit-category-before'></a>
```cs
[Test]
[Category("Fast")]
[Property("Owner", "payments")]
public async Task Unknown_code_keeps_the_total()
{
    await Assert.That(Pricing.Discounted(100, "NONE")).IsEqualTo(100);
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L50-L58' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-category-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-category-after -->
<a id='snippet-migrate-from-tunit-category-after'></a>
```cs
[VerifyTest]
[Category("Fast")]
[Trait("Owner", "payments")]
public void Unknown_code_keeps_the_total()
{
    Pricing.Discounted(100, "NONE").Should().Be(100);
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L50-L58' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-category-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[Category(name)]` keeps its name, and it is the trait `[Trait("Category", name)]`. `[Property(name, value)]` becomes a trait with the same name and value. TUnit selects the test with `--treenode-filter "/*/*/*/*[Category=Fast]"`. VerificationGlue.Tests selects it with `dotnet test --filter "Category=Fast"` or `--vg-filter "trait:Category=Fast"`. `Owner=payments` selects it in the same way. [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md#select-tests-with---filter) shows both filter syntaxes.

## Dependencies between tests

`[DependsOn]` runs a test after the test it names. TUnit skips the test when the test it names failed:

<!-- snippet: migrate-from-tunit-depends-on-before -->
<a id='snippet-migrate-from-tunit-depends-on-before'></a>
```cs
public class PrintedReceiptTests
{
    private static string? s_receipt;

    [Test]
    public async Task Prints_the_receipt()
    {
        s_receipt = await new Receipts().PrintAsync(20, CancellationToken.None);
        await Assert.That(s_receipt).StartsWith("Total");
    }

    [Test]
    [DependsOn(nameof(Prints_the_receipt))]
    public async Task Reads_the_printed_receipt()
    {
        await Assert.That(s_receipt).IsEqualTo("Total: 20");
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/Before/CheckoutTests.cs#L193-L212' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-depends-on-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

VerificationGlue.Tests orders schedule groups, not tests. Put each test in a class with its own `[ScheduleGroup]`, and put `[RunAfter]` on the class that waits:

<!-- snippet: migrate-from-tunit-depends-on-after -->
<a id='snippet-migrate-from-tunit-depends-on-after'></a>
```cs
[ScheduleGroup("print")]
public partial class PrintReceiptTests
{
    public static string? Receipt { get; private set; }

    [VerifyTest]
    public async Task Prints_the_receipt(CancellationToken cancellationToken)
    {
        Receipt = await new Receipts().PrintAsync(20, cancellationToken);
        Receipt.Should().StartWith("Total");
    }
}

[ScheduleGroup("read")]
[RunAfter("print")]
public partial class ReadReceiptTests
{
    [VerifyTest]
    public void Reads_the_printed_receipt()
    {
        PrintReceiptTests.Receipt.Should().Be("Total: 20");
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/After/CheckoutTests.cs#L165-L189' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-depends-on-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The `read` group starts after every test of the `print` group has finished. `[RunAfter]` skips nothing, so `Reads_the_printed_receipt` runs and fails its own check when `Prints_the_receipt` failed. A filter that selects only `Reads_the_printed_receipt` runs it without `Prints_the_receipt`, so it fails. TUnit runs the test it depends on in that case. When the second test needs what the first one made, a single test that does both steps, or a fixture that does the first step, does not depend on the order. [Scheduling groups and resources](scheduling-groups-and-resources.md#wait-for-another-group) describes `[RunAfter]`.

`[NotInParallel]` keeps its name. Without keys, it runs the test with no other test beside it. With keys, two tests that hold the same key never run at the same time. TUnit takes several keys as an array, such as `[NotInParallel(new[] { "a", "b" })]`, and VerificationGlue.Tests takes them as arguments, such as `[NotInParallel("a", "b")]`. TUnit uses the method's `[NotInParallel]` in place of the class's. VerificationGlue.Tests applies both, so a test can wait for more tests than it did on TUnit. TUnit's `Order` on `[NotInParallel]` has no equivalent. [Scheduling groups and resources](scheduling-groups-and-resources.md#run-a-test-with-nothing-beside-it) describes `[NotInParallel]`.

## Keep TUnit.Assertions

`TUnit.Assertions` holds `Assert.That` without the TUnit engine. It depends on no other TUnit package and not on Microsoft.Testing.Platform, so it stays referenced next to `VerificationGlue.Tests`. Reference it at the version of `TUnit` you used, to keep the checks unchanged. The After project keeps it, with the version in this repository's `Directory.Packages.props`:

<!-- snippet: migrate-from-tunit-keep-assertions -->
<a id='snippet-migrate-from-tunit-keep-assertions'></a>
```csproj
<ItemGroup>
  <PackageReference Include="TUnit.Assertions" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromTUnit/After/MigrateFromTUnit.After.csproj#L9-L13' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-keep-assertions' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-tunit-keep-assertions-file -->
<a id='snippet-migrate-from-tunit-keep-assertions-file'></a>
```cs
[AllowNoChecks]
public partial class KeptAssertionsTests
{
    [VerifyTest]
    public async Task Prints_the_total(CancellationToken cancellationToken)
    {
        await Assert.That(await new Receipts().PrintAsync(20, cancellationToken)).IsEqualTo("Total: 20");
    }
}
```
<sup><a href='/samples/MigrateFromTUnit/After/KeptAssertionsTests.cs#L8-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-tunit-keep-assertions-file' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A failed `Assert.That` throws `TUnit.Assertions.Exceptions.AssertionException`, and VerificationGlue.Tests reports the test as failed with its message. `Assert.Multiple()` reports each failed check of its scope in that message. The package adds global usings of `TUnit.Assertions` and `TUnit.Assertions.Extensions`, and no name in them clashes with `VerificationGlue.Tests` or `VerificationGlue.Fluent`.

VerificationGlue.Tests does not count a TUnit check. The build reports [VGT0021](../diagnostics/VGT0021.md) for a test whose only checks are `Assert.That` calls, and the runner marks it `Ran no check.` when it passes. `[AllowNoChecks]` turns off both, as the class above shows. It also goes on the assembly, as `[assembly: AllowNoChecks]`, while most tests keep `Assert.That`. Remove it when the checks have moved to `Should()`.

A shared helper that throws when its check fails, such as `AssertRoundTrips(value)`, is a check that VerificationGlue.Tests cannot see inside. Add `[CountsAsCheck]` to the helper rather than `[AllowNoChecks]` to its tests. [VGT0021](../diagnostics/VGT0021.md) then counts a call to it as a check, and the runner does not mark a test whose only check is that call. A CsCheck property whose predicate returns `bool`, such as `Gen.Int.Sample(x => x >= 0)`, counts with no attribute.

## Move with VerificationGlue.Migrate

The `VerificationGlue.Migrate` package has a code fix for [VGT0023](../diagnostics/VGT0023.md) that writes the attributes of each test. Run these commands in the directory of the test project:

```shell
dotnet remove package TUnit
dotnet add package VerificationGlue.Tests
dotnet add package TUnit.Core --version <your TUnit version>
dotnet add package TUnit.Assertions --version <your TUnit version>
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGT0023 --severity info
```

The first two commands swap the runner, as [Change the project](#change-the-project) shows. Remove the `OutputType` too. `TUnit.Core` holds the TUnit attributes without the TUnit engine. It does not depend on Microsoft.Testing.Platform, so the project builds next to `VerificationGlue.Tests` while you convert it. `TUnit.Assertions` keeps `Assert.That`, as [Keep TUnit.Assertions](#keep-tunitassertions) describes. Leave it out when the tests use no `Assert.That`.

`dotnet format analyzers` applies the fix to each test that VGT0023 reports. Fix all in the IDE does the same while the package is referenced. The fix writes these attributes:

| TUnit | VerificationGlue.Tests |
|---|---|
| `[Test]` | `[VerifyTest]` |
| `[Arguments(values)]` | `[Row(values)]` |
| `Skip` and `DisplayName` without `$` on `[Arguments]` | `Skip` and `DisplayName` on `[Row]` |
| `Categories = ["A", "B"]` on `[Arguments]` | `Categories = ["A", "B"]` on `[Row]` |
| `[Arguments("a", "b")]` for a last `params string[]` parameter | `[Row(new object[] { new string[] { "a", "b" } })]`, or `[Row(1, new string[] { "a", "b" })]` after another value |
| `[MethodDataSource(nameof(member))]`, when `[RowSource]` reads the member as TUnit does | `[RowSource(nameof(member))]` |
| `[MethodDataSource(typeof(T), nameof(member))]` and `[MethodDataSource<T>(nameof(member))]` | `[RowSource(nameof(member), MemberType = typeof(T))]` |
| `Arguments = [values]` on `[MethodDataSource]` | `[RowSource(nameof(member), values)]` |
| `[Skip(reason)]`, with a reason that has text | `[Skip(reason)]` |
| `[Category(name)]` on the method or the class | `[Category(name)]` |
| `[RunOn(OS.Linux)]`, `[RunOn(OS.Windows)]` and `[RunOn(OS.MacOs)]` on the method or the class | `[RunWhen<OnLinux>]`, `[RunWhen<OnWindows>]` and `[RunWhen<OnMacOS>]` |
| `[Property(name, value)]` | `[Trait(name, value)]` |
| `[Timeout(n)]`, with `n` a constant above 0 | `[TimeLimit(n)]` |
| `[NotInParallel]` and `[NotInParallel(keys)]` without `Order`, on the method or the class | `[NotInParallel]` with the same keys |

The fix adds `using VerificationGlue.Tests;` when the file does not have it from a using directive or a global using. TUnit has no class marker. The fix changes a class only to write its `[Category]`, `[RunOn]` and `[NotInParallel]`. It leaves each call of TUnit.Assertions, such as `await Assert.That(total).IsEqualTo(20)`, and its using directives as they are.

`TUnit.Core` adds `global using TUnit.Core;` to every file, and `TUnit.Core` has a `[Skip]`, a `[Category]` and a `[NotInParallel]` too. So the fix writes them as `[VerificationGlue.Tests.Skip(reason)]`, `[VerificationGlue.Tests.Category(name)]` and `[VerificationGlue.Tests.NotInParallel]` while the project references `TUnit.Core`. Write them as `[Skip(reason)]`, `[Category(name)]` and `[NotInParallel]` again after you remove the package. In a test that the fix leaves, it writes `Skip`, `TestContext` and each other name of a type that both `TUnit.Core` and `VerificationGlue.Tests` declare in full with `TUnit.Core`, such as `TUnit.Core.Skip.Unless(...)`. So the file builds, and TUnit still runs that test with its own types. A `using TUnit.Core.Enums;` for `OS` stays in the file, and you can remove it.

`TUnit.Core` brings TUnit's analyzer too. It reports TUnit0014 on each public method without `[Test]` in a class with TUnit tests, and each method that the fix writes as `[VerifyTest]` is such a method. `VerificationGlue.Migrate` suppresses TUnit0014 on a method with `[VerifyTest]` or another VerificationGlue.Tests test attribute, with [VGX0003](../diagnostics/VGX0003.md), so a project with warnings as errors builds while part of its tests are on TUnit. TUnit0014 still fails the build on any other public method. With an older `VerificationGlue.Migrate` package that does not have VGX0003, turn TUnit0014 off in the project file while you convert:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);TUnit0014</NoWarn>
</PropertyGroup>
```

Remove the line when you remove `TUnit.Core`.

The fix does not change a test that has an attribute it cannot rewrite. The test keeps its attributes and its VGT0023. These stop the fix for one test:

- `[ClassDataSource]`, `[MatrixDataSource]` and `[Matrix]`. [Data sources](#data-sources) shows how to write them.
- A `[MethodDataSource]` whose member returns `IEnumerable<Func<T>>`, or rows with a value that is not null, a primitive, a decimal, a string or an enum. Such a row needs `DeterministicReplay` or a key, which only you can choose. [Data sources](#data-sources) shows how to move it. A member that is private, is not static, returns a `string`, or gives rows that do not fill the parameters one for one stops the fix too, and so do `SkipIfEmpty` and `DeferEnumeration`. [VGT0023](../diagnostics/VGT0023.md#tunit-tests) gives the full list.
- `[Repeat]`, `[Retry]` and `[Explicit]`. VerificationGlue.Tests has attributes of the same names, but each counts or selects runs by rules of its own. [VGT0023](../diagnostics/VGT0023.md#tunit-tests) gives the differences.
- `[DependsOn]`, `[ParallelGroup]`, and `[NotInParallel]` with `Order`, an empty key or an empty array of keys. [Dependencies between tests](#dependencies-between-tests) shows how to write them.
- `[DisplayName]`, because `[VerifyTest]` has no display name, and a `DisplayName` with a `$` placeholder on `[Arguments]`.
- `[Skip]` with an empty reason, and `[Timeout]` of 0 or less or of a value that is not a constant `int`.
- `[Arguments]` with `SkipIfEmpty` or another property that `[Row]` does not have, the generic `[Arguments<T>]`, and `[Test]` with arguments.
- An `[Arguments]` whose values do not fill every parameter one for one, other than the values of a last `params` array parameter, or a value that C# does not convert implicitly to its parameter. A `null` or an array among the values of a `params` parameter stops the fix too.
- A generic test method.
- A body that uses a TUnit type, such as `TestContext.Current` or `Skip.Unless`.
- A `[RunOn]` of several systems, such as `[RunOn(OS.Linux | OS.MacOs)]`, or of `OS.Browser`. VerificationGlue.Tests has no condition for either. Write a condition of your own, as [Skip a test](skip-a-test.md) shows.
- Any other TUnit attribute on the method or a parameter, such as `[ExcludeOn]`, and an attribute class that derives from a TUnit attribute.

These stop the fix for every test of a class, because VerificationGlue.Tests would not run the class as TUnit does:

- A method with `[Before]`, `[After]`, `[BeforeEvery]` or `[AfterEvery]` in the class or a base class. Move that code as [Test hooks](#test-hooks) and [Class and assembly hooks](#class-and-assembly-hooks) show, and run the fix again.
- A TUnit attribute on the class other than a `[Category]`, `[RunOn]` or `[NotInParallel]` that the fix writes, such as `[ClassDataSource]`. A TUnit attribute on a base class, or on a property or field of either, stops it too.
- A TUnit interface on the class, such as `TUnit.Core.Interfaces.IAsyncInitializer`.

The fix does not look at other classes or at the assembly. On the Before project, it writes 7 of the 16 test methods:

- `TaxTests` gets `[VerifyTest]` while the `[Before(Assembly)]` method of `TaxSetup` stays. VerificationGlue.Tests does not call that method, so `Adds_the_tax_rate` fails until you move it to a fixture.
- `Prints_the_receipt` gets `[VerifyTest]`, and `Reads_the_printed_receipt` keeps `[Test]` and `[DependsOn]`. Write the second test by hand, as [Dependencies between tests](#dependencies-between-tests) shows.
- `Refunds_through_the_sandbox` keeps `[Test]`, because its body calls TUnit's `Skip.Unless`. The fix adds `using VerificationGlue.Tests;` to the file, and `Skip` names a type of both namespaces, so it writes the call as `TUnit.Core.Skip.Unless`. When you write the test by hand, write `Skip.Unless` without the namespace once you remove `TUnit.Core`.
- Each fixed test whose only check is `Assert.That` reports VGT0021, as [Keep TUnit.Assertions](#keep-tunitassertions) describes.

In a test it writes, the fix changes only attributes and leaves the body as it is.

Write the tests that still report VGT0023 by hand. When the build reports no VGT0023, remove both packages:

```shell
dotnet remove package TUnit.Core
dotnet remove package VerificationGlue.Migrate
```

Keep `TUnit.Assertions` while the tests call `Assert.That`. When no test uses it, remove it with `dotnet remove package TUnit.Assertions`.

## Next

- [Getting started with VerificationGlue.Tests](getting-started-tests.md)
- [Data rows](data-rows.md)
- [Share a fixture across tests](share-a-fixture-across-tests.md)
- [Scheduling groups and resources](scheduling-groups-and-resources.md)
