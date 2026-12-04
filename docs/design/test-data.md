# Test data and test identity

Status: design. Parent: [tests.md](tests.md). Issues: ipjohnson/VerificationGlue#253 (rows on a test class), ipjohnson/VerificationGlue#260 (tests of a base class), ipjohnson/VerificationGlue#261 (generic tests), ipjohnson/VerificationGlue#268 (a row's display name, skip reason and traits), ipjohnson/VerificationGlue#272 (combined parameter values) and ipjohnson/VerificationGlue#273 (`[RowSource]` on another type, with arguments).

Each of the six issues adds a new way to produce a test from data. This design gives them one identity rule. A test ID is built from the class the test runs on, the method's declared signature, and the data of each dimension in a named segment. No segment comes from a source position, a declaration order or a display name. A segment that does not apply is left out, so every ID that exists today keeps its exact text, with one exception. An `#index` ID of a method with more than one source changes from the source's position to the source's name, as "The rule" explains.

## The rule

A test ID has these parts, in this order:

```text
<class> "." <method> [<class data>] [<method data>]
```

| Part | Text | Example |
|---|---|---|
| Class | The concrete class the test runs on, fully qualified, as `TestDiscovery.TypeName` writes it. A closed generic class carries its type arguments. | `Shop.InMemoryOrderStoreTests`, `Shop.ParserTests<System.Int32>` |
| Method | The method name. For a generic method, its type arguments in angle brackets. Then the declared parameter types in parentheses, with each type parameter written by its name. | `Totals(System.Int32,System.Int32)`, `Swap<System.Int32>(T,T)` |
| Class data | Present when the class has class rows. `#class-row(...)`, `#class-key(...)` or `#class-index(...)`, with the same contents as the method segments below. | `#class-row(System.String:"SqlServer")` |
| Method data | Present when the method has rows. `#row(...)`, `#key(...)` or `#index(...)`, as `RowReader` and `DataSource` write them today, except the `#index` change below. | `#row(System.Int32:2,System.Int32:10)` |

Each data segment takes its contents by the rules of "Naming and identity" in [tests.md](tests.md):

- A literal row, a combination of `[Values]` and a runtime row whose values are all null, primitives, decimals, strings or enums take a value segment. It lists each value with its type, converted to the type of its parameter.
- A runtime row with a `TestRow.Key` takes a key segment, and the key wins over the values.
- A runtime row from a source with `DeterministicReplay` and no key takes an index segment.
- The second and later copies of an identical row get `#2`, `#3` and so on, right after the segment they number. `#class-row(A)#2#row(B)` and `#class-row(A)#row(B)#2` are different tests.

One change applies to index segments. Today `#index(position,index)` holds the source's position among the method's sources when the method has more than one source. This design replaces the position with the source's name, so reordering two sources cannot move an index ID to the other source's rows. The name is the member name for a member of the test's class, `Type.Member` for a member of another type, and the argument list in the form of a value segment when the source takes arguments. An `ITestDataSource` attribute is named by its type name. Two deterministic-replay sources of one method with the same name fail discovery, with a message that asks for keys. The text becomes `#index(OrderCases.Above(System.Int32:100),3)`. A method with one source keeps `#index(3)`.

The generator and the runtime write the segments with one shared builder. Today `RowReader` writes literal segments and `DataSource.ValueIdentity` writes runtime ones, and both write the same `Type:value` text. The builder keeps that text and adds the class part, the method type arguments and the class segments.

### The display name is never part of the ID

The display name comes from `ITestNameFormatter`, from a row's `DisplayName`, or from a fixed name on the test. None of them enters the ID. Changing a display name, a skip reason or a trait never changes an ID.

## The five cases

Each example is in the namespace `Shop`.

### A class row

```csharp
[Row("SqlServer")]
[Row("Postgres")]
public partial class OrderStoreTests(string database)
{
    [VerifyTest]
    public void Saves_an_order()
    {
    }

    [VerifyTest]
    [Row(2)]
    public void Totals(int quantity)
    {
    }
}
```

| Test | ID | Display name |
|---|---|---|
| `Saves_an_order`, first class row | `Shop.OrderStoreTests.Saves_an_order()#class-row(System.String:"SqlServer")` | `Saves_an_order [database: "SqlServer"]` |
| `Saves_an_order`, second class row | `Shop.OrderStoreTests.Saves_an_order()#class-row(System.String:"Postgres")` | `Saves_an_order [database: "Postgres"]` |
| `Totals`, first class row | `Shop.OrderStoreTests.Totals(System.Int32)#class-row(System.String:"SqlServer")#row(System.Int32:2)` | `Totals(quantity: 2) [database: "SqlServer"]` |

The class data follows the method in the ID, so every ID of a test still starts with `Class.Method(...)`. A `FullyQualifiedName` filter, a `Name` filter and the prefix match that selects a failed source by a row's UID work as they do today. The default display name writes the class data in square brackets after the method part, with the constructor's parameter names.

### An inherited test

```csharp
public abstract partial class OrderStoreContract
{
    protected abstract IOrderStore Create();

    [VerifyTest]
    public void Saves_an_order()
    {
    }
}

public partial class InMemoryOrderStoreTests : OrderStoreContract
{
    protected override IOrderStore Create() => new InMemoryOrderStore();
}

public partial class SqlOrderStoreTests : OrderStoreContract
{
    protected override IOrderStore Create() => new SqlOrderStore();
}
```

| Test | ID | Display name |
|---|---|---|
| In the first derived class | `Shop.InMemoryOrderStoreTests.Saves_an_order()` | `Saves_an_order` |
| In the second derived class | `Shop.SqlOrderStoreTests.Saves_an_order()` | `Saves_an_order` |

The class part is the concrete class, not the class that declares the method. The two tests have the same display name, and a test explorer shows each under its own class, because `TestMethodIdentifierProperty` names the concrete class. Moving a test method from a base class to the derived class, or the other way, keeps its ID when the declared parameter types do not change.

### A generic test

```csharp
public partial class SwapTests
{
    [VerifyTest]
    [Row(1, 2)]
    [Row("a", "b")]
    public void Swap_exchanges_the_values<T>(T left, T right)
    {
    }
}

[TypeArguments(typeof(int))]
[TypeArguments(typeof(decimal))]
public partial class ParserTests<T>
{
    [VerifyTest]
    public void Parses()
    {
    }
}
```

| Test | ID | Display name |
|---|---|---|
| Generic method, first row | `Shop.SwapTests.Swap_exchanges_the_values<System.Int32>(T,T)#row(System.Int32:1,System.Int32:2)` | `Swap_exchanges_the_values<Int32>(left: 1, right: 2)` |
| Generic method, second row | `Shop.SwapTests.Swap_exchanges_the_values<System.String>(T,T)#row(System.String:"a",System.String:"b")` | `Swap_exchanges_the_values<String>(left: "a", right: "b")` |
| Generic class, first closed form | `Shop.ParserTests<System.Int32>.Parses()` | `Parses [T: Int32]` |
| Generic class, second closed form | `Shop.ParserTests<System.Decimal>.Parses()` | `Parses [T: Decimal]` |

The parameter types stay as declared, with `T`. Two overloads such as `M<T>(T, int)` and `M<T>(int, T)` would both close to `(System.Int32,System.Int32)` when `T` is `int`, and the declared form keeps their IDs apart. The type arguments sit in the method part, so the key of a runtime row needs to be unique only within one closed form.

A closed derived class, such as `public partial class Int32ParserTests : ParserTests<int>`, is a concrete class with no type parameters. Its tests take the inherited form: `Shop.Int32ParserTests.Parses()`, shown as `Parses`.

In the default display name a type argument is the type's name without its namespace, in C# form, such as `List<Int32>`. The class's type arguments go in the square brackets with the class row values, type arguments first: `Parses [T: Int32, culture: "en-GB"]`.

### A combined row

```csharp
public partial class MoneyTests
{
    [VerifyTest]
    public void Converts([Values(1, 100)] int amount, [Values("EUR", "USD")] string currency)
    {
    }
}
```

| Test | ID | Display name |
|---|---|---|
| First combination | `Shop.MoneyTests.Converts(System.Int32,System.String)#row(System.Int32:1,System.String:"EUR")` | `Converts(amount: 1, currency: "EUR")` |
| Last combination | `Shop.MoneyTests.Converts(System.Int32,System.String)#row(System.Int32:100,System.String:"USD")` | `Converts(amount: 100, currency: "USD")` |

The generator expands the combinations at build time into literal rows. A combination has the ID and the display name that the same values written as `[Row(1, "EUR")]` would have. `[Values]` is the issue's placeholder name.

### A row with a name of its own

```csharp
public partial class OrderTests
{
    [VerifyTest]
    [Row(2, 10, DisplayName = "a small order")]
    [Row(0, 10, Skip = "zero quantity is not decided yet")]
    public void Totals(int quantity, int price)
    {
    }
}
```

| Test | ID | Display name |
|---|---|---|
| The named row | `Shop.OrderTests.Totals(System.Int32,System.Int32)#row(System.Int32:2,System.Int32:10)` | `a small order` |
| The skipped row | `Shop.OrderTests.Totals(System.Int32,System.Int32)#row(System.Int32:0,System.Int32:10)` | `Totals(quantity: 0, price: 10)` |

The ID is the one the row has without `DisplayName`. The row's name replaces what the formatter writes for the method and its row values. Class data still follows it, as in `a small order [database: "SqlServer"]`. A class row's `DisplayName` replaces the contents of the square brackets, as in `Saves_an_order [SQL Server]`.

### All of them together

A test can use several dimensions at once. `Totals` inherited by `SqlOrderStoreTests`, which has the class rows of the first example, has the ID `Shop.SqlOrderStoreTests.Totals(System.Int32)#class-row(System.String:"SqlServer")#row(System.Int32:2)` and the display name `Totals(quantity: 2) [database: "SqlServer"]`.

## Why reordering never moves an ID to other data

An ID is a function of the test's own data, and every ID carries all of that data. The argument for each kind of reordering follows.

**Rows.** A value segment lists every value of the row with its type, and a key segment holds the row's key. Neither depends on where the row is. Inserting, removing or reordering `[Row]` attributes, `[Values]` lists, class rows or the rows a source returns changes no other row's segment. Two rows that differ in any value differ in their segment, so one row's ID can never name another row's values.

**Identical rows.** Only identical rows share a segment, and they are told apart by `#2`, `#3` and so on, which depend on order. Swapping two identical rows maps each ID to the same data. This design makes that hold for row metadata as well. Two literal rows with the same values and a different `DisplayName`, `Skip`, `Traits`, `Explicit` or `TimeLimit` are build error VGT0001. Two such runtime rows fail discovery, as duplicate keys do today. The fix in both cases is a key or one row instead of two.

**Index rows.** An index segment is allowed only for a source that declares `DeterministicReplay`. That source promises the same rows at the same indices in every process. With the change above, the segment names the source instead of its position, so reordering sources keeps each index on its own source.

**Classes.** The class part is the concrete class's name. It does not depend on the order of classes in a file, the order of files, or the order in which the generator meets derived classes. Each concrete class has its own class part, so a base test in two derived classes has two IDs that can never swap.

**Class rows and method rows.** Class data and method data sit in segments with different names. `#class-row(A)#row(B)` and `#class-row(B)#row(A)` are different IDs, so swapping a value between the class and the method gives a new ID rather than an old ID with other data.

**Type arguments.** The type arguments of a generic method come from the values of the row, so they are a function of data that the row segment already carries. The method part repeats them, so the ID also says which closed form runs. Reordering rows does not change any row's type arguments. Reordering `[TypeArguments]` attributes does not change any closed form's class part. Reordering a declaration's type parameters, such as `M<T, U>` to `M<U, T>`, changes the order inside the angle brackets. The row segment keeps the same values, so the new ID cannot equal the old ID of a row with other values.

**Collisions are build errors.** Every class part, method part and literal segment is known at build time. Any two equal IDs that the generator writes are VGT0001. This covers a method that hides an inherited test with `new`. A collision among runtime rows fails discovery. No case lets two tests share an ID quietly.

## Answers to the open questions

### ipjohnson/VerificationGlue#253: rows on a test class

- **The UID of a class row with a method row.** `Class.Method(...)#class-row(...)#row(...)`, as above. Class data comes before method data, and both are named.
- **A class scope and a class-scoped container for each class row.** Each class row has its own class scope and its own class-scoped container. A class row usually picks a provider, and a container or a fixture built for one provider must not reach the tests of another. `TestRunner` keys class scopes by the class part and the class data, instead of by `TestDescriptor.TestClass`. A scope node that fails to dispose takes that key followed by `#class-scope`, such as `Shop.OrderStoreTests#class-row(System.String:"SqlServer")#class-scope`.
- **`[RowSource]` on a class.** It is allowed, with the same identity rules as a method source, in `#class-row`, `#class-key` and `#class-index` segments. The source runs once at discovery in each process, and its rows apply to every test of the class. When the class and the method both have runtime sources, the class's rows expand first. A class source that fails is published as an error node under each test's ID without data, and a UID filter on any row of it selects that node, as for a method source today.
- **Display names.** The class data in square brackets after the method part, as above. `TestNameContext` gains the constructor's parameters, the class row values, the class's type arguments and the method's type arguments, so a custom formatter can write them. A formatter that ignores them gives two class rows the same display name. Their IDs still differ.
- **The analyzers.** VGT0001 reports a duplicate across class and method data. VGT0002 reports a class row value that does not fit the constructor parameter it goes to. The values go to the first parameters of the constructor that the runner calls today, and the rest resolve as usual.
- **A static test in a class with class rows.** It runs once for each class row, with the class data in its ID. Each class row has its own class scope, and the static test runs in it.
- **A derived class.** Class rows are read from the concrete class only, because they go to its constructor. A base class's class rows do not apply to a derived class.
- **Delivered.** Literal class `[Row]` attributes, with the `#class-row` segment and `#2` for identical class rows, a class scope and a class-scoped container for each class row, the display name in square brackets, `TestNameContext.ConstructorParameters`, `ClassArguments` and `ClassDisplayName`, and `DisplayName`, `Skip` and `Traits` on a class row. VGT0002 reports a class row value that does not fit, more values than the constructor has parameters, and a class row on a static class. VGT0001 reports identical class rows whose metadata differs, and names the class followed by the segment. A static test runs once for each class row. A test with a class row always gets its class from the generated constructor call, never from the container. `[RowSource]` on a class, the `#class-key` and `#class-index` segments, and the class's type arguments in `TestNameContext` are not delivered yet.

### ipjohnson/VerificationGlue#260: tests of a base class

- **The test ID and the display name.** The ID has the concrete class in its class part and the declared signature in its method part. The display name is the one the test would have in the base class, and the explorer shows it under the concrete class.
- **A base class in another assembly.** The generator reads the method and its attributes from metadata, as Roslyn gives `AttributeData` for both. The test calls the base method's `__Verified` copy when `VerifyRewriteRules.WillRewrite` finds one with this contract version in that assembly, as it does for any method from another assembly today. Otherwise it calls the method. A metadata method has no source location, so the test's file and line are those of the concrete class's declaration. A `[RowSource]` member of the base that the generated code cannot reach, such as a `protected` or an `internal` member of the other assembly, is VGT0005 with the reason that generated code cannot reach it.
- **Class attributes on the base and the derived class.** The class attributes read from the concrete class out to its bases. The concrete class is the narrowest. A single-valued attribute, such as `[Container<T>]`, `[ScheduleGroup]`, `[NameFormatter<T>]` or `[TimeLimit]`, comes from the narrowest class that has one, after the method and before the assembly. A many-valued attribute, such as `[Trait]`, `[Resource]` or `[SkipWhen<T>]`, applies from every class in the chain, widest first, as the class's and the method's apply today.
- **A test method that the derived class overrides.** It stays one test for each concrete class. The runner calls the method through its virtual slot, so the override's body runs. The method attributes read from the override back to the declaration with `[VerifyTest]`, narrowest first, by the same rule as class attributes. Rows and row sources come from the most derived declaration that has any, and they replace those of the base. A virtual method has no tier 3 copy, so its checks give tier 2 messages.
- **A method that hides an inherited test with `new`.** If both methods have `[VerifyTest]` and the same signature, both IDs are equal, and the build fails with VGT0001.
- **An abstract class with tests and no derived class.** It registers no test, because it has no instance. A `public` abstract class gets no diagnostic, because another assembly can derive from it. A non-public abstract class with no concrete derived class in the compilation gets VGT0004 with the reason that no concrete test class derives from it. The reason "is an instance method of an abstract class" goes away.
- **A concrete base class.** A concrete class with tests runs them itself, and each concrete derived class runs them again under its own name, as NUnit does.
- **A generic base class.** A closed derived class runs its tests under its own name, as in "A generic test".
- **Delivered.** A concrete class registers the instance tests it inherits, with its own name in the ID and in `TestMethodIdentifierProperty`. The registration calls the method through the class that declares it, so a method that hides it with `new` does not run in its place, and an override runs through the virtual slot. Class attributes read from the concrete class out to its bases, by `AttributeUsage`: a base's attribute with `Inherited = false` is left out, and so is one with `AllowMultiple = false` when a narrower class has one. A base class in another assembly works, and its tests take the file and line of the concrete class. An override with its own `[VerifyTest]` replaces the inherited test, and its own attributes and rows apply. An override without `[VerifyTest]` keeps the attributes and rows of the base declaration, so the merge of method attributes along the override chain is not delivered. A static test of a base class runs only in its declaring class. A closed class derived from a generic base runs its tests, as ipjohnson/VerificationGlue#261 delivers.

### ipjohnson/VerificationGlue#261: generic tests

- **Runtime rows.** A `[RowSource]` member returns `IEnumerable<(T1, T2, ...)>` or `IAsyncEnumerable<...>` with types known at build time. The generator closes the method once for each source from those declared types. Under Native AOT each closed method is a call that the generated code names. An `ITestDataSource` attribute returns `object?` values, so it cannot close a generic method, and VGT0004 keeps the reason "is generic, and its data source attribute gives values whose types are known only at run time". This answer extends the issue's proposal from literal rows to typed sources.
- **The type arguments in the test ID and the display name.** In the method part, `Name<System.Int32>(T,T)`, and in the class part, `ParserTests<System.Int32>`. The default display name writes `Name<Int32>(...)` for a method and `[T: Int32]` for a class.
- **Constraints.** The generator infers the type arguments of each row as C# does for a call with those values. A row whose values infer a type argument that breaks a constraint is VGT0002, and the message names the type argument and the constraint. A row whose values infer nothing, such as `null` for a `T` parameter, is VGT0002 with the reason that the type arguments cannot be inferred.
- **Type arguments that no row parameter names.** A type parameter that no row value fixes is VGT0004, with the reason that the row values do not fix it. No attribute supplies a method's type arguments in this design.
- **Generic classes.** A generic class runs through a closed derived class, or through `[TypeArguments(typeof(...))]` on the class, one attribute for each closed form. `[TypeArguments]` is a placeholder name. A generic class with neither keeps the VGT0004 reason "is in the generic type".
- **Tier 3.** `VerifyRewriteRules.WillRewrite` does not copy generic methods or methods of generic types. Their checks give tier 2 messages, and the "Data rows" guide says so.
- **Delivered.** Each literal `[Row]` of a generic method closes it with the type arguments its values infer: from a value for a `T`, `T?` or `T[]` parameter, and the one type that the others convert to when the values give several. The registration calls each closed form directly, so it runs under Native AOT. The ID is `Name<System.Int32>(T,T)#row(...)`, and the default display name is `Name<Int32>(...)`. `TestNameContext.MethodTypeArguments` carries the type arguments. Identical rows are numbered within their closed form. VGT0002 reports a row that infers no type argument, values whose types none of them converts to, and a type argument that breaks a `class`, `struct`, `unmanaged`, `new()` or type constraint. VGT0004 reports a generic method with `[Values]`, a `[RowSource]` or a data source attribute, and a type parameter that no parameter uses. A closed class derived from a generic class runs its instance tests, including a generic method that the base declares, and a generic class that no closed class of the compilation derives from keeps VGT0004, even when it is `public`. A static test of a generic class reports VGT0004. `[TypeArguments]`, closing a generic method from a typed `[RowSource]`, and the class's type arguments in `TestNameContext` are not delivered.

### ipjohnson/VerificationGlue#268: a row's display name, skip reason and traits

- **The test ID.** It keeps coming from the row's values or its key. `DisplayName`, `Skip`, `Traits`, `Explicit` and `TimeLimit` never enter it. Identical rows that differ only in these are VGT0001, as "Identical rows" explains.
- **The properties.** `[Row]` and `TestRow` both gain `DisplayName`, `Skip` and `Traits`. A trait is written `"Name=Value"` in `[Row]`, because an attribute cannot hold a pair, and `TestRow.Traits` is a list of pairs. A row's traits add to the test's traits for that row, so a trait filter can select one row. A row with `Skip` is reported as skipped with its reason before any scope is created, as a `[Skip]` is.
- **A fixed display name for a whole test.** `[VerifyTest(DisplayName = "...")]`. It replaces the method name in the default display name, and the row values still follow it. `TestNameContext` carries it, and a custom formatter decides what to do with it. A row's `DisplayName` wins over it.
- **An explicit row.** The property is `Explicit` on `[Row]` and `TestRow`. What it does follows ipjohnson/VerificationGlue#267, which decides what counts as selected.
- **A time limit for one row.** The property is `TimeLimit`, in milliseconds, on `[Row]` and `TestRow`. It is narrower than the method's limit, as [time-limits-and-attempts.md](time-limits-and-attempts.md) expects.
- **Class rows.** A class `[Row]` takes the same properties. Its `DisplayName` replaces the square brackets' contents, its `Skip` skips every test of that class row, and its traits add to every test of that class row.
- **Delivered.** `DisplayName`, `Skip` and `Traits` on `[Row]` and `TestRow`, with VGT0001 for identical literal rows whose metadata differs and a discovery failure for such runtime rows. A trait in `[Row]` that is not `"Name=Value"` is VGT0002. `[VerifyTest(DisplayName = ...)]`, `Explicit` and `TimeLimit` on a row are not delivered yet. Class rows take `DisplayName`, `Skip` and `Traits`, as ipjohnson/VerificationGlue#253 delivers them. A `[RowSource]` member cannot return `TestRow` elements, so a row with metadata comes from `[Row]` or an `ITestDataSource`.

### ipjohnson/VerificationGlue#272: combined values

- **A cap on combinations.** Above 1,000 combinations for one method, the generator reports a warning with the next free VGT ID and still registers every combination. A user who wants more suppresses the warning.
- **An `enum` or a `bool` with no list.** `[Values]` with no arguments on a `bool` gives `false` and `true`. On an enum it gives each distinct value of the declared members, so an alias of another member adds no row. On a nullable `bool` or enum it adds `null`. On any other type it is VGT0002.
- **Pairwise reduction and ranges.** Not in this design. Either one would produce literal rows that take their IDs from their values, so the identity rule does not stand in the way.
- **A parameter with no values.** It resolves from the container as usual, when every parameter with `[Values]` comes before it. A parameter without values between two parameters with values is VGT0002, because a row's values go to the first parameters.
- **`[Values]` with `[Row]` on one method.** Both give rows, and the test runs each. A combination equal to a `[Row]` is an identical row.
- **A value that does not fit its parameter.** VGT0002, as for `[Row]`.
- **Delivered.** `[Values]` on parameters, with the cap warning as VGT0019, the `bool` and enum lists, VGT0002 for a parameter without values before one with values, and `[Values]` with `[Row]` as above. A `[Values]` that does not fit registers none of the method's combinations. The name `[Values]` is kept.

### ipjohnson/VerificationGlue#273: `[RowSource]` on another type, with arguments

- **The form.** `[RowSource(nameof(T.Member), arguments..., MemberType = typeof(T))]`, and `[RowSource(nameof(Member), arguments...)]` for the test's own class. The generator writes a typed call to the member, with no reflection. An earlier draft proposed `[RowSource<T>]`. C# does not accept a static class as a type argument (CS0718), and shared rows usually live in a static class, so the delivered form is xunit's `MemberType` property.
- **A member that the generated code cannot reach.** VGT0005, with the reason that generated code cannot reach it. Examples are a `private` member, and an `internal` member of another assembly without `InternalsVisibleTo`. Reflection is not a fallback, because it would not work under Native AOT. VGT0005 names the type it searched.
- **Arguments that are not constants.** An attribute argument is a constant, a `typeof`, an enum value or an array of those, and C# accepts nothing else. The generator writes each as a literal, as it does for `[Row]` values. An argument that does not fit the member's parameter is VGT0005. A source that needs other values is an `ITestDataSource`.
- **The arguments in the identity of runtime rows.** Rows identify themselves by their values or their keys, so the arguments do not enter a value or key segment. Two sources whose rows are equal give identical rows. The arguments enter only an index segment, through the source's name, such as `#index(OrderCases.Above(System.Int32:100),3)`.

## Questions for the owner

1. **The `#index` change.** Naming a source instead of numbering it changes the ID of each index row of a method that has two or more sources. This touches only sources with `DeterministicReplay`. IDE history and saved UID filters for those rows break once. The recommendation is to make the change, because a position can move an ID to the rows of another source.
2. **The new names.** `[Values]`, `[TypeArguments]`, the `#class-row`, `#class-key` and `#class-index` segment names, and the `"Name=Value"` form of a row's trait are proposals.
3. **The cap of 1,000 combinations.** It is a starting point and can move.

## Not in this design

- `[Values]` on constructor parameters. A class uses class `[Row]` attributes.
- Pairwise reduction and ranges of values.
- An attribute that names a generic method's type arguments directly.
- Closing a generic method from an `ITestDataSource`.

## Delivery

Each issue keeps its own pull request and its own "Done when" list. The order follows the segments each one adds:

1. The shared identity builder and the `#index` change, with the current IDs as its tests.
2. ipjohnson/VerificationGlue#268, ipjohnson/VerificationGlue#273 and ipjohnson/VerificationGlue#272. They add no segment.
3. ipjohnson/VerificationGlue#253. It adds the class data segments and the class scope key.
4. ipjohnson/VerificationGlue#260. It changes the class part from the declaring class to the concrete class.
5. ipjohnson/VerificationGlue#261. It adds type arguments to the class part and the method part, and builds on the closed derived classes of step 4.

The specs that guard IDs today, `test/VerificationGlue.Tests.Generator.Specs/RowSpecs.cs`, `RowSourceSpecs.cs` and `test/VerificationGlue.Tests.Specs/RowSourceSpecs.cs`, gain the reordering cases above for each new segment. Each case reorders rows, sources, classes or type arguments, then runs a retry in a fresh process and checks that each ID runs the same data.
