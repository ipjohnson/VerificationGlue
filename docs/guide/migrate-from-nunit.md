# Migrate from NUnit

At the end of this page you can move an NUnit test project to `VerificationGlue.Tests`. Each test keeps its name, its data and its checks, and runs with `dotnet test` as before.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromNUnit/Before`](../../samples/MigrateFromNUnit/Before), which uses NUnit with `NUnit3TestAdapter` on Microsoft.Testing.Platform, and [`samples/MigrateFromNUnit/After`](../../samples/MigrateFromNUnit/After), which uses `VerificationGlue.Tests`. [Move with VerificationGlue.Migrate](#move-with-verificationgluemigrate) shows a code fix that writes the test attributes for you.

## Change the project

Remove the `NUnit3TestAdapter` reference and the `OutputType` and `EnableNUnitRunner` properties:

<!-- snippet: migrate-from-nunit-project-before -->
<a id='snippet-migrate-from-nunit-project-before'></a>
```csproj
<PropertyGroup>
  <OutputType>Exe</OutputType>
  <EnableNUnitRunner>true</EnableNUnitRunner>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="NUnit" />
  <PackageReference Include="NUnit3TestAdapter" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromNUnit/Before/MigrateFromNUnit.Before.csproj#L3-L12' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-project-before' title='Start of snippet'>anchor</a></sup>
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

The package makes the project a test application, so the project needs no `OutputType`. `NUnit3TestAdapter` 5.2.0 is built on Microsoft.Testing.Platform 1.9 and does not start on the 2.x version that `VerificationGlue.Tests` uses, so one project cannot reference both.

The `NUnit` package can stay. It holds the NUnit attributes and `Assert`, and it does not depend on Microsoft.Testing.Platform. VerificationGlue.Tests does not run a `[Test]`, `[TestCase]` or `[TestCaseSource]` method. The build warns about each such method that has no `[VerifyTest]` with [VGT0023](../diagnostics/VGT0023.md).

`dotnet test` needs this line in the `global.json` next to the solution, as it does for `NUnit3TestAdapter` on Microsoft.Testing.Platform:

```json
{
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

## What changes

| NUnit | VerificationGlue.Tests |
|---|---|
| `[TestFixture]` on the class | nothing, because a class with a `[VerifyTest]` method is a test class |
| `[TestFixture(values)]` | [`[Row(values)]` on the class](data-rows.md#rows-on-a-test-class), which passes the values to the constructor |
| `[Test]` | `[VerifyTest]` |
| `[TestCase(values)]` | `[VerifyTest]` with `[Row(values)]` |
| `TestName`, `Ignore` and `Category = "A,B"` on `[TestCase]` | `DisplayName`, `Skip` and `Categories = ["A", "B"]` on `[Row]` |
| `ExpectedResult = value` on `[TestCase]` | the value as the last value of the `[Row]`, checked in the test |
| `[TestCaseSource(nameof(Cases))]` | `[RowSource(nameof(Cases))]` returning tuples |
| `[TestCaseSource(typeof(X), nameof(X.Cases))]` | `[RowSource(nameof(X.Cases), MemberType = typeof(X))]` |
| `[TestCaseSource(nameof(Cases), new object[] { 10 })]` | `[RowSource(nameof(Cases), 10)]` |
| `TestCaseData` with `SetName`, `Ignore` or `SetCategory` | `TestRow` with `DisplayName`, `Skip` or `Traits`, from an `ITestDataSource` |
| `[Values]` on parameters | `[Values]` on parameters |
| `[SetUp]` | the constructor, or `IAsyncInitializer.InitializeAsync` for async code |
| `[TearDown]` | `Dispose`, or `IAsyncDisposable.DisposeAsync` for async code |
| `[OneTimeSetUp]` and `[OneTimeTearDown]` | an `ITestFixture<T>` with `[Fixture<T>]` on the class |
| one instance of the class for all its tests | a new instance for each test |
| `TestContext.CurrentContext.CancellationToken` | a `CancellationToken` parameter |
| `TestContext.Out.WriteLine` | an `ITestOutput` parameter |
| tests run one at a time unless `[Parallelizable]` says otherwise | every test runs in parallel, up to the processor count |
| `[NonParallelizable]` | `[NotInParallel]` |
| `[Category(name)]` | `[Category(name)]` |
| `[Ignore(reason)]` | `[Skip(reason)]` |
| `Assert.Ignore(reason)` | `Skip.Test(reason)` |
| `Assume.That(condition, message)` | `Skip.Unless(condition, reason)` |
| `[Explicit]` | `[Explicit]` |
| `[Timeout(n)]` and `[CancelAfter(n)]` | [`[TimeLimit(n)]`](test-lifecycle.md#time-limits) |
| `[Repeat(n)]` | `[Repeat(n)]` |
| `[Retry(n)]` | `[Retry(n - 1)]`, which also retries after an exception that is not an assertion failure |

Put `using VerificationGlue.Tests;` in each test file, or add it as a global using.

## Tests

<!-- snippet: migrate-from-nunit-test-before -->
<a id='snippet-migrate-from-nunit-test-before'></a>
```cs
[TestFixture]
public class TotalTests
{
    [Test]
    public void Total_multiplies_quantity_and_price()
    {
        Assert.That(Pricing.Total(2, 10), Is.EqualTo(20));
    }
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L6-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-test-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-test-after -->
<a id='snippet-migrate-from-nunit-test-after'></a>
```cs
public partial class TotalTests
{
    [VerifyTest]
    public void Total_multiplies_quantity_and_price()
    {
        Pricing.Total(2, 10).Should().Be(20);
    }
}
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L7-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-test-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A class with a `[VerifyTest]` method is a test class, so `[TestFixture]` goes. The checks in the samples also move from `Assert.That` to fluent checks with `Should()`. That step is optional. [Keep NUnit's Assert](#keep-nunits-assert) shows how to leave the checks as they are.

## Rows from [TestCase]

<!-- snippet: migrate-from-nunit-test-case-before -->
<a id='snippet-migrate-from-nunit-test-case-before'></a>
```cs
[TestCase("SAVE10", 90)]
[TestCase("HALF", 50)]
public void Discounts(string code, int expected)
{
    Assert.That(Pricing.Discounted(100, code), Is.EqualTo(expected));
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L20-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-test-case-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-test-case-after -->
<a id='snippet-migrate-from-nunit-test-case-after'></a>
```cs
[VerifyTest]
[Row("SAVE10", 90)]
[Row("HALF", 50)]
public void Discounts(string code, int expected)
{
    Pricing.Discounted(100, code).Should().Be(expected);
}
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L20-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-test-case-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each row is its own test, with its own ID and result. [Data rows](data-rows.md) describes the IDs and the value types a row takes. A value must convert to its parameter without a cast. NUnit converts more, such as `"2030-01-01"` for a `DateTime`, and a `[Row]` with such a value fails the build with [VGT0002](../diagnostics/VGT0002.md).

`TestName`, `Ignore` and `Category` of a `[TestCase]` become `DisplayName`, `Skip` and `Categories` of the `[Row]`. NUnit's `Category` is one string with the categories split by commas, and `Categories` is an array with one element for each:

<!-- snippet: migrate-from-nunit-test-case-properties-before -->
<a id='snippet-migrate-from-nunit-test-case-properties-before'></a>
```cs
[TestCase(2, 10, TestName = "A small order")]
[TestCase(0, 10, Ignore = "Zero quantity is not decided yet.")]
[TestCase(500, 10, Category = "Bulk")]
public void Charges(int qty, int price)
{
    Assert.That(Pricing.Total(qty, price), Is.GreaterThan(0));
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L29-L37' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-test-case-properties-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-test-case-properties-after -->
<a id='snippet-migrate-from-nunit-test-case-properties-after'></a>
```cs
[VerifyTest]
[Row(2, 10, DisplayName = "A small order")]
[Row(0, 10, Skip = "Zero quantity is not decided yet.")]
[Row(500, 10, Categories = ["Bulk"])]
public void Charges(int qty, int price)
{
    Pricing.Total(qty, price).Should().BeGreaterThan(0);
}
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L30-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-test-case-properties-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each applies to its row only. [A row's own name, skip reason and traits](data-rows.md#a-rows-own-name-skip-reason-and-traits) describes the three.

A `[Row]` has no expected result. Pass `ExpectedResult` as the last value, and check it in the test:

<!-- snippet: migrate-from-nunit-expected-result-before -->
<a id='snippet-migrate-from-nunit-expected-result-before'></a>
```cs
[TestCase(2, 10, ExpectedResult = 20)]
[TestCase(3, 5, ExpectedResult = 15)]
public int Totals(int qty, int price) => Pricing.Total(qty, price);
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L39-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-expected-result-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-expected-result-after -->
<a id='snippet-migrate-from-nunit-expected-result-after'></a>
```cs
[VerifyTest]
[Row(2, 10, 20)]
[Row(3, 5, 15)]
public void Totals(int qty, int price, int expected) => Pricing.Total(qty, price).Should().Be(expected);
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L41-L46' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-expected-result-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Every combination of values

`[Values]` keeps its name and its meaning. The test runs once for each combination of the values of the parameters that have `[Values]`:

<!-- snippet: migrate-from-nunit-values-before -->
<a id='snippet-migrate-from-nunit-values-before'></a>
```cs
[Test]
public void Discounts_lower_the_total([Values(10, 100)] int total, [Values("SAVE10", "HALF")] string code)
{
    Assert.That(Pricing.Discounted(total, code), Is.LessThan(total));
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L59-L65' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-values-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-values-after -->
<a id='snippet-migrate-from-nunit-values-after'></a>
```cs
[VerifyTest]
public void Discounts_lower_the_total([Values(10, 100)] int total, [Values("SAVE10", "HALF")] string code)
{
    Pricing.Discounted(total, code).Should().BeLessThan(total);
}
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L63-L69' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-values-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Both projects run this test four times. [Every combination of values](data-rows.md#every-combination-of-values) describes `[Values]` without values on a `bool` or an enum. NUnit's `[Range]`, `[Random]`, `[ValueSource]`, `[Sequential]` and `[Pairwise]` have no attribute of the same name. Write their rows with `[Row]` or `[RowSource]`.

## Rows from a source

<!-- snippet: migrate-from-nunit-test-case-source-before -->
<a id='snippet-migrate-from-nunit-test-case-source-before'></a>
```cs
private static readonly object[] Orders =
[
    new object[] { 2, 10, 20 },
    new object[] { 3, 5, 15 },
];

[TestCaseSource(nameof(Orders))]
public void Order_totals(int qty, int price, int expected)
{
    Assert.That(Pricing.Total(qty, price), Is.EqualTo(expected));
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L45-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-test-case-source-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-test-case-source-after -->
<a id='snippet-migrate-from-nunit-test-case-source-after'></a>
```cs
public static IEnumerable<(int Qty, int Price, int Expected)> Orders =>
[
    (2, 10, 20),
    (3, 5, 15),
];

[VerifyTest]
[RowSource(nameof(Orders))]
public void Order_totals(int qty, int price, int expected)
{
    Pricing.Total(qty, price).Should().Be(expected);
}
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L48-L61' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-test-case-source-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[RowSource]` takes a static method, property or field. It returns `IEnumerable<T>` where `T` is a tuple of the row's values, or a single value when the method takes one. An `object[]` of `object[]` rows does not fit, because the generator writes a typed call to the member. NUnit reads a private member. A private member fails the build with [VGT0005](../diagnostics/VGT0005.md), so make the member `public`.

`MemberType` names the type that declares the member, and the arguments after the member name go to a method:

```csharp
[VerifyTest]
[RowSource(nameof(OrderCases.Above), 10, MemberType = typeof(OrderCases))]
public void Bills_large_orders(int qty, int price) => Pricing.Total(qty, price).Should().BeGreaterThan(30);
```

A missing member, arguments that do not fit, or rows of the wrong shape fail the build with VGT0005. [Rows from another type, with arguments](data-rows.md#rows-from-another-type-with-arguments) gives the rules. A source of `TestCaseData` that sets a name, an ignore reason or a category becomes an [`ITestDataSource`](data-rows.md#rows-from-a-data-source-attribute) that returns `TestRow` values.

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

## Setup and teardown

NUnit creates one instance of a test class for all its tests and calls `[SetUp]` before each one. VerificationGlue.Tests creates a new instance for each test, so the constructor runs before each test and a field that one test sets is not seen by the next.

A `[SetUp]` method becomes the constructor:

<!-- snippet: migrate-from-nunit-setup-before -->
<a id='snippet-migrate-from-nunit-setup-before'></a>
```cs
public class ReceiptTests
{
    private Receipts _receipts = null!;

    [SetUp]
    public void CreateReceipts() => _receipts = new Receipts();

    [Test]
    public async Task Prints_the_total()
    {
        var receipt = await _receipts.PrintAsync(20, TestContext.CurrentContext.CancellationToken);

        TestContext.Out.WriteLine(receipt);
        Assert.That(receipt, Is.EqualTo("Total: 20"));
    }
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/LifecycleTests.cs#L6-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-setup-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-setup-after -->
<a id='snippet-migrate-from-nunit-setup-after'></a>
```cs
public partial class ReceiptTests
{
    private readonly Receipts _receipts;

    public ReceiptTests() => _receipts = new Receipts();

    [VerifyTest]
    public async Task Prints_the_total(ITestOutput output, CancellationToken cancellationToken)
    {
        var receipt = await _receipts.PrintAsync(20, cancellationToken);

        output.WriteLine(receipt);
        receipt.Should().Be("Total: 20");
    }
}
```
<sup><a href='/samples/MigrateFromNUnit/After/LifecycleTests.cs#L7-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-setup-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The field can now be `readonly`. A test takes the built-in values it needs, such as `CancellationToken` and `ITestOutput`, as parameters after its row values. [Parameters and where they come from](test-parameters.md#built-in-values) lists them. Prefer them to VerificationGlue.Tests' `TestContext.Current`, which is for a helper that has no parameter to take them.

An async `[SetUp]` becomes `IAsyncInitializer.InitializeAsync`, and a `[TearDown]` becomes `IAsyncDisposable.DisposeAsync`:

<!-- snippet: migrate-from-nunit-async-setup-before -->
<a id='snippet-migrate-from-nunit-async-setup-before'></a>
```cs
public class PriceListTests
{
    private PriceList _prices = null!;

    [SetUp]
    public async Task LoadPrices() => _prices = await PriceList.LoadAsync();

    [TearDown]
    public async Task ReleasePrices() => await _prices.DisposeAsync();

    [Test]
    public void Pen_costs_two()
    {
        Assert.That(_prices["pen"], Is.EqualTo(2));
    }
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/LifecycleTests.cs#L25-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-async-setup-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-async-setup-after -->
<a id='snippet-migrate-from-nunit-async-setup-after'></a>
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
<sup><a href='/samples/MigrateFromNUnit/After/LifecycleTests.cs#L25-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-async-setup-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The runner awaits `InitializeAsync` before each test, after it creates the class. It disposes the instance after the test, with `DisposeAsync` or `Dispose`. When `InitializeAsync` throws, the test fails with that exception and the runner still disposes the instance. [Test lifecycle](test-lifecycle.md#async-setup) shows where the setup runs among the other steps, and [who disposes what](test-lifecycle.md#who-disposes-what).

## Fixtures

`[OneTimeSetUp]` and `[OneTimeTearDown]` run once for the class. The tests read what they set from a field of the one instance:

<!-- snippet: migrate-from-nunit-one-time-setup-before -->
<a id='snippet-migrate-from-nunit-one-time-setup-before'></a>
```cs
public class CatalogTests
{
    private PriceList _prices = null!;

    [OneTimeSetUp]
    public async Task LoadPrices() => _prices = await PriceList.LoadAsync();

    [OneTimeTearDown]
    public async Task ReleasePrices() => await _prices.DisposeAsync();

    [Test]
    public void Pen_costs_two()
    {
        Assert.That(_prices["pen"], Is.EqualTo(2));
    }

    [Test]
    public void Ink_costs_five()
    {
        Assert.That(_prices["ink"], Is.EqualTo(5));
    }
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/LifecycleTests.cs#L44-L67' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-one-time-setup-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each test gets a new instance in VerificationGlue.Tests, so a field cannot hold what the one-time setup made. Move it to a fixture, a class that implements `ITestFixture<TSelf>`. `[Fixture<T>]` on the test class starts it before the class's first test and disposes it after its last. A test takes it as a parameter:

<!-- snippet: migrate-from-nunit-one-time-setup-after -->
<a id='snippet-migrate-from-nunit-one-time-setup-after'></a>
```cs
/// <summary>The prices that the tests of a class share. The class scope starts it before its first test and disposes it after its last.</summary>
public sealed class LoadedPrices : ITestFixture<LoadedPrices>
{
    private LoadedPrices(PriceList prices) => Prices = prices;

    public PriceList Prices { get; }

    public static async ValueTask<LoadedPrices> StartAsync(TestFixtureContext context) => new(await PriceList.LoadAsync());

    public ValueTask DisposeAsync() => Prices.DisposeAsync();
}

[Fixture<LoadedPrices>]
public partial class CatalogTests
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
<sup><a href='/samples/MigrateFromNUnit/After/LifecycleTests.cs#L42-L70' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-one-time-setup-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Scope = TestScopeKind.Assembly` shares one fixture across the classes that name it, and `[assembly: Fixture<T>]` shares one across the assembly. The code of an NUnit `[SetUpFixture]` class moves to such a fixture too. [Share a fixture across tests](share-a-fixture-across-tests.md) shows each scope. [Containers and scopes](containers-and-scopes.md#share-a-container-across-a-class-or-the-assembly) shows a container that a class shares.

## Tests that share state

NUnit runs the tests of an assembly one at a time, unless `[Parallelizable]` says otherwise. VerificationGlue.Tests runs every test in parallel, up to the processor count. Tests that pass on NUnit only because they never overlap can fail after the move.

Give tests that share something the same `[Resource]` key, so that they never run at the same time. Give a test that changes process-wide state `[NotInParallel]`, as NUnit's `[NonParallelizable]` does, so that nothing runs beside it. `[assembly: ScheduleGroup("default", MaxParallel = 1)]` runs every test without a group one at a time, as NUnit does without `[Parallelizable]`. `--vg-max-parallel 1` does the same for one run, which helps to find the tests that overlap. [Scheduling groups and resources](scheduling-groups-and-resources.md) describes each.

## Skipped tests

`[Ignore]` becomes `[Skip]`:

<!-- snippet: migrate-from-nunit-ignore-before -->
<a id='snippet-migrate-from-nunit-ignore-before'></a>
```cs
[Test]
[Ignore("Store credit is not supported yet.")]
public void Pays_with_store_credit()
{
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L79-L85' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-ignore-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-ignore-after -->
<a id='snippet-migrate-from-nunit-ignore-after'></a>
```cs
[VerifyTest]
[Skip("Store credit is not supported yet.")]
public void Pays_with_store_credit()
{
}
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L83-L89' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-ignore-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Ignore` becomes `Skip.Test`:

<!-- snippet: migrate-from-nunit-assert-ignore-before -->
<a id='snippet-migrate-from-nunit-assert-ignore-before'></a>
```cs
[Test]
public void Pays_with_a_gift_card()
{
    Assert.Ignore("Gift cards are not supported yet.");
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L87-L93' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-assert-ignore-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-assert-ignore-after -->
<a id='snippet-migrate-from-nunit-assert-ignore-after'></a>
```cs
[VerifyTest]
public void Pays_with_a_gift_card()
{
    Skip.Test("Gift cards are not supported yet.");
}
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L91-L97' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-assert-ignore-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assume.That` becomes `Skip.Unless`:

<!-- snippet: migrate-from-nunit-assume-before -->
<a id='snippet-migrate-from-nunit-assume-before'></a>
```cs
[Test]
public void Refunds_through_the_sandbox()
{
    var url = Sandbox.Url;
    Assume.That(url, Is.Not.Null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
    Assert.That(url, Does.StartWith("https://"));
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L95-L103' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-assume-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-assume-after -->
<a id='snippet-migrate-from-nunit-assume-after'></a>
```cs
[VerifyTest]
public void Refunds_through_the_sandbox()
{
    var url = Sandbox.Url;
    Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
    url.Should().StartWith("https://");
}
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L99-L107' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-assume-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

NUnit reports a failed `Assume.That` as inconclusive, and the Microsoft.Testing.Platform runner shows it as skipped. `Skip.Unless` reports the test as skipped with its reason. It tells the compiler that the condition holds after the call, so `url` is not null on the next line. Do not replace a skip with an early `return`, because a test that returns is reported as passed.

A test that calls `Skip` stops there. The console prints the reason under the test's name, and the TRX file gives the test the outcome `NotExecuted` with the reason as its message. [Skip a test](skip-a-test.md) shows every form, including `[SkipWhen<T>]` for a condition that an attribute checks, such as NUnit's `[Platform]`.

## Categories

<!-- snippet: migrate-from-nunit-category-before -->
<a id='snippet-migrate-from-nunit-category-before'></a>
```cs
[Test]
[Category("Fast")]
public void Unknown_code_keeps_the_total()
{
    Assert.That(Pricing.Discounted(100, "NONE"), Is.EqualTo(100));
}
```
<sup><a href='/samples/MigrateFromNUnit/Before/CheckoutTests.cs#L67-L74' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-category-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-nunit-category-after -->
<a id='snippet-migrate-from-nunit-category-after'></a>
```cs
[VerifyTest]
[Category("Fast")]
public void Unknown_code_keeps_the_total()
{
    Pricing.Discounted(100, "NONE").Should().Be(100);
}
```
<sup><a href='/samples/MigrateFromNUnit/After/CheckoutTests.cs#L71-L78' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-category-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[Category(name)]` keeps its name, and it is the trait `[Trait("Category", name)]`. `dotnet test --filter "Category=Fast"` selects the test in both projects. `--vg-filter "trait:Category=Fast"` selects it in the VerificationGlue.Tests project. A `[Category]` on the class stays on the class, and the categories of the class and the method add up. [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md#select-tests-with---filter) shows both filter syntaxes.

## Explicit tests

NUnit's `[Explicit]` keeps its name. `[Explicit]` on a method or a class leaves the test out of a run with no filter. A filter runs the test when it names the test by its ID, by its exact name or by an exact trait value, and a wildcard does not. [Explicit tests](ci-setup-with-trx-and-retries.md#explicit-tests) lists each filter that names a test.

## Keep NUnit's Assert

The `NUnit` package holds `Assert` as well as the attributes, so the checks can stay as they are. Keep the reference that the project has:

<!-- snippet: migrate-from-nunit-keep-assert-project -->
<a id='snippet-migrate-from-nunit-keep-assert-project'></a>
```csproj
<ItemGroup>
  <PackageReference Include="NUnit" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromNUnit/After/MigrateFromNUnit.After.csproj#L9-L13' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-keep-assert-project' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A `[VerifyTest]` method calls `Assert.That` as before:

<!-- snippet: migrate-from-nunit-keep-assert -->
<a id='snippet-migrate-from-nunit-keep-assert'></a>
```cs
public partial class KeptAssertTests
{
    [VerifyTest]
    public void Total_multiplies_quantity_and_price()
    {
        Assert.That(Pricing.Total(2, 10), Is.EqualTo(20));
    }
}
```
<sup><a href='/samples/MigrateFromNUnit/After/KeptAssertTests.cs#L7-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-nunit-keep-assert' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A failed `Assert.That` throws NUnit's `AssertionException`, and the test fails. `ClassicAssert`, in the `NUnit.Framework.Legacy` namespace, is in the same package. [VGT0021](../diagnostics/VGT0021.md) counts a call to NUnit's `Assert` as a check.

A shared helper that throws when its check fails, such as `AssertRoundTrips(value)`, is a check that VerificationGlue.Tests cannot see inside. Add `[CountsAsCheck]` to the helper rather than `[AllowNoChecks]` to its tests. [VGT0021](../diagnostics/VGT0021.md) then counts a call to it as a check, and the runner does not mark a test whose only check is that call. A CsCheck property whose predicate returns `bool`, such as `Gen.Int.Sample(x => x >= 0)`, counts with no attribute.

`Assert` and `Is` are in the `NUnit.Framework` namespace, so keep `using NUnit.Framework;`. In a file that has both using directives, `TestContext` and the attributes `[Category]`, `[Explicit]`, `[Repeat]`, `[Retry]`, `[Values]` and `[Culture]` name a type of both namespaces. Write such a name in full, such as `[VerificationGlue.Tests.Values(10, 100)]`, and take a `CancellationToken` or `ITestOutput` parameter in place of `TestContext`. Once no file uses `NUnit.Framework`, remove the `NUnit` package.

## Move with VerificationGlue.Migrate

The `VerificationGlue.Migrate` package has a code fix for [VGT0023](../diagnostics/VGT0023.md#nunit) that writes the attributes of each test as the table in [What changes](#what-changes) shows. Run these commands in the directory of the test project:

```shell
dotnet remove package NUnit3TestAdapter
dotnet add package VerificationGlue.Tests
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGT0023 --severity info
```

The first two commands swap the runner, as [Change the project](#change-the-project) shows. Remove the `OutputType` and `EnableNUnitRunner` properties too. Keep the `NUnit` package while you convert. It holds the NUnit attributes, so the project builds, and it holds `Assert`, as [Keep NUnit's Assert](#keep-nunits-assert) describes.

`dotnet format analyzers` applies the fix to each test that VGT0023 reports. Fix all in the IDE does the same while the package is referenced. The fix writes these attributes:

| NUnit | VerificationGlue.Tests |
|---|---|
| `[Test]` | `[VerifyTest]` |
| `[TestCase(values)]` | `[Row(values)]`, with `[VerifyTest]` before the first when the method has no `[Test]` |
| `TestName`, `Ignore` or `IgnoreReason`, and `Category = "A,B"` on `[TestCase]` | `DisplayName`, `Skip`, and `Categories = ["A", "B"]` on `[Row]` |
| `[Values(values)]` on the parameters of a `[Test]` | `[Values(values)]` |
| `[Ignore(reason)]` | `[Skip(reason)]` |
| `[Explicit]` | `[Explicit]` |
| `[Timeout(n)]` and `[CancelAfter(n)]` | `[TimeLimit(n)]` |
| `[Repeat(n)]` | `[Repeat(n)]` |
| `[Category(name)]` on the method or the class | `[Category(name)]` |
| `[NonParallelizable]` on the method or the class | `[NotInParallel]` |
| `[TestFixture]` without arguments on the class | removed |

The fix adds `using VerificationGlue.Tests;` when the file does not have it from a using directive or a global using. It removes `using NUnit.Framework;` only when nothing else in the file binds to it. A file that calls `Assert` or uses `Is` keeps it. In such a file the fix writes `[Category]`, `[Explicit]`, `[Repeat]` and `[Values]` in full, such as `[VerificationGlue.Tests.Category("Fast")]`, because NUnit has attributes of the same names. It also writes in full an NUnit attribute of a shared name on a test it leaves, such as `[NUnit.Framework.Retry(3)]` or `[NUnit.Framework.Category("Fast")]`. Write them as `[Category("Fast")]` again once the file no longer imports `NUnit.Framework`.

The fix does not change a test that has an attribute or a property it cannot rewrite. The test keeps its attributes and its VGT0023. These stop the fix:

- `[SetUp]`, `[TearDown]`, `[OneTimeSetUp]` or `[OneTimeTearDown]` on a method of the class or a base class. The fix leaves every test of the class. Move the code as [Setup and teardown](#setup-and-teardown) and [Fixtures](#fixtures) show, and apply the fix again.
- An NUnit attribute on the class other than `[TestFixture]` without arguments, `[Category]` or `[NonParallelizable]`, such as `[TestFixture(values)]` or `[Parallelizable]`. An NUnit attribute on a base class other than `[TestFixture]` without arguments stops it too.
- `[TestCaseSource]`, `[Range]`, `[Random]`, `[ValueSource]`, `[Sequential]` or `[Pairwise]`. [Rows from a source](#rows-from-a-source) shows how to write them.
- `ExpectedResult` on `[Test]` or `[TestCase]`. [Rows from [TestCase]](#rows-from-testcase) shows how to pass it as a value.
- NUnit's `[Retry]` and `[Culture]`. VerificationGlue.Tests has attributes of the same names that mean something else.
- A value that C# does not convert implicitly to its parameter, a `[TestCase]` whose values do not fill every parameter, and a generic test method.
- Any other NUnit attribute or property on the method, and an attribute class that derives from an NUnit attribute.

[VGT0023](../diagnostics/VGT0023.md#nunit) lists every case, with the reason for each. The fix changes only attributes. Change `TestContext` by hand. While a file has both using directives, each use of `TestContext` reports CS0104. Assembly attributes such as `[assembly: Parallelizable]` and `[assembly: NonParallelizable]` stay as they are.

Write the tests that still report VGT0023 by hand. When the build reports no VGT0023, remove the code fix package:

```shell
dotnet remove package VerificationGlue.Migrate
```

Keep `NUnit` while a file calls its `Assert`.

## Next

- [Getting started with VerificationGlue.Tests](getting-started-tests.md)
- [Data rows](data-rows.md)
- [Test lifecycle](test-lifecycle.md)
- [Share a fixture across tests](share-a-fixture-across-tests.md)
- [Scheduling groups and resources](scheduling-groups-and-resources.md)
