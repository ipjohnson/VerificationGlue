# Migrate from MSTest

At the end of this page you can move an MSTest project that runs on Microsoft.Testing.Platform to `VerificationGlue.Tests`. Each test keeps its name, its data and its checks, and runs with `dotnet test` as before.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromMSTest/Before`](../../samples/MigrateFromMSTest/Before), which uses MSTest 4 with the MSTest runner, and [`samples/MigrateFromMSTest/After`](../../samples/MigrateFromMSTest/After), which uses `VerificationGlue.Tests`. [Move with VerificationGlue.Migrate](#move-with-verificationgluemigrate) shows a code fix that writes the test attributes for you.

## Change the project

Remove the `MSTest` reference, the `OutputType` and `EnableMSTestRunner`:

<!-- snippet: migrate-from-mstest-project-before -->
<a id='snippet-migrate-from-mstest-project-before'></a>
```csproj
<PropertyGroup>
  <OutputType>Exe</OutputType>
  <EnableMSTestRunner>true</EnableMSTestRunner>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="MSTest" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromMSTest/Before/MigrateFromMSTest.Before.csproj#L3-L11' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-project-before' title='Start of snippet'>anchor</a></sup>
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

The package makes the project a test application, so the project needs no `OutputType`. `dotnet test` does not run a project that references both the `MSTest` package and `VerificationGlue.Tests`. A project can keep `MSTest.TestFramework` for its attributes and its `Assert` and build, but VerificationGlue.Tests does not run a `[TestMethod]` method. The build warns about each such method that has no `[VerifyTest]` with [VGT0023](../diagnostics/VGT0023.md).

`dotnet test` needs this line in the `global.json` next to the solution, as it does for the MSTest runner:

```json
{
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

## What changes

| MSTest | VerificationGlue.Tests |
|---|---|
| `[TestClass]` | no attribute on the class |
| `[TestMethod]`, `[DataTestMethod]` | `[VerifyTest]` |
| `[TestMethod]` with `[DataRow]` | `[VerifyTest]` with `[Row]` |
| `[DataRow(..., DisplayName = name, IgnoreMessage = reason)]` | `[Row(..., DisplayName = name, Skip = reason)]` |
| `[DynamicData]` returning `object[]` rows | `[RowSource]` returning tuples |
| `[TestInitialize]` | the constructor, or `IAsyncInitializer.InitializeAsync` for async setup |
| `[TestCleanup]` | `Dispose`, or `IAsyncDisposable.DisposeAsync` for async cleanup |
| `[ClassInitialize]` and `[ClassCleanup]` | `StartAsync` and `DisposeAsync` of a fixture, with `[Fixture<T>]` on the class |
| `[AssemblyInitialize]` and `[AssemblyCleanup]` | `StartAsync` and `DisposeAsync` of a fixture, with `[assembly: Fixture<T>]` |
| `[Ignore(reason)]` | `[Skip(reason)]` |
| `[OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]` | `[SkipWhen<OnWindows>(reason)]` |
| `[OSCondition(OperatingSystems.Windows)]` | `[RunWhen<OnWindows>(reason)]` |
| `Assert.Inconclusive(reason)` | `Skip.Test(reason)` |
| `[TestCategory(name)]` | `[Trait("TestCategory", name)]` |
| `[TestProperty(name, value)]` | `[Trait(name, value)]` |
| `[Owner(name)]` | `[Trait("Owner", name)]` |
| `[Priority(n)]` | `[Trait("Priority", "n")]` |
| `[Timeout(n)]` | [`[TimeLimit(n)]`](test-lifecycle.md#time-limits) |
| `[Retry(n)]` | [`[Retry(n)]`](test-lifecycle.md#retry-or-repeat-a-test-in-process), which retries each row on its own |
| a `TestContext` property | a `TestContext` parameter of the test method or the constructor |
| `TestContext.CancellationToken` | `TestContext.CancellationToken`, or a `CancellationToken` parameter |
| `TestContext.WriteLine` | `TestContext.Output.WriteLine`, or an `ITestOutput` parameter |
| `TestContext.TestName` | `TestContext.DisplayName`, or `TestContext.Method` |
| `TestContext.AddResultFile(path)` | `TestContext.AddFile(path)` |
| tests run one at a time, or `[assembly: DoNotParallelize]` | `[assembly: ScheduleGroup("default", MaxParallel = 1)]` |
| `[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]` | `[assembly: RunClassTestsOneAtATime]` |
| `[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]` | the default schedule |

Put `using VerificationGlue.Tests;` in each test file, or add it as a global using.

## Tests

<!-- snippet: migrate-from-mstest-test-before -->
<a id='snippet-migrate-from-mstest-test-before'></a>
```cs
[TestMethod]
public void Total_multiplies_quantity_and_price()
{
    Assert.AreEqual(20, Pricing.Total(2, 10));
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L13-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-test-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-test-after -->
<a id='snippet-migrate-from-mstest-test-after'></a>
```cs
[VerifyTest]
public void Total_multiplies_quantity_and_price()
{
    Pricing.Total(2, 10).Should().Be(20);
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L13-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-test-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The class loses `[TestClass]`. The runner finds each `[VerifyTest]` method without a class attribute.

The checks in the samples also move from `Assert` to fluent checks with `Should()`. That step is optional. [Keep MSTest's Assert](#keep-mstests-assert) shows how to leave the checks as they are.

## Rows with DataRow

<!-- snippet: migrate-from-mstest-data-row-before -->
<a id='snippet-migrate-from-mstest-data-row-before'></a>
```cs
[TestMethod]
[DataRow(2, 10, 20)]
[DataRow(3, 5, 15, DisplayName = "Three at five")]
public void Totals(int qty, int price, int expected)
{
    Assert.AreEqual(expected, Pricing.Total(qty, price));
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L21-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-data-row-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-data-row-after -->
<a id='snippet-migrate-from-mstest-data-row-after'></a>
```cs
[VerifyTest]
[Row(2, 10, 20)]
[Row(3, 5, 15, DisplayName = "Three at five")]
public void Totals(int qty, int price, int expected)
{
    Pricing.Total(qty, price).Should().Be(expected);
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L21-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-data-row-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each row is its own test, with its own ID and result. `DisplayName` keeps its meaning, so both runners show the second row as `Three at five`. A row without a `DisplayName` gets a different name in each runner. MSTest shows `Totals (2,10,20)`, and VerificationGlue.Tests shows `Totals(qty: 2, price: 10, expected: 20)`. `IgnoreMessage` on a `[DataRow]` becomes `Skip` on the `[Row]`. [Data rows](data-rows.md) describes the IDs and the value types a row takes.

A `[DataRow]` whose one value is an array, such as `[DataRow(new[] { "a", "b" })]`, passes the array as one value in MSTest. `[Row]` spreads such an array over the parameters, so write it as a `[RowSource]`.

## Rows from DynamicData

<!-- snippet: migrate-from-mstest-dynamic-data-before -->
<a id='snippet-migrate-from-mstest-dynamic-data-before'></a>
```cs
public static IEnumerable<object[]> Codes =>
[
    ["SAVE10", 90],
    ["HALF", 50],
];

[TestMethod]
[DynamicData(nameof(Codes))]
public void Discounts(string code, int expected)
{
    Assert.AreEqual(expected, Pricing.Discounted(100, code));
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L31-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-dynamic-data-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-dynamic-data-after -->
<a id='snippet-migrate-from-mstest-dynamic-data-after'></a>
```cs
public static IEnumerable<(string Code, int Expected)> Codes =>
[
    ("SAVE10", 90),
    ("HALF", 50),
];

[VerifyTest]
[RowSource(nameof(Codes))]
public void Discounts(string code, int expected)
{
    Pricing.Discounted(100, code).Should().Be(expected);
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L31-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-dynamic-data-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[RowSource]` takes a static method, property or field. It returns `IEnumerable<T>` where `T` is a tuple of the row's values, or a single value when the method takes one. MSTest finds the member when the test runs. VerificationGlue.Tests writes a typed call to it, so a missing member or rows of the wrong shape fail the build with [VGT0005](../diagnostics/VGT0005.md). [Rows from a member](data-rows.md#rows-from-a-member) gives the rules, including `MemberType` for a member of another type.

The runner reads the member when it lists the tests, and each row is its own test. A row whose values are all `null`, primitives, decimals, strings or enums takes its test ID from its values, and needs nothing more. A row with any other value, such as a class, a record, a `Guid`, a `DateTime`, a `Type` or an array, needs `DeterministicReplay` or a key. Without one, the build warns with [VGT0026](../diagnostics/VGT0026.md) and the test fails discovery.

When the member returns the same rows in the same order in every process, set `DeterministicReplay = true`:

<!-- snippet: tests-row-source-replay -->
<a id='snippet-tests-row-source-replay'></a>
```cs
public sealed record Receipt(string Code, int Total);

public partial class ReceiptTests
{
    public static IEnumerable<(Receipt Receipt, bool Free)> Receipts() =>
    [
        (new Receipt("HALF", 50), false),
        (new Receipt("GIFT", 0), true),
    ];

    [VerifyTest]
    [RowSource(nameof(Receipts), DeterministicReplay = true)]
    public void Is_free_at_zero(Receipt receipt, bool free) => (receipt.Total == 0).Should().Be(free);
}
```
<sup><a href='/samples/TestsDataRows/ReceiptTests.cs#L6-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-row-source-replay' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

When the rows or their order can change between processes, give each row a key. A `[RowSource]` member cannot set one. Write an attribute that implements [`ITestDataSource`](data-rows.md#rows-from-a-data-source-attribute) and returns each row as a `TestRow` with a `Key`, and put it on the test in place of `[RowSource]`. [Test IDs of runtime rows](data-rows.md#test-ids-of-runtime-rows) gives the rules.

## Initialize and cleanup

MSTest creates the class for each test, and so does VerificationGlue.Tests. So the code of a `[TestInitialize]` method moves to the constructor:

<!-- snippet: migrate-from-mstest-initialize-before -->
<a id='snippet-migrate-from-mstest-initialize-before'></a>
```cs
[TestClass]
public class ReceiptTests
{
    private Receipts _receipts = null!;

    [TestInitialize]
    public void CreateReceipts() => _receipts = new Receipts();

    [TestMethod]
    public async Task Prints_the_total()
    {
        Assert.AreEqual("Total: 20", await _receipts.PrintAsync(20, CancellationToken.None));
    }
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L56-L71' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-initialize-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-initialize-after -->
<a id='snippet-migrate-from-mstest-initialize-after'></a>
```cs
public partial class ReceiptTests
{
    private readonly Receipts _receipts;

    public ReceiptTests() => _receipts = new Receipts();

    [VerifyTest]
    public async Task Prints_the_total()
    {
        (await _receipts.PrintAsync(20, CancellationToken.None)).Should().Be("Total: 20");
    }
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L56-L69' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-initialize-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A `[TestInitialize]` method that awaits moves to `IAsyncInitializer.InitializeAsync`, and an async `[TestCleanup]` method moves to `IAsyncDisposable.DisposeAsync`:

<!-- snippet: migrate-from-mstest-async-initialize-before -->
<a id='snippet-migrate-from-mstest-async-initialize-before'></a>
```cs
[TestClass]
public class PriceListTests
{
    private PriceList _prices = null!;

    [TestInitialize]
    public async Task LoadPrices() => _prices = await PriceList.LoadAsync();

    [TestCleanup]
    public async Task ReleasePrices() => await _prices.DisposeAsync();

    [TestMethod]
    public void Pen_costs_two()
    {
        Assert.AreEqual(2, _prices["pen"]);
    }
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L73-L91' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-async-initialize-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-async-initialize-after -->
<a id='snippet-migrate-from-mstest-async-initialize-after'></a>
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
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L71-L86' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-async-initialize-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The runner awaits `InitializeAsync` after it creates the class and before each test. After the test it disposes the instance it created, with `Dispose` when the class implements `IDisposable` and with `DisposeAsync` when it implements `IAsyncDisposable`. When `InitializeAsync` throws, the test fails with that exception and the runner still disposes the instance. [Test lifecycle](test-lifecycle.md#async-setup) shows where the setup runs among the other steps.

## Class and assembly setup

A `[ClassInitialize]` method runs once before the first test of its class, and `[ClassCleanup]` runs after the last one. The two methods share state through a static field:

<!-- snippet: migrate-from-mstest-class-initialize-before -->
<a id='snippet-migrate-from-mstest-class-initialize-before'></a>
```cs
[TestClass]
public class SharedPriceListTests
{
    private static PriceList s_prices = null!;

    [ClassInitialize]
    public static async Task LoadPrices(TestContext context) => s_prices = await PriceList.LoadAsync();

    [ClassCleanup]
    public static async Task ReleasePrices() => await s_prices.DisposeAsync();

    [TestMethod]
    public void Pen_costs_two()
    {
        Assert.AreEqual(2, s_prices["pen"]);
    }

    [TestMethod]
    public void Ink_costs_five()
    {
        Assert.AreEqual(5, s_prices["ink"]);
    }
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L93-L117' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-class-initialize-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

That state becomes a fixture. `StartAsync` holds the code of `[ClassInitialize]`, and `DisposeAsync` holds the code of `[ClassCleanup]`. `[Fixture<T>]` on the class starts the fixture once for the class, and each test that needs it takes it as a parameter:

<!-- snippet: migrate-from-mstest-class-initialize-after -->
<a id='snippet-migrate-from-mstest-class-initialize-after'></a>
```cs
public sealed class LoadedPrices : ITestFixture<LoadedPrices>
{
    private LoadedPrices(PriceList prices) => Prices = prices;

    public PriceList Prices { get; }

    public static async ValueTask<LoadedPrices> StartAsync(TestFixtureContext context) => new(await PriceList.LoadAsync());

    public ValueTask DisposeAsync() => Prices.DisposeAsync();
}

[Fixture<LoadedPrices>]
public partial class SharedPriceListTests
{
    [VerifyTest]
    public void Pen_costs_two(LoadedPrices loaded)
    {
        loaded.Prices["pen"].Should().Be(2);
    }

    [VerifyTest]
    public void Ink_costs_five(LoadedPrices loaded)
    {
        loaded.Prices["ink"].Should().Be(5);
    }
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L88-L115' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-class-initialize-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[AssemblyInitialize]` and `[AssemblyCleanup]` become a fixture that the assembly names. The fixture starts when the first selected test starts and is disposed after the last test of the run:

<!-- snippet: migrate-from-mstest-assembly-initialize-before -->
<a id='snippet-migrate-from-mstest-assembly-initialize-before'></a>
```cs
[TestClass]
public class TaxSetup
{
    [AssemblyInitialize]
    public static void SetTheTaxRate(TestContext context) => TaxRate.Percent = 20;

    [AssemblyCleanup]
    public static void ResetTheTaxRate() => TaxRate.Percent = 0;
}

[TestClass]
public class TaxTests
{
    [TestMethod]
    public void Adds_the_tax_rate()
    {
        Assert.AreEqual(120, TaxRate.WithTax(100));
    }
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L119-L139' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-assembly-initialize-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-assembly-initialize-after -->
<a id='snippet-migrate-from-mstest-assembly-initialize-after'></a>
```cs
[assembly: Fixture<MigrateFromMSTest.TwentyPercentTax>]

namespace MigrateFromMSTest;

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
<sup><a href='/samples/MigrateFromMSTest/After/TaxTests.cs#L5-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-assembly-initialize-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An assembly attribute comes before the namespace declaration, so it names the fixture with its namespace. `TaxTests` takes nothing from the fixture, and still runs after `StartAsync` has set the tax rate. No static field holds a fixture. [Share a fixture across tests](share-a-fixture-across-tests.md) describes the scopes, the order in which fixtures start and how a container reads one.

## Skipped tests

`[Ignore(reason)]` becomes `[Skip(reason)]`:

<!-- snippet: migrate-from-mstest-ignore-before -->
<a id='snippet-migrate-from-mstest-ignore-before'></a>
```cs
[TestMethod]
[Ignore("Gift cards are not supported yet.")]
public void Pays_with_a_gift_card()
{
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L144-L150' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-ignore-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-ignore-after -->
<a id='snippet-migrate-from-mstest-ignore-after'></a>
```cs
[VerifyTest]
[Skip("Gift cards are not supported yet.")]
public void Pays_with_a_gift_card()
{
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L119-L125' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-ignore-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[OSCondition]` becomes `[SkipWhen<T>]` or `[RunWhen<T>]` with a shipped condition such as `OnWindows`. `ConditionMode.Exclude` skips on the named systems, so it becomes `[SkipWhen<OnWindows>]`. The default mode runs only on the named systems, so `[OSCondition(OperatingSystems.Windows)]` becomes `[RunWhen<OnWindows>]`. `IgnoreMessage` becomes the reason of either:

<!-- snippet: migrate-from-mstest-os-condition-before -->
<a id='snippet-migrate-from-mstest-os-condition-before'></a>
```cs
[TestMethod]
[OSCondition(ConditionMode.Exclude, OperatingSystems.Windows, IgnoreMessage = "Windows writes CRLF line endings.")]
public void Writes_unix_line_endings()
{
    Assert.AreEqual("\n", Environment.NewLine);
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L152-L159' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-os-condition-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-os-condition-after -->
<a id='snippet-migrate-from-mstest-os-condition-after'></a>
```cs
[VerifyTest]
[SkipWhen<OnWindows>("Windows writes CRLF line endings.")]
public void Writes_unix_line_endings()
{
    Environment.NewLine.Should().Be("\n");
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L127-L134' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-os-condition-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test that calls `Assert.Inconclusive` is reported as skipped by MSTest. VerificationGlue.Tests reports it as failed with `AssertInconclusiveException`, so replace each call with a `Skip` call. `Skip.Unless` takes the condition and the reason in one call:

<!-- snippet: migrate-from-mstest-inconclusive-before -->
<a id='snippet-migrate-from-mstest-inconclusive-before'></a>
```cs
[TestMethod]
public void Refunds_through_the_sandbox()
{
    var url = Sandbox.Url;
    if (url is null)
    {
        Assert.Inconclusive("Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
    }

    Assert.StartsWith("https://", url);
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L161-L173' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-inconclusive-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-inconclusive-after -->
<a id='snippet-migrate-from-mstest-inconclusive-after'></a>
```cs
[VerifyTest]
public void Refunds_through_the_sandbox()
{
    var url = Sandbox.Url;
    Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");

    url.Should().StartWith("https://");
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L136-L145' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-inconclusive-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Skip.Test(reason)` always skips, as `Assert.Inconclusive(reason)` does. `Skip.Unless` tells the compiler that the condition holds after the call, so `url` is not null on the next line. [Skip a test](skip-a-test.md) shows every form.

## Categories

<!-- snippet: migrate-from-mstest-category-before -->
<a id='snippet-migrate-from-mstest-category-before'></a>
```cs
[TestMethod]
[TestCategory("Fast")]
public void Unknown_code_keeps_the_total()
{
    Assert.AreEqual(100, Pricing.Discounted(100, "NONE"));
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L46-L53' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-category-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-category-after -->
<a id='snippet-migrate-from-mstest-category-after'></a>
```cs
[VerifyTest]
[Trait("TestCategory", "Fast")]
public void Unknown_code_keeps_the_total()
{
    Pricing.Discounted(100, "NONE").Should().Be(100);
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L46-L53' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-category-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`dotnet test --filter "TestCategory=Fast"` selects the test in both projects. VerificationGlue.Tests reads `TestCategory` as the name of a trait, so the trait keeps the name MSTest uses. `--vg-filter "trait:TestCategory=Fast"` selects it in the VerificationGlue.Tests project too. `[Owner]`, `[Priority]` and `[TestProperty]` become traits the same way. [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md#select-tests-with---filter) shows both filter syntaxes.

## TestContext

MSTest sets a `TestContext` property of the class. VerificationGlue.Tests passes its own `TestContext` to a test method or a constructor that takes one:

<!-- snippet: migrate-from-mstest-context-before -->
<a id='snippet-migrate-from-mstest-context-before'></a>
```cs
[TestClass]
public class ReceiptOutputTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task Prints_the_receipt()
    {
        var receipt = await new Receipts().PrintAsync(20, TestContext.CancellationToken);

        TestContext.WriteLine($"{TestContext.TestName}: {receipt}");
        Assert.AreEqual("Total: 20", receipt);
    }
}
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L176-L191' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-context-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-context-after -->
<a id='snippet-migrate-from-mstest-context-after'></a>
```cs
public partial class ReceiptOutputTests
{
    [VerifyTest]
    public async Task Prints_the_receipt(TestContext context)
    {
        var receipt = await new Receipts().PrintAsync(20, context.CancellationToken);

        context.Output.WriteLine($"{context.DisplayName}: {receipt}");
        receipt.Should().Be("Total: 20");
    }
}
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L148-L160' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-context-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`context.DisplayName` is the name the results show. For a test without rows it is the method name, as `TestName` is. For a row it is the row's name, and `context.Method` gives the method. `context.Output.WriteLine` writes to the output of the test. A test can also take a `CancellationToken` or an `ITestOutput` parameter on its own. [Parameters and where they come from](test-parameters.md#built-in-values) lists the built-in values.

`TestContext.Current` gives the same context to a helper or a service that has no parameter to take it, and is null outside a test.

## Keep MSTest's schedule

MSTest runs the tests of an assembly one at a time unless the assembly has `[Parallelize]` or a run setting turns parallel runs on. `VerificationGlue.Tests` runs every test in parallel, up to the processor count. The Before project states the MSTest default:

<!-- snippet: migrate-from-mstest-schedule-before -->
<a id='snippet-migrate-from-mstest-schedule-before'></a>
```cs
[assembly: DoNotParallelize]
```
<sup><a href='/samples/MigrateFromMSTest/Before/CheckoutTests.cs#L4-L6' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-schedule-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

To keep it, limit the default schedule group to one test at a time:

<!-- snippet: migrate-from-mstest-schedule-after -->
<a id='snippet-migrate-from-mstest-schedule-after'></a>
```cs
[assembly: ScheduleGroup("default", MaxParallel = 1)]
```
<sup><a href='/samples/MigrateFromMSTest/After/CheckoutTests.cs#L5-L7' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-schedule-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test whose method or class has its own `[ScheduleGroup]` follows that group's `MaxParallel` instead. `[assembly: NotInParallel]` also runs the tests one at a time, but its group `not-in-parallel` has a `MaxParallel` limit, so `--partition` puts every class in one partition. `[Parallelize(Scope = ExecutionScope.ClassLevel)]` becomes `[assembly: RunClassTestsOneAtATime]`, and `ExecutionScope.MethodLevel` needs no attribute. [Scheduling groups and resources](scheduling-groups-and-resources.md) describes both, and `[Resource]` for tests that share state.

## Keep MSTest's Assert

`MSTest.TestFramework` holds `Assert` without the MSTest runner. Reference it at the version of `MSTest` you used, to keep the checks unchanged. A failed `Assert` fails the test as it did on MSTest. The After project keeps it, with the version in this repository's `Directory.Packages.props`:

<!-- snippet: migrate-from-mstest-keep-assert -->
<a id='snippet-migrate-from-mstest-keep-assert'></a>
```csproj
<ItemGroup>
  <PackageReference Include="MSTest.TestFramework" />
  <Using Include="VerificationGlue.Tests.TestContext" Alias="TestContext" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromMSTest/After/MigrateFromMSTest.After.csproj#L9-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-keep-assert' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-mstest-keep-assert-file -->
<a id='snippet-migrate-from-mstest-keep-assert-file'></a>
```cs
public partial class KeptAssertTests
{
    [VerifyTest]
    public async Task Prints_the_total(CancellationToken cancellationToken)
    {
        Assert.AreEqual("Total: 20", await new Receipts().PrintAsync(20, cancellationToken));
    }
}
```
<sup><a href='/samples/MigrateFromMSTest/After/KeepAssertTests.cs#L7-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-mstest-keep-assert-file' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert` is in `Microsoft.VisualStudio.TestTools.UnitTesting`. When `ImplicitUsings` is on, `MSTest.TestFramework` adds a global using of that namespace to every file of the project. `TestContext`, `Retry`, `TestRun` and `ITestDataSource` name a type of both that namespace and `VerificationGlue.Tests`, so each use of them reports CS0104. The `Using` item with `Alias="TestContext"` makes `TestContext` mean the VerificationGlue.Tests type in every file. Write the others with an alias or their full name in the same way.

A shared helper that throws when its check fails, such as `AssertRoundTrips(value)`, is a check that VerificationGlue.Tests cannot see inside. Add `[CountsAsCheck]` to the helper rather than `[AllowNoChecks]` to its tests. [VGT0021](../diagnostics/VGT0021.md) then counts a call to it as a check, and the runner does not mark a test whose only check is that call. A CsCheck property whose predicate returns `bool`, such as `Gen.Int.Sample(x => x >= 0)`, counts with no attribute.

## Move with VerificationGlue.Migrate

The `VerificationGlue.Migrate` package has a code fix for [VGT0023](../diagnostics/VGT0023.md) that writes the attributes of each test. Run these commands in the directory of the test project:

```shell
dotnet remove package MSTest
dotnet add package VerificationGlue.Tests
dotnet add package MSTest.TestFramework --version <your MSTest version>
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGT0023 --severity info
```

The first two commands swap the runner, as [Change the project](#change-the-project) shows. Remove the `OutputType` and `EnableMSTestRunner` too. `MSTest.TestFramework` holds the MSTest attributes and `Assert` without the MSTest runner, so the project builds while you convert it.

`dotnet format analyzers` applies the fix to each test that VGT0023 reports. Fix all in the IDE does the same while the package is referenced. The fix writes these attributes:

| MSTest | VerificationGlue.Tests |
|---|---|
| `[TestMethod]`, `[DataTestMethod]` | `[VerifyTest]` |
| `[DataRow(values)]` | `[Row(values)]` |
| `DisplayName` and `IgnoreMessage` on `[DataRow]` | `DisplayName` and `Skip` on `[Row]` |
| `[Ignore(reason)]` | `[Skip(reason)]`, and `[Skip("")]` for an `[Ignore]` without a reason |
| `[Timeout(n)]`, with `n` a constant above 0 | `[TimeLimit(n)]` |
| `[TestCategory(name)]` | `[Trait("TestCategory", name)]` |
| `[TestProperty(name, value)]` | `[Trait(name, value)]` |
| `[Owner(name)]` | `[Trait("Owner", name)]` |
| `[Priority(n)]`, with `n` a constant | `[Trait("Priority", "n")]` |
| `[OSCondition(OperatingSystems.Linux)]`, `[OSCondition(OperatingSystems.Windows)]` and `[OSCondition(OperatingSystems.OSX)]`, with `IgnoreMessage` as the reason | `[RunWhen<OnLinux>(reason)]`, `[RunWhen<OnWindows>(reason)]` and `[RunWhen<OnMacOS>(reason)]` |

`[TestCategory]` does not become `[Category]`, because `[Category(name)]` is the trait `Category` and filters select `TestCategory`.

The fix adds `using VerificationGlue.Tests;` when the file does not have it from a using directive or a global using. It removes `[TestClass]` from a class when no other member of the class has an MSTest attribute. It removes `using Microsoft.VisualStudio.TestTools.UnitTesting;` only when nothing else in the file binds to it. A file that calls `Assert` keeps it.

The fix does not change a test that has an attribute it cannot rewrite. The test keeps its attributes and its VGT0023. These stop the fix for one test:

- `[DynamicData]` and `[DataSource]`. [Rows from DynamicData](#rows-from-dynamicdata) shows how to write them with `[RowSource]`.
- `[Retry]`, because MSTest's `[Retry]` retries a test with rows as a whole and VerificationGlue.Tests' `[Retry]` retries each row on its own.
- `DisplayName` or a constructor argument on `[TestMethod]`, because `[VerifyTest]` has no display name.
- `ArgumentsDisplayName` or `UnfoldingStrategy` on `[DataRow]` or `[TestMethod]`.
- A `[DataRow]` whose one value is an array.
- `[Timeout]` of 0 or less, or of a value that is not a constant `int`.
- An `[OSCondition]` of several systems, of `FreeBSD`, or with `ConditionMode.Exclude`. [Skipped tests](#skipped-tests) shows how to write them.
- Any other MSTest attribute, such as `[DoNotParallelize]`, and an attribute class that derives from an MSTest attribute, such as `[STATestMethod]`.

These stop the fix for every test of a class, because VerificationGlue.Tests would not run the class's setup or set its `TestContext`:

- A method with `[TestInitialize]`, `[TestCleanup]`, `[ClassInitialize]`, `[ClassCleanup]`, `[AssemblyInitialize]`, `[AssemblyCleanup]`, `[GlobalTestInitialize]` or `[GlobalTestCleanup]` in the class or a base class. Move that code as [Initialize and cleanup](#initialize-and-cleanup) and [Class and assembly setup](#class-and-assembly-setup) show, and run the fix again.
- A property, field or constructor parameter of MSTest's `TestContext` in the class or a base class. Take VerificationGlue.Tests' `TestContext` as [TestContext](#testcontext) shows.
- An MSTest attribute on the class other than `[TestClass]`, such as `[TestCategory]` or `[OSCondition]`, or a class marker derived from `[TestClass]`, such as `[STATestClass]`.

The fix does not look at other classes. An `[AssemblyInitialize]` method in another class does not run for the fixed tests, and `[assembly: Parallelize]` or `[assembly: DoNotParallelize]` does not change how VerificationGlue.Tests schedules them. On the Before project, the fix writes the tests of `TaxTests` while the `[AssemblyInitialize]` method of `TaxSetup` stays. Move that method to a fixture before you run the tests.

The fix changes only attributes. It leaves calls in the test body as they are. An `Assert.Inconclusive` call in a fixed test fails the test, so replace it as [Skipped tests](#skipped-tests) shows.

Write the tests that still report VGT0023 by hand. When the build reports no VGT0023, remove the package of the code fix:

```shell
dotnet remove package VerificationGlue.Migrate
```

Keep `MSTest.TestFramework` while the tests call `Assert`, as [Keep MSTest's Assert](#keep-mstests-assert) describes. When no test uses it, remove it with `dotnet remove package MSTest.TestFramework`.

## Next

- [Getting started with VerificationGlue.Tests](getting-started-tests.md)
- [Data rows](data-rows.md)
- [Share a fixture across tests](share-a-fixture-across-tests.md)
- [Migrate from xunit](migrate-from-xunit.md)
