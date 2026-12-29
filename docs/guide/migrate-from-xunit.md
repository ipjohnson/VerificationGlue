# Migrate from xunit

At the end of this page you can move an xunit v3 test project to `VerificationGlue.Tests`. Each test keeps its name, its data and its checks, and runs with `dotnet test` as before.

Each pair comes from two test projects that CI builds and runs: [`samples/MigrateFromXunit/Before`](../../samples/MigrateFromXunit/Before), which uses xunit v3, and [`samples/MigrateFromXunit/After`](../../samples/MigrateFromXunit/After), which uses `VerificationGlue.Tests`. [Move with VerificationGlue.Migrate](#move-with-verificationgluemigrate) shows a code fix that writes the test attributes for you. This repository's own `.Specs` projects moved the same way. [Moving a large project](#moving-a-large-project) describes that move.

## Change the project

Remove the `xunit.v3` reference and the `OutputType`:

<!-- snippet: migrate-from-xunit-project-before -->
<a id='snippet-migrate-from-xunit-project-before'></a>
```csproj
<PropertyGroup>
  <OutputType>Exe</OutputType>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="xunit.v3" />
</ItemGroup>
```
<sup><a href='/samples/MigrateFromXunit/Before/MigrateFromXunit.Before.csproj#L3-L10' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-project-before' title='Start of snippet'>anchor</a></sup>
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

The package makes the project a test application, so the project needs no `OutputType`. `xunit.v3` and `VerificationGlue.Tests` run on different versions of Microsoft.Testing.Platform, so one project cannot reference both. A project can keep `xunit.v3.extensibility.core` for its attributes and build, but VerificationGlue.Tests does not run a `[Fact]` or `[Theory]` method. The build warns about each such method that has no `[VerifyTest]` with [VGT0023](../diagnostics/VGT0023.md).

`dotnet test` needs this line in the `global.json` next to the solution, as it does for xunit v3 on Microsoft.Testing.Platform:

```json
{
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

Tests and their data sources run in the test project's output directory, as they do on xunit v3, whatever directory the run was started from. A test that opens a file the build copies there by a relative path still finds it, and so does a test with `WebApplicationFactory`. [Current directory](test-lifecycle.md#current-directory) has the rules.

## What changes

| xunit v3 | VerificationGlue.Tests |
|---|---|
| `[Fact]` | `[VerifyTest]` |
| `[Theory]` with `[InlineData]` | `[VerifyTest]` with `[Row]` |
| `[InlineData(..., Skip = reason, TestDisplayName = name, Traits = ["Name", "Value"])]` | `[Row(..., Skip = reason, DisplayName = name, Traits = new[] { "Name=Value" })]` |
| `Traits = ["Category", "A"]` on `[InlineData]` | `Categories = ["A"]` on `[Row]` |
| `TheoryDataRow` with `Skip`, `TestDisplayName` or `Traits` | `TestRow` with `Skip`, `DisplayName` or `Traits`, from an `ITestDataSource` |
| `[MemberData]` returning `TheoryData` | `[RowSource]` returning tuples |
| `[MemberData(nameof(X.Cases), MemberType = typeof(X))]` | `[RowSource(nameof(X.Cases), MemberType = typeof(X))]` |
| `[MemberData(nameof(Cases), 10, "a")]` | `[RowSource(nameof(Cases), 10, "a")]` |
| `TestContext.Current.CancellationToken` in a test | a `CancellationToken` parameter |
| `TestContext.Current` in a helper or service | `TestContext.Current`, which is null outside a test |
| `ITestOutputHelper` in the constructor | an `ITestOutput` parameter |
| tests of one class run one at a time | `[assembly: RunClassTestsOneAtATime]` |
| `[Collection]` | `[Resource]` or `[ScheduleGroup]` |
| `[Collection]` with `DisableParallelization = true` | `[NotInParallel]` on each class of the collection |
| `[Trait]` | `[Trait]` |
| `[Trait("Category", name)]` | `[Category(name)]` |
| `IClassFixture<T>` | `[Container<T>]` with class scope |
| `IAsyncLifetime` on a test class | `IAsyncInitializer` and `IAsyncDisposable`, with the same `InitializeAsync` and `DisposeAsync` bodies |
| `Assert.Skip(reason)` | `Skip.Test(reason)` |
| `Assert.SkipWhen(condition, reason)` | `Skip.When(condition, reason)` |
| `Assert.SkipUnless(condition, reason)` | `Skip.Unless(condition, reason)` |
| `Record.Exception(action)` | `NotThrow()`, `Throws<T>`, `ThrowsExactly<T>` or a try/catch, as [Replace Record.Exception](#replace-recordexception) shows |
| `Record.ExceptionAsync(action)` | `NotThrowAsync()`, `ThrowsAsync<T>`, `ThrowsExactlyAsync<T>` or a try/catch with an `await` |
| `[Fact(Skip = reason)]` | `[VerifyTest]` with `[Skip(reason)]` |
| `[Fact(Skip = reason, SkipWhen = nameof(P))]` | `[SkipWhen<T>(reason)]`, where `T` has a `Skip` member |
| `[Fact(Skip = reason, SkipUnless = nameof(P))]` | `[RunWhen<T>(reason)]` |
| `SkipType = typeof(X)` | `T` is the condition type, so there is no separate property |
| `[Fact(Explicit = true)]` | `[VerifyTest]` with `[Explicit]` |
| `[Fact(Timeout = n)]` | `[VerifyTest]` with [`[TimeLimit(n)]`](test-lifecycle.md#time-limits) |

Put `using VerificationGlue.Tests;` in each test file, or add it as a global using.

## Tests

<!-- snippet: migrate-from-xunit-fact-before -->
<a id='snippet-migrate-from-xunit-fact-before'></a>
```cs
[Fact]
public void Total_multiplies_quantity_and_price()
{
    Assert.Equal(20, Pricing.Total(2, 10));
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L8-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-fact-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-fact-after -->
<a id='snippet-migrate-from-xunit-fact-after'></a>
```cs
[VerifyTest]
public void Total_multiplies_quantity_and_price()
{
    Pricing.Total(2, 10).Should().Be(20);
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L9-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-fact-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The checks in the samples also move from `Assert` to fluent checks with `Should()`. That step is optional. [Keep xunit's Assert](#keep-xunits-assert) shows how to leave the checks as they are.

## Rows

<!-- snippet: migrate-from-xunit-inline-data-before -->
<a id='snippet-migrate-from-xunit-inline-data-before'></a>
```cs
[Theory]
[InlineData(2, 10, 20)]
[InlineData(3, 5, 15)]
public void Totals(int qty, int price, int expected)
{
    Assert.Equal(expected, Pricing.Total(qty, price));
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L16-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-inline-data-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-inline-data-after -->
<a id='snippet-migrate-from-xunit-inline-data-after'></a>
```cs
[VerifyTest]
[Row(2, 10, 20)]
[Row(3, 5, 15)]
public void Totals(int qty, int price, int expected)
{
    Pricing.Total(qty, price).Should().Be(expected);
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L17-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-inline-data-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each row is its own test, with its own ID and result. [Data rows](data-rows.md) describes the IDs and the value types a row takes.

## Rows from a member

<!-- snippet: migrate-from-xunit-member-data-before -->
<a id='snippet-migrate-from-xunit-member-data-before'></a>
```cs
public static TheoryData<string, int> Codes => new()
{
    { "SAVE10", 90 },
    { "HALF", 50 },
};

[Theory]
[MemberData(nameof(Codes))]
public void Discounts(string code, int expected)
{
    Assert.Equal(expected, Pricing.Discounted(100, code));
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L26-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-member-data-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-member-data-after -->
<a id='snippet-migrate-from-xunit-member-data-after'></a>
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
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L27-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-member-data-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[RowSource]` takes a static method, property or field. It returns `IEnumerable<T>` where `T` is a tuple of the row's values, or a single value when the method takes one. `TheoryData` does not fit, because its elements are `TheoryDataRow` objects.

`MemberType` and the member's arguments keep their xunit form. `MemberType` names the type that declares the member, and the arguments after the member name go to a method:

```csharp
[VerifyTest]
[RowSource(nameof(OrderCases.Above), 10, MemberType = typeof(OrderCases))]
public void Bills_large_orders(int qty, int price) => Pricing.Total(qty, price).Should().BeGreaterThan(30);
```

xunit finds the member by reflection when the test runs. VerificationGlue.Tests writes a typed call to it, so a missing member, arguments that do not fit, or rows of the wrong shape fail the build with [VGT0005](../diagnostics/VGT0005.md). [Rows from another type, with arguments](data-rows.md#rows-from-another-type-with-arguments) gives the rules.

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

## Tests in a base class

A suite written once in a base class, such as one contract checked against several implementations, keeps its shape. xunit runs the `[Fact]` methods of a base class in each derived class:

<!-- snippet: migrate-from-xunit-base-class-before -->
<a id='snippet-migrate-from-xunit-base-class-before'></a>
```cs
public abstract class DiscountContract
{
    protected abstract string Code { get; }

    protected abstract int Expected { get; }

    [Fact]
    public void Discounts_a_total_of_100()
    {
        Assert.Equal(Expected, Pricing.Discounted(100, Code));
    }
}

public class Save10Tests : DiscountContract
{
    protected override string Code => "SAVE10";

    protected override int Expected => 90;
}

public class HalfTests : DiscountContract
{
    protected override string Code => "HALF";

    protected override int Expected => 50;
}
```
<sup><a href='/samples/MigrateFromXunit/Before/DiscountContractTests.cs#L6-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-base-class-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

VerificationGlue.Tests runs a `[VerifyTest]` method of a base class once for each concrete class that inherits it, on an instance of that class:

<!-- snippet: migrate-from-xunit-base-class-after -->
<a id='snippet-migrate-from-xunit-base-class-after'></a>
```cs
public abstract partial class DiscountContract
{
    protected abstract string Code { get; }

    protected abstract int Expected { get; }

    [VerifyTest]
    public void Discounts_a_total_of_100()
    {
        Pricing.Discounted(100, Code).Should().Be(Expected);
    }
}

public partial class Save10Tests : DiscountContract
{
    protected override string Code => "SAVE10";

    protected override int Expected => 90;
}

public partial class HalfTests : DiscountContract
{
    protected override string Code => "HALF";

    protected override int Expected => 50;
}
```
<sup><a href='/samples/MigrateFromXunit/After/DiscountContractTests.cs#L7-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-base-class-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test ID and the explorer name the derived class, so the two tests above are `MigrateFromXunit.Save10Tests.Discounts_a_total_of_100()` and `MigrateFromXunit.HalfTests.Discounts_a_total_of_100()`. Both show the display name `Discounts_a_total_of_100`. A concrete base class also runs its tests itself.

The class attributes of the derived class apply to the tests it inherits, and so do those of its base classes. Where one attribute applies, such as `[Retry]`, `[TimeLimit]` or `[Container<T>]`, the narrowest class wins. Attributes that add up, such as `[Trait]`, come from every class. A `[Row]` on a class goes only to the constructor of that class. An override of a test method runs in place of the base method. An override that has its own `[VerifyTest]` replaces the inherited test with its own attributes. A static test method runs only in the class that declares it.

A test in an abstract class that is not `public` and that no concrete class derives from never runs, and [VGT0004](../diagnostics/VGT0004.md) reports it.

## Cancellation and output

<!-- snippet: migrate-from-xunit-context-before -->
<a id='snippet-migrate-from-xunit-context-before'></a>
```cs
public class ReceiptTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Prints_the_total()
    {
        var receipt = await new Receipts().PrintAsync(20, TestContext.Current.CancellationToken);

        output.WriteLine(receipt);
        Assert.Equal("Total: 20", receipt);
    }
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L110-L122' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-context-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-context-after -->
<a id='snippet-migrate-from-xunit-context-after'></a>
```cs
public partial class ReceiptTests
{
    [VerifyTest]
    public async Task Prints_the_total(ITestOutput output, CancellationToken cancellationToken)
    {
        var receipt = await new Receipts().PrintAsync(20, cancellationToken);

        output.WriteLine(receipt);
        receipt.Should().Be("Total: 20");
    }
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L112-L124' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-context-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test takes the built-in values it needs, such as `CancellationToken`, `ITestOutput` and `TestContext`, as parameters after its row values. [Parameters and where they come from](test-parameters.md#built-in-values) lists them. Prefer a parameter in a test, and pass the value on to a helper method you call.

`TestContext.Current` is for a helper or a service that has no parameter to take it, such as a logger that a container builds. It is the context of the test whose code is running, and it is null outside a test. A helper that read xunit's `TestContext.Current`:

<!-- snippet: migrate-from-xunit-context-current-before -->
<a id='snippet-migrate-from-xunit-context-current-before'></a>
```cs
public static class ReceiptLog
{
    public static void Write(string line) => TestContext.Current.TestOutputHelper?.WriteLine(line);
}

public class ReceiptLogTests
{
    [Fact]
    public async Task Logs_the_receipt()
    {
        var receipt = await new Receipts().PrintAsync(20, TestContext.Current.CancellationToken);

        ReceiptLog.Write(receipt);
        Assert.NotNull(TestContext.Current.Test);
    }
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L188-L205' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-context-current-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

reads `VerificationGlue.Tests.TestContext.Current` instead:

<!-- snippet: migrate-from-xunit-context-current -->
<a id='snippet-migrate-from-xunit-context-current'></a>
```cs
/// <summary>Writes to the output of the test whose code is running, and does nothing outside a test.</summary>
public static class ReceiptLog
{
    public static void Write(string line) => TestContext.Current?.Output.WriteLine(line);
}

public partial class ReceiptLogTests
{
    [VerifyTest]
    public async Task Logs_the_receipt(CancellationToken cancellationToken)
    {
        var receipt = await new Receipts().PrintAsync(20, cancellationToken);

        ReceiptLog.Write(receipt);
        TestContext.Current.Should().NotBeNull();
    }
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L187-L205' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-context-current' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Keep xunit's schedule

xunit runs different classes in parallel and the tests of one class one at a time. `VerificationGlue.Tests` runs every test in parallel, up to the processor count, so the tests of one class can run at the same time. These tests share a cart, so they pass on xunit only because xunit runs them one at a time:

<!-- snippet: migrate-from-xunit-class-schedule-before -->
<a id='snippet-migrate-from-xunit-class-schedule-before'></a>
```cs
public class CartTests
{
    [Fact]
    public async Task Adds_a_pen() => Assert.Equal(1, await Cart.UseAsync());

    [Fact]
    public async Task Adds_ink() => Assert.Equal(1, await Cart.UseAsync());

    [Fact]
    public async Task Empties_the_cart() => Assert.Equal(1, await Cart.UseAsync());
}
```
<sup><a href='/samples/MigrateFromXunit/Before/ClassScheduleTests.cs#L6-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-class-schedule-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Add this line to one file of the project to keep xunit's schedule:

<!-- snippet: migrate-from-xunit-class-schedule-after -->
<a id='snippet-migrate-from-xunit-class-schedule-after'></a>
```cs
[assembly: RunClassTestsOneAtATime]
```
<sup><a href='/samples/MigrateFromXunit/After/ClassScheduleTests.cs#L5-L7' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-class-schedule-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

With it, the tests of one class run one at a time, and different classes run in parallel. A test whose method or class has its own `[ScheduleGroup]` follows that group's `MaxParallel` instead. `[Resource]` keys still apply beside it. [Scheduling groups and resources](scheduling-groups-and-resources.md#run-the-tests-of-a-class-one-at-a-time) describes the option.

## Tests that must not overlap

xunit runs the classes of one collection one at a time.

Give tests that share state the same `[Resource]` key. Two tests that hold the same key never run at the same time:

<!-- snippet: migrate-from-xunit-collection-before -->
<a id='snippet-migrate-from-xunit-collection-before'></a>
```cs
[Collection("stock")]
public class TakeTests
{
    [Fact]
    public async Task Taking_two_leaves_eight()
    {
        Stock.Reset(10);
        Assert.Equal(8, await Stock.TakeAsync(2));
    }
}

[Collection("stock")]
public class RestockTests
{
    [Fact]
    public async Task Taking_five_leaves_five()
    {
        Stock.Reset(10);
        Assert.Equal(5, await Stock.TakeAsync(5));
    }
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L141-L163' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-collection-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-collection-after -->
<a id='snippet-migrate-from-xunit-collection-after'></a>
```cs
[Resource("stock")]
public partial class TakeTests
{
    [VerifyTest]
    public async Task Taking_two_leaves_eight()
    {
        Stock.Reset(10);
        (await Stock.TakeAsync(2)).Should().Be(8);
    }
}

[Resource("stock")]
public partial class RestockTests
{
    [VerifyTest]
    public async Task Taking_five_leaves_five()
    {
        Stock.Reset(10);
        (await Stock.TakeAsync(5)).Should().Be(5);
    }
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L143-L165' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-collection-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

To run all the tests of a class one at a time, put the class in a schedule group with `MaxParallel = 1`. [Scheduling groups and resources](scheduling-groups-and-resources.md) describes both.

## Tests that must run alone

xunit runs a collection with `DisableParallelization = true` after the other tests, with nothing beside it. Use it for tests that change process-wide state:

<!-- snippet: migrate-from-xunit-disable-parallelization-before -->
<a id='snippet-migrate-from-xunit-disable-parallelization-before'></a>
```cs
[CollectionDefinition("tax-rate", DisableParallelization = true)]
public class TaxRateCollection;

[Collection("tax-rate")]
public class TaxTests
{
    [Fact]
    public void Adds_the_tax_rate()
    {
        TaxRate.Percent = 20;
        try
        {
            Assert.Equal(120, TaxRate.WithTax(100));
        }
        finally
        {
            TaxRate.Percent = 0;
        }
    }
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L165-L186' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-disable-parallelization-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Put `[NotInParallel]` on each class of the collection. Its tests start after every other test has finished, run one at a time, and no other test starts while they run, as xunit runs the collection:

<!-- snippet: migrate-from-xunit-disable-parallelization-after -->
<a id='snippet-migrate-from-xunit-disable-parallelization-after'></a>
```cs
[NotInParallel]
public partial class TaxTests
{
    [VerifyTest]
    public void Adds_the_tax_rate()
    {
        TaxRate.Percent = 20;
        try
        {
            TaxRate.WithTax(100).Should().Be(120);
        }
        finally
        {
            TaxRate.Percent = 0;
        }
    }
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L167-L185' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-disable-parallelization-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[NotInParallel]` is the short form of `[ScheduleGroup("not-in-parallel", MaxParallel = 1, Exclusive = true)]`. It needs no `[RunAfter]`, and a group added later does not run beside it. [Scheduling groups and resources](scheduling-groups-and-resources.md#run-a-test-with-nothing-beside-it) describes `[NotInParallel]`, and [Run a group alone](scheduling-groups-and-resources.md#run-a-group-alone) the long form with a name of its own.

## Traits

<!-- snippet: migrate-from-xunit-trait-before -->
<a id='snippet-migrate-from-xunit-trait-before'></a>
```cs
[Fact]
[Trait("Speed", "Fast")]
public void Unknown_code_keeps_the_total()
{
    Assert.Equal(100, Pricing.Discounted(100, "NONE"));
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L41-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-trait-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-trait-after -->
<a id='snippet-migrate-from-xunit-trait-after'></a>
```cs
[VerifyTest]
[Trait("Speed", "Fast")]
public void Unknown_code_keeps_the_total()
{
    Pricing.Discounted(100, "NONE").Should().Be(100);
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L42-L49' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-trait-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A trait named `Category` has a short form, `[Category(name)]`, which is `[Trait("Category", name)]`. `Categories = ["A"]` on a `[Row]` is `Traits = new[] { "Category=A" }`.

`dotnet test --filter "Speed=Fast"` selects the test in both projects, with the VSTest filter syntax that xunit.v3 takes. `--vg-filter "trait:Speed=Fast"` selects it in the VerificationGlue.Tests project. [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md#select-tests-with---filter) shows both syntaxes and how `--filter` differs from xunit.v3.

## Fixtures

A class fixture becomes a container that the class shares. [Containers and scopes](containers-and-scopes.md#share-a-container-across-a-class-or-the-assembly) shows `[Container<T>(Scope = ContainerScope.Class)]`. The runner disposes a test class instance that it created, as xunit does. [Test lifecycle](test-lifecycle.md#who-disposes-what) lists who disposes what.

## Async setup with IAsyncLifetime

A test class that implements xunit's `IAsyncLifetime` implements `IAsyncInitializer` and `IAsyncDisposable` instead. `IAsyncInitializer.InitializeAsync` returns `ValueTask`, as xunit v3's does, so the body moves unchanged. The runner awaits it before each test, after it creates the class, as xunit does.

<!-- snippet: migrate-from-xunit-async-lifetime-before -->
<a id='snippet-migrate-from-xunit-async-lifetime-before'></a>
```cs
public class PriceListTests : IAsyncLifetime
{
    private PriceList _prices = null!;

    public async ValueTask InitializeAsync() => _prices = await PriceList.LoadAsync();

    public ValueTask DisposeAsync() => _prices.DisposeAsync();

    [Fact]
    public void Pen_costs_two()
    {
        Assert.Equal(2, _prices["pen"]);
    }
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L124-L139' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-async-lifetime-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

becomes:

<!-- snippet: migrate-from-xunit-async-lifetime-after -->
<a id='snippet-migrate-from-xunit-async-lifetime-after'></a>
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
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L126-L141' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-async-lifetime-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

When `InitializeAsync` throws, the test fails with that exception and the runner still disposes the instance. [Test lifecycle](test-lifecycle.md#async-setup) shows where the setup runs among the other steps.

## Skipped tests

A test that calls `Skip` stops there and is reported as skipped with its reason. Replace each `Assert.Skip` call with the `Skip` call of the same form. Do not replace it with an early `return`, because a test that returns is reported as passed.

`Assert.SkipUnless` becomes `Skip.Unless`:

<!-- snippet: migrate-from-xunit-skip-unless-before -->
<a id='snippet-migrate-from-xunit-skip-unless-before'></a>
```cs
[Fact]
public void Refunds_through_the_sandbox()
{
    var url = Sandbox.Url;
    Assert.SkipUnless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
    Assert.StartsWith("https://", url);
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L53-L61' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-skip-unless-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-skip-unless-after -->
<a id='snippet-migrate-from-xunit-skip-unless-after'></a>
```cs
[VerifyTest]
public void Refunds_through_the_sandbox()
{
    var url = Sandbox.Url;
    Skip.Unless(url is not null, "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.");
    url.Should().StartWith("https://");
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L54-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-skip-unless-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Skip.Unless` tells the compiler that the condition holds after the call, so `url` is not null on the next line.

`Assert.SkipWhen` becomes `Skip.When`:

<!-- snippet: migrate-from-xunit-skip-when-before -->
<a id='snippet-migrate-from-xunit-skip-when-before'></a>
```cs
[Fact]
public void Writes_unix_line_endings()
{
    Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows writes CRLF line endings.");
    Assert.Equal("\n", Environment.NewLine);
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L63-L70' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-skip-when-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-skip-when-after -->
<a id='snippet-migrate-from-xunit-skip-when-after'></a>
```cs
[VerifyTest]
public void Writes_unix_line_endings()
{
    Skip.When(OperatingSystem.IsWindows(), "Windows writes CRLF line endings.");
    Environment.NewLine.Should().Be("\n");
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L64-L71' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-skip-when-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Assert.Skip` becomes `Skip.Test`:

<!-- snippet: migrate-from-xunit-skip-before -->
<a id='snippet-migrate-from-xunit-skip-before'></a>
```cs
[Fact]
public void Pays_with_a_gift_card()
{
    Assert.Skip("Gift cards are not supported yet.");
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L72-L78' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-skip-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-skip-after -->
<a id='snippet-migrate-from-xunit-skip-after'></a>
```cs
[VerifyTest]
public void Pays_with_a_gift_card()
{
    Skip.Test("Gift cards are not supported yet.");
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L73-L79' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-skip-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

xunit's `Skip`, `SkipWhen`, `SkipUnless` and `SkipType` properties of `[Fact]` become attributes. `[Skip(reason)]` always skips. A `SkipWhen` or `SkipUnless` property names a static `bool` property of the test class or of `SkipType`. Move that property into a class of its own and name it `Skip`. Then `SkipWhen` becomes `[SkipWhen<T>(reason)]` and `SkipUnless` becomes `[RunWhen<T>(reason)]`, which skips when `T` answers false. A platform check becomes a shipped condition such as `OnWindows`:

<!-- snippet: migrate-from-xunit-fact-skip-before -->
<a id='snippet-migrate-from-xunit-fact-skip-before'></a>
```cs
public class SkippedFactTests
{
    public static bool HasSandbox => Sandbox.Url is not null;

    [Fact(Skip = "Store credit is not supported yet.")]
    public void Pays_with_store_credit()
    {
    }

    [Fact(Skip = "Set PAYMENTS_SANDBOX_URL to run the sandbox tests.", SkipUnless = nameof(HasSandbox))]
    public void Charges_through_the_sandbox()
    {
        Assert.StartsWith("https://", Sandbox.Url);
    }

    [Fact(Skip = "Windows writes CRLF line endings.", SkipType = typeof(Platforms), SkipWhen = nameof(Platforms.IsWindows))]
    public void Writes_unix_line_endings_to_the_receipt()
    {
        Assert.Equal("\n", Environment.NewLine);
    }
}

public static class Platforms
{
    public static bool IsWindows => OperatingSystem.IsWindows();
}
```
<sup><a href='/samples/MigrateFromXunit/Before/CheckoutTests.cs#L81-L108' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-fact-skip-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-fact-skip-after -->
<a id='snippet-migrate-from-xunit-fact-skip-after'></a>
```cs
public partial class SkippedFactTests
{
    [VerifyTest]
    [Skip("Store credit is not supported yet.")]
    public void Pays_with_store_credit()
    {
    }

    [VerifyTest]
    [RunWhen<HasSandbox>("Set PAYMENTS_SANDBOX_URL to run the sandbox tests.")]
    public void Charges_through_the_sandbox()
    {
        Sandbox.Url.Should().StartWith("https://");
    }

    [VerifyTest]
    [SkipWhen<OnWindows>("Windows writes CRLF line endings.")]
    public void Writes_unix_line_endings_to_the_receipt()
    {
        Environment.NewLine.Should().Be("\n");
    }
}

public sealed class HasSandbox
{
    public static bool Skip => Sandbox.Url is not null;
}
```
<sup><a href='/samples/MigrateFromXunit/After/CheckoutTests.cs#L82-L110' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-fact-skip-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The runner asks these conditions before it creates the test's scopes, so a skipped test costs nothing. [Skip a test](skip-a-test.md) shows every form.

The console prints the reason under the test's name, and the TRX file gives the test the outcome `NotExecuted` with the reason as its message. A failure beats a skip. A check that failed before the skip, or a failure while the runner disposes the test, reports the test as failed. [Test lifecycle](test-lifecycle.md#skip-a-test) gives the rules.

## Explicit tests

xunit's `Explicit = true` on `[Fact]` or `[Theory]` becomes `[Explicit]` on the method. `[Explicit]` can also go on a class, which makes each of its tests explicit:

```cs
[Fact(Explicit = true)]
public void Rebuilds_the_search_index() => Assert.True(SearchIndex.Rebuild() > 0);
```

becomes:

```cs
[VerifyTest]
[Explicit]
public void Rebuilds_the_search_index() => SearchIndex.Rebuild().Should().BeGreaterThan(0);
```

A run with no filter leaves the test out, and running the test alone in an IDE runs it, as in xunit. xunit's `--explicit on` and `--explicit only` have no equivalent. A filter runs the test when it names the test by its ID, by its exact name or by an exact trait value. A wildcard or a `~` condition does not. [Explicit tests](ci-setup-with-trx-and-retries.md#explicit-tests) lists each filter that names a test.

## Keep xunit's Assert

The `xunit.v3.assert` package holds `Assert` without the xunit runner. Reference it at the version of `xunit.v3` you used, to keep the `Assert` calls unchanged. This repository's `test/Directory.Build.props` does so, with the version in `Directory.Packages.props`:

<!-- snippet: migrate-from-xunit-keep-assert -->
<a id='snippet-migrate-from-xunit-keep-assert'></a>
```props
<PackageReference Include="xunit.v3.assert" />
```
<sup><a href='/test/Directory.Build.props#L59-L61' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-keep-assert' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The package does not include `Record`. [Replace Record.Exception](#replace-recordexception) shows what to write in its place.

`Assert` is in the `Xunit` namespace, so keep `using Xunit;`. A failed `Assert` fails the test as it did on xunit. To move the checks to fluent checks later, follow [Migrate from xunit Assert](migrate-from-xunit-assert.md).

A shared helper that throws when its check fails, such as `AssertRoundTrips(value)`, is a check that VerificationGlue.Tests cannot see inside. Add `[CountsAsCheck]` to the helper rather than `[AllowNoChecks]` to its tests. [VGT0021](../diagnostics/VGT0021.md) then counts a call to it as a check, and the runner does not mark a test whose only check is that call. A CsCheck property whose predicate returns `bool`, such as `Gen.Int.Sample(x => x >= 0)`, counts with no attribute.

### Replace Record.Exception

`Record.Exception` and `Record.ExceptionAsync` are in `xunit.v3.extensibility.core`, so a project that keeps only `xunit.v3.assert` reports CS0103 for each use. The replacement depends on what the test expects.

When the test expects that nothing is thrown, use `NotThrow` on an `Action` and `NotThrowAsync` on a `Func<Task>`. Both are fluent checks, so the file needs `using VerificationGlue.Fluent;`:

<!-- snippet: migrate-from-xunit-record-none-before -->
<a id='snippet-migrate-from-xunit-record-none-before'></a>
```cs
[Fact]
public void Accepts_a_code() =>
    Assert.Null(Record.Exception(() => Coupon.Check("SAVE10")));

[Fact]
public async Task Accepts_a_code_async() =>
    Assert.Null(await Record.ExceptionAsync(() => Coupon.CheckAsync("SAVE10")));
```
<sup><a href='/samples/MigrateFromXunit/Before/RecordTests.cs#L8-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-record-none-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-record-none-after -->
<a id='snippet-migrate-from-xunit-record-none-after'></a>
```cs
[VerifyTest]
public void Accepts_a_code()
{
    Action check = () => Coupon.Check("SAVE10");
    check.Should().NotThrow();
}

[VerifyTest]
public async Task Accepts_a_code_async()
{
    Func<Task> check = () => Coupon.CheckAsync("SAVE10");
    await check.Should().NotThrowAsync();
}
```
<sup><a href='/samples/MigrateFromXunit/After/RecordTests.cs#L10-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-record-none-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

When the test expects an exception, use `ThrowsExactly<T>` or `ThrowsExactlyAsync<T>`. They return the exception. The file needs `using static VerificationGlue.VerifySyntax;`:

<!-- snippet: migrate-from-xunit-record-expected-before -->
<a id='snippet-migrate-from-xunit-record-expected-before'></a>
```cs
[Fact]
public void Rejects_a_space()
{
    var error = Record.Exception(() => Coupon.Check("SAVE 10"));

    Assert.IsType<FormatException>(error);
    Assert.Equal("'SAVE 10' contains a space.", error.Message);
}

[Fact]
public async Task Rejects_a_space_async()
{
    var error = await Record.ExceptionAsync(() => Coupon.CheckAsync("SAVE 10"));

    Assert.IsType<FormatException>(error);
    Assert.Equal("'SAVE 10' contains a space.", error.Message);
}
```
<sup><a href='/samples/MigrateFromXunit/Before/RecordTests.cs#L18-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-record-expected-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-record-expected-after -->
<a id='snippet-migrate-from-xunit-record-expected-after'></a>
```cs
[VerifyTest]
public void Rejects_a_space()
{
    var error = ThrowsExactly<FormatException>(() => Coupon.Check("SAVE 10"));

    error.Message.Should().Be("'SAVE 10' contains a space.");
}

[VerifyTest]
public async Task Rejects_a_space_async()
{
    var error = await ThrowsExactlyAsync<FormatException>(() => Coupon.CheckAsync("SAVE 10"));

    error.Message.Should().Be("'SAVE 10' contains a space.");
}
```
<sup><a href='/samples/MigrateFromXunit/After/RecordTests.cs#L26-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-record-expected-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`ThrowsExactly<T>` passes only for exactly `T`, as `Assert.IsType<T>` does. Where the test used `Assert.IsAssignableFrom<T>` or `Assert.NotNull` on the exception, use `Throws<T>` or `ThrowsAsync<T>`, which also pass for a type derived from `T`.

When some data rows throw and others do not, use a try/catch that keeps the exception, or null when nothing is thrown:

<!-- snippet: migrate-from-xunit-record-rows-before -->
<a id='snippet-migrate-from-xunit-record-rows-before'></a>
```cs
[Theory]
[InlineData("SAVE10", null)]
[InlineData("SAVE 10", "'SAVE 10' contains a space.")]
public void Checks_each_code(string code, string? message)
{
    var error = Record.Exception(() => Coupon.Check(code));

    Assert.Equal(message, error?.Message);
}
```
<sup><a href='/samples/MigrateFromXunit/Before/RecordTests.cs#L38-L48' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-record-rows-before' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: migrate-from-xunit-record-rows-after -->
<a id='snippet-migrate-from-xunit-record-rows-after'></a>
```cs
[VerifyTest]
[Row("SAVE10", null)]
[Row("SAVE 10", "'SAVE 10' contains a space.")]
public void Checks_each_code(string code, string? message)
{
    Exception? error = null;
    try
    {
        Coupon.Check(code);
    }
    catch (Exception thrown)
    {
        error = thrown;
    }

    (error?.Message).Should().Be(message);
}
```
<sup><a href='/samples/MigrateFromXunit/After/RecordTests.cs#L44-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-record-rows-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

For `Record.ExceptionAsync`, await the call inside the `try`, as `Checks_each_code_async` in [`After/RecordTests.cs`](../../samples/MigrateFromXunit/After/RecordTests.cs) does.

## Move with VerificationGlue.Migrate

The `VerificationGlue.Migrate` package has a code fix for [VGT0023](../diagnostics/VGT0023.md) that writes the attributes of each test as the table in [What changes](#what-changes) shows. Run these commands in the directory of the test project:

```shell
dotnet remove package xunit.v3
dotnet add package VerificationGlue.Tests
dotnet add package xunit.v3.extensibility.core --version <your xunit.v3 version>
dotnet add package xunit.v3.assert --version <your xunit.v3 version>
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGT0023 --severity info
```

The first two commands swap the runner, as [Change the project](#change-the-project) shows. Remove the `OutputType` too. `xunit.v3.extensibility.core` holds `[Fact]`, `[Theory]` and `[InlineData]` without the xunit runner, so the project builds while you convert it. `xunit.v3.assert` keeps `Assert`, as [Keep xunit's Assert](#keep-xunits-assert) describes. Leave it out when the tests use no `Assert`.

`dotnet format analyzers` applies the fix to each test that VGT0023 reports. Fix all in the IDE does the same while the package is referenced. The fix writes these attributes:

| xunit v3 | VerificationGlue.Tests |
|---|---|
| `[Fact]` | `[VerifyTest]` |
| `[Theory]` with `[InlineData]` | `[VerifyTest]` with `[Row]` |
| `Skip = reason` on `[Fact]` or `[Theory]` | `[Skip(reason)]` |
| `Explicit = true` on `[Fact]` or `[Theory]` | `[Explicit]` |
| `Timeout = n` on `[Fact]` or `[Theory]` | `[TimeLimit(n)]` |
| `Skip`, `TestDisplayName` and `Traits = ["Name", "Value"]` on `[InlineData]` | `Skip`, `DisplayName` and `Traits = new[] { "Name=Value" }` on `[Row]` |
| `Traits = ["Category", "A"]` on `[InlineData]` | `Categories = ["A"]` on `[Row]`, next to `Traits` for the traits with other names |
| `[Trait("Category", name)]` on the method or the class | `[Category(name)]` |
| `[Trait(name, value)]` | `[Trait(name, value)]` |

The fix adds `using VerificationGlue.Tests;` when the file does not have it from a using directive or a global using. It removes `using Xunit;` only when nothing else in the file binds to it. A file that calls `Assert` keeps it, because `Assert` is in the `Xunit` namespace.

The fix does not change a test that has an attribute it cannot rewrite. The test keeps its attributes and its VGT0023. These attributes and properties stop the fix:

- `[MemberData]` and `[ClassData]`. [Rows from a member](#rows-from-a-member) shows how to write them with `[RowSource]`.
- `DisplayName` on `[Fact]` or `[Theory]`, because `[VerifyTest]` has no display name.
- `SkipWhen`, `SkipUnless` and `SkipType`. [Skipped tests](#skipped-tests) shows how to write them with `[SkipWhen<T>]` and `[RunWhen<T>]`.
- `Explicit`, `Timeout`, `Label`, `SkipWhen`, `SkipUnless` and `SkipType` on `[InlineData]`, and `Traits` that are not constant strings in pairs.
- Any other xunit attribute or property on the method, and an attribute class that derives from an xunit attribute, such as a `[SlowFact]` of your own.

The fix changes only the attributes of a test method. Change `ITestOutputHelper`, `IClassFixture<T>`, `[Collection]` and `IAsyncLifetime` by hand, as the sections above show.

While the project references `xunit.v3.extensibility.core`, `Trait` and `TestContext` name a type of both `Xunit` and `VerificationGlue.Tests`. In a file that keeps `using Xunit;`, the fix writes each `[Trait]` as `[VerificationGlue.Tests.Trait]`. xunit has no `[Category]`, so the fix writes `[Category]` as it is. It does not change a use of `TestContext`, so the file reports CS0104 for each one until you remove the package.

Write the tests that still report VGT0023 by hand.

Replace each `Record.Exception` and `Record.ExceptionAsync` before you remove `xunit.v3.extensibility.core`, as [Replace Record.Exception](#replace-recordexception) shows. That package holds `Record`, so the build passes until you remove it and no warning names these calls.

When the build reports no VGT0023 and no test uses `Record`, remove both packages:

```shell
dotnet remove package xunit.v3.extensibility.core
dotnet remove package VerificationGlue.Migrate
```

## Moving a large project

This repository moved its `.Specs` projects to `VerificationGlue.Tests` one project at a time, and kept `Assert` through `xunit.v3.assert`. `test/Directory.Build.props` adds the package and the references to every `.Specs` project. `test/VerificationGlue.Tests.Specs` stays on xunit v3, because a runner cannot be the only check of itself.

The conformance suites of `VerificationGlue` and `VerificationGlue.Mocks` also run on xunit v3 in CI, so a defect in `VerificationGlue.Tests` cannot hide a defect in those packages. `dotnet test -p:SpecsRunner=xunit` builds such a project against `test/XunitShim.cs`, which gives `[VerifyTest]`, `[Row]` and `[RowSource]` to xunit.

## Next

- [Getting started with VerificationGlue.Tests](getting-started-tests.md)
- [Data rows](data-rows.md)
- [Scheduling groups and resources](scheduling-groups-and-resources.md)
- [Migrate from xunit Assert](migrate-from-xunit-assert.md)
