# Data rows

At the end of this page you can run one test method with several sets of values, from literal rows, from every combination of listed values, or from a source that the runner reads at discovery. You can also run every test of a class once for each set of constructor values. You can find each row's result, run one row on its own, and retry it in a fresh process.

## One test per row

Put a `[Row]` attribute on a `[VerifyTest]` method for each set of values. The generator registers one test per row:

<!-- snippet: tests-literal-rows -->
<a id='snippet-tests-literal-rows'></a>
```cs
[VerifyTest]
[Row(2, 10, 20)]
[Row(3, 5, 15)]
public void Totals(int qty, int price, int expected) => Pricing.Total(qty, price).Should().Be(expected);
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L22-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-literal-rows' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test explorer and the TRX report show two results:

```text
Totals(qty: 2, price: 10, expected: 20)
Totals(qty: 3, price: 5, expected: 15)
```

Each row is its own test. It gets its own test scope, its own container and its own result.

## Rows and other parameters

The values of a row go to the method's first parameters, in order. The other parameters come from the usual sources in [Parameters and where they come from](test-parameters.md), such as the container or the built-in values:

<!-- snippet: tests-row-and-other-parameters -->
<a id='snippet-tests-row-and-other-parameters'></a>
```cs
[VerifyTest]
[Row("SAVE10", 90)]
[Row("HALF", 50)]
public void Discounts(string code, int expected, ITestOutput output)
{
    output.WriteLine($"Applying {code} to 100");
    Pricing.Discounted(100, code).Should().Be(expected);
}
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L47-L56' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-row-and-other-parameters' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The display name lists only the values from the row: `Discounts(code: "SAVE10", expected: 90)`.

## Value types

A value must convert to its parameter type the way C# converts it without a cast. An `int` value fits a `long` or `double` parameter, and an `int` that is in range fits a `byte` or `short` parameter. `null` fits a reference type or a nullable value type. A value that does not fit, or a row with more values than the method has parameters, fails the build with [VGT0002](../diagnostics/VGT0002.md).

Attribute arguments cannot be `decimal`, but a whole number fits a `decimal` parameter: `[Row(2, 10)]` gives `price` the value `10m` in `Totals(int qty, decimal price)`. For a fraction, pass a `string` and parse it in the test. A `double` value does not fit a `decimal` parameter, because C# needs a cast for that conversion.

## Test IDs

A row's test ID is the method's ID followed by the row's values with their types:

```text
TestsDataRows.PricingTests.Totals(System.Int32,System.Int32,System.Int32)#row(System.Int32:2,System.Int32:10,System.Int32:20)
```

The ID comes from the values, not from the row's position. Adding a row, removing another, or moving rows keeps the ID of every row whose values did not change. A retry, a filter or a test explorer's history therefore finds the same row.

Two rows with the same values get the same ID plus an occurrence number. The second copy ends with `#2`, the third with `#3`.

## Run one row

Pass a row's test ID to `--filter-uid`:

```sh
dotnet run --project TestsDataRows -- --filter-uid "TestsDataRows.PricingTests.Totals(System.Int32,System.Int32,System.Int32)#row(System.Int32:3,System.Int32:5,System.Int32:15)"
```

Only that row runs. Its container is built and disposed, and the other rows build nothing.

## A row's own name, skip reason and traits

A `[Row]` takes four named properties. Each applies to that row only, and the other rows of the test are not affected:

<!-- snippet: tests-row-metadata -->
<a id='snippet-tests-row-metadata'></a>
```cs
[VerifyTest]
[Row(2, 10, DisplayName = "a small order")]
[Row(0, 10, Skip = "zero quantity is not decided yet")]
[Row(500, 10, Traits = new[] { "Size=Bulk" }, Categories = ["Slow"])]
public void Charges(int qty, int price) => Pricing.Total(qty, price).Should().BeGreaterThan(0);
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L29-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-row-metadata' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `DisplayName` is the name a test explorer and the TRX report show for the row. It replaces the name that the test's name formatter writes, so the first row shows as `a small order`.
- `Skip` is the reason the row is skipped. The runner reports the row as skipped with this reason before it creates any scope or container for it. The other rows run.
- `Traits` adds traits to the row, each written `"Name=Value"`. They add to the `[Trait]` attributes of the class and the method, so a trait filter can select one row. `--vg-filter "trait:Size=Bulk"` or `--filter "Size=Bulk"` runs only the third row. A trait without `=` or without a name fails the build with [VGT0002](../diagnostics/VGT0002.md).
- `Categories` adds categories to the row. Each is the trait `Category=value`, as `[Category]` on a test is, so `Categories = ["Slow"]` is `Traits = new[] { "Category=Slow" }`. `--vg-filter "trait:Category=Slow"` or `--filter "Category=Slow"` runs only the third row. A null category fails the build with [VGT0002](../diagnostics/VGT0002.md).

None of the four is part of the test ID. A row keeps its ID when you add, change or remove its display name, skip reason, traits or categories. Two rows with the same values and a different display name, skip reason, traits or categories fail the build with [VGT0001](../diagnostics/VGT0001.md), because only their order would tell their IDs apart. Keep one of the rows.

A `TestRow` from a [data source attribute](#rows-from-a-data-source-attribute) has `DisplayName`, `Skip` and `Traits`. Its `Traits` is a list of name and value pairs:

<!-- snippet: tests-test-row-metadata -->
<a id='snippet-tests-test-row-metadata'></a>
```cs
/// <summary>Gives one row per region. Each row sets one of DisplayName, Skip and Traits.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RegionsAttribute : Attribute, ITestDataSource
{
    public async IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context)
    {
        await Task.Yield();
        yield return new TestRow("eu") { DisplayName = "ships to Europe" };
        yield return new TestRow("mars") { Skip = "no route to mars yet" };
        yield return new TestRow("us") { Traits = [new("Market", "Home")] };
    }
}
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L125-L138' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-test-row-metadata' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Every combination of values

Put `[Values]` on a parameter to list its values. The generator registers one test for each combination of the values of the parameters that have `[Values]`:

<!-- snippet: tests-values -->
<a id='snippet-tests-values'></a>
```cs
[VerifyTest]
public void Labels([Values(1, 100)] int amount, [Values("EUR", "USD")] string currency) =>
    Pricing.Label(amount, currency).Should().EndWith(currency);
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L37-L41' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-values' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Two parameters with two values each give four results:

```text
Labels(amount: 1, currency: "EUR")
Labels(amount: 1, currency: "USD")
Labels(amount: 100, currency: "EUR")
Labels(amount: 100, currency: "USD")
```

A combination is a row. It has the test ID and the display name that a `[Row]` with the same values has, so `Labels(amount: 100, currency: "USD")` has this ID:

```text
TestsDataRows.PricingTests.Labels(System.Int32,System.String)#row(System.Int32:100,System.String:"USD")
```

Adding a value, removing one or reordering a list keeps the ID of every other combination. A value must fit its parameter by the rules of [Value types](#value-types). A value that does not fit fails the build with [VGT0002](../diagnostics/VGT0002.md), and none of the method's combinations is registered.

`[Values]` with no values works on a `bool` and on an enum. A `bool` takes `false` and `true`. An enum takes the value of each member, in declaration order, and a member that has the value of an earlier member adds no combination. A nullable `bool` or enum also takes `null`. On a parameter of another type, `[Values]` with no values is VGT0002.

The parameters with `[Values]` come first, because the values of a row go to the method's first parameters. The parameters after them come from the usual sources. A parameter without `[Values]` before one with it is VGT0002.

`[Values]` and `[Row]` can be on the same method, and the test runs the rows of both. A combination with the values of a `[Row]` is an identical row, so it gets `#2`. Write single cases that matter as `[Row]` attributes, and use `[Values]` when every combination is worth a test. More than 1,000 combinations for one method is warning [VGT0019](../diagnostics/VGT0019.md). The build still registers each one.

## Rows on a test class

Put `[Row]` on the class to give values to its constructor. Every test of the class runs once for each class row:

<!-- snippet: tests-class-rows -->
<a id='snippet-tests-class-rows'></a>
```cs
[Row("EUR")]
[Row("USD")]
public partial class LabelTests(string currency)
{
    [VerifyTest]
    public void Ends_with_the_currency() => Pricing.Label(5, currency).Should().EndWith(currency);

    [VerifyTest]
    [Row(1)]
    [Row(100)]
    public void Starts_with_the_amount(int amount) => Pricing.Label(amount, currency).Should().StartWith($"{amount} ");
}
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L166-L179' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-class-rows' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Two class rows and two tests, one of them with two rows of its own, give six results:

```text
Ends_with_the_currency [currency: "EUR"]
Ends_with_the_currency [currency: "USD"]
Starts_with_the_amount(amount: 1) [currency: "EUR"]
Starts_with_the_amount(amount: 100) [currency: "EUR"]
Starts_with_the_amount(amount: 1) [currency: "USD"]
Starts_with_the_amount(amount: 100) [currency: "USD"]
```

The values of a class row go to the first parameters of the constructor that the runner calls, in order. The other constructor parameters come from the usual sources in [Parameters and where they come from](test-parameters.md). A value must fit its parameter by the rules of [Value types](#value-types). A value that does not fit, a row with more values than the constructor has parameters, or a class row on a static class fails the build with [VGT0002](../diagnostics/VGT0002.md), and no test of that class row is registered.

The class row's values follow the method part of the test ID, in a `#class-row(...)` segment. A test with rows of its own adds its `#row(...)` segment after it:

```text
TestsDataRows.LabelTests.Ends_with_the_currency()#class-row(System.String:"EUR")
TestsDataRows.LabelTests.Starts_with_the_amount(System.Int32)#class-row(System.String:"USD")#row(System.Int32:100)
```

The class row keeps its ID when you add, remove or reorder other class rows. Two identical class rows get `#2` after the class segment, as identical rows do. Pass one of these IDs to `--filter-uid` to run one test of one class row. A retry in a fresh process runs the same class row again.

Each class row has a class scope of its own, with the ID `TestsDataRows.LabelTests#class-row(System.String:"EUR")`. A container shared with `Scope = Class` and a value that a listener stores in the class scope reach only the tests of that class row. A static test of the class also runs once for each class row, in that class row's scope. The runner always creates a class with class rows through its constructor, and never takes it from the container.

A class `[Row]` takes `DisplayName`, `Skip`, `Traits` and `Categories`, which apply to every test of the class row. `DisplayName` replaces the values in the square brackets, as in `Ends_with_the_currency [Euro]`. `Skip` skips each test of the class row, and `Traits` and `Categories` add to each one. Two class rows with the same values and a different display name, skip reason, traits or categories fail the build with [VGT0001](../diagnostics/VGT0001.md). A method row's `DisplayName` is followed by the class row, as in `a small order [currency: "EUR"]`. Class rows are read from the class itself. A `[Row]` on a base class does not apply to a derived class.

## Rows from a member

`[RowSource(nameof(Member))]` takes the rows from a static member of the test class. The member is a method, a property or a field. A method takes no arguments unless the attribute passes them, as [the next section](#rows-from-another-type-with-arguments) shows. The member returns `IEnumerable<T>` or `IAsyncEnumerable<T>`, where `T` is a tuple of the values of the method's first parameters:

<!-- snippet: tests-row-source -->
<a id='snippet-tests-row-source'></a>
```cs
public static IEnumerable<(int Qty, int Price, int Expected)> Orders() =>
[
    (1, 4, 4),
    (6, 2, 12),
];

[VerifyTest]
[RowSource(nameof(Orders))]
public void Order_totals(int qty, int price, int expected) => Pricing.Total(qty, price).Should().Be(expected);
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L58-L68' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-row-source' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The runner reads the member at discovery, and each row is its own test, as with `[Row]`. The generator writes a typed call to the member, so the call needs no reflection. A member with a single value per row can return `IEnumerable<int>` or any other element type instead of a tuple.

Each tuple value must convert to its parameter type without a cast. A member that is missing, is not static, is private, or returns rows that do not fit the method fails the build with [VGT0005](../diagnostics/VGT0005.md).

A row with a value that is not `null`, a primitive, a decimal, a string or an enum cannot take its test ID from its values. When the member returns the same rows in the same order in every process, set `DeterministicReplay = true`, and each row takes its ID from its position:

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

When the rows or their order can change between processes, use a [data source attribute](#rows-from-a-data-source-attribute) in place of `[RowSource]`, because only a `TestRow` can set a `Key`. A member whose rows are each one `InvalidCase<T>` or `PairwiseCase<T>` needs neither, because the runner takes the case's `Key`. The build warns about a source that needs one of these with [VGT0026](../diagnostics/VGT0026.md). [Test IDs of runtime rows](#test-ids-of-runtime-rows) gives the rules.

## Rows from another type, with arguments

Set `MemberType` to take the rows from a static member of another type, so several test classes can share one set of rows. Arguments after the member name go to the member, which must then be a method:

<!-- snippet: tests-row-source-shared -->
<a id='snippet-tests-row-source-shared'></a>
```cs
public static class OrderCases
{
    public static IEnumerable<(int Qty, int Price)> Above(int minimum) =>
    [
        (minimum + 1, 3),
        (minimum * 2, 2),
    ];
}

public partial class InvoiceTests
{
    [VerifyTest]
    [RowSource(nameof(OrderCases.Above), 10, MemberType = typeof(OrderCases))]
    public void Bills_large_orders(int qty, int price) => Pricing.Total(qty, price).Should().BeGreaterThan(30);
}

public partial class WarehouseTests
{
    [VerifyTest]
    [RowSource(nameof(OrderCases.Above), 100, MemberType = typeof(OrderCases))]
    public void Splits_bulk_orders(int qty, int price) => qty.Should().BeGreaterThan(100);
}
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L77-L100' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-row-source-shared' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each class gets its own rows: `Bills_large_orders` runs with `Above(10)`, and `Splits_bulk_orders` runs with `Above(100)`. The type can be a static class. The generator writes a typed call such as `OrderCases.Above(10)`, so the call needs no reflection and works under Native AOT.

The rules for the member are those of a member of the test class. The generated code must be able to call it, so a member of another type is `public` or `internal`, and a member of another assembly is `public`. Each argument must convert to its parameter without a cast, as a `[Row]` value does. A method with optional parameters can take fewer arguments, and the generator picks the first overload that takes the arguments. Arguments are constants, because C# accepts nothing else in an attribute. A source that needs other values is a [data source attribute](#rows-from-a-data-source-attribute).

The arguments are not part of a row's test ID, which comes from the row's values or key as [Test IDs of runtime rows](#test-ids-of-runtime-rows) describes. Two sources of one method that give equal rows give identical rows, which get `#2`. A message about a failing source names the attribute with its arguments and its type, such as `[RowSource("Above", 10, MemberType = typeof(TestsDataRows.OrderCases))]`.

## Rows from a data source attribute

An attribute that implements `ITestDataSource` gives rows to the method it is placed on. `GetRowsAsync` returns a `TestRow` for each row. A `TestRow` holds the values of the method's first parameters, an optional `Key`, and the optional [display name, skip reason and traits](#a-rows-own-name-skip-reason-and-traits) of the row:

<!-- snippet: tests-data-source -->
<a id='snippet-tests-data-source'></a>
```cs
/// <summary>Gives one row per stored customer, keyed by the customer's name.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CustomersAttribute : Attribute, ITestDataSource
{
    public async IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context)
    {
        await Task.Yield();
        foreach (var customer in CustomerStore.All())
        {
            yield return new TestRow(customer) { Key = customer.Name };
        }
    }
}
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L109-L123' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-data-source' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Put the attribute on a test method:

<!-- snippet: tests-data-source-usage -->
<a id='snippet-tests-data-source-usage'></a>
```cs
[VerifyTest]
[Customers]
public void Earns_points(Customer customer) => customer.Points.Should().BeGreaterThanOrEqualTo(0);
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L70-L74' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-data-source-usage' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`TestDataContext` names the test method and its parameters, and carries a cancellation token. [Extending VerificationGlue.Tests](extending.md#data-sources) describes the interface.

## Test IDs of runtime rows

The runner computes a runtime row's test ID at discovery, in every process that runs tests. A retry by `Microsoft.Testing.Extensions.Retry` starts a fresh process, which reads the source again. The ID must therefore name the same data in every process, whatever order the source gives its rows in. The runner picks the first of these rules that applies:

1. A row with a `TestRow.Key` takes its ID from the key, such as `#key("ann")`. Each key of a test must be unique. An `ITestDataSource` attribute sets the key. A `[RowSource]` member cannot, except that a row of one `InvalidCase<T>` or `PairwiseCase<T>` takes the `Key` of the case.
2. A row whose values are all `null`, primitives, decimals, strings or enums takes its ID from its values, such as `#row(System.Int32:1,System.Int32:4,System.Int32:4)`. Two rows with the same values get `#2`, `#3`, as literal rows do.
3. A row from a source that declares deterministic replay takes its ID from its position, such as `#index(0)`. Set `DeterministicReplay = true` on `[RowSource]`, or return `true` from `ITestDataSource.DeterministicReplay`, only when the source gives the same rows in the same order in every process.

A row that matches none of these rules fails discovery. A row of records from a database, for example, needs a key, because its position can change between processes.

## A source that fails

The runner never selects different data in place of a row it cannot find. A source fails discovery in these cases:

- It throws while the runner reads it.
- It gives no rows.
- Two of its rows have the same key.
- A row has no key, its values are not all primitives, strings or enums, and the source does not declare deterministic replay.
- A row has more values than the method has parameters, or a value that its parameter cannot take.
- A row has the values of an earlier row of the test but a different `DisplayName`, `Skip` or `Traits`, and neither has a key.
- A row has a trait with no name or a null value.

The test method is then reported once, under its own test ID, as failed with the reason. `--list-tests` exits with code 2. A run selects this failed result when it filters on any of the method's row IDs, so a retry whose source fails in the fresh process reports the failure and runs no row.

## Generic tests

A generic test method runs once for each set of type arguments its rows give it. The generator infers the type arguments of each `[Row]` from its values, as C# infers them for a call with those values:

<!-- snippet: tests-generic-method -->
<a id='snippet-tests-generic-method'></a>
```cs
[VerifyTest]
[Row(1, 2)]
[Row("a", "b")]
public void Swaps<T>(T left, T right)
{
    var (first, second) = (right, left);
    first.Should().Be(right);
    second.Should().Be(left);
}
```
<sup><a href='/samples/TestsDataRows/GenericTests.cs#L8-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-generic-method' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The two rows close the method twice, as `Swaps<int>` and `Swaps<string>`. Each closed form is its own test, with the type arguments in its ID and its display name:

```text
TestsDataRows.SwapTests.Swaps<System.Int32>(T,T)#row(System.Int32:1,System.Int32:2)
TestsDataRows.SwapTests.Swaps<System.String>(T,T)#row(System.String:"a",System.String:"b")
```

The parameter types in the ID stay as declared, with `T`. The display names are `Swaps<Int32>(left: 1, right: 2)` and `Swaps<String>(left: "a", right: "b")`. The registration calls each closed form directly, so generic tests run under Native AOT.

When the values give several types for one type parameter, the generator picks the one that each of them converts to: `[Row(1, 2L)]` closes `Swaps<long>`. A row that infers no type argument, such as `[Row(null)]` for a `T` parameter, or that infers one that breaks a constraint, fails the build with [VGT0002](../diagnostics/VGT0002.md). The generator takes type arguments only from `[Row]` values. A generic method with `[Values]`, a `[RowSource]` or a data source attribute, or with a type parameter that no parameter uses, is not registered, and [VGT0004](../diagnostics/VGT0004.md) says why.

A test of a generic class runs through each closed class that derives from it:

<!-- snippet: tests-generic-class -->
<a id='snippet-tests-generic-class'></a>
```cs
public abstract partial class ParserTests<T>
    where T : IParsable<T>
{
    [VerifyTest]
    public void Parses_seven() => T.Parse("7", null).ToString().Should().Be("7");
}

public partial class Int32ParserTests : ParserTests<int>;
```
<sup><a href='/samples/TestsDataRows/GenericTests.cs#L21-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-generic-class' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Int32ParserTests` runs `Parses_seven` with `T` as `int`, under its own test ID `TestsDataRows.Int32ParserTests.Parses_seven()`. A generic class that no closed class derives from reports VGT0004. A fluent check in a generic method or in a generic class gives the same message as anywhere else.

## Display names

The default name is the method name followed by each row value with its parameter name. A generic method's type arguments follow its name. Strings and characters are in quotes, enums have their type name, and numbers use the invariant culture. A test without rows shows the method name. A class row follows in square brackets, with the constructor's parameter names.

To write other names, add an `ITestNameFormatter` with `[NameFormatter<T>]`. [Extending VerificationGlue.Tests](extending.md#name-formatters) shows one. A row's `DisplayName` wins over the formatter for that row. A formatter gets the class row in `TestNameContext.ClassArguments`, `ConstructorParameters` and `ClassDisplayName`, and `DefaultNameFormatter.FormatClassRow` writes the square brackets. A formatter that leaves the class row out gives the tests of two class rows the same display name. The display name never changes the test ID.

## Next

- [Parameters and where they come from](test-parameters.md)
- [Extending VerificationGlue.Tests](extending.md)
- [Containers and scopes](containers-and-scopes.md)
- [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md)
