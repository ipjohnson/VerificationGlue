# Generated data

Status: design, 2026-12-09. Parent: [Goal 2 of the next star](../next-star.md#goal-2-checks-that-search-for-failures), parts 1 to 4 and 8, and open decisions 6 and 7. Prior art: [SimpleFixture](https://github.com/ipjohnson/SimpleFixture), the owner's earlier library for random test data. Companions: [failure-record.md](failure-record.md), which this page extends with generated values, and [test-data.md](test-data.md), whose identity rule a stored case follows.

A test asks for an `Order` and gets one whose every member holds valid, varied data, with no setup. `Generate.A<Order>()` builds it anywhere, and `[Generate] Order order` builds it as a test parameter. The generator writes a plan for each type at build time: which constructor to call, and which pattern fills each constructor parameter and settable member. The pattern comes from the member's name, its type, the type that declares it and its validation attributes, so `Email` gets an email and `[Range(1, 10)] int Quantity` gets a number from 1 to 10. Nothing is looked up by reflection, so it works under Native AOT.

Every random draw goes through one recorded source. A seed replays a whole run, a failed test shows the values it was given, and Goal 2 reduces a failing value with no shrinker code. A test that needs a specific value says so in its body, with `Generate.A<Order>(o => o.Where(t => t.Total).Is(30m))`. A test that checks how the code rejects bad input asks for `Generate.A<Order>(Validity.Invalid)` and gets an order that breaks exactly one rule, which the record names.

The package is `VerificationGlue.Data`. It ships its own generator and about 15 KB of compressed English data, and it depends on nothing. `VerificationGlue.Tests` references it, as it references `VerificationGlue.Mocks`, so a project on our runner installs nothing more.

## Decisions

The owner settled these on 2026-12-09, in the conversation that produced this page. The first two answer questions put to the owner. The owner proposed or asked for the rest in the same conversation.

1. **The generation layer of Goal 2.** Every draw goes through a recorded source from the first version, so replay, stored cases and reduction build on it without a change to the plans or the rules. The choice that was not taken was a standalone fixture library first, with replay added when Goal 2 starts.
2. **Its own package.** `VerificationGlue.Data` with its own generator, which `VerificationGlue.Tests` references. This settles open decision 7 of the next star. The choices that were not taken were to put it in `VerificationGlue`, or to decide after the engine spike.
3. **The names.** `[Generate]` on a parameter, and static methods on `Generate` such as `Generate.A<T>()`. A name that makes the user pick a provider, such as `[DataFrom<TProvider>]`, was refused: the common case picks nothing.
4. **The common case picks nothing.** The generator builds a plan for each type from its metadata at build time, and the data is valid and varied by default. Profiles change what is drawn.
5. **Overrides are opt-in.** `[GenerateWith<T>]`, which a team can derive from, or any attribute that implements the generator interface.
6. **`[Generate]` is shorthand only.** It has no way to set values for one test. A test that needs control uses the fluent form in its body.
7. **The fluent form is a chain that selects a member with a lambda**, as in `.Where(t => t.Value).Is(20)`.
8. **The data is always available.** It is compressed into the assembly and expanded once, on first use. A language pack is an assembly with an overriding implementation.
9. **The data is built from small lists that combine.** A city is a last name or a place word with a suffix that each language defines, so a few kilobytes give many values.
10. **Valid or invalid.** An optional `Validity` argument, `Valid` by default, on `Generate.A<T>(validity)` and `Generate.A<T>(overrides, validity)`. The build warns when it can work out from what it read that a call cannot give what it asks for.
11. **Better guesses from the name and its context.** A member's pattern comes from its name read with the names around it: the path from the root, the type that holds it and that type's other members.

Everything else on this page is a proposal. [Open questions](#open-questions) lists the ones that need the owner.

## What the user gets

The scenarios use these types:

```csharp
public sealed class Customer
{
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    [EmailAddress] public required string Email { get; init; }
    public Address? Address { get; set; }
}

public sealed class Address
{
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
    [StringLength(2)] public string State { get; set; } = "";
    public string PostalCode { get; set; } = "";
}

public sealed class Order(Customer customer)
{
    public int Id { get; set; }
    public Customer Customer { get; } = customer;
    public List<OrderLine> Lines { get; set; } = [];
    public decimal Total { get; set; }
    public DateTime Placed { get; set; }
}

public sealed class OrderLine
{
    public string Sku { get; set; } = "";
    [Range(1, 100)] public int Quantity { get; set; }
    public decimal Price { get; set; }
    public Order? Order { get; set; }
}
```

### A test takes a generated order

```csharp
public partial class ShippingTests
{
    [VerifyTest]
    public void Every_order_gets_a_label([Generate] Order order, ShippingService sut)
    {
        var label = sut.LabelFor(order);

        label.Should().Contain(order.Customer.LastName);
    }
}
```

One run gives `order` a value such as:

```json
{
  "Id": 1,
  "Customer": {
    "FirstName": "Ava", "LastName": "Harrison", "Email": "ava.harrison@example.com",
    "Address": { "Street": "4127 Ashford Lane", "City": "Northbrook", "State": "OH", "PostalCode": "43215" }
  },
  "Lines": [
    { "Sku": "OL-58213", "Quantity": 3, "Price": 24.99 },
    { "Sku": "OL-10482", "Quantity": 1, "Price": 7.49 }
  ],
  "Total": 82.46,
  "Placed": "2019-03-14T10:22:07Z"
}
```

- `Customer` comes through the constructor. The plan passes values by member name, whether a member is a constructor parameter, an `init` member or a setter.
- `Id` comes from a sequence, because its name ends in `Id`.
- `Email` is built from the same customer's names, at a reserved domain, so a test never mails a real address.
- `State` is a real two-letter state that fits `[StringLength(2)]`, and `PostalCode` starts with that state's prefix, because the plan sees `City`, `State` and `PostalCode` together and fills them as one address.
- `Quantity` fits `[Range(1, 100)]`.
- `OrderLine.Order` is not shown, because each line points back to `order`. The plan finds the cycle at build time and closes it.
- `Address` is nullable, so about one run in ten gives `null`.
- `Placed` is before the reference date of [What else must hold still](#what-else-must-hold-still).

### A test needs a specific value

```csharp
[VerifyTest]
public void A_paid_order_cannot_be_cancelled(OrderService sut)
{
    var order = Generate.A<Order>(o => o
        .Where(t => t.Total).Is(30m)
        .Where(t => t.Customer.Email).Uses(c => "vip@example.com")
        .Where(t => t.Lines).Count(1));

    sut.Cancel(order).Should().BeFalse();
}
```

Each `Where` names a member by its path. `Is` fixes a value, `Uses` hands the member to a function, and `Count` sets the size of a collection. Every other member is generated as usual. A record can also use `with`: `Generate.A<Order>() with { Total = 30m }`.

### A test of rejection

```csharp
[VerifyTest]
public void The_validator_rejects_a_broken_order(OrderValidator sut)
{
    var order = Generate.A<Order>(Validity.Invalid);

    sut.Validate(order).IsValid.Should().BeFalse();
}
```

`order` breaks exactly one of the rules the generator read, such as `[Range(1, 100)]` on one line's `Quantity`, and every other member is valid. The rule is a recorded draw, so the seed replays it, and a failure record names it.

### Every rule of a request reaches a 400

```csharp
public static IEnumerable<InvalidCase<CreateOrder>> Rejected() => Generate.EachInvalid<CreateOrder>();

[VerifyTest]
[RowSource(nameof(Rejected))]
public async Task Rejects_each_broken_rule(InvalidCase<CreateOrder> @case, HttpClient client)
{
    var response = await client.PostAsJsonAsync("/orders", @case.Value);

    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
```

`EachInvalid` returns one case for each rule the generator can break, and each case is a row with a stable ID, such as `#key("Customer.Email:EmailAddress")`. A rule that the app forgot to enforce fails its own row.

### A team-wide rule

```csharp
public static class ShopData
{
    [GenerateFor("*Sku")]
    public static string Sku(GenerateContext c) => $"SKU-{c.Source.Int(1000, 9999)}";

    [GenerateFor("ProductName")]
    public static readonly string[] ProductNames = ["Tea", "Mug", "Kettle"];
}
```

Every member whose name ends in `Sku`, in every planned type of the project, now gets `SKU-` and four digits. The generator writes a direct call to `ShopData.Sku` into each plan.

### A rule with its own attribute

```csharp
public sealed class CustomerEmailGenerator : IGenerator<string>
{
    public string Generate(GenerateContext context) => $"customer{context.Source.Int(1, 99999)}@shop.test";
}

public sealed class CustomerEmailAttribute : GenerateWithAttribute<CustomerEmailGenerator>;
```

`Customer.Email` then takes the attribute in place of `[EmailAddress]`:

```csharp
[CustomerEmail] public required string Email { get; init; }
```

### A test fails

```text
FAILED  Shop.OrderTests.A_refund_restores_the_total
  check     order.Total.Should().Be(30)
  at        tests/Shop.Tests/OrderTests.cs:16
  actual    order.Total = 27
  expected  30
  params    order (generated) = { "Id": 1, "Customer": { "Email": "ava.harrison@example.com" }, "Total": 30.00 }
  generated Generate.A<Shop.Customer>() at OrderTests.cs:14 =
              { "FirstName": "Liam", "LastName": "Okafor", "Email": "liam.okafor@example.org" }
  data      seed 1840023391 from run seed 81723, en, VerificationGlue.Data 1.0.0
  rerun     dotnet run --project tests/Shop.Tests -- --filter-uid "Shop.OrderTests.A_refund_restores_the_total(Shop.Order)" --vg-seed 81723
```

The `rerun` line gives the same `order` and the same `customer` on any machine.

### Data in another language

```csharp
[VerifyTest]
[Culture("de-DE")]
public void Formats_a_german_address([Generate] Address address, AddressFormatter sut) { ... }
```

With `VerificationGlue.Data.Locale.De` referenced, `address` gets a German street such as `Lindenstraße 12`, a five-digit postal code and a city such as `Müllersdorf`. Without the pack, it gets English data. The machine's culture never changes the data.

### A generic helper

```csharp
[assembly: GenerateType(typeof(Shop.Order))]

public static class Builders
{
    public static List<T> Some<T>() => Generate.Many<T>(3);
}
```

The generator cannot see which `T` the helper is called with, so the assembly attribute names it. This is the rule of `[assembly: GenerateMock(typeof(T))]` in [Mock a type from a generic helper](../guide/mock-a-type-from-a-generic-helper.md). A call for a type with no plan throws an exception that names the type and the attribute.

### Under xunit or NUnit

```csharp
[Fact]
public void Totals()
{
    using var scope = Generate.Scope(seed: 81723);
    var order = Generate.A<Order>();
    ...
}
```

`Generate.A<T>()` works in any test framework. Without `Generate.Scope`, the seed is random. `Generate.CurrentSeed` gives the seed so the test can print it, because only our runner writes a failure record.

## The parts

| Part | Where | What it does |
|---|---|---|
| `Generate`, `[Generate]`, `IGenerator<T>`, `[GenerateWith<T>]`, `[GenerateFor]`, `GenerateContext`, `GenerateSource` | `VerificationGlue.Data` | The API of this page |
| The plan generator and its analyzers | `VerificationGlue.Data`, in `analyzers/dotnet/cs` | Writes one plan for each type, the overrides for it, and the registration of [Loading across assemblies](#loading-across-assemblies) |
| English data | `VerificationGlue.Data` | One compressed blob |
| Language packs | `VerificationGlue.Data.Locale.<Language>` | A class that overrides the English data |
| The `[Generate]` parameter provider, seeds, `--vg-seed`, `[Seed]` and the record | `VerificationGlue.Tests` | Sets the source for each attempt, rebuilds generated values for the record |
| JSON writers for generated types | `VerificationGlue.Tests.Generator` | `ValueWriterDiscovery` also finds the `T` of `Generate.A<T>()` |

`VerificationGlue.Data` references no other package of ours. It does not know `TestContext`. `VerificationGlue.Tests` sets the ambient source and listens through `GenerateReports.Listener`, the pattern of `CheckReports.Listener` in `VerificationGlue`.

## `Generate`

```csharp
namespace VerificationGlue.Data;

public static class Generate
{
    public static T A<T>(
        Validity validity = Validity.Valid,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0);

    public static T A<T>(
        Action<Overrides<T>> overrides,
        Validity validity = Validity.Valid,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0);

    public static IEnumerable<InvalidCase<T>> EachInvalid<T>(bool inferred = false);

    public static IReadOnlyList<PairwiseCase<T>> Pairwise<T>(
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0);

    public static List<T> Many<T>(int count,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0);

    public static void Populate<T>(T instance,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) where T : class;

    public static string From(string input);

    public static T From<T>(string input,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0);

    public static GenerateScope Scope(long seed, string? profile = null, string? culture = null, TimeProvider? time = null, int? size = null);

    public static T Parameter<T>(string key, string name, GenerateAttribute? attribute = null);

    public static long CurrentSeed { get; }

    public static string CurrentCulture { get; }
}
```

- The file and line are for the record only. They never key a value, as [Seeds and replay](#seeds-and-replay) explains.
- `Populate` fills the settable members of an instance that the caller made. The plan comes from the static type `T`, not from `GetType()`. `T` is a class, because a struct passed by value would be filled as a copy.
- `Many<T>(n)` draws each of its `n` values from the stream that a call of `A<T>()` would use, as in [Seeds from the run to each value](#seeds-from-the-run-to-each-value). The values share their parents, as [Choosing values](#choosing-values) says, so they differ from the values of `n` calls of `A<T>()` when `T` has a member whose type has a key.
- A call for a type with no plan throws `InvalidOperationException`. The message names the call, its file and line, the type, and `[assembly: GenerateType(typeof(T))]`, which asks for a plan for a type that reaches the call only as a generic parameter.
- Step 3 of [Delivery](#delivery) built `A<T>()`, `Many<T>` and `Populate<T>` with their file and line. Step 7 built `A<T>(overrides)` with its file and line. The core part of step 6 added `Validity` and the `validity` argument of both forms, before the caller information, so a helper that passes the file and line names them: `Generate.A<T>(file: file, line: line)`.
- `Generate.A<T>()` returns a `T`. It does not return a builder, so `var order = Generate.A<Order>()` is an `Order`.
- The seed of `Scope` is a `long`, so the value of `CurrentSeed` or of a test's seed can be passed back. Step 2 of [Delivery](#delivery) built `Scope(long seed)` and `CurrentSeed`. The providers part of step 7 added the `culture` argument, as `Scope(long seed, string? culture = null)`, and `CurrentCulture`, because a list that a provider replaces for one culture needs a culture to pick it. A scope with no culture keeps the culture of the scope open before it, or `en`. An empty or blank culture throws `ArgumentException`. The parameter part of step 8 added the `profile` before the culture and the `time` after it, as `Scope(long seed, string? profile = null, string? culture = null, TimeProvider? time = null)`. A scope with no profile keeps the profile of the scope before it, or `typical`, and a scope with no clock keeps the clock of the scope before it. The runner opens a scope for each attempt with the culture of the narrowest `[Culture]`. The profiles part of step 10 checks the profile: a name that is not one of `Profiles.All`, ignoring case, throws `ArgumentException`, and a scope with no profile and no scope before it takes `Profiles.Default`, which `[assembly: GenerateProfile]` sets.
- `Parameter<T>` makes the value of a `[Generate]` parameter from the plan that `ParameterPlans` holds under its key, the documentation ID of its method, `#` and its name. A test framework calls it. VerificationGlue.Tests calls it for each `[Generate]` parameter.

### The fluent overrides

```csharp
public sealed class Overrides<T>
{
    public Member<T, TValue> Where<TValue>(
        Func<T, TValue> member,
        [CallerArgumentExpression(nameof(member))] string text = "");
}

public sealed class Member<T, TValue>
{
    public Overrides<T> Is(TValue value);
    public Overrides<T> Uses(Func<GenerateContext, TValue> make);
    public Overrides<T> Uses<TGenerator>() where TGenerator : IGenerator<TValue>, new();
    public Overrides<T> IsOneOf(params TValue[] values);
    public Overrides<T> Between(TValue min, TValue max);   // for a comparable TValue
    public Overrides<T> Count(int count);                   // for a collection
    public Overrides<T> Count(int min, int max);
    public Overrides<T> Invalid();                          // break one rule of this member
    public Overrides<T> Breaks(Rule rule);                  // break this rule of this member
}
```

The compiler checks the lambda: the member exists and `Is` takes its type. The runtime never calls the lambda. It reads the member's path from the text that `[CallerArgumentExpression]` gives: `t => t.Customer.Email` becomes `Customer.Email`, and `t => t.Lines[0].Price` becomes `Lines[0].Price`. The plan applies each override by path before it constructs the object, so a constructor parameter or an `init` member can be overridden. No expression tree is built, no reflection runs, and no code is generated for the call. A spike on .NET SDK 10.0.403 read all three paths and built the object, including the constructor-only `Total`, under the JIT and under Native AOT with no warning (see [Evidence](#evidence)).

- A selector that is not a member path, such as a cast or a method call, is a build error from an analyzer, [VGD0007](../diagnostics/VGD0007.md). At run time the same selector throws `ArgumentException` with its text. A member path starts at the lambda's parameter and reads properties and fields, with `!` after any of them, and items of an array or list at an index that is a whole-number literal.
- `Is` fixes the value, so Goal 2 never varies or reduces that member. `IsOneOf` and `Between` narrow the draw instead, so the member still varies.
- Two overrides of one path: the last wins.
- `Invalid()` and `Breaks(rule)` choose the rule that a `Validity.Invalid` value breaks. They imply `Validity.Invalid`.
- Step 7 of [Delivery](#delivery) built `Where`, `Is`, `Uses(make)`, `IsOneOf`, `Between`, both forms of `Count`, and VGD0007. Its generators part built `Uses<TGenerator>()`, which makes one instance of the generator for the call. The override replaces the plan's value, so `Default<T>()` throws in that generator. The core part of step 6 built `Invalid()` and `Breaks(rule)`.

### How an override reaches a plan

The root `GenerateContext` of the call holds a table from each path to its override, and every fill checks its own `Path` in the table before it draws.

- `Generate.A<T>(overrides)` runs the action once, on a new `Overrides<T>`. Each `Where` reads its path, and each `Is`, `Uses`, `IsOneOf`, `Between` or `Count` puts one entry in the table. `ForMember` and `ForItem` pass the table to each context below the root. A context looks up its own path once, when it is made.
- Paths compare ignoring case. The plan names the context of a constructor parameter after the parameter, so the parameter `customer` takes the override of the property `Customer` that it sets. This follows the rule of [What the plan decides](#what-the-plan-decides) that a property with the name of a constructor parameter, ignoring case, is not filled again.
- `HasOverride` says that an entry sets the value at the context's path, and `Override<T>()` gives the value. A generated plan writes a local for the context of each member and checks it first, as in `c0.HasOverride ? c0.Override<decimal>() : Values.Money(c0)`. The constructor arguments and the initializers are made this way before the object is constructed, so a constructor parameter or an `init` member takes its override. An override wins over a back reference, a cycle that stops, a relation such as `Email` built from the names, and the draw of null.
- `Value(member, plan, instance)` makes the same check, so a plan written by hand gets it. `Create(GenerateContext)` and `Value` keep the signatures that step 3 shipped in `PublicAPI.Unshipped.txt`.
- `Is(value)` gives the value with no draw. `Uses(make)` calls `make` with the member's context, so `make` draws from `context.Source` and a seed replays it. `IsOneOf` picks one of its values, and `Between` draws from its range in place of the member's pattern. Both draw from the member's `Source`. `Between` takes the whole-number types, `decimal` at the larger scale of its bounds, `float`, `double`, `char`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly` and `TimeSpan`, and their nullable forms. Any other type throws `NotSupportedException` at the call.
- A collection asks `GenerateContext.Count(min, max)` for its number of items. An entry of `Count` gives the number. Otherwise the context draws from `Source`, with both bounds raised to hold the highest index that a path below it names, so `Lines[3].Price` makes at least four lines. Each item checks its own context, so `Lines[0]` takes an override too.
- `HasOverrideBelow` says that an entry names a path below the context or sets the context's count. A nullable member is not null then, so `Where(t => t.Address!.City)` does not fail when `Address` would have been null.
- When the plan returns, an entry that no fill read throws `InvalidOperationException` with its path. That happens for a path below a value that an override sets, below a member that `[DoNotGenerate]` leaves alone, a back reference or a cycle that stops, for an index of a set or dictionary that drew fewer items than the index needs, and for `Count` on a member that is not a collection. A test does not run with an override that it asked for and did not get.
- The same seed and the same overrides give the same value. An override changes which draws a value takes, so the members after it can differ from the value with no overrides.

### The forms that were considered

| Form | Example | Why not |
|---|---|---|
| Anonymous object and an interceptor at each call | `Generate.A<Order>(new { Total = 30m })` | Works with no reflection: the interceptor recovers the anonymous type by casting to an example of the same shape, which is the same type within one assembly. But it is code for each call, which principle 10 of the next star avoids. The repository writes such code only for each `Arg` call of the mocks and each `[VerifyHelper]` call. |
| Anonymous object and reflection | `Generate.For<Order>().A(new { Total = 30m })` | `[DynamicallyAccessedMembers]` on the anonymous type parameter keeps it trim-safe, but C# cannot infer that parameter while `Order` is named, and a nested anonymous object is not covered. |
| Expression trees | `.Set(x => x.Total, 30m)` | Allocates a tree on each call and needs a check under trimming. `[CallerArgumentExpression]` gives the same path from the compiler. |
| A method for each member, generated for each type | `o => o.Total(30m).Customer(c => c.Email("a@b.c"))` | Typed and fast, but it adds generated code to every planned type for a rare need. |
| An override class with an initializer | `Generate.A(new OrderOverrides { Total = 30m })` | Reads well, but the user must know the generated name, and a count or a function has no clean place. |
| A profile for each file and line | `Generate.A<T>()` with caller info, and a generated table of the call's paths | Code for each call, and every edit above the call changes its key. |

## `[Generate]`

```csharp
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class GenerateAttribute : Attribute
{
    public string? As { get; init; }        // a pattern by name, such as "Email"
    public bool Shared { get; init; }       // one value of this type for the whole test
    public string? Profile { get; init; }
}
```

- On a test parameter, `VerificationGlue.Tests` supplies the value as a parameter-level provider, in the second place of the order in [Parameters and where they come from](../guide/test-parameters.md#the-order).
- Validation attributes on the parameter apply: `[Generate, Range(1, 10)] int quantity`. This replaces SimpleFixture's `[Generate(Min, Max)]`.
- `Shared = true` makes one value of the type for the test. Every other generated value of the test that needs that type uses it. It is SimpleFixture's `Freeze`.
- `[Generate]` takes no overrides. A test that needs a specific value calls `Generate.A<T>(o => ...)` in its body.

The parameter part of step 8 built `[Generate]` with `As`, `Shared` and `Profile`. The core part of step 6 added `Validity`. These rules hold:

- The generator reads each `[Generate]` parameter of a method or constructor with `ForAttributeWithMetadataName` and writes a plan for it: the value that a member of the parameter's type and name would get, with the rules of the parameter's attributes. The registration adds it to `ParameterPlans` under the documentation ID of its method, `#` and its name. The test generator writes the same key into the test's registration, so neither generator reads the other's output.
- `As` is a pick of the pattern of that name, as `[EmailAddress]` picks `email`. `PostalCode`, `postal-code` and `Postal_Code` name the same pattern. When the plan does not use it, because no pattern of that name fits the type or another rule fills the value first, the analyzer reports VGD0012 at the attribute. The plan checks of a `Generate` call, VGD0003 to VGD0006 and VGD0011, run at each `[Generate]` parameter too.
- `Shared` keeps the value in the scope as the one value of its type. `Generate.A<T>()`, `Many<T>`, `Parameter<T>`, `GenerateContext.A<T>()` and `Value` give it, and a generated plan makes each value of a planned type through `GenerateContext.Create(plan)`, which gives it too. `A<T>(overrides)` and `Populate` do not, because the caller asked for a value of its own. The runner makes each shared parameter before the test's other parameters, so the order of the parameters does not matter.
- `Profile` reaches `GenerateContext.Profile`, and the plan of the parameter draws by it, as [Profiles](#profiles) says. A name that is not a profile is [VGD0018](../diagnostics/VGD0018.md) at build time, and `Generate.Parameter` throws `ArgumentException` for it.
- A nullable parameter, such as `Customer? customer`, is null one time in ten, as a nullable member is.

## Valid and invalid

```csharp
public enum Validity { Valid, Invalid }

public sealed class InvalidCase<T>
{
    public T Value { get; }
    public string Path { get; }     // "Customer.Email"
    public Rule Rule { get; }       // Rule.EmailAddress
    public string Key { get; }      // "Customer.Email:EmailAddress"
}
```

`Validity.Invalid` breaks exactly one rule on exactly one member, and every other member is valid. With two broken rules, a test that checks "the validator rejects this" could pass on the wrong rule. Which rule breaks is a recorded draw, so the seed replays it, reduction keeps the same rule broken while it shrinks the rest, and the record names it.

### The rules the generator breaks

Each rule comes from what the generator read at build time ([Facts from the user's code](#facts-from-the-users-code)):

| Rule | Invalid value |
|---|---|
| `[Required]`, FluentValidation `NotEmpty()` and `NotNull()` | `null`, `""`, white space |
| `[StringLength]`, `[MaxLength]`, `MaximumLength(n)` | `n + 1` characters |
| `[MinLength]`, `MinimumLength(n)` | `n - 1` characters, or an empty collection |
| `[Range(a, b)]`, `InclusiveBetween`, `GreaterThan` | Just below `a` or just above `b`, at the member's precision: `100.01` above `100.00` for a value with two decimals |
| `[EmailAddress]`, `EmailAddress()` | A string one step from valid: `ava.harrison@`, `ava harrison@example.com`, `@example.com` |
| `[RegularExpression]`, a `[GeneratedRegex]` that validates the member | A string the pattern's automaton rejects, one character away from a match |
| `[AllowedValues]`, `[DeniedValues]`, `IsInEnum()` | A value outside the set, such as `(Status)999` |
| A unique index in EF Core | A copy of a value already generated in the test |
| A rule of ValidationModules | The same as the attribute it matches |

A nullable annotation alone is not a rule. A non-nullable `string` with no `[Required]` and no validator rule is never made null on purpose. The annotation is not checked at run time, so a null there tests the compiler, not the user's validation.

### Declared and inferred rules

A rule the user declared comes from an attribute, a validator or a mapping. A rule the generator inferred comes from [Guessing a member's pattern](#guessing-a-members-pattern), such as `End` after `Start` or `UpdatedAt` after `CreatedAt`. `Invalid` breaks only declared rules. Breaking an inferred rule needs `Breaks(Rule.Inferred)` on a member or `EachInvalid<T>(inferred: true)`, so a test never fails because of a rule the user did not write.

### Choosing the rule

```csharp
var order = Generate.A<Order>(o => o.Where(t => t.Customer.Email).Invalid());
var order = Generate.A<Order>(o => o.Where(t => t.Lines).Breaks(Rule.MinLength));
```

### Every case at once

`Generate.EachInvalid<T>()` returns one `InvalidCase<T>` for each rule of `T` and of the types its plan reaches. The generator knows the list at build time, so the order and the keys are fixed. Used as a `[RowSource]`, each case is a row keyed by `Key`, under [the rule of test-data.md](test-data.md#the-rule). Adding a rule adds a row and leaves the other IDs as they were. This is the negative testing that Schemathesis does from an OpenAPI schema, with the schema read at build time from the code.

A rule that construction cannot reach, such as a constructor that throws on a bad value, is left out of `EachInvalid`, and the info diagnostic [VGD0016](../diagnostics/VGD0016.md) names it.

A validation test should not need a static member to list its cases. `[InvalidData]` on a `[VerifyTest]` gives the same rows from the first parameter's type:

```csharp
[VerifyTest, InvalidData(MaxRows = 20)]
public async Task Rejects_each_broken_rule(InvalidCase<CreateOrder> invalid, HttpClient client)
{
    var response = await client.PostAsJsonAsync("/orders", invalid.Value);

    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
```

These rules hold:

- The test generator reads `T` from the first parameter, which is `InvalidCase<T>` or `T`, and writes a typed `Generate.EachInvalid<T>(inferred)` call with the file and line of the attribute, as it writes a typed call for `[RowSource]`. Nothing is read by reflection, so it runs under Native AOT. The VerificationGlue.Data generator writes a plan for that `T`, as it does for the `T` of an `EachInvalid` call.
- A parameter of type `T` gets the case's `Value` when the runner resolves it in the attempt's scope. Its row holds the case until then, so the row keeps the case's key and the display name shows it, as in `Rejects(order: Customer.Email:EmailAddress)`.
- `T` is a class or struct of the project that the generated code can name. A first parameter that is missing, `ref`, `out` or `in`, has `[Mock]`, `[Fake<TService>]` or `[Generate]`, or has any other type fails the build with [VGT0022](../diagnostics/VGT0022.md). A generic method with `[InvalidData]` is VGT0004.
- `MaxRows` is a named `int`, because an attribute argument cannot be `int?`. 0 takes the `MaxRows` of `[assembly: InvalidDataDefaults(MaxRows = N)]`, and without it the cap is 50. A value below 0 is VGT0022. The defaults are a separate attribute, because `[InvalidData]` on a method makes the method a data test, and on the assembly it would only set a number. `Inferred` passes through to `EachInvalid<T>(inferred)`.
- The rows are in breadth-first order: the first rule of each path in plan order, then the second rule of each path, and so on. The first `MaxRows` rows run. So a cap below the number of rules covers as many members as it can before it covers a second rule of any member.
- Each rule past the cap is a row that is skipped, with its `Path:Rule` key and a reason that names `MaxRows`. A rule that the app does not enforce is never dropped silently.
- The order and the cap depend only on the plan, never on the seed, so discovery, the run and a retry in a fresh process see the same tests.
- One row is made for each rule. One row for each invalid variant, such as both sides of a `[Range]`, is out of scope.

### Validity and profiles

Validity decides whether the value passes its rules. A [profile](#profiles) decides how values spread inside or outside them. `boundary` with `Valid` gives values on each edge, such as the maximum length. `boundary` with `Invalid` gives values just past it, such as the maximum length plus one.

### What step 6 built

The core part of step 6 built `Validity`, `Rule`, `Invalid()` and `Breaks(rule)`. Its rows part built `EachInvalid`, `InvalidCase<T>`, the broken rule in the record and the sample of every rule reaching a 400. Its analyzer part built VGD0013 to VGD0016 of [Diagnostics](#diagnostics). These rules hold:

- Each rule of a plan carries how a value breaks it, which the generator decides at build time from the rule and the member's other rules. Each plan class writes `OwnRules`, a `GenerateRule` for each rule of its members that a value can break, and overrides `GeneratePlan<T>.Rules` to join them with the `OwnRules` of each plan it reaches, under the path of the value, such as `Customer` or `Lines[0]`. A constructor parameter's path is the name of the property it sets, so `Order(Customer customer)` gives `Customer`, as the `Where` of an override names it. A back reference, a member that a generator makes, a member whose value comes from another member's, a member that stops a cycle and a type already on the path are not followed. A plan whose type has a generator lists none. A `[Generate]` parameter lists the rules of its own attributes at the empty path, and its plan checks the override of the value itself.
- `Validity.Invalid` fixes the rules that the call may break before the value begins: the declared rules of `Rules`, without a rule at or below a path that an override of the call sets. The first draw of the value's stream after the draws of swarm testing picks one, when there are two or more, so the seed replays it and `GeneratedValue.Replay` makes the same value. `ReplayedValue.Overridden` does not list the broken rule. The value is never the shared value of a `[Generate(Shared = true)]` parameter.
- The rule enters the call's table of overrides at its path, so every fill takes it as it takes an override, and a nullable value above it is not null and a collection above it has the item its index needs. When the plan made no value at that path, the call throws `InvalidOperationException` that names the rule.
- `Invalid()` and `Breaks(rule)` mark a path, at any index, and the call breaks one of the marked rules. `Invalid()` takes the member's declared rules, and `Breaks(Rule.Inferred)` its inferred ones. A mark with no such rule throws `InvalidOperationException` that lists the rules the member has.
- The invalid values follow the table above and keep the member's other rules where they can. `[Required]` and `NotNull()` give null, and `[Required]` alone on a string gives null, an empty string or white space. `NotEmpty()` gives an empty collection, the default of a value type, or null for a nullable value type, which FluentValidation compares with null. A length gives one character or item past a bound, as an email, digits, an http URL or Base64 when the member also has that rule, or else as a match of the member's automaton. A range gives the exclusive bound itself or one step past an inclusive bound: 1 for a whole number, one in the last digit for a real number with at least two decimals, a tick for a date or time and a day for a `DateOnly`, or the nearest multiple outside with `[MultipleOf]`. A pattern changes one character at a time of a match, keeping each change that the member's other patterns pass, until the pattern rejects it. `[AllowedValues]` gives a value outside the set, `[DeniedValues]` one of the denied values, an enum rule a number that no member has, `[EmailAddress]` a name with no domain, a domain with no name or no `@`, `[Phone]` digits with a letter, `[Url]` an address with no scheme, `[CreditCard]` a number that fails the Luhn check, `[Base64String]` a string that starts with `*`, and `[FileExtensions]` a name with an extension that is not listed. A key or a unique index of one member gives a copy of a value of the member that the scope made before, and cannot be broken before there is one. `[JsonRequired]`, `[UniqueItems]`, `[JsonDerivedType]` and a foreign key have no invalid value.
- No value breaks a rule of a member that a guard clause of its type reads, because construction would throw.
- An inferred rule breaks at its first member. An end comes before its start, a confirmation differs from what it confirms, a count or a sum is one more, a parent's id is another id, a settable parent is the value itself, a birth date gives an age of 101 to 120, a latitude is 91 to 179 degrees, an amount of money has five decimals, a postal code is of another region or a state is another state, and a name, an email or a username of a person is another person's. Where the plan makes the member from another member's value, it checks `GenerateContext.BreaksRule` and keeps that member from being null.
- `Generate.EachInvalid<T>(inferred)` lists `GeneratePlan<T>.Rules` in their order, without the inferred ones unless `inferred` is true, and without a key or a unique index, which only a value made before in the scope can break. The plan has no rule of a member that a guard clause reads, a back reference, a member that a generator makes or a cycle, so those are left out too. A case's `Key` is `Path:Rule`. A second rule of the same rule at the same path adds `:` and what gives it, such as `Total:Range:OrderValidator.InclusiveBetween`. A plan with no case throws `InvalidOperationException` that says why. The generator writes a plan for the `T` of an `EachInvalid` call, and `ValueWriterDiscovery` writes its JSON writers.
- Listing the cases draws nothing. A case makes its value when `InvalidCase<T>.Value` is first read in a scope, from a stream whose seed is the hash of the scope's seed, the type and the key, with the case's rule in the table of overrides. So the value does not depend on the other values of the test, the test's seed replays it, each attempt makes it again, and the listener of the scope receives it as `Generate.EachInvalid<T>()` with the file and line of the call. A read where no scope is open gives the value made last, which is how the record writes the row after the attempt's scope closed.
- `MemberRowSource` gives a row whose one value is an `IInvalidCase` or an `IPairwiseCase` its `Key` as `TestRow.Key`. `InvalidCase<T>.ToString()` gives the key, which the default display name shows, as in `Rejects_each_broken_rule(invalid: Customer.Email:EmailAddress)`.
- `ReplayedValue.Broken` is the `GenerateRule` that the value breaks, at its path, or null. The record writes it after the value as `invalid   <path> breaks <from>`, with the parameter's name for a rule of a `[Generate]` parameter's own value, and as `broken` with `path`, `rule`, `from` and `text` in the JSON file.
- `samples/TestsRequestRules` posts each case of a request with DataAnnotations rules on the request, its customer and its lines to the `[ApiController]` of `samples/RequestRulesApi`, and checks each gets 400. A `[Generate]` request gets 200.

## The plan for each type

The generator writes one plan for each type that a `Generate.A<T>()`, `Many<T>`, `Populate<T>`, `[Generate]` or `[assembly: GenerateType(typeof(T))]` names, and for each type those plans reach. The plan is a class that constructs the type and fills it, with direct calls and no lookups:

```csharp
// generated, a sketch
file sealed class OrderPlan : GeneratePlan<Order>
{
    public override Order Create(GenerateContext c)
    {
        var customer = c.Value(OrderMembers.Customer, CustomerPlan.Instance);
        var order = new Order(customer);
        order.Id = c.Sequence(OrderMembers.Id);
        order.Lines = c.Many(OrderMembers.Lines, OrderLinePlan.Instance, back: order);
        order.Total = c.Decimal(OrderMembers.Total, Patterns.Money);
        order.Placed = c.DateTime(OrderMembers.Placed, Patterns.Past);
        return order;
    }
}
```

`OrderMembers` holds one static `GenerateMember` for each member: its name, type, declaring type, kind, nullability and attributes. The path is not on it, because one member has a path for each place the type is generated. `GenerateContext.Path` gives it. The attributes are written as `new XAttribute(args)` expressions, as `AttributeMaterializer` in `VerificationGlue.Tests.Generator` writes them for tests, and are made only when a generator asks for them.

### What the plan decides

- **The constructor.** The accessible constructor with the most parameters. A tie goes to the one with more parameters that are not primitives, as in SimpleFixture. A type with no accessible constructor is a build error.
- **The members.** Public settable properties, `init` and `required` members, and public fields. `[DoNotGenerate]` on a member leaves it alone. `[assembly: DoNotGenerate<User>(nameof(User.Orders))]` does the same for a type the project does not own, in the shape of `[DoNotWrite]` in [failure-record.md](failure-record.md).
- **Null.** A member that is not nullable is never null. A nullable member is null about one time in ten in the default profile. A `required` member is always set.
- **Collections.** Arrays, `List<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, sets and dictionaries get 1 to 5 items. `[MinLength]`, `[MaxLength]` and `[Length]` change the count. SimpleFixture gave 5 to 10. Fewer items keep failure output short and reduction fast.
- **Cycles.** The generator sees the type graph, so it finds cycles at build time. A member whose type is an ancestor in the graph points back to that ancestor, as `OrderLine.Order` does in the scenario. This is SimpleFixture's `AutoWire`, made the default, because valid object models have consistent back references. Any other cycle stops at the second visit, with `null` or an empty collection. A member of the type that holds it, such as `Employee.Manager`, is made one level down, and its own such member stops. A cycle through members that are neither nullable nor collections is a build error.
- **Interfaces and abstract classes.** A member of such a type picks among the types its `[JsonDerivedType]` attributes list, or else among the concrete types in the compilation that implement it. `[assembly: GenerateAs<IShape, Circle>]` pins one.
- **Enums.** Each distinct declared value. A `[Flags]` enum also gets combinations.

Step 3 of [Delivery](#delivery) built the generator for the constructor, the members, null, collections, enums, cycles, interfaces, `GenerateAs`, `[DoNotGenerate]`, the registration in the assembly and the diagnostics of plans in [Diagnostics](#diagnostics). These rules hold:

- The plans of an assembly are in one generated file, `VerificationGlue.Data.Plans.g.cs`. Each plan class is file-local. The registration class of the file puts each plan in `Plans<T>.Instance`, after the plans of the references, as [Loading across assemblies](#loading-across-assemblies) says.
- A copy constructor and a constructor with a `ref` or `out` parameter are not counted. A copy constructor takes one parameter of its own type that is not nullable, so `Employee(Employee? manager)` counts, and its plan makes the manager one level down and passes null at the second visit. A tie that the rule above leaves goes to the first declared constructor.
- A property or field with the name of a constructor parameter, ignoring case, is not filled again, unless it is `required` and the constructor has no `[SetsRequiredMembers]`. This leaves the properties of a positional record to its constructor.
- A value whose name picks no pattern, as [Guessing a member's pattern](#guessing-a-members-pattern) says, is a plain draw over its type's range: the whole range of each integer type, of `float` and of `double`, a `decimal` with two decimals, a printable ASCII `char`, a `bool`, and any `DateTime`, `DateTimeOffset`, `TimeSpan`, `DateOnly` or `TimeOnly`. A string gets lorem words, and a `Guid` a version 7 UUID.
- A type with a `GeneratePlan<T>` written in its compilation keeps that plan. The generator writes none for it, and a member of that type asks `Plans<T>`.
- A member whose value no plan can make is left as the constructor set it. Such types are arrays of more than one dimension, the other types of `System` and `Microsoft` namespaces, interfaces and abstract classes with no type to pick, types with no accessible constructor, and collections of any of these. A constructor parameter or a `required` member of such a type gets `default` when it is nullable or a value type. Otherwise the type that holds it gets no plan, and a `Generate` call for that type throws.
- An array of one dimension is made as an array. `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>` and `IReadOnlyCollection<T>` are made as a `List<T>`. `HashSet<T>`, `ISet<T>` and `IReadOnlySet<T>` are made as a `HashSet<T>`. `Dictionary<TKey, TValue>`, `IDictionary<TKey, TValue>` and `IReadOnlyDictionary<TKey, TValue>` are made as a `Dictionary<TKey, TValue>`. An item can be any value a plan can make, a collection included.
- `[Length(min, max)]` gives the count of a collection. `[MinLength]` alone keeps a maximum of 5 or the minimum, and `[MaxLength]` alone a minimum of 1 or the maximum. A set or a dictionary draws again for an item or key it already holds, up to four times the count, so a type with few values can give fewer items.
- An item is made in the context that `GenerateContext.ForItem` gives, with the `Element` kind, the name of the member that holds the collection and the path `Lines[2]`. A pair of a dictionary is an item of type `KeyValuePair<TKey, TValue>`, and its key and value are its `Key` and `Value` properties, at `Prices[0].Key` and `Prices[0].Value`. A key is never null.
- An enum draws from its distinct declared values, in declaration order. A `[Flags]` enum gives a declared value half the time, and otherwise the bitwise or of the declared values that each pass a draw. An enum with no declared value gives `default`.
- A member is in a cycle when a plan its value is made from reaches the type that holds it. When the member's type is a class or an interface other than that type, it is a back reference: it points at the nearest value above it that is already constructed and is an instance of its type, and is never null then. A member declared as an interface or a base class points at the ancestor that implements it or derives from it. A value whose ancestor is still in its constructor, such as an item of a collection that the constructor takes, finds none.
- A member in a cycle with no value to point at stops when a type of the cycle is already being made above it. A member whose type is the type that holds it, or a collection of that type, looks above the value that holds it, so it is made once below that value, as `Employee.Manager` and `Category.Parent` are, and stops at the next level. Step 4 made this change, so that the worked example of [Guessing a member's pattern](#guessing-a-members-pattern) has a manager. A settable member is left as it was, a constructor parameter or `init` member that is a collection is empty, and one that is nullable is null. A needed member that is neither nullable nor a collection does not stop. An optional `init` member that is neither nullable, a collection nor a back reference is never filled.
- An interface or abstract class picks among the types its own `[JsonDerivedType]` attributes list, in their order, or else among the concrete types that implement it in the assembly that declares it and in the compilation, in the order of their names. A type the generated file cannot name, such as an internal type of another assembly or a file-local type, and a generic type are not picked. One draw picks the type, and its plan makes the value in the same context.
- `[assembly: GenerateAs<TService, TImplementation>]` replaces that choice. `TService` can also be a class, whose own plan it replaces. Two for the same `TService` are picked among. A `TImplementation` that is abstract, the same as `TService`, or itself a `TService` of `GenerateAs` is not picked.
- `[DoNotGenerate]` goes on a property, a field or a constructor parameter. A constructor parameter is also left alone when the property or field of its name, ignoring case, has it, so `[property: DoNotGenerate]` on a positional record works. `[assembly: DoNotGenerate<T>(name)]` matches a member that `T` declares, or a member of `T` itself, or a constructor parameter of `T` by name ignoring case. A member left alone does not reach its type. A constructor parameter or `required` member left alone gets `default`.
- A `Generate` call for a collection, an enum or a type with a plain draw gets a plan that makes the value. Its items have the name `Item`. The plan of `T?` for a value type is null one time in ten. The plan of a reference type is one plan for `T` and `T?`, and is never null.

### Which rule fills a member

The generator decides at build time, from the most specific rule to the least:

1. A generator attribute on the member or parameter.
2. `[GenerateWith]` on the member's type.
3. A code provider of [Providers in code](#providers-in-code), first by name, then by type.
4. The built-in pattern. The member's name picks it, validation attributes narrow it, and the member's type is the fallback.

The plan records which rule won for each member. The JSON file of a failure shows it, so a reader sees why `City` is `Northbrook`. The record part of step 8 built this: each `GenerateMember` that the generator writes has the `Pattern` and `Reason` of its row of the table above the plan.

The generators part of step 7 built rules 1 and 2, as [Generators](#generators) says. The table above each plan names the generator of a member as the `generator` pattern, with the attribute that attaches it. A plan whose type has a generator says so above the table. The providers part of step 7 built rule 3, as [Providers in code](#providers-in-code) says. The table names the provider of a member as the `provider` pattern, with the member and the attribute, such as `ShopData.Sku, [GenerateFor("*Sku")]`.

### Diagnostics

The generator reports these with the prefix `VGD`:

- A planned type with no accessible constructor.
- A member whose type has no plan, no generator and no built-in pattern.
- A generator attribute whose generator does not implement `IGenerator<T>` for the member's type.
- Two code providers that match the same member with the same rank.
- A cycle that cannot be closed.
- A `Where` selector that is not a member path.
- `Validity.Invalid` on a type with no rule the generator can read. The warning says the type has no validation rule the generator can read, so it cannot make an invalid value, and asks for a validation attribute or a validator, or for `Validity.Invalid` to be removed.
- `Invalid()` or `Breaks(rule)` on a member that has no such rule. A warning that names the member.
- An override that breaks a declared rule on a `Valid` call, when its value is a constant, such as `Where(t => t.Quantity).Is(500)` against `[Range(1, 100)]`. The warning says the value is not valid. This catches a test that thinks it tests the valid path and does not.
- A rule that construction cannot reach. Info, as above.

These come from an analyzer that reads each call. It generates nothing for the call.

`VerificationGlue.Tests.DependencyInjection` reports VGD0001 and VGD0002, so the diagnostics of generated data start at VGD0003. Step 3 of [Delivery](#delivery) built the three that read plans. `PlanAnalyzer` reads each call and `[assembly: GenerateType]` as the generator does and reports at it:

- [VGD0003](../diagnostics/VGD0003.md), an error, for a type with no accessible constructor that keeps the named type from getting a plan. The message gives the path from the named type, such as `customer.Token`.
- [VGD0004](../diagnostics/VGD0004.md) for a member whose type has no plan. Generators and patterns come with steps 4 and 7. It is a warning when the plan leaves the member as the constructor set it or passes `default`. It is an error when the plan must pass a value that cannot be `default`, so the named type gets no plan. A member with `[DoNotGenerate]` is not reported.
- [VGD0005](../diagnostics/VGD0005.md), an error, for a cycle whose every member must have a value and is neither nullable nor a collection. A back reference in such a cycle finds no ancestor, because each ancestor is still in its constructor or object initializer.

Step 5 added [VGD0006](../diagnostics/VGD0006.md), a warning, for each regular expression of a member that the generator cannot draw, with the reason, such as `uses a lookahead at index 1`. The member gets the value it would get with no pattern.

Step 7 added [VGD0007](../diagnostics/VGD0007.md), an error, for a `Where` selector that is not a member path, with the reason, such as `it calls a method`. `OverrideAnalyzer` reports it at the selector. It needs no plan, so it reports a selector of a generic `T` too.

The generators part of step 7 added two diagnostics that `GeneratorAnalyzer` reports. They need no `Generate` call, so they report at the declaration:

- [VGD0008](../diagnostics/VGD0008.md), an error, at a generator attribute that the plan does not call, with the reason: the generator does not implement `IGenerator<T>` for the type of what the attribute is on, the generated file cannot name the generator or make the attribute, or another generator attribute on the same target fills it first.
- [VGD0009](../diagnostics/VGD0009.md), a warning, at `new Random` or `Random.Shared` inside a type that implements `IGenerator<T>`, as [`GenerateContext`](#generatecontext) says.

The providers part of step 7 added two errors:

- [VGD0010](../diagnostics/VGD0010.md) at a `[GenerateFor]` that the plans cannot use, with the reason, such as `it is not static`. `ProviderAnalyzer` reports it at the attribute. It also reports a provider of a type that `[assembly: GenerateProviders]` shares when the member or a type that holds it is not public.
- [VGD0011](../diagnostics/VGD0011.md) for two providers that match one value at the same rank. `PlanAnalyzer` reports it at each call whose plans reach the value, with its path, such as `'Sku' of 'Shop.Product'`. `ProviderAnalyzer` reports two lists that replace one built-in list for the same culture at each of them.

The analyzer part of step 6 added four diagnostics that `ValidityAnalyzer` reports. It reads the plans as the generator does, and `PlanRules`, which the generator uses to write `GeneratePlan<T>.Rules`, gives it the rules of each member at its path. A type that is or holds a type parameter and a type with a plan written by hand get none:

- [VGD0013](../diagnostics/VGD0013.md), a warning, at the `Validity.Invalid` argument of `Generate.A<T>` or at `[Generate(Validity = Validity.Invalid)]` when `Rules` has no declared rule. The reason says whether the type has no rule, only inferred rules, or only rules that a guard clause reads. Overrides are not counted.
- [VGD0014](../diagnostics/VGD0014.md), a warning, at `Invalid()` or `Breaks(rule)` when `Rules` has no such rule at the path of the selector, at any index. The message lists the rules that the member has, as `Rule.StringLength from [StringLength]`. It reads a mark outside a `Generate` call too, such as in an `Action<Overrides<T>>` kept in a field.
- [VGD0015](../diagnostics/VGD0015.md), a warning, at the constant of `Is` when it breaks a declared rule of the member, on a `Generate.A<T>` call whose validity is `Valid` and that marks no member. It checks a rule as its validator does: null for `[Required]`, the length of a string, a number outside a range or not a multiple, an email or a URL, a pattern with no match ignoring case, the allowed and denied values, and an enum member. A range of dates and a value that is not a constant are not checked.
- [VGD0016](../diagnostics/VGD0016.md), an info, at `Generate.EachInvalid<T>()`, `Validity.Invalid` and `[Generate(Validity = Validity.Invalid)]` for each rule of a member that a guard clause reads. `PlanRule.Guarded` marks such a rule.

The mechanism part of step 9 added one diagnostic:

- [VGD0017](../diagnostics/VGD0017.md), an error, at a `[LanguagePack]` on a class that the registration cannot make, with the reason, such as `it is abstract`. `LanguagePackAnalyzer` reports it at the attribute, and the generator does not register the class.
- [VGD0018](../diagnostics/VGD0018.md), an error, at the `Profile` of a `[Generate]` and the name of `[assembly: GenerateProfile]` when it is not one of the four profiles, ignoring case. `ProfileAnalyzer` reports it at the name. The registration does not set such a name, and `Generate.Parameter` throws for it.

## Guessing a member's pattern

The generator reads a member's name with the names around it, all at build time, and scores the patterns that could fit. The highest score wins, and the plan keeps the reason.

### The path from the root

A member's context is every name from the root of the value down to it, and the namespace of the root's type.

| Path | Guess |
|---|---|
| `Order.ShippingAddress.City` and `Order.BillingAddress.City` | Two addresses that are usually the same and sometimes differ, by a recorded draw |
| `Employee.Manager.Email` | The same company domain as `Employee.Email` |
| `Patient.DateOfBirth` and `Customer.DateOfBirth` | An age of 0 to 100 for a patient, and 18 to 90 for a customer |
| `Invoice.Lines[].Amount` and `Invoice.Total` | `Total` is the sum of the line amounts |
| `Shop.Billing.Charge.Amount` and `Hr.Payroll.Shift.Rate` | The namespace gives the domain: money in billing, an hourly rate in payroll |

### The shape of the type

A type with `Street`, `City` and `PostalCode` is an address, whatever its name is: `Location`, `ShipTo` or `Destination`. The generator scores each type against known shapes:

| Shape | Members | Rule it adds |
|---|---|---|
| Address | street, city, state or region, postal code, country | Filled as one coherent address |
| Person | first, last and full name, email, phone, birth date | `FullName` is `FirstName LastName`, the email is built from the names, the age fits the path |
| Money | `Amount` with `Currency` | Two decimals, an ISO 4217 currency, an amount that fits the currency |
| Geographic point | `Latitude` with `Longitude` | Valid ranges, and inside the address's country when the type has one |
| Range | `Start` and `End`, `From` and `To`, `Min` and `Max`, `CheckIn` and `CheckOut` | `End` is at or after `Start` |
| Audit | `CreatedAt`, `UpdatedAt`, `DeletedAt` | Created at or before updated, and `DeletedAt` mostly null |
| Confirmation | `Password` with `ConfirmPassword`, `Email` with `ConfirmEmail` | The two are equal |
| Count | `ItemCount` with `Items` | `ItemCount` is `Items.Count` |
| Tree | `Id` with `ParentId`, or a `Parent` of the same type | Each parent exists, and there is no loop |

These rules are inferred. [Declared and inferred rules](#declared-and-inferred-rules) says how `Validity.Invalid` treats them.

### The tokens of a name

- **Splitting.** `ShippingAddressLine1` gives `shipping`, `address`, `line` and `1`. Snake case, kebab case and the name in `[JsonPropertyName]` split the same way. The last token with a meaning picks the pattern, and the others narrow it. The token dictionary is part of the data, about 300 tokens.
- **Units.** `WeightKg`, `HeightCm`, `DurationMs`, `TimeoutSeconds`, `SizeBytes`, `PriceCents`. A member in cents is an `int` such as 499. A `TimeSpan` named `Timeout` is seconds to minutes long.
- **Prefixes and suffixes.** `Is`, `Has` and `Can` start a `bool`. `At`, `On`, `Date` and `Time` end a date. `Url`, `Uri`, `Id`, `Count`, `Code`, `Key`, `Hash` and `Token` each have a pattern, and `Code` is a short upper-case string. `Previous` and `Original` are near the current value. `Max` and `Min` pair with the member they bound.
- **Abbreviations.** `Addr`, `Qty`, `Amt`, `Desc`, `Dob`, `Tel`, `No`, `Num`, `Nbr`, `Pct` and `Dt`.
- **The declaring type.** `Name` on `Customer`, `User`, `Employee` or `Contact` is a person's name. On `Company`, `Vendor` or `Supplier` it is a company. On `Product` or `Item` it is a product name. On `Category` or `Tag` it is a word. `Title` and `Code` work the same way.
- **The member's type.** `Zip` as an `int` is a five-digit number, and as a `string` it uses the postal template. `Rating` as an `int` is 1 to 5. `Percent` is 0 to 100.

### Scores and reasons

Each candidate pattern gets a score from the member's tokens, its path, the shape of its type, its own type and its attributes. Two rules keep the guess honest:

- **The reason is visible.** The generated plan file holds a comment table of each member, its pattern and why, such as `Email: token "email", Person shape (FirstName, LastName), email from the names`. The JSON of a failure holds the same reason.
- **A weak guess is not used.** When no pattern scores well, the member gets lorem words that fit its rules. A wrong guess is worse than plain data, because it looks like a decision.

Step 4 of [Delivery](#delivery) built guessing from the tokens of a name, the declaring type, the member's type, its attributes, the path from the root and the shape of the type. These rules hold:

- The generator embeds `name-tokens.txt` from `src/VerificationGlue.Data/en/`, so the build and the package read the same tokens. A name splits at a change from lower to upper case, before the last capital of a run of capitals, between letters and digits, and at any character that is not a letter or a digit. Two or three neighbours that join into a `pattern` token or an alias of one are one token, so `FirstName` is `firstname` and `ZipCode` is `zipcode`. A token the list does not hold is read as its singular, so `Emails` is `email`. An alias is followed to the token it stands for.
- `At` and `On` pick a date only as the last token of a name of two or more, so `AddOn` is not a date.
- A name that starts with a `prefix` token is a `bool`, and nothing else. A `bool` member with no other guess is a plain `bool`, and a `Guid` member a version 7 UUID.
- The last `pattern` token picks the pattern. An earlier `pattern` token narrows a generic last token: `PhoneNumber` is a phone, `EmailAddress` an email, `CountryCode` an alpha-2 code, `ProductName` a product name and `ExpiryDate` a future date. A `name-part` modifier before `Name` gives a first, last or full name, `Job` before `Title` a job title, and `Next` before a date a future date. `Line` after `Address` with `1` is a street, and with `2` or more a second address line. A name with an `audit` modifier and no `pattern` token, such as `LastModified`, is a past date and time.
- A `unit` token sets the range of a number, such as 1 to 60,000 for `ms` and 1 to 100,000 for `cents`. A name with a unit and no `pattern` token, such as `WeightKg`, is a measure in that unit.
- `Name`, `Title`, `Code` and `State` read the type that holds the member, and then the base type that declares it. A `context` token or a `pattern` token in the type's name gives the domain: `Name` on `Customer` is a full name, on `Vendor` a company, on `Item` a product name, on `Tag` a word and on `Country` a country.
- The member's type picks the form of the pattern. `Zip` is a postal code from the templates as a `string` and a number from 10000 to 99999 as an `int`. A number is clamped to the range of its type, and a pattern that does not fit the type, such as `Email` on an `int`, is not used.
- `[EmailAddress]`, `[Phone]`, `[Url]` and `[CreditCard]` pick their pattern ahead of the name. `[Range]` narrows the range of a number to the part inside it, or replaces the range when the two do not overlap, and gives its own range to a number whose name picks nothing. It replaces the range of a year, which follows the reference date. A bound with more digits after the decimal point than the pattern draws raises the digits to fit it, so `[Range(0.1, 0.9)] decimal Level` draws with one.
- A candidate scores 100 from an attribute, 70 from two tokens or a token and the declaring type, 60 from one token or a unit, 50 from an `audit` modifier, 40 from the member's type, and 30 from `Name` or `State` alone. The highest that fits the type and scores 40 or more wins. A tie goes to the attributes, then the member's name, then its `[JsonPropertyName]`.
- A string with no pattern gets 1 to 3 lorem words. `[StringLength]`, `[MinLength]`, `[MaxLength]` and `[Length]` cut the words to the maximum and add words to the minimum. Text patterns, such as `Description`, fit the same way. Since step 5, a string of any other pattern is drawn again, up to eight more times, until it fits, and then cut or padded with lorem words.
- The values are drawn by methods of the generated `Values` class that call `EnglishData`, `Computed` and `Dates`, so a seed replays them. Language, culture, time zone, MIME type, file extension and user agent values are short arrays in that class until their lists ship.
- A comment table above each plan class gives each member, its pattern and the reason, such as `Name  full-name  token "name", declaring type "Customer" is a person`. A member that no pattern fills says why, such as `token "name" scores 30, below 40` or `token "email" does not fit int`. Below it, a second table gives each rule of the type, what gave it and its kind, such as `[Range]  declared  Salary is 30000 to 400000` or `Range  inferred  TerminatedOn is at or after HiredOn, and null 8 times in 10`. A declared rule comes first, and a validator rule that the generator does not read comes last, as `not read` with the reason.
- After its members are guessed, each planned type is scored against the shapes. A person has a full name, or a first and a last name, and one more of an email, a phone, a birth date and a username. A `Name` that scored 30 alone is then a full name. An address has two or more of a street, a city, a state and a postal code, each once, and a `State` alone is then a state code. A geographic point has one latitude and one longitude. Money has one currency and amounts drawn as `decimal` or `double`. A range has a start, named by `start`, `begin`, `from`, `hired`, `min`, `lower` or `checkin`, and an end, named by `end`, `finish`, `to`, `until`, `terminated`, `max`, `upper` or `checkout`, of the same type. They pair when the rest of their names is the same, or when they are the only start and end. An audit has `created`, then `updated` or `modified`, then `deleted`. A confirmation is a member with `confirm` and the member of the same name and type without it. A count is a `count` member whose other tokens name a collection, such as `ItemCount` and `Items`. A tree is a `Parent` of the type's own type, or an `Id` with a `ParentId`.
- A value that a shape draws once for the whole value, such as a person's names, an address or a currency, is kept by the value's context, so every member of the value reads the same draw in any order. The full name is the first and last names, the email and the username are built from them, the parts of an address are one `EnglishData.Address`, and an amount has the decimal places of the currency.
- A value that reads another member is made after it: the end of a range or an audit, a confirmation, a count, a parent's id and a sum. The plan writes the values of the constructor and the initializer as locals first when one reads another, and `Populate` reads a member through its public getter. A rule whose member the plan cannot read, such as a settable member that reads a constructor parameter with no property, is left out. A date at or after a start that is before the reference date is no later than the reference date, and otherwise up to a year after the start. A nullable end of a range and a nullable `DeletedAt` are null 8 times in 10.
- The path and the root's namespace are read at run time, because one plan serves every path its type is made at. An address under a member whose name has `Shipping`, `Billing`, `Mailing` or `Delivery` is the same as such an address beside it 4 times in 5, by a recorded draw. An email of a type named `Employee`, `Staff`, `Worker` or `Manager`, or of a type with a company, department or job title, is at a company domain that the topmost value of the email's declaring type above it keeps, so `Manager.Email` uses the domain of `Employee.Email`. A birth date gives an age of 0 to 100 when a member or type above it has `Patient` in its name, 0 to 17 under `Child`, and 18 to 90 otherwise. A `Rate` drawn as `decimal` or `double` is an hourly wage of 15 to 80 when the namespace of the root, or else of the type that declares it, has `Payroll`, `Hr`, `HumanResources`, `Wages` or `Timesheets`, money of 1 to 1,000 with `Billing`, `Invoicing`, `Payments`, `Finance` or `Accounting`, and a percent of 0 to 100 otherwise. A `Total` or `Subtotal` beside a collection whose items have an amount or total, or a price and a quantity, is the sum over the items.
- Every rule a shape or a path adds is marked inferred in the plan's model and its table. `Validity.Invalid` of step 6 breaks an inferred rule only with `Breaks(Rule.Inferred)`.
- A salary is drawn in whole units.

### A worked example

```csharp
public sealed class Employee
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public Employee? Manager { get; set; }
    public DateOnly HiredOn { get; set; }
    public DateOnly? TerminatedOn { get; set; }
    [Range(30_000, 400_000)] public decimal Salary { get; set; }
    public string Status { get; set; } = "";
}
```

- `Name` is a full name, because the type has the person shape.
- `Email` is built from that name at a company domain, and `Manager.Email` uses the same domain.
- `Manager` is an `Employee` one level down. The cycle stops at the second visit.
- `HiredOn` is in the past. `TerminatedOn` is mostly null, and after `HiredOn` when set, by the range shape and the `On` suffix.
- `Salary` is inside its range, in whole units.
- `Status` is `"Active"` or `"OnLeave"` when the code compares it with those constants, as [Facts from the user's code](#facts-from-the-users-code) describes, and lorem words otherwise.

With `Validity.Invalid`, `Salary` is `29,999.99` or `400,000.01`, the one declared rule. `TerminatedOn` before `HiredOn` needs `Breaks(Rule.Inferred)`.

### Facts from the user's code

The generator reads these from the compilation at build time. Each becomes a constraint, a list of values or a rule that `Validity.Invalid` can break.

1. **Validation attributes.** `[Range]`, `[StringLength]`, `[MinLength]`, `[MaxLength]`, `[Length]`, `[Required]`, `[EmailAddress]`, `[Phone]`, `[Url]`, `[AllowedValues]`, `[DeniedValues]`, `[Base64String]` and `[RegularExpression]`, matched by name with no package reference.
2. **FluentValidation validators.** `RuleFor(x => x.Email).EmailAddress().MaximumLength(100)` is syntax with literal arguments. The generator reads each `AbstractValidator<T>` in the compilation and turns its rules into rules on `T`. `Ordering.API` in [dotnet/eShop](https://github.com/dotnet/eShop) validates its commands with such validators.
3. **The rules of [ValidationModules](https://github.com/ipjohnson/ValidationModules)**, matched by name.
4. **EF Core mappings.** `[MaxLength]`, `[Key]`, `[Index(IsUnique = true)]` and `[ForeignKey]`, and the literal arguments of `IEntityTypeConfiguration<T>` calls such as `HasMaxLength(50)`, `IsRequired()` and `HasIndex(...).IsUnique()`. A unique member gets values that do not repeat in a test. A foreign key points at a generated parent, as Model Bakery does for Django.
5. **Regular expressions.** `[RegularExpression]`, a `[GeneratedRegex]` method, or `Regex.IsMatch(x.Sku, ...)` in a validator. The generator turns the pattern into a small automaton at build time, as Fare does at run time. The plan draws a path through it from the recorded source, so the strings replay and reduce.
6. **Route constraints.** `/orders/{id:int:min(1)}` and the parameters of a minimal API say which values bind, so an app test can make requests that reach the handler, or fail binding on purpose.
7. **Examples the user wrote.** `[Row(...)]` values, literals assigned to members in the test project such as `new Order { Total = 30m }`, `[DefaultValue]`, and `<example>` tags in XML docs, which Swashbuckle also reads. They become seed values that the plan mixes in, as a fuzzer's corpus does.
8. **Guard clauses** of a value type in the same compilation, such as `ArgumentOutOfRangeException.ThrowIfNegative(value)` or `if (value.Length > 50) throw`. For a type outside the compilation, the plan constructs it, catches `ArgumentException` and draws again, and Goal 2's health check counts how often.
9. **Serialization contracts.** `[JsonSerializable]` contexts list the types that cross the wire. `[JsonDerivedType]`, `[JsonRequired]` and `JsonStringEnumConverter` say which values are legal.
10. **Enum members, `const` fields and `switch` arms** in the same compilation give the values of a member such as `string Status`.
11. **Constants and comparisons in the code under test**, such as `if (order.Total > 100m)`, `status == "Shipped"` and `StartsWith("SKU-")`. They give exact edges: `99.99`, `100.00` and `100.01`. AFL and libFuzzer get much of their power from such dictionaries. A test project's generator sees a referenced project through its reference assembly, which has no method bodies. So this needs an opt-in analyzer in the product project that writes the constants it finds into an assembly attribute.

A string member that matches nothing gets lorem words that fit its rules. SimpleFixture padded with `'1'` and cut to fit `[StringLength]`, which could break an email. A plan picks a value that fits instead.

Step 5 of [Delivery](#delivery) built items 1, 2, 3, 4, 5, 7, 8, 9 and 10. These rules hold:

- Each plan keeps a list of rules. A rule has a name, such as `Range`, what gave it, such as `[Range]` or `BookingRules.Range`, its text, the members it names, its arguments as the invariant culture writes them, and whether it is declared or inferred. Every rule from an attribute, a rules class or a JSON contract is declared. Every rule from a shape or a path is inferred and has the name `Inferred`. Step 6 breaks the declared rules.
- An attribute is matched by the name of its class in `System.ComponentModel.DataAnnotations` or `ValidationModules.Constraints`, so neither package is referenced. The attributes of a constructor parameter and of the property or field of its name, ignoring case, are read together, so `[property: Range(1, 5)]` on a positional record counts.
- A rule of ValidationModules has the name of the DataAnnotations attribute it matches: `[Pattern]` is `RegularExpression` and `[ItemCount]` is `Length`. `[MultipleOf]`, `[EnumDefined]` and `[UniqueItems]` have their own names.
- A rules class is a class of the compilation that implements `ValidationModules.IValidationRulesFor<T>`. The generator reads the calls in the body of its static `Describe` method whose value is a member of the second parameter, such as `rules.Require(x.Guest).Length(2, 12)`. `Require`, `RequireAllowingEmpty`, `Length`, `Range`, `RangeAtLeast`, `RangeAtMost`, `MultipleOf`, `Pattern`, `AllowedValues`, `Count` and `Unique` are read with their constant arguments. `For` starts a chain. A chain stops at `Each` or `Nested`, and `Ensure` is not read. A rules class of a referenced assembly has no body to read.
- A validator is a class of the compilation that derives from `FluentValidation.AbstractValidator<T>`, matched by name. The generator reads each `RuleFor(x => x.Member)` statement in an instance constructor of it and of its base classes, and each call of the chain is a declared rule of the member of `T` of that name, ignoring case, or of a base type of `T`. `NotNull`, `NotEmpty`, `Length`, `MinimumLength`, `MaximumLength`, `InclusiveBetween`, `ExclusiveBetween`, `GreaterThan`, `GreaterThanOrEqualTo`, `LessThan`, `LessThanOrEqualTo`, `EmailAddress`, `CreditCard`, `Matches`, `IsInEnum`, `Equal` and `NotEqual` are read with their constant arguments, a `const` field included. `WithMessage`, `WithName`, `WithErrorCode`, `WithSeverity`, `WithState`, `OverridePropertyName`, `Cascade` and `DependentRules` change no rule. A rule's source is the validator and the method, such as `CreateOrderCommandValidator.NotEmpty`.
- A validator rule has the name of the attribute it matches: `NotEmpty` on a string or a reference is `Required`, `Length` is `StringLength`, `MinimumLength` is `MinLength`, `MaximumLength` is `MaxLength`, the comparisons and `InclusiveBetween` and `ExclusiveBetween` are `Range`, `Matches` is `RegularExpression`, `IsInEnum` is `EnumDefined`, `Equal` is `AllowedValues` and `NotEqual` is `DeniedValues`. `NotNull` and `NotEmpty` on a collection or a value type keep their names. `NotEmpty` on a collection keeps it from being null and gives it an item, and on a value type denies its default, such as `0` or `false`. The ranges of one member join, from attributes, rules classes and validators alike: each side keeps the tighter bound, and an exclusive bound wins a tie. So `GreaterThan(0).LessThanOrEqualTo(8)` draws 1 to 8, and `[Range(5, 10)]` with `GreaterThan(0)` draws 5 to 10. The reason of the member names the rules that give the bounds. The lengths of one string join into the tightest in the same way.
- The generator does not read a validator rule that runs code, such as `Must` or `Custom`, except a `Must` whose predicate only calls `IsMatch` on the value, as item 5 reads it, one that uses another validator, such as `SetValidator`, `ChildRules` or `Include`, one with an argument that is not a constant, one that does not fit the member's type, a method that is not of FluentValidation, a rule before `When` or `Unless` in its chain (only the one just before with `ApplyConditionTo.CurrentValidator`), a statement inside a `When` or `Unless` block, a rule set, an `if` or a method other than a constructor, the rules of `RuleForEach`, and a `RuleFor` whose lambda does not read a member of its parameter, such as `x => x.Address.City`. The table below the plan lists each as `not read`, with the reason, such as `cardExpiration: Must(BeValidExpirationDate) runs code`. `Invalid` never breaks such a rule, and a valid value may break it. A validator of a referenced assembly has no body to read.
- An EF Core mapping is read by name with no package reference. `[MaxLength]` is read as item 1 reads it. On the type or a base type, the `[Key]` members are one key, `[PrimaryKey]` is a key of the members it names, and `[Index]` with `IsUnique = true` is a unique index. The generator reads the `Configure` method of each class of the compilation that implements `Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<T>`, and each chain of calls in it whose receiver is the builder parameter. `Property(x => x.Name)` with `HasMaxLength(n)` is `MaxLength`, and with `IsRequired()` it is `Required`, which keeps a member that can be null from being null. `HasKey` is a key, and `HasAlternateKey` and `HasIndex(...).IsUnique()` are unique indexes. Each names its members with a lambda, an anonymous object or constant strings. A rule's source is the configuration and the method, such as `CustomerConfiguration.HasIndex`. Other calls change no value. A configuration of a referenced assembly has no body to read, and `OnModelCreating` is not read.
- A key or a unique index of one member keeps its values from repeating in a test. The plan draws it through `GenerateContext.Unique`, which draws again while the value equals a value of the same member made before in the scope, comparing strings ignoring case. It throws after 100 draws. A null is not kept. A key or an index of several members does the same for its first member, in the mapping's order, that no foreign key sets, so the combination does not repeat either. When a foreign key sets each member, the table lists the rule as `not read`. The plan makes a unique member before the other members, so a value below it reads the key that is set.
- A foreign key comes from `[ForeignKey]`, or from `HasOne` or `HasMany` with `WithOne` or `WithMany`, then `HasForeignKey`, `HasPrincipalKey` and `IsRequired`. On a foreign key `[ForeignKey]` names its navigation, and on a navigation it names its foreign key. With no `HasForeignKey`, the foreign key is the member that the convention of EF Core names, such as `CatalogBrandId` for the navigation `CatalogBrand`. The principal's key is the member of `HasPrincipalKey`, else its declared key of one member, else its member named `Id` or its type's name and `Id`. The foreign key is the key of its navigation. The navigation is never null when the foreign key cannot be null or `IsRequired` says so. With no navigation, the foreign key is the key of the nearest principal above it, as `OrderLine.OrderNumber` is under `Order.Lines`, or its own draw when there is none. A foreign key of several members, one whose type is not the type of the key, and one that the plan makes before it can read its navigation are listed as `not read`.
- `[Required]`, `Require` and `[JsonRequired]` keep a nullable member from being null. A string is never empty or white space, because no pattern gives one.
- `[Range]` reads two whole or real numbers, a type and two strings, or the named `Min` and `Max` of ValidationModules. An exclusive bound moves in by one for a whole number, by one day for a `DateOnly`, by one tick for another date or time, and by 0.01 for a real number, or by one in the last digit of a bound with more digits. A bound left out is a million from the other, ten years for a date and one day for a time. A date, time or `TimeSpan` is drawn inside its bounds in ticks. A number is narrowed as step 4 says.
- `[MultipleOf]` and `MultipleOf` draw a whole number of divisors inside the range, or inside the range of the type, or a million either side of zero for a real type.
- `[AllowedValues]` and `AllowedValues` pick one of their values that has the member's type, without the denied ones. `[DeniedValues]` draws again, up to 16 more times, while the value is denied. A value of an enum member is written as a cast of its number.
- `[Base64String]` draws random bytes, three at a time, whose Base64 fits the length. `[FileExtensions]` gives a lorem word with one of its extensions, `png`, `jpg`, `jpeg` or `gif` by default, without dots and in lower case.
- `[UniqueItems]` and `Unique` make a list or an array with no item twice, drawing up to four times the count, so a type with few values can give fewer items. `[ItemCount]` and `Count` give the count as `[Length]` does.
- A member with a declared rule that limits its value beyond its length, such as `[Range]`, `[AllowedValues]` or `[Base64String]`, is left out of the shapes of its type, so an inferred rule never breaks a declared one.
- A regular expression comes from `[RegularExpression]`, `[Pattern("...")]` with its `Options`, `[Pattern(typeof(P), nameof(P.Sku))]` and `rules.Pattern(x.Sku, P.Sku)`, which name a `[GeneratedRegex]` method or property, and FluentValidation `Matches`. `Matches` takes a constant pattern with constant options, a call of a `[GeneratedRegex]` method, a `[GeneratedRegex]` property, or `new Regex(...)` with constant arguments. A `Must` counts when its predicate, a lambda or a method of the compilation, has a body that only calls `IsMatch` on the value, such as `Must(sku => Regex.IsMatch(sku, "^[A-Z]{3}$"))` or `Must(BeSku)` with `bool BeSku(string sku) => Sku().IsMatch(sku)`. Each is a declared rule named `RegularExpression` with the pattern as its argument.
- The generator parses the pattern at build time into a position automaton. It has a start state and a state for each character that the pattern reads, and each state goes to each state that can read the next character. The plan holds a `RegexAutomaton` of `VerificationGlue.Data` with these tables in a static field.
- The syntax read is a subset of .NET's: literal characters and escaped symbols, the escapes `\t \n \r \f \v \e \a \0 \xHH \uHHHH \cX`, `.`, sets with ranges, negation and subtraction such as `[a-z-[aeiou]]`, `\d \w \s \D \W \S`, `\p{L} \p{Lu} \p{Ll} \p{N} \p{Nd}` and their `\P` forms, groups that only group, `(?#...)` comments, inline options `(?imnsx-imnsx)` and `(?imnsx-imnsx:...)`, alternation, the quantifiers `* + ? {n} {n,} {n,m}` and their lazy forms, and `^ $ \A \z \Z` where nothing before or after them can read a character. Every `RegexOptions` value but `RightToLeft` is read. A quantifier repeats at most 1000 times, and an automaton has at most 1000 states.
- A pattern outside the subset is [VGD0006](../diagnostics/VGD0006.md), and its member gets the value it would get with no pattern. Lookarounds, atomic groups, conditionals, balancing groups, backreferences, `\b \B \G`, other Unicode categories, an anchor between characters, characters outside the Basic Multilingual Plane and `RightToLeft` are outside it, and so is a `[Pattern]` or `rules.Pattern` whose regex the generator cannot read.
- A set that a negation or a class gives draws from printable ASCII, U+0020 to U+007E. `.` and `[^a]` draw from it, `\w` is `[0-9A-Za-z_]` and `\s` is a space. Under `IgnoreCase`, a negation leaves out both cases of each letter. Each string the automaton draws matches from its start to its end, so it matches under every option.
- The plan walks from the start. At each state one draw picks between ending the string, when the state accepts, and each next state, and a second draw picks the character of that state's set. Choice 0 ends the string or goes toward the nearest accepting state, and character 0 is the first digit or letter of the set. A choice with one option draws nothing. So a replay that lowers its choices gives a shorter string, and a replay with no choices gives the shortest match, such as `AA-0000` for `^[A-Z]{2}-\d{4}$`.
- The length that `[StringLength]`, `[MinLength]`, `[MaxLength]` and the validator rules give bounds the walk, and `[Required]` raises the least length to 1. A next state is a choice only when the string can still end inside the length. With no maximum, a string has at most 32 characters more than the longer of the shortest match and the least length. When no path fits the length, the walk takes the shortest path.
- The patterns of one member join into one automaton, whose states are pairs of states that read a common character. A pattern that matches no string that the others match is VGD0006.
- A rule that calls `IsMatch` passes a string that holds a match anywhere. When its member has another pattern or a length rule, a side of its pattern with no anchor takes any printable characters, so `MinimumLength(8).Matches("[A-Z]").Matches("[a-z]").Matches("[0-9]")` draws 8 characters or more with an upper case letter, a lower case letter and a digit among them. A pattern alone draws only strings that match it from start to end.
- `[RegularExpression]` of DataAnnotations passes a value only when the first match starts at its start and ends at its end, so `Mr|Mrs` rejects `Mrs`. For it the plan checks each string with `Regex.Match`, walks again up to 16 times in all, and then gives the shortest path. The other rules call `IsMatch`, which a string that matches from start to end passes.
- `[JsonSerializable(typeof(T))]` on a class names `T` as `[GenerateType]` does, when `T` is a class or struct a plan can make, or an interface or abstract class. A collection, an enum or a plain type gets no plan from it. The analyzer does not report on these types.
- A member whose type has `[JsonDerivedType]` attributes has a declared rule that names the types it lists. An enum member has a declared rule when `JsonStringEnumConverter` or `JsonStringEnumConverter<TEnum>` is the `[JsonConverter]` of the member or of the enum, or when a class of the compilation has `[JsonSourceGenerationOptions]` with `UseStringEnumConverter = true` or the converter in `Converters`. The draw is a declared value already.
- A string member with no attribute that picks a pattern and no regular expression gets the values that the code of the same compilation gives it, each a literal that fits its length and is not denied. The string constants of the arms of a `switch` statement or expression on the member come first, with `or` patterns and `const` fields read as their values. Else an enum or a class whose name is the type's name and the member's, or the member's alone, with `s`, `es`, `Values`, `Names` or `Constants` after it or nothing, gives its member names or its `const string` fields. So `Ticket.Priority` reads `TicketPriority` and `Ticket.Channel` reads `Channels`. These values are not a rule, so `Invalid` does not break them.
- The examples of a member come from the compilation of the test project: a literal assigned to the property or field in an object initializer, a `with` expression or an assignment, a literal argument of a constructor for its parameter, and each value of a `[Row]` of VerificationGlue.Tests for a member whose name is the name of its parameter, ignoring case, of a type that a `Generate.A`, `Many` or `Populate` call in the method names. A `[Row]` on a class gives the parameters of its constructor with the most parameters, and the calls in the class name the types. A row of a method that generates nothing gives no examples, so a value written for another test does not reach every member of its name. `[DefaultValue]` on the member, with a constant or a type and a text, and the text of each `<example>` in its XML documentation are examples too. The comment is read from the source when the compilation does not parse documentation.
- An example is kept when it is a value of the member's type and passes the declared rules the generator can check at build time: the length, `[Required]`, the range, `[MultipleOf]`, `[DeniedValues]`, the regular expressions, `[EmailAddress]`, `[Url]` and `[FileExtensions]`. A text is read in the invariant culture as a number, a `Guid`, a date or a time. A string, a `char`, a number, a `Guid`, a date or a time takes examples. An enum, a `bool`, a collection, a member of `[AllowedValues]`, a member with `[Phone]`, `[CreditCard]`, `[Base64String]` or a regular expression the generator cannot read, and a member that a shape of its type draws, makes from another member or names in an inferred rule, or that a foreign key sets, take none, so an example never breaks an inferred rule.
- The plan picks one of the examples of a member one time in four, with one draw for the choice and one for the example, and draws as before otherwise. The table above the plan adds the count and the sources to the reason, such as `mixed with 2 examples from [Row] and assignments`.
- The guard clauses of a type of the compilation are read from the constructor that the plan calls, the initializers of the members of a type whose primary constructor it calls, and the `set` and `init` accessors of its properties. A guard is a statement of the body, not one nested in another statement. Each becomes the declared rule of the validator rule of the same meaning, whose source is the type and the method, such as `Quantity.ThrowIfNegative`, or `Sku guard` for a condition. `ThrowIfNull` is `NotNull`, `ThrowIfNullOrEmpty` is `NotNull` and `MinLength` 1, `ThrowIfNullOrWhiteSpace` is `Required`, `ThrowIfNegative`, `ThrowIfNegativeOrZero` and the comparisons with a constant are `Range`, `ThrowIfZero` and `ThrowIfEqual` are `DeniedValues`, and `ThrowIfNotEqual` is `AllowedValues`.
- An `if` with no `else` whose body only throws, and a `throw` expression after `??` or in a branch of `?:`, give a rule for each comparison of a parameter, or of the `Length` of a string parameter, with a constant, each null check, `string.IsNullOrEmpty`, `string.IsNullOrWhiteSpace` and `Regex.IsMatch` on the parameter. `||` in a condition that throws, `&&` in one that must hold, and `!` are read. A guard that names a parameter and that the generator cannot read, such as `if (!IsLabel(label)) throw`, `ThrowIfNotEqual(weight % 2, 0)` or `if (ceiling < floor) throw`, which compares two parameters, is listed as `not read` with the reason. A guard that names no parameter is not read.
- The plan of a type outside the compilation, and of a type with a guard listed as `not read`, makes its value through `GenerateContext.Construct`. It makes the value again from the same source while the constructor, an initializer or a setter throws `ArgumentException`, up to 100 values in all, and then throws `InvalidOperationException` with the last `ArgumentException` inside. `GenerateScope.Retries` counts each value made again for its type, for Goal 2's health check to read. A value made again keeps the unique values that the rejected value drew.

### Built-in patterns

| Pattern | Picked by | Example |
|---|---|---|
| First, last and full name | `FirstName`, `GivenName`, `LastName`, `Surname`, `FullName`, `Name` on a person type | `Ava`, `Harrison`, `Ava Harrison` |
| Email | `Email`, `EmailAddress`, `[EmailAddress]` | `ava.harrison@example.com` |
| Username, password | `Username`, `Login`, `Password` | `ava.h42`, `Tq7!m2Vx9pLa` (upper, lower, digit, symbol, 12 long) |
| Phone | `Phone`, `Mobile`, `[Phone]` | `(614) 555-0148` |
| Street, city, state, postal code, country | `Street`, `AddressLine1`, `City`, `Town`, `State`, `Zip`, `PostalCode`, `Country`, `CountryCode` | `4127 Ashford Lane`, `Northbrook`, `OH`, `43215`, `US` |
| Company, job title, department | `Company`, `Employer`, `JobTitle`, `Department` | `Harrison & Okafor`, `Senior Data Analyst` |
| Product, SKU, category | `ProductName`, `Sku`, `Category` | `Ergonomic Steel Kettle`, `OL-58213` |
| Money, quantity, percent, rating | `Price`, `Amount`, `Total`, `Cost`, `Quantity`, `Count`, `Percent`, `Rating` | `24.99`, `3`, `40`, `4` |
| Dates | `DateOfBirth`, `Birthday`, `CreatedAt`, `UpdatedAt`, `Expires` | a past date, an age 18 to 90, a future date |
| Identifiers | `Id`, `*Id` as `int` or `long`; `Guid` members | a sequence; a version 7 UUID |
| Text | `Description`, `Notes`, `Comment`, `Body`, `Title`, `Subject`, `Slug`, `Tags` | lorem sentences, a title, `ashford-lane` |
| Web | `Url`, `Website`, `Domain`, `IpAddress`, `MacAddress`, `UserAgent` | `https://example.com/ashford-lane`, `192.0.2.14` |
| Codes with a checksum | `CardNumber`, `Iban`, `Isbn`, `Ean` | Luhn-valid test card, IBAN with check digits, ISBN-13 |
| Formats | `Currency`, `Language`, `Culture`, `TimeZone`, `MimeType`, `FileName`, `Version`, `Color` | `EUR`, `de`, `en-GB`, `Europe/Berlin`, `image/png`, `notes.pdf`, `1.4.2`, `#3a7bd5` |

## Generators

```csharp
public interface IGenerator<T>
{
    T Generate(GenerateContext context);
}

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter |
                AttributeTargets.Class | AttributeTargets.Struct)]
public class GenerateWithAttribute<TGenerator> : Attribute where TGenerator : new();
```

There are two ways to attach a generator, and the generator checks both at build time:

- `[GenerateWith<TGenerator>]` on a member, a parameter or a type. The class is not sealed, so a team derives `[CustomerEmail]` from it.
- Any attribute that implements `IGenerator<T>` itself, such as `[Between(10, 20)]` with its bounds as constructor arguments.

The generator knows the member's type, checks that the generator implements `IGenerator<TMember>`, and writes a typed call with no cast. A mismatch is a build error, [VGD0008](../diagnostics/VGD0008.md).

A generator on a type handles rules across members. It asks for the plan's value and changes it:

```csharp
public sealed class OrderGenerator : IGenerator<Order>
{
    public Order Generate(GenerateContext context)
    {
        var order = context.Default<Order>();
        order.Total = order.Lines.Sum(line => line.Price * line.Quantity);
        return order;
    }
}
```

The generators part of step 7 built both ways, `IGenerator<T>`, `GenerateWithAttribute<TGenerator>` and `Default<T>()`. These rules hold:

- The generator must implement `IGenerator<T>` for exactly the type of what the attribute is on, ignoring nullable reference annotations. `IGenerator<string>` fills a `string?` member, and `IGenerator<int>` does not fill an `int?` member.
- The plan holds one instance of each generator in a static field, made with `new TGenerator()` or with the attribute's own constructor and arguments, and calls it for every value. The call is `c0.Use<string>(Member_Email_Generator, static p0 => ...)`, after the check for an override, so an override wins over a generator.
- A generator on a member or a constructor parameter wins over every other rule. A constructor parameter also takes the generator attribute of the property or field of its name, ignoring case, as `[property: CustomerEmail]` on a positional record puts it. The plan does not make the member null, keep it unique, relate it to another member or stop a cycle at it, and a shape of the type infers no rule that names it. `[DoNotGenerate]` wins over a generator.
- A generator on a type wraps the type's plan, so a member, an item and a `Generate` call of that type all get its value. `Generate.Populate` fills the members of a value it is given and does not call it.
- A member or a type that no plan can make still gets a plan with a generator, and `Default<T>()` throws in it. VGD0003 and VGD0004 do not report it.
- `GenerateWithAttribute<TGenerator>` has `Inherited = false`, because the generator of a base type makes values of the base type.

### `GenerateContext`

```csharp
public sealed class GenerateContext
{
    public GenerateSource Source { get; }       // every draw recorded
    public GenerateMember Member { get; }
    public GenerateContext? Parent { get; }
    public object? Instance { get; }            // the object being filled; null for a constructor argument
    public string Path { get; }                 // "Lines[2].Price", from the value of the Generate call
    public string Profile { get; }
    public string Culture { get; }
    public DateTime Reference { get; }          // the date this value's dates are relative to
    public int Depth { get; }
    public GenerateContext ForMember(GenerateMember member, object? instance = null);
    public GenerateContext ForItem(GenerateMember item, int index);
    public T Value<T>(GenerateMember member, GeneratePlan<T> plan, object? instance = null);
    public bool HasOverride { get; }            // a Where override sets the value at Path
    public bool HasOverrideBelow { get; }       // a Where override names a path below Path, or its count
    public T Override<T>();                     // the value of that override
    public int Count(int min, int max);         // the number of items of the collection at Path
    public int Count(int min, int max, int least);   // the same, with the fewest items the rules allow for boundary
    public T Default<T>();                      // what the plan gives this member without this generator
    public T Use<T>(IGenerator<T> generator, Func<GenerateContext, T>? plan = null);   // a plan calls a generator
    public T A<T>();                            // a value of another type from its plan
    public T Create<T>(GeneratePlan<T> plan);   // the shared value of T, or the plan's value
    public T? Get<T>() where T : class;         // VerificationGlue.Tests puts TestContext here
}

public sealed class GenerateMember
{
    public GenerateMember(string name, Type type, GenerateMemberKind kind, Type? declaringType = null,
        bool isNullable = false, bool isRequired = false, Func<Attribute[]>? attributes = null,
        string? pattern = null, string? reason = null);

    public string Name { get; }                 // "Price"
    public Type Type { get; }
    public Type? DeclaringType { get; }
    public GenerateMemberKind Kind { get; }     // Root, Parameter, ConstructorParameter, Property, Field, Element
    public bool IsNullable { get; }
    public bool IsRequired { get; }
    public IReadOnlyList<Attribute> Attributes { get; }
    public string? Pattern { get; }             // "email", the rule that fills it, from the table above its plan
    public string? Reason { get; }              // "token \"email\""
}
```

These map SimpleFixture's `DataRequest`: `RequestName` to `Member.Name`, `RequestedType` to `Member.Type`, `DependencyType` to `Member.Kind`, `ParentRequest` to `Parent`, `Instance` to `Instance` and `RequestDepth` to `Depth`. `ExtraInfo`, which held a `PropertyInfo` or `ParameterInfo`, becomes `Member.Attributes` and `Path`, with no reflection.

- A plan calls `ForMember` for each member it fills, and `Value` to fill a member from another plan. The new context has the member, the instance, this context as its parent, the path one member longer and the depth one more.
- A plan calls `ForItem` for each item of a collection it fills. The new context has the item's member, no instance, this context as its parent, the path with `[index]` added and the depth one more.
- `A<T>()` makes its value in a context with a `Root` member of `T`, at the same path.
- A value more than 64 members deep throws `InvalidOperationException` with its path, in place of a stack overflow. A generated plan closes its cycles, so only a plan written by hand reaches it.
- `HasOverride`, `HasOverrideBelow`, `Override<T>()` and `Count` read the overrides of the `Generate` call, as [How an override reaches a plan](#how-an-override-reaches-a-plan) says. A context with no overrides draws `Count` from `Source`.
- Step 3 of [Delivery](#delivery) built `Source`, `Member`, `Parent`, `Instance`, `Path`, `Depth`, `ForMember`, `ForItem`, `Value` and `A<T>()`. Step 7 built `HasOverride`, `HasOverrideBelow`, `Override<T>()` and `Count`, and its generators part built `Default<T>()`. Its providers part built `Culture`, the culture of the scope that was current when the value of the `Generate` call began. The parameter part of step 8 built `Profile`, `Reference` and `Create(plan)`, which gives the shared value of a `[Generate(Shared = true)]` parameter or else the plan's value. `Get<T>()` comes with a later part of step 8. The profiles part of step 10 made the plans draw by `Profile`, through `ProfileValues`.
- A plan calls a generator through `Use<T>(IGenerator<T> generator, Func<GenerateContext, T>? plan = null)`, which the generators part of step 7 added. It passes the generator a copy of the context that holds `plan`, and `Default<T>()` calls `plan` in it. `Default<T>()` throws `InvalidOperationException` on a context that no plan passed to a generator, when `plan` is null, and when `T` is not the type of the value.

A generator must draw from `context.Source`. A generator that calls `Random` itself gives values that a seed does not replay and that Goal 2 cannot reduce. An analyzer warns on `new Random` and `Random.Shared` inside a type that implements `IGenerator<T>`, [VGD0009](../diagnostics/VGD0009.md).

### `GenerateSource`

```csharp
public sealed class GenerateSource
{
    public GenerateSource(long seed);
    public static GenerateSource Replay(IReadOnlyList<ulong> choices);
    public IReadOnlyList<ulong> Choices { get; }
    public bool Overran { get; }

    public int Int(int min, int max);
    public long Long(long min, long max);
    public decimal Decimal(decimal min, decimal max, int scale);
    public double Double(double min, double max);
    public bool Bool();
    public T Pick<T>(IReadOnlyList<T> values);
    public int Count(int min, int max);
    public string String(int minLength, int maxLength, CharSet chars);
    public DateTime DateTime(DateTime min, DateTime max);
    public Guid Guid();
}
```

Every method is built on one primitive, a whole number between two bounds. [Seeds and replay](#seeds-and-replay) gives the reason.

- Every bound is included, so `Int(1, 6)` can give 6.
- `Decimal` draws a whole number of units of its scale, so each value of that scale in the range is equally likely. `Double` cuts its range into 2<sup>53</sup> equal steps.
- `CharSet` holds the characters of `String` in a fixed order. It has `Digits`, `Lowercase`, `Uppercase`, `Letters`, `LettersAndDigits` and `PrintableAscii`, and a constructor that takes a string.
- `Guid` gives a version 4 GUID from two draws of 64 bits.

## Providers in code

```csharp
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Field | AttributeTargets.Property)]
public sealed class GenerateForAttribute : Attribute
{
    public GenerateForAttribute();                  // match by return type or element type
    public GenerateForAttribute(string name);       // match by member name; '*' is a wildcard
    public string? Culture { get; init; }
}
```

A static method `T M(GenerateContext)` or a static list of `T` marked `[GenerateFor]` is a provider.

```csharp
public static class ShopData
{
    [GenerateFor("*Sku")]
    public static string Sku(GenerateContext c) => $"SKU-{c.Source.Int(1000, 9999)}";

    [GenerateFor]
    public static Money Money(GenerateContext c) => new(c.Source.Decimal(0, 500, 2), "USD");

    [GenerateFor("ProductName")]
    public static readonly string[] ProductNames = ["Tea", "Mug", "Kettle"];

    [GenerateFor(Dataset.FirstName, Culture = "fr")]
    public static readonly string[] FrenchFirstNames = ["Camille", "Louis", "Chloé"];
}
```

- The generator finds the providers of a compilation once, by the members marked `[GenerateFor]`.
- It checks their shape. A method that is not static, that takes other parameters or that returns `void` is a build error.
- It writes a direct call, such as `ShopData.Sku(c)`, into each plan whose member the provider matches. There is no lookup and no delegate at run time.
- A list becomes a dataset that `Source.Pick` draws from.
- `Dataset.FirstName` and the other built-in dataset names replace a built-in dataset, for every language or for one.
- A library of shared providers declares `[assembly: GenerateProviders(typeof(ShopData))]`. The generator of a project that references it reads that assembly attribute and no types of the library.

The providers part of step 7 built `[GenerateFor]`, `[assembly: GenerateProviders]` and the replacement of built-in lists. These rules hold:

- The generator reads the providers of a compilation once: the static methods, fields and properties of its own types that have `[GenerateFor]`, and the members of each type that a reference lists in `[assembly: GenerateProviders]`. It does not use `ForAttributeWithMetadataName`, because the plan of each `Generate` call is read in the step of that call, which sees the compilation and not the other steps. The read is kept for the compilation, so each call reads none again.
- A method is `static T M(GenerateContext)`, not generic and not returning a reference. A list is a static field or property whose type implements `IReadOnlyList<T>` for one `T`, or is a `Dataset`. A plan calls a method as `ShopData.Sku(c0)`, draws from a list with `c0.Source.Pick(ShopData.ProductNames)`, and from a `Dataset` with `ShopData.Codes.Pick(c0.Source)`, which keeps its weights. A provider the plans cannot call, such as a `private` member, or a member of a reference that is not public, is not used.
- A provider matches a value whose type is its `T`, ignoring nullable reference annotations, as a generator does. A provider of `int` does not fill an `int?`. With a name, it matches a value whose name matches, ignoring case, where `*` stands for any characters. The name of a member is its own, a constructor parameter's included, and an item of a collection or the value of a dictionary has the name of the member that holds it, so `[GenerateFor("Tags")]` on a list of strings fills each item of `List<string> Tags`. A dictionary key and the value of a `Generate` call have no name.
- The rank is a name without `*`, then a name with `*`, then no name. The provider of the best rank fills the value. Two providers at that rank are VGD0011, and the plan calls the first in the order of their names.
- A generator attribute on the member, and a generator on the member's type, win over a provider. A provider fills the value of a member with a generator attribute in `Default<T>()`. A provider without a name for a planned type gives the plan of that type, so `Generate.A<Money>()` calls it.
- The plan never makes the value of a provider null, keeps it unique, relates it to another member, stops a cycle at it, or mixes examples into it, and a shape of the type infers no rule that names it, as for a generator. The declared rules of the member stay in the plan's table. VGD0006 does not report a regular expression of a member that a provider fills.
- A list replaces a built-in list when its name is a constant of `Dataset`, such as `Dataset.FirstName`. The value of the constant is `dataset:` and the name of the property of `EnglishData`, such as `dataset:FirstNames`, which no member name can match. There is a constant for each list that plans read at run time, so not for `NameTokens`, which guessing reads at build time. A list of strings replaces a list whose entries have one field. `RealCity`, `StreetType`, `UsState`, `Country` and `Currency` have more, so their replacement is a `Dataset` whose entries have them.
- `Culture` applies only to a replacement. Without it, the list replaces the built-in list for every culture. With it, the list replaces it for that culture and each culture under it, ignoring case, so `fr` covers `fr-CA`, and the most specific culture wins. The `Values` class of the generated file gets a data class that derives from `EnglishData` for every culture and one for each culture of a replacement, and its `English` member picks the data of `Generate.CurrentCulture`. Two replacements of one list for the same culture are VGD0011.
- A replacement changes only the plans of the compilation that declares it or that references a library that shares it. `EnglishData` itself, and the plans of other assemblies, keep their lists.

## Profiles

A profile is a named set of patterns. It changes which values are drawn, not how a type is built, so one plan serves every profile.

| Profile | Draws |
|---|---|
| `typical` (default) | Values that look real, spread across each rule |
| `boundary` | The edges of each rule: minimum and maximum lengths and values, empty collections where allowed, `null` where nullable, the first and last day of a range. With `Validity.Invalid`, values just past each edge. |
| `realistic` | `typical`, with `.com` domains and phone numbers outside the reserved ranges |
| `hostile` | Strings from the Big List of Naughty Strings that still fit each rule: quotes, control characters, right-to-left text, very long values |

Whether a value passes its rules is not a profile. [Valid and invalid](#valid-and-invalid) covers it.

`[Generate(Profile = "boundary")]`, `Generate.Scope(seed, profile: "boundary")` and `[assembly: GenerateProfile("boundary")]` choose one, in that order. `Profiles.Typical`, `Profiles.Boundary`, `Profiles.Realistic` and `Profiles.Hostile` are the names as constants.

The profiles part of step 10 built the four profiles and the three ways to choose one. These rules hold:

- The plan is the same for every profile. Each draw that a profile changes goes through `ProfileValues` in the runtime, or through a `Values` method that calls it, and reads `GenerateContext.Profile` when it runs. Under `typical`, `realistic` and `hostile`, each one draws as [Choosing values](#choosing-values) says.
- `boundary` draws one bit for each value that it puts on an edge, so a seed replays it and a draw of 0 gives the lower edge. A whole number, a decimal, a real number, a date, a time and a duration take the lowest or the highest value of their range: the range of a `[Range]`, of the pattern, such as 18 to 90 for an age, or of the type when neither gives one. A decimal takes the nearest value of its scale inside the range, so `[Range(0.5, 2.5)]` gives `0.50` or `2.50`. A collection takes the fewest or the most items, and the fewest is 0 when no rule gives a minimum, so a list with no rule can be empty. A nullable value is null half the time. Free text, as `hostile` defines it below, takes its shortest or longest length: the edges of its length rules, the empty string when no rule asks for a character, and no longer edge when no rule gives a maximum. The text is the pattern's draw, cut or padded with lorem words to the length. Dates that a pattern draws relative to the reference date, such as `Past` and `BirthDate`, a string with a form, a choice of `[AllowedValues]`, an enum and a `bool` keep their typical draws.
- `boundary` with `Validity.Invalid` breaks the chosen rule with its invalid value of [What step 6 built](#what-step-6-built), which for a length or a range is one step past an edge, and puts every other value on an edge.
- A key or a unique index under a profile that gives few values, such as the two edges of `boundary`, draws again under `typical` with edges off once a value repeats, through `GenerateContext.Unique`. `GenerateContext.Construct` makes a value again under `typical` with edges off too, because a constructor may reject an edge.
- `realistic` reads its data from a copy of the culture's data whose `EmailDomains` are its `RealisticEmailDomains` and whose `PhoneFormats` are its `RealisticPhoneFormats`. `Locales.For(context)` gives that copy, and every email, domain, URL and phone number of the plans reads it. The English lists are the `.com` domains of common email providers and North American formats outside 555-0100 to 555-0199. The German pack has its own phone formats outside the drama blocks. A `[GenerateFor(Dataset.EmailDomain)]` list still replaces the domains on top, and `Dataset.RealisticEmailDomain` and `Dataset.RealisticPhoneFormat` replace the realistic lists. A realistic value can reach a real person or system.
- `hostile` draws a string of the Big List of Naughty Strings in place of free text: a value of the patterns first name, last name, full name, username, company, department, job title, product name, category, material, city, county, street, words, title and sentences, and a string that no pattern fills. The string fits the value's length rules, and is not empty or only white space when a rule asks for a character. Each fitting string is equally likely, and when none fits the value keeps its typical draw. A name, a username or a street that a shape of the type builds another member from, such as the email from the names, keeps its typical draw, so the inferred rule holds. A value with a form, such as an email, a phone number, a URL or a code, and a value of a regular expression keep their typical draws.
- `[assembly: GenerateProfile]` is written into the registration of its assembly as `Profiles.UseByDefault`, after the registrations of its references, so the attribute of the test project wins over one of a library it references. An assembly with only the attribute gets a registration.

## Choosing values

Each draw is still a recorded number. These change which numbers count as likely.

- **Edges first, size later.** Draws lean toward the edges of each rule, as Hypothesis does, because bugs gather there. Under Goal 2's search, early cases are small and later cases larger, as QuickCheck's `sized` grows them.
- **Swarm testing.** Each case turns off a random set of features: no nulls in one case, only ASCII in another, empty collections in a third. Research on Csmith-style fuzzing found that this gives more varied combinations than leaving every feature on.
- **Pairs of classes.** The plan knows each member's value classes, such as empty, minimum, maximum, typical and null. `Generate.Pairwise<T>()` returns a small fixed set of values that covers every pair of classes across members, by the method of Microsoft's PICT. It is a strong set of cases before random search starts, and each one has a stable key.
- **Real frequencies.** Census name frequencies weight the name lists, and prices lean to small amounts, so data looks real. Each list still starts with its plainest entry for reduction.
- **Consistent graphs.** Unique values stay unique in a test, a foreign key points at a parent that exists, and `Generate.Many<Order>(10)` shares a few customers, as factory_bot associations and Model Bakery do.
- **The same fake for the same input.** `Generate.From(realEmail)` always gives the same fake email for one input, as copycat does. It suits snapshots of captured data that must not hold real values.
- **Plans as fuzz targets.** A plan draws only from `GenerateSource`, so a coverage-guided fuzzer can supply the numbers from its own bytes, as `arbitrary` lets cargo-fuzz drive Rust types. That is part 9 of Goal 2, the second engine, with no change to the plans.

The choice part of step 10 built edge bias, size, swarm testing, money that leans small, shared parents and `Generate.From`. Its pairwise part built `Generate.Pairwise<T>()`. These rules hold:

- **Every choice is a draw.** Each choice below is a number of the value's stream, so a seed and `GeneratedValue.Replay` give the same value. A draw of 0 makes the plainest choice, so a reduction that lowers the numbers still reads plainly: a draw across the range, no feature off, the smallest band of money and the first parent. The name lists keep their plainest entry first.
- **Edges.** Under `typical`, `realistic` and `hostile`, `ProfileValues.Long`, `Decimal`, `Double` and `Amount` and `GenerateContext.Count` draw a number from 0 to 15 before a range of more than one value. A 14 gives the lowest value of the range, a 15 the highest, and anything else a draw across the range, so each edge comes about one time in sixteen. The edges of a decimal are the nearest values of its scale inside the range, as under `boundary`. The edges of a count are the fewest and the most items that the plan draws, not the fewest that the rules allow, so a typical collection is not empty when its plan draws at least one item. Each draw a plan makes through `ProfileValues` changes with this, so a seed gives other values than it gave before step 10. A value that breaks an inferred rule draws no edges, because no value is past an edge of the type.
- **Size.** `Generate.Scope(seed, size: s)` sets `GenerateScope.Size` from 0 to `GenerateScope.MaxSize`, which is 100, and a nested scope with no size keeps the outer one. `GenerateContext.Count` lowers the most items of a collection to its fewest plus `s` in a hundred of the rest, so at size 0 each collection has its fewest items. A search opens a scope for each case and grows the size over its cases. Size does not change numbers or text.
- **Swarm testing.** Each root value, of a `Generate` call or a `[Generate]` parameter, draws a number from 0 to 3 first. A 3 draws a second number, from 1 to 31, which is the set of `GenerateFeatures` that the value turns off, so one value in four turns some off. `Nulls` makes `ProfileValues.IsNull` false with no draw. `Items` gives each collection the fewest items that its plan draws. `Edges` stops the draw of an edge. `Negatives` raises a range that holds 0 to start at 0. `NonAscii` leaves out of `hostile` each naughty string with a character outside ASCII. Every member of the value keeps the set, and `GenerateContext.FeaturesOff` gives it to a generator. A value under `boundary` draws nothing for swarm testing and turns nothing off, so its edges are as [Profiles](#profiles) says. Swarm testing never makes a value that the plan could not make without it.
- **Real frequencies.** The first names, last names and states were already weighted by the census, as [Small lists that combine](#small-lists-that-combine) says, and the German names by their counts. The `money` pattern draws through `ProfileValues.Amount`, which the generator's `Amount_Decimal`, `Amount_Double` and `Amount_Single` call, as does the `Money` shape. After the edge draw, a draw from 0 to 2 picks the lowest hundredth of the range, the lowest tenth or all of it, and a second draw picks the amount in it, so a price from 1 to 1,000 is at most about 101 seven times in ten. Under `boundary` it gives the edges.
- **Shared parents.** The values of one `Generate.Many<T>(n)` call share a `ParentPool`. A member of a value, not an item of a collection, whose type is a class with a key and is not `T` is a parent. A plan has a key when the type has a declared key or, by the convention of EF Core, a member named `Id` or the type's name and `Id`, and the generator writes `GeneratePlan<T>.HasKey` for it. With `k` parents of the member's path made before the value began, a draw from 0 to `k` picks one, and `k` makes a new one, which the pool keeps. So ten orders share about three customers. An owned value, such as an address with no key, and a member of the value's own type, such as a manager, stay the value's own. A replay of a value sees the parents made before it began. A value that took a shared parent gets the same instance again, and a value that made its own makes an equal one.
- **The same fake for the same input.** `Generate.From(input)` draws from a stream whose seed is the FNV-1a hash of the input alone, not of a scope's seed, so one input gives one value in every run and process. An input with one `@` between other characters and no space gives an email of a drawn name at one of the reserved email domains of the scope's language. Any other input keeps its form: each letter becomes a letter of the same case, each digit a digit, and the other characters stay. `Generate.From<T>(input)` gives a value of `T` from its plan, from a stream keyed by the input and the type, and reports it to the listener as a `Generate` call does. It makes the value in a scope of its own, under `typical` at size 100, with the culture and clock of the current scope. So a key or a unique member does not draw again because of a value of the current scope, and the current scope keeps nothing of it.
- **Pairs of classes.** `Generate.Pairwise<T>()` returns an `IReadOnlyList<PairwiseCase<T>>`. A member's classes, of `ValueClass`, are the edges that `boundary` draws for it and `Typical`: `Minimum` and `Maximum` for a range of `ProfileValues.Long`, `Decimal`, `Double` or `Amount`, `Empty` or `Minimum` and `Maximum` for the length of `ProfileValues.Length` and the count of `GenerateContext.Count`, `Empty` when the fewest that the rules allow is 0 and `Minimum` otherwise, no `Maximum` for a text with no longest length, and `Null` for `ProfileValues.IsNull`. `Typical` is a value inside the edges when the range holds one, and not null. A typical text takes a length drawn from one past its shortest to one short of its longest, or to 40 past its shortest when it has no longest, and the plan's text is cut or padded with lorem words to that length, as under `boundary`. A range, a length or a count with no value inside its edges gives no `Typical` class. A nullable member still has `Typical` for a value that is not null, and its draw is then across the range. A member with a form, a bool or an enum has no class, as under `boundary`, and a member with one class is left out.
- **The plan's classes come from one value.** `Pairwise<T>` makes one value of the plan, from the seed of `GenerateSeed.ForPair` with the seed 0 and an empty key, in a scope of its own under `typical`. Its `OverrideTable` holds a `ClassProbe`, which each of those draws tells the classes it has at its path. The value is never null where a member may be, and a collection has one item where its rules allow, so it reaches the members below. Only a path with index 0 for each item is kept, as `GeneratePlan<T>.Rules` names an item. The value draws nothing for swarm testing, no listener receives it, and the current scope keeps nothing of it. So the cases depend on the plan and the culture, not on the seed or the profile of the scope. A member whose type the plan picks by a draw, such as an interface, has the classes of the type that this value picked.
- **The method of PICT.** `PairwiseCover` builds the rows greedily, as Microsoft's PICT does, with no random choice. Each row starts from the pair of members with the most pairs of classes not yet in a row, and takes its first such pair. Each other member then takes the class that puts the most new pairs in the row. A tie goes to a class that is not `Null` or `Empty`, then to the member and the class that come first, in the order of the plan and of `ValueClass`. A member below a value that a row makes null or empty, such as `Address.City` under a null `Address` or `Lines[0].Quantity` under empty `Lines`, has no class in that row, and no pair of that class with it is asked for. A class that no pair asks for, such as `Empty` of `Lines` when only its items are other members, gets a row of its own, and a type with one member gets one row for each class. A type with no member of two classes throws `InvalidOperationException` that says what has classes.
- **Stable keys.** A case's `Key` is the path and the class of each member that is not `Typical`, in the order of the plan, joined by spaces, such as `Quantity:Minimum Note:Null`, or `Typical` when every member is typical. Each row adds a pair or a class that no row before it has, so no two keys are equal. `PairwiseCase<T>.Classes` gives the class of each member that has a value in the case, and `ToString()` gives the key.
- **Each case's value.** A case makes its value when `PairwiseCase<T>.Value` is first read in a scope, from a stream whose seed is the hash of the scope's seed, the type and the key, under the scope's profile, with a `ClassOverride` of each member's class in the table of overrides. The draws of the member read it in place of an edge draw, a null draw or the profile, and the value draws nothing for swarm testing. So the test's seed replays it, each attempt makes it again, and the listener of the scope receives it as `Generate.Pairwise<T>()` with the file and line of the call, with no path in `ReplayedValue.Overridden`. A key or a unique member at an edge that a value made before in the scope holds draws again as `GenerateContext.Unique` does, and `GenerateContext.Construct` makes a value again, both with the classes of the member and the members below it off. A collection's class ignores the size. A path that the value does not reach is not an error.
- **As rows.** `MemberRowSource` gives a row whose one value is an `IPairwiseCase` its `Key` as `TestRow.Key`, as it does for an `IInvalidCase`, so `[RowSource]` over `Generate.Pairwise<Order>()` gives one test for each case, with an ID that ends in `#key("Quantity:Minimum Note:Null")`. The VerificationGlue.Data generator writes a plan for the `T` of a `Pairwise` call, and `ValueWriterDiscovery` writes its JSON writers.

## The data

### Small lists that combine

English is a set of base lists and rules for combining them. The estimates come from average word lengths. The measured bytes are the sizes of the list files that ship, which [Storage](#storage) describes. The name and state lists are larger than the estimate because each line also holds its weight. The state and city lists also hold the ZIP prefixes and coordinates that a coherent address reads. The token list is three times its estimate because each token also holds its kind and its meaning.

| List | Items | Estimated bytes | Measured bytes | Used for |
|---|---|---|---|---|
| First names, 100 female and 100 male | 200 | 1,400 | 2,808 | person, email, username, company, street |
| Last names | 200 | 1,600 | 2,804 | person, city root, street, company, email, domain |
| Place words: trees, colors, landforms | 60 | 400 | 368 | city root, street, company, product color |
| Place suffixes, prefixes and second words | 52 | 300 | 298 | city |
| Real cities, with their states and coordinates | 50 | 500 | 1,302 | one city draw in five, the point of an address |
| Street types, with their abbreviations | 15 | 100 | 155 | street |
| Company endings | 15 | 100 | 114 | company |
| Industry and department words | 40 | 300 | 384 | company, job title, department |
| Product adjectives, materials, nouns | 140 | 1,000 | 1,009 | product name, SKU prefix, category |
| Job seniority and role words | 33 | 200 | 302 | job title |
| Lorem words | 200 | 1,400 | 1,469 | sentences, titles, descriptions, slugs, tags, file names |
| US states and abbreviations, with their ZIP prefixes and populations | 50 | 600 | 1,427 | state, address, the postal code of an address |
| Countries, ISO 3166 names, alpha-2 and alpha-3 | 249 | 3,500 | 4,529 | country, country code |
| Currencies, ISO 4217, with names, numbers and decimal places | 155 | 3,000 | 3,528 | currency, money |
| Templates for phone, postal code, address, email, and the email domains | 28 | 300 | 441 | phone, postal code, address, email |
| Tokens for name guessing, with their kinds and meanings | 347 | 2,500 | 7,483 | picking a pattern |

The measured total is 28,421 bytes before ISO time zones, MIME types and file extensions. The owner's budget is 50 KB.

| Pattern | Rule | Distinct values, estimated |
|---|---|---|
| Full name | first × last | 40,000 |
| City | (last name or place word) × suffix, plus `North`, `Port` or `Lake` before it, plus a two-word form such as `Harrison Falls` | 60,000 |
| Street | (last, first or place word, or an ordinal) × street type, with a house number | 5,000 names, 50 million addresses |
| Company | last × ending, last & last, place word + industry | 50,000 |
| Email | name × 4 formats × domain | millions |
| Product | adjective × material × noun | 72,000 |
| Job title | seniority × area × role | 4,000 |

English city suffixes, from the owner's list:

- Farm and settlement: `-ton`, `-ham`, `-stead`, `-worth`, `-by`, `-thorpe`, `-wick`, `-wich`, `-ville`, `-town`.
- Forts: `-bury`, `-borough`, `-burgh`, `-burg`, `-chester`, `-caster`.
- Water and crossings: `-ford`, `-bridge`, `-mouth`, `-port`, `-pool`, `-bourne`, `-brook`, `-mere`.
- Woods, fields and landforms: `-ley`, `-leigh`, `-field`, `-dale`, `-den`, `-combe`, `-hill`, `-don`, `-mont`.

A combined value is several draws, one for each part. Goal 2 reduces each draw toward 0, so each list starts with its plainest entry. A reduced city reads `Smithton`.

`EnglishData` has a method for each combination: `FullName`, `City`, `Street`, `SecondaryAddress`, `PostalCode`, `Company`, `ProductName`, `Sku`, `JobTitle`, `Email`, `Username`, `PhoneNumber`, `CompanyDomain` and `Address`. Each takes a `GenerateSource` and is virtual, so a language pack can change how the parts join. The first draw of `City` is from 0 to 4, and a 4 gives one of the real cities, so one city draw in five is real and a reduced city is made. `JoinPlace` writes the suffix in lower case and drops one letter when the root ends in two of the letter that starts the suffix, so `Hill` and `ley` give `Hilley`. A street, an email and a username fill a format by drawing each part in the order the format names it. `Email` also takes a domain, and `CompanyDomain` gives one under a reserved domain, such as `smith.example.com`. `Address` returns a `PostalAddress` in the United States whose parts agree. It draws the city first. When the city is one of the real cities and its state is in the state list, the state is that city's, and otherwise the state is drawn. Then it draws the street, the first three digits of the postal code from the state's range, and the last two. The point is within 0.02 degrees of the city when it is real, and otherwise of a drawn real city of the state, or of any real city when the state has none.

### Values that need no list

- **Computed values with a checksum.** Card numbers with a Luhn digit, IBANs with check digits for each country, ISBN-13, EAN-13, version 7 UUIDs, hex tokens, versions, MAC addresses, latitude and longitude.
- **Ranges reserved so they reach no real person or system.** `example.com`, `example.org`, `example.net` and `.test` domains. North American phone numbers 555-0100 to 555-0199. IP ranges 192.0.2.0/24, 198.51.100.0/24, 203.0.113.0/24 and 2001:db8::/32, reserved for documentation. Test card prefixes such as 4111. These pass format checks, so the default profile is valid and safe at once.

`Computed` holds the values of both kinds that need no list. `CardNumber` starts with the first six digits of the test number that Visa, Mastercard, American Express or Discover publishes. `Iban` draws Germany, the United Kingdom, the Netherlands, Austria or Switzerland, whose account numbers carry no national check digit. `Isbn13` starts with 978. `Ean13` starts with 2, which GS1 keeps for numbers used inside one company. `UuidV7` takes its time from up to a year before the reference date. `Dates.Past`, `Dates.Future` and `Dates.BirthDate` give dates relative to the reference date of [What else must hold still](#what-else-must-hold-still).

The runtime's `CultureInfo`, `RegionInfo` and `TimeZoneInfo` are not used as data. Their contents depend on the operating system and ICU, and they fail under `InvariantGlobalization`. A seed must give the same data on every machine, so the country, currency and time zone lists ship in the package.

### Languages

A language pack is a class that overrides the English one:

```csharp
public class EnglishData                    // in VerificationGlue.Data
{
    public virtual Dataset FirstNames => ...;
    public virtual Dataset PlaceSuffixes => ...;
    public virtual Template Phone => "(###) 555-01##";
    public virtual string JoinPlace(string root, string suffix) => ...;     // Smithton, Hilley
}

[LanguagePack("de")]
public class GermanData : EnglishData       // in VerificationGlue.Data.Locale.De
{
    protected override Dataset? FindList(string name) => ...;   // de/*.txt: names, -dorf, -hausen, ..., "030 23125###"
    public override string JoinPlace(string root, string suffix) => ...;   // Müllersdorf, Lindenberg, Lindingen
    public override string FormatAddress(...) => ...;                     // Lindenstraße 12, 10115 Müllersdorf
}

public class AustrianData : GermanData { ... }
```

Inheritance gives the fallback. What `de-AT` does not override comes from `de`, and what `de` does not override comes from `en`. A pack is code, so it can change how parts join, the order of an address, and where the postal code goes.

The data language is the culture that `[Culture]` sets (see [Run a test under a culture](../guide/run-a-test-under-a-culture.md)) or that `Generate.Scope` sets, and `en` otherwise. It never follows the machine's culture, because a seed must give the same data everywhere.

The mechanism of step 9 works as follows:

- **Each list reads three places in order.** A list property of `EnglishData`, such as `LastNames`, gives the list that a `WithLists` copy replaces, then the list that `FindList(Dataset.LastName)` returns, then the English list. `FindList` is protected and virtual and returns null in `EnglishData`. A pack overrides it to return the lists of its blob through `LanguageLists.Find`, and calls the base method for the rest, so `AustrianData` falls back to `GermanData` and then to English one list at a time. A pack may still override a list property directly, and a `[GenerateFor]` replacement then does not reach that list.
- **A pack has its own blob.** `eng/DataBlob/DataBlob.targets` writes the blob of any language. A pack project sets `DataBlobNamespace` and `DataBlobClass`, adds its list files as `DataList` items and imports the file, as `VerificationGlue.Data` does for `EnglishData`. `new LanguageLists(Blob, BlobLength)` expands the blob and reads each list from the file of the English name, such as `last-names.txt`. `LanguageLists.File(name)` reads a list that no `Dataset` constant names.
- **The rules a pack overrides.** `JoinPlace` joins a city's root and suffix. `FormatAddress(street, city, state, postalCode)` gives the order of an address on one line, which `AddressText` draws, so a pack writes `Lindenstraße 12, 10115 Müllersdorf`. `Ordinal` writes the `{ordinal}` part of a street format. `County`, `Street`, `City`, `Address` and the other combinations are virtual too. The templates are lists: `PhoneFormats`, `PostalCodeFormats`, `StreetAddressFormats`, `SecondaryAddressFormats` and `EmailFormats`, and `Phone` is the first of `PhoneFormats` of the pack. `FillFormat` is protected, so a pack that overrides a combination fills its formats as `Street` does.
- **`Locales` holds the packs.** `[LanguagePack("de")]` on a class makes it the pack of `de`. The generator writes `Locales.Add("de", new GermanData())` into the registration of the pack's assembly, after its references and its plans, as [Loading across assemblies](#loading-across-assemblies) shows. A pack registered later for the same culture replaces the earlier one, so the pack of the assembly nearest the test wins. `Locales.For("de-AT")` gives the pack of `de-AT`, or else of `de`, or else of `en`, or else `Locales.English`. Cultures compare ignoring case.
- **Plans read the culture of the value.** The `Values` class of the generated file reads its data from `English(context)`, which is `Locales.For(context)`: `Locales.For(context.Culture)`, or its realistic copy under the `realistic` profile. `context.Culture` is the culture of the scope that was current when the value began, so a replay after the scope ends reads the same pack. When `[GenerateFor]` providers replace lists, `English(context)` returns `Locales.For(context).WithLists(lists)`, with the lists of the most specific culture they name. The replacements apply on top of the pack, and a second call with the same dictionary returns the same copy.
- **The runner sets the culture.** `GeneratedData.Begin` in `VerificationGlue.Tests` opens the scope of each attempt with the culture of the narrowest `[Culture]`. `[Culture("")]`, the invariant culture, leaves the data in `en`.
- **VGD0017** reports a `[LanguagePack]` class that the registration cannot make: an empty culture, a class that does not derive from `EnglishData`, an abstract or generic class, a class the registration cannot name, or one with no constructor without parameters. The generator does not register it.

The German pack, `VerificationGlue.Data.Locale.De`, is the other part of step 9. `GermanData` is marked `[LanguagePack("de")]`, so `de-DE`, `de-AT` and `de-CH` get it. Its lists are the files in `src/VerificationGlue.Data.Locale.De/de/`, and it overrides these rules:

- **Names.** The first names are the 100 most common first given names of each sex in Cologne from 2019 to 2023, weighted by the number of babies. The last names are 100 common German surnames, weighted by their rank.
- **Cities.** One city in five is one of the 30 largest German cities. The others join a last name or a place word, such as `Linden`, to one of the suffixes `dorf`, `hausen`, `heim`, `berg`, `feld`, `bach`, `stadt` and `ingen`. `JoinPlace` puts the linking `s` after a name, as in `Müllersdorf`. A root that ends in `en` takes the suffix directly, as in `Lindenberg`, and one that ends in `e` takes an `n`, as in `Schulzendorf`. No `s` follows a root that ends in `s`, `ß`, `x` or `z`. A suffix that starts with a vowel drops a final `en` or `e` of the root, as in `Lindingen`. A word from `PlacePrefixes`, such as `Bad`, sometimes comes before the name, and a word from `PlaceSecondWords`, such as `am Main`, after it.
- **Streets.** The street formats put the type after the name and the house number last, `{name}{type} {number}` and `{name}{abbreviation} {number}`, so a street is `Lindenstraße 12` or `Müllerstr. 7`. The name is a last name or a place word, and the house number is from 1 to 199. `Ordinal` writes `1.`.
- **Addresses.** `us-states.txt` holds the 16 states with their ISO 3166-2 codes, so the `State` pattern gives a code such as `BY`. `Address` gives a `PostalAddress` in `Deutschland` whose state is the state of its real city, and whose point is near the city or the state's capital. The postal code is drawn from `#####`, so it need not be one of the city's. `FormatAddress` writes `Lindenstraße 12, 10115 Müllersdorf` without the state. `County` gives a `Landkreis`.
- **Phone numbers.** Each format is in a block that the Bundesnetzagentur reserves for films and drama, such as `030 23125###`, so a generated number reaches no one. `Phone` is `030 23125###`. Under the `realistic` profile the numbers come from `realistic-phone-formats.txt`, such as `030 2######`, which are outside those blocks.
- **Emails.** `Email`, `Username` and `CompanyDomain` write `ä`, `ö`, `ü` and `ß` as `ae`, `oe`, `ue` and `ss` before they build the address, so `Jürgen Weiß` gives `juergen.weiss@example.com`.

Countries, currencies, job titles, products, lorem words, the email domains and the name tokens stay English.

### Storage

Each language is one Brotli blob, compiled into its assembly as a `ReadOnlySpan<byte>` property. The first draw from the language expands the whole blob into a static field. Measured on 29 KB of sample lists: one blob compressed to 13.8 KB, 15 separate datasets to 14.8 KB in total, and expanding the blob took about 420 microseconds. Splitting costs 7% and gains nothing at this size, so there is one blob for each language. The text of each list stays in the repository, one file per dataset, so a reviewer reads a change as text. A build step writes the blob.

The English lists are in `src/VerificationGlue.Data/en/`, one file for each dataset. `eng/DataBlob/DataBlob.targets` holds the build step, and a language pack imports the same file for its own lists, as [Languages](#languages) says. Each file has one entry per line, plainest entry first. An entry is a value and its other fields, separated by tabs, such as `New York` and `NY`. In a weighted list the last field is the weight. Before each framework's compile, `eng/DataBlob` reads the files and writes `EnglishData.Blob.g.cs` into `obj`. That file holds the blob as `Blob`, a `ReadOnlySpan<byte>` property, and its length as `BlobLength`. The build fails on an empty line, an empty field, a field that starts or ends with a space, a line with a different number of fields from the first line, or a value that an earlier line already holds. The first read of any list of `EnglishData` expands the blob into a static field, and every list and every `EnglishData` share it.

Measured on 2026-12-12, the 30 lists that ship are 28,678 bytes in 1,855 lines. The blob's text, with the names of the lists and the separators, is 29,140 bytes, and Brotli at quality 11 compresses it to 12,066 bytes, 41% of the text. Each build prints the two sizes, and the comment at the top of `EnglishData.Blob.g.cs` repeats them.

A template list holds the pattern of a `Template`, where `#` is a digit and `?` an upper-case letter. A name in braces is a part that the combination fills. The street formats use `{number}`, `{name}`, `{type}`, `{abbreviation}` and `{ordinal}`, and the email formats use `{first}`, `{last}`, `{f}` and `{l}` for the initials, and `{domain}`. `EnglishData.Phone` is the first of `PhoneFormats`.

Each line of `name-tokens.txt` is a token in lower case, its kind and its meaning. A `pattern` token names the pattern it picks, such as `email`. An `alias` stands for another token that is not an alias, such as `qty` for `quantity`. A `prefix` starts a `bool`, such as `is`. A `modifier` narrows the token after it, and its meaning is its group, such as `name-part` for `first` or `bound` for `max`. A `unit` names the unit of a number, such as `millisecond` for `ms`. A `context` is a type or path name that sets the domain, such as `person` for `customer`.

### Sources and licences

The design names the source of each list before it ships. US Census surnames and Social Security baby names are in the public domain. faker-js locale data is MIT-licensed and can be copied with its notice. SimpleFixture's lists belong to the owner.

| File | Source | Licence |
|---|---|---|
| `first-names-female.txt`, `first-names-male.txt` | Social Security Administration, national baby name data, `https://www.ssa.gov/oact/babynames/names.zip`. The 100 names of each sex with the most births from 1940 to 2005, the years of birth of adults aged 21 to 86 in 2026. The weight is the number of births over those years. | Public domain, a work of the US government |
| `last-names.txt` | US Census Bureau, [Frequently Occurring Surnames from the 2010 Census](https://www2.census.gov/topics/genealogy/2010surnames/names.zip). The 200 surnames with the highest count, in title case. The weight is the count of people. | Public domain, a work of the US government |
| `real-cities.txt` | US Census Bureau, [Vintage 2023 population estimates for incorporated places](https://www2.census.gov/programs-surveys/popest/datasets/2020-2023/cities/totals/sub-est2023.csv). The 50 places with the largest 2023 estimate, with their state's postal abbreviation, in order of population. Consolidated governments go by their city name, such as `Nashville`. The latitude and longitude of each city's centre, to two decimal places, were written for this project. | Public domain, a work of the US government. The coordinates are MIT, with the repository. |
| `street-types.txt` | USPS Publication 28, *Postal Addressing Standards*, appendix C1, for each type's standard abbreviation, in title case. | Public domain, a work of the US government |
| `place-suffixes.txt` | The owner's list in [Small lists that combine](#small-lists-that-combine). | MIT, with the repository |
| `place-words.txt`, `place-prefixes.txt`, `place-second-words.txt` | Written for this project. | MIT, with the repository |
| `us-states.txt` | The names and abbreviations are from USPS Publication 28, [appendix B](https://pe.usps.com/text/pub28/28apb.htm). The weights are the July 2023 estimates of the US Census Bureau, [Vintage 2023 state population totals](https://www2.census.gov/programs-surveys/popest/datasets/2020-2023/state/totals/NST-EST2023-ALLDATA.csv). The 50 states without the District of Columbia, in order of population. The lowest and highest first three digits of each state's ZIP codes were written for this project from the ZIP prefixes that USPS assigns to the state. Each state keeps its main range, so a few prefixes outside it, such as Georgia's 398 and 399 and Texas's 885, are left out. | Public domain, works of the US government |
| `countries.txt` | The 249 current ISO 3166-1 codes, as listed by [datasets/country-codes](https://github.com/datasets/country-codes). Each name is the English label of the Wikidata item, `https://www.wikidata.org/`, that holds both codes. 11 labels were changed to the ISO 3166 short name without its article: Angola, which had no label, and Åland Islands, Bahamas, China, Côte d'Ivoire, Czechia, Gambia, Macao, Netherlands, Saint Martin and Türkiye. `United States` first, and the rest in alphabetical order with accents ignored. | Wikidata labels are CC0. ISO allows free-of-charge use of its country codes. |
| `currencies.txt` | ISO 4217 [List One](https://www.six-group.com/dam/download/financial-information/data-center/iso-currrency/lists/list-one.xml), published by SIX Group, the maintenance agency, on 2026-09-17. Each current code with its name, numeric code and minor unit. Funds and the units with no minor unit, such as `XAU` and `XXX`, are left out. `USD` first, and the rest in order of code. | ISO allows free-of-charge use of its currency codes. SIX publishes the list free of charge and states no licence for it. |
| `lorem-words.txt` | The standard Lorem ipsum passage, then Cicero, *De finibus bonorum et malorum* 1.10.32–33, which it is drawn from. The first 200 distinct words of two or more letters, in lower case, in the order they first appear. | Public domain |
| `company-endings.txt`, `industries.txt`, `departments.txt`, `job-seniorities.txt`, `job-roles.txt`, `product-adjectives.txt`, `product-materials.txt`, `product-nouns.txt` | Written for this project. | MIT, with the repository |
| `phone-formats.txt`, `postal-code-formats.txt`, `street-address-formats.txt`, `secondary-address-formats.txt`, `email-formats.txt` | Written for this project. The phone formats keep to 555-0100 to 555-0199, which North American numbering reserves for fiction. The second address lines use the unit designators of USPS Publication 28, appendix C2. | MIT, with the repository |
| `email-domains.txt` | The three second-level domains that [RFC 2606](https://www.rfc-editor.org/rfc/rfc2606) reserves for examples. | MIT, with the repository |
| `realistic-email-domains.txt` | Written for this project: ten `.com` domains of common email providers, `gmail.com` first, for the `realistic` profile. | MIT, with the repository |
| `realistic-phone-formats.txt` | Written for this project, for the `realistic` profile. Each format fixes the first and last digit of the area code and of the exchange, so no area code starts with 0, 1, 3, 5 or 9, no exchange starts with 0, 1 or 5, and neither ends in `11`. No number is in 555-0100 to 555-0199. | MIT, with the repository |
| `name-tokens.txt` | Written for this project, from the tokens, abbreviations and units in [The tokens of a name](#the-tokens-of-a-name) and the names in [Built-in patterns](#built-in-patterns). | MIT, with the repository |

The German lists are in `src/VerificationGlue.Data.Locale.De/de/`:

| File | Source | Licence |
|---|---|---|
| `first-names-female.txt`, `first-names-male.txt` | Standesamt Stadt Köln, *Vornamen 2019–2022* and *Vornamen 2023*, on [Offene Daten Köln](https://www.offenedaten-koeln.de/), downloaded on 2026-12-11. The 100 names of each sex with the most births in Cologne from 2019 to 2023, counting only the first given name, with ties in alphabetical order. The weight is the number of births over those years. | Datenlizenz Deutschland – Zero – Version 2.0, which allows any use without a notice |
| `last-names.txt` | Written for this project. 100 surnames common in Germany, most of them names of trades, such as `Müller` and `Schmidt`, in about the order of their frequency. No open list of German surname counts was found, so the weight is 10000 divided by the line number, rounded down, and is not a count. | MIT, with the repository |
| `real-cities.txt` | The 30 German cities with the largest population in [Wikidata](https://www.wikidata.org/) on 2026-12-11, in that order, with the ISO 3166-2 code of each city's state and the coordinates of its item, to two decimal places. | Wikidata is CC0 |
| `us-states.txt` | The 16 states from [Wikidata](https://www.wikidata.org/) on 2026-12-11, each with its ISO 3166-2 code without `DE-`, the coordinates of its capital to two decimal places, and its latest population there as the weight, in order of population. The populations are of dates from 2022 to 2025. Berlin, Bremen and Hamburg are their own capitals. | Wikidata is CC0 |
| `phone-formats.txt` | Bundesnetzagentur, *Rufnummern für Medienproduktionen ("Drama Numbers")*, [Mitteilung 148/2021](https://www.bundesnetzagentur.de/DE/Fachthemen/Telekommunikation/Nummerierung/_DL/mittlg148_2021.pdf): the landline blocks of Berlin, Frankfurt am Main, Hamburg, Cologne and Munich, the mobile blocks of Telekom and O2, and the Berlin block in international form. | The number blocks are facts. The formats are MIT, with the repository. |
| `realistic-phone-formats.txt` | Written for this project, for the `realistic` profile: landline numbers of Berlin, Hamburg, Frankfurt am Main, Munich, Cologne, Düsseldorf and Stuttgart and mobile numbers of four prefixes. Where a prefix has a drama block, its numbers have another length or another first digit than the block, so no number is in one. | MIT, with the repository |
| `place-suffixes.txt` | The suffixes that [Languages](#languages) names. | MIT, with the repository |
| `place-words.txt`, `place-prefixes.txt`, `place-second-words.txt`, `street-types.txt`, `street-address-formats.txt`, `secondary-address-formats.txt`, `postal-code-formats.txt`, `company-endings.txt` | Written for this project. The company endings are legal forms of German company law, such as `GmbH`. | MIT, with the repository |

The `hostile` profile draws from `src/VerificationGlue.Data/NaughtyStrings.cs`, which is not a list file, because its strings hold tabs, control characters and white space that the blob does not allow. It holds 156 strings of [minimaxir/big-list-of-naughty-strings](https://github.com/minimaxir/big-list-of-naughty-strings), `blns.txt` at commit `18a88989dabb06077c5740fde3f31fab36355052`: the first six of each section and the first twelve of Script Injection, in the order of the file, with each invisible character, control character and combining mark written as an escape. The list is MIT-licensed, Copyright (c) 2015-2020 Max Woolf. The file and `THIRD-PARTY-NOTICES.txt` in the package carry its notice.

## Loading across assemblies

Two things cross assemblies, and only one needs registering.

**Providers need nothing.** A plan calls a provider directly, such as `ShopData.Sku(c)`. That call loads the library the first time it runs. Nothing is registered, so nothing is registered twice.

**Plans and language packs need a lookup.** `Generate.A<T>()` is in `VerificationGlue.Data` and must find the plan for `T` without reflection. It reads a static generic slot:

```csharp
public static class Plans<T>
{
    public static GeneratePlan<T>? Instance { get; set; }
}
```

The setter is public, because the code that sets it is generated into the user's assembly.

This is the shape of `DependencyRegistry<T>` in DependencyModules. DependencyModules fills it from a field, `private static int xField = DependencyRegistry<TModule>.Add(Method)`, which runs only when something reads the module type's static fields. Here the generator writes explicit calls instead:

```csharp
// generated in every assembly that has plans or references an assembly with [GeneratedData]
[assembly: GeneratedData(typeof(GeneratedDataRegistration_Shop_Tests), typeof(Order))]

namespace VerificationGlue.Data.Generated;

public static class GeneratedDataRegistration_Shop_Tests
{
    static GeneratedDataRegistration_Shop_Tests()
    {
        GeneratedDataRegistration_Shop_TestData.Register();   // each reference that has [GeneratedData]
        Plans<Order>.Instance = Shop_Order_Plan.Instance;      // then this assembly's own plans
        Locales.Add("de", new GermanData());                   // then each [LanguagePack] class of this assembly
    }

    public static void Register()
    {
    }

    [ModuleInitializer]
    internal static void Initialize() => Register();
}
```

- A module initializer runs before any code of its assembly. The assembly that calls `Generate.A<T>()` is running code, so its initializer has run.
- A referenced library is loaded by the call to its `Register`. Its own module initializer alone would run only if something loaded it. The call is direct, so the trimmer and Native AOT see it.
- The guard runs each `Register` once, also when two libraries share a third.
- References register first and the calling assembly last, so the plan nearest the test wins. When two sibling libraries both have a plan for `Order`, the generator of their parent sees both in their `[GeneratedData]` attributes and writes its own plan for `Order`. The result never depends on the order of references.
- The generator reads only the assembly attributes of references, not their types.

The providers part of step 7 built the registration. These rules hold:

- The registration class is public, named `GeneratedDataRegistration_` and the assembly's name with each character an identifier cannot hold as `_`, in the namespace `VerificationGlue.Data.Generated`, so two assemblies never declare the same name. `[EditorBrowsable(Never)]` keeps it out of completion lists.
- `[assembly: GeneratedData(registration, plans)]` names the class and each type the assembly has a plan for. The parent reads the plans from it to find a conflict.
- The static constructor does the work and `Register()` is empty. The runtime runs a static constructor once, and a second thread that calls `Register()` while the first is registering waits for it. A flag set with `Interlocked.Exchange`, as the sketch first had it, would let that thread go on before the plans are in place.
- An assembly with plans, a `[LanguagePack]` class, or a reference that has `[GeneratedData]` gets the file. One with none of them gets none. A pack's assembly with no plans still writes `[assembly: GeneratedData(registration)]`, so a project that references it calls its `Register()`. The references are called in the order of their names, and each of them registers its own references first, so an assembly that references another registers after it whatever the parent's order is.
- A type is a conflict when two references plan it and neither of them references the other, directly or through another assembly. The parent then writes its own plan for the type and registers it last. When one of them references the other, the nearer one registers last, so the parent writes no plan. The parent's own `Generate` calls give it a plan of each type they name, which also registers last.

## Seeds and replay

### One source of whole numbers

`GenerateSource` has one primitive: a whole number between two bounds. A pick from a list, a string, a decimal, a date and a count are each built from those numbers. The source appends each number to a list, the choice sequence.

- Replaying a choice sequence gives the same values.
- Goal 2 reduces a failing case by shortening its choice sequence or lowering its numbers, then replaying it. A reduced value goes through the same plan and patterns, so it still meets their rules. This is the reduction of part 2 of Goal 2.

### A generator of our own

The random number generator is a small fixed algorithm, such as SplitMix64 or PCG32, written into `VerificationGlue.Data`. `System.Random` is not used, because its seeded output is an implementation detail of the runtime. The output of ours never changes across .NET versions, operating systems or processors.

- A `double` or a `decimal` is assembled from whole numbers with exact arithmetic.
- No pattern calls `Math.Log`, `Math.Pow` or another function whose last bit can differ by platform.

### Seeds from the run to each value

| Level | Seed | Effect |
|---|---|---|
| Run | Random at start and printed once, or `--vg-seed 81723` | One number replays the run |
| Test | A hash of the run seed and the test ID, with FNV-1a over UTF-8. `string.GetHashCode` changes in each process. | A test gets the same data alone, filtered, in parallel or in another order |
| Attempt | The same as the test | A `[Retry]` attempt sees the same data, so passing on a retry means flaky, not different data |
| Value | One stream for each `[Generate]` parameter, keyed by its name. One stream for each `Generate.A<T>()`, keyed by `T` and how many values of `T` the test drew before. | A new `Generate.A<Customer>()` above a `Generate.A<Order>()` leaves the order's values as they were |

`GenerateSeed.ForTest`, `ForParameter` and `ForValue` compute the seeds below the run. Each hashes the seed above it as 8 bytes little-endian, then the UTF-8 bytes of its key. A `GenerateScope` counts the values of each type it gave, which is the index of `ForValue`.

`[Seed(81723)]` on a test, a class or the assembly fixes the seed, as Instancio's `@Seed` does.

The parameter part of step 8 built the runner's seeds. These rules hold:

- `--vg-seed` sets `TestRun.Seed`. Without it, the seed is a random number chosen when the process starts. A value that is not a whole number fails the run before any test runs. A run in which a test generated data ends with `Generated data used the run seed 81723. Run with --vg-seed 81723 to get the same values.` A child process of `[OwnProcess]` gets the seed as `--vg-seed`.
- The narrowest `[Seed]` gives the test's seed, and `--vg-seed` does not change it. Otherwise the seed is `GenerateSeed.ForTest(TestRun.Seed, uid)`, where `uid` is the test's ID with its row segment.
- At the start of each attempt, after the `[Mock]` and `[Fake<TService>]` parameters are made, the runner opens `Generate.Scope` with the seed, sets `GenerateReports.Listener`, and makes each `[Generate(Shared = true)]` parameter. It closes both when the attempt's body and middleware end.
- A process of `--retry-failed-tests` is a new run, so it gets a new random seed unless the command passes `--vg-seed`.

### What else must hold still

- **Time.** A generated date is relative to the test's `FakeTimeProvider` when [Control time in a test](../guide/control-time-in-a-test.md) gives it one, and relative to a fixed reference date otherwise, never to `DateTime.UtcNow`. A seed from last week gives the same `DateOfBirth` today, and a date before a fixed date stays in the past. The runner gives the scope the `TimeProvider` that the test registers as an override with no key, such as a `[Fake<TimeProvider>]` parameter. Each value reads the clock once, when it begins, into `GenerateContext.Reference`, and the generated plans pass it to `Dates` and `Computed.UuidV7`. `GeneratedValue.Reference` reports it, so a replay can use the same date.
- **Language.** `en` unless `[Culture]` or `Generate.Scope` sets it. `[Culture("")]`, the invariant culture, keeps `en`.
- **Package version.** A new version of `VerificationGlue.Data` can change a list, and the same seed then gives other values, which are still valid. The `data` line of the record names the version.
- **Concurrency.** Two `Generate.A<Order>()` calls racing on parallel tasks of one test can swap their stream numbers. A test generates its data before it goes parallel. The runner warns when two flows of one test draw a value of the same type at once.

### Stored cases

A stored case, part 4 of Goal 2, saves the choice sequence of each stream, not only the seed. It also saves the package version and a hash of each type's plan. When a plan changed since the case was saved, replay clamps a number that is now out of bounds, draws 0 where numbers run out, and the record says `the plan for Order changed since this case was saved`. That meets the acceptance check of Goal 2 that a stored case from an older version replays, or the run says that it cannot and why.

### Outside VerificationGlue.Tests

Under another framework the ambient source takes its seed from `Generate.Scope(seed)`, then the environment variable `VG_DATA_SEED`, then a random one. `Generate.CurrentSeed` gives it to the test.

## The failure record

### What the record already shows

The `params` section writes every test parameter with the JSON writers (see [What the runner already holds](failure-record.md#what-the-runner-already-holds)). A `[Generate]` parameter appears there with no new work. It gains the mark `generated`, before its value as `order (generated) =`, because no text follows a value on its line.

### What this page adds

- **A `generated` section**, after `params`. It lists each value that `Generate.A<T>()`, `Many<T>`, `Populate<T>` or a case of `EachInvalid<T>` or `Pairwise<T>` produced in the test, with the call's file and line, and the value. The local that a value was assigned to is not shown: only code written for each call could name it, which [Cold-build cost](#cold-build-cost) rules out.
- **A `data` line**, with the seed, the language and the package version.
- **`--vg-seed`** in the `rerun` line.
- For an invalid value, the rule it breaks, such as `invalid   Customer.Email breaks [EmailAddress]`.
- In the JSON file, for each generated value: the paths that an override set, the rule that filled each member with its reason, the broken rule as `broken`, and the choice sequence of its stream.

The record part of step 8 built the rest. [Generated values](failure-record.md#generated-values) gives the text and the JSON of each part. These rules hold:

- The `data` line names the test's seed and where it came from, `from run seed 81723` or `from [Seed]`, then the culture and the informational version of `VerificationGlue.Data`. The rerun line ends with `--vg-seed` and the run's seed when the test's seed came from it. A seed that `[Seed]` fixed needs no option.
- The generator writes the rule of each member into its `GenerateMember`, as `pattern` and `reason`, from the table above the plan. A `[Generate]` parameter's member gets the rule of its value. A member that a plan written by hand describes has none, and is not listed.
- A Populate value is the caller's instance, so the record writes it as it is when the record is built and says `as it is now`. Its `members` are not listed, because no replay made it.

### How the values get there

1. At the start of each attempt, the runner sets the ambient source to the attempt's seed and sets `GenerateReports.Listener`.
2. Each `Generate` call reports its stream, its type, its file and its line to the listener. That costs one list entry. The parameter part of step 8 built this: `IGenerateListener.Generated` receives a `GeneratedValue` with the call, the type, the parameter's name, the file, the line, the seed of the stream, its `GenerateSource`, the reference date, the culture and the profile, before the plan makes the value. The runner keeps them for the attempt.
3. When the test fails, the record builder replays each stream and rebuilds each value as it was generated, then writes it. A test that changed the order afterwards still shows what it was given. `Track(order)` still shows its state at the failure.
4. A passing test writes nothing. Its cost is the list of draws and the list of calls.

The record part of step 8 built steps 3 and 4 with `GeneratedValue.Replay()`, which returns a `ReplayedValue` with the value, the paths of the overrides as `Overridden`, each `ReplayedMember` with its `Path`, `Pattern` and `Reason`, and `Overran`. These rules hold:

- A value that a listener receives keeps a small log while it is made: the answer of each check that a unique member's value is new in the scope, and how many shared values the scope held when the value began. The replay reads the choice sequence through the same plan, with the same scope, overrides, profile and reference date, and takes those answers from the log, so it changes no state of the scope. A value made with no listener keeps no log.
- The replay makes the value's scope current while it runs, because a generated plan reads the culture of the open scope, and sets no listener, so a value made inside it is not reported. It restores both after.
- `Replay()` on a value that `Populate` filled throws `InvalidOperationException`. `GeneratedValue.Instance` holds that value.
- A generator that keeps state of its own, or calls `Generate.A<T>()` in place of `context.A<T>()`, can replay differently. The record shows what the replay gives.

The JSON writers for these types come from `ValueWriterDiscovery` in `VerificationGlue.Tests.Generator`, which writes them for parameter, tracked and field types. The record part of step 8 made it find the `T` of `Generate.A<T>()`, `Many<T>` and `Populate<T>` calls too, so `VerificationGlue.Data` needs no writers of its own. A call whose `T` is a type parameter names no type.

### Attempts

Each attempt replays the same seed, so a `RETRIED` record and the final `FAILED` record show the same generated values. The rules of [Attempts](failure-record.md#attempts) apply unchanged.

## Test identity

A `[Generate]` parameter does not make rows. A test with one keeps its declared signature as its ID, such as `Shop.ShippingTests.Every_order_gets_a_label(Shop.Order,Shop.ShippingService)`, and different data in each run does not change it. Only a case that Goal 2's search finds, a stored case, or a row from `EachInvalid` or `Pairwise` gets a `#key(...)` segment under [the rule of test-data.md](test-data.md#the-rule). The key of an `EachInvalid` row is its path and rule, such as `#key("Customer.Email:EmailAddress")`.

## SimpleFixture

| SimpleFixture | Here |
|---|---|
| `Generate<T>()` | `Generate.A<T>()` |
| `Populate(instance)` | `Generate.Populate(instance)` |
| `Freeze` and `[Freeze]` | `[Generate(Shared = true)]` |
| `Locate<T>()` and `[Locate]` | Dropped. The class under test of [test-parameters.md](../guide/test-parameters.md#the-class-under-test) builds a class with its dependencies. |
| Constraints as an anonymous object: `min`, `max`, `prefix`, `_Values`, `_skipProps` | Dropped, because they need reflection. Validation attributes and the fluent overrides replace them. |
| `Return(...).For<T>().WhenNamed(...).WhenMatching(...)` | `[GenerateFor("name")]` providers and `[GenerateWith]`. A filter chain at run time would hide which rule made a value. |
| `Customize<T>().New`, `NewFactory`, `Apply`, `Behavior.Add` | An `IGenerator<T>` on the type |
| `Customize<T>().Set`, `SetProperties` | A member attribute or a provider |
| `Skip`, `SkipProperties` | `[DoNotGenerate]` |
| `IConvention`, `DataRequest`, `ConventionPriority` | `IGenerator<T>`, `GenerateContext`, and a fixed order of rules |
| `StringNamedConvention` lists and camel-case matching | Kept and extended, decided at build time |
| `Range`, `StringLength`, `EmailAddress`, `Phone`, `Url` read by name | Kept, read at build time, with more attributes |
| `IRandomDataGeneratorService` | `GenerateSource`, with each draw recorded |
| `StringType`: `Alpha`, `Numeric`, `LoremIpsum` | Patterns that `As` names |
| Lists, dictionaries, read-only collections, arrays | Kept, with 1 to 5 items |
| `CircularReferenceHandling` | Decided at build time, with `AutoWire` the default |
| `ConstructorSelector` | Kept, at build time, with no non-public constructors |
| `PopulateFields` | Public fields are always filled |
| `Export`, `ExportAs`, `ExportAllByInterface` | `[JsonDerivedType]`, the implementations in the compilation, and `GenerateAs` |
| Moq, NSubstitute and FakeItEasy conventions, `DelegateConvention` | Dropped. A service comes from `[Mock]` or the class under test. |
| `GContainer`, `IFixtureConfiguration` | Dropped. Nothing is configured at run time. |
| `SimpleFixture.xUnit`, `AutoData` | `[Generate]` under `VerificationGlue.Tests`, `Generate.A<T>()` elsewhere |

## Cold-build cost

The generator writes code for each planned type and for each assembly, never for each call. `Where` selectors cost nothing at build time. The cost to measure in `test/ColdBuild`, by principle 10 of the next star:

- one plan and one member descriptor class for each planned type;
- the token matching of each member, done once for each type;
- finding `Generate.A<T>()` calls, which is a syntax provider over invocations, as the mock generator's search for `Mock.Of<T>()` is;
- reading the assembly attributes of references;
- reading each `AbstractValidator<T>` and `IEntityTypeConfiguration<T>` in the compilation, which is a walk of the syntax of those classes only;
- turning each regular expression into an automaton, once for each pattern;
- the analyzer that checks `Validity` and constant overrides at each call, which reports and generates nothing.

A project that does not reference `VerificationGlue.Data` pays nothing, because the generator ships in that package. A project on `VerificationGlue.Tests` gets the generator through the reference, so its cold build with no `Generate` call must stay within the budget in `test/ColdBuild/budgets.json`.

## Engine spike

Open decision 6 of the next star asks whether the recorded source is our own or an adopted engine. The spike under `spikes/data-engine` compares three engines against the criteria below. The criteria were written and committed before the spike ran.

The engines:

- **Our own recorded source.** SplitMix64 or PCG32 written into the spike, a choice sequence of whole numbers between bounds, and a reducer that shortens the sequence and lowers its numbers, as [Seeds and replay](#seeds-and-replay) describes.
- **[CsCheck](https://github.com/AnthonyLloyd/CsCheck)**, version 5.0.2 from nuget.org.
- **[Hegel](https://hegel.dev/)**, the `Hegel` package, version 0.4.6 from nuget.org.

Each engine drives the same generator: the builder of `SequenceGenerator` in `test/Hardening.Specs`, which makes the mock sequences of the hardening harness. The builder draws every choice from a `Random`, and the spike hands it a `Random` whose draws come from the engine. So the three engines make the same kind of value, and only the source of the numbers and the reduction differ.

### The criteria

| Criterion | How the spike measures it | Passes when |
|---|---|---|
| Replay of a choice sequence on Linux, macOS and Windows | A fixed list of seeds is run on each platform. For each seed the spike prints a hash of the numbers drawn and of the sequences built. A failing case is saved in the engine's own replay form and replayed in a new process. | The hashes are the same on every platform, and the saved case replays to the same sequence and the same mismatch. |
| Reduction of the seeded defects in `test/Hardening.Specs` | The two faults of `ModelFault` in `ReferenceModel`: `FirstSetupWins` and `CheckConsumesSequences`. For each fault and each of 10 seeds, the engine searches up to 2,000 cases, then reduces the first failing case. The hand-written `Shrinker` with `SequenceGenerator.Reductions` is the baseline. | The engine finds each fault on every seed, and every reduced case has at most 3 ops, the bar of `A_broken_rule_in_the_model_shrinks_to_a_minimal_sequence_and_prints_its_replay_command`. The spike also reports the size of each reduced case, the runs the reduction took and its time. |
| Native AOT publish with no trim or AOT warning | A console app for each engine draws values, finds a failure and reduces it. It is published with `PublishAot` on the .NET SDK 10.0.403. | The publish reports no warning, and the binary prints the same result as the JIT. |
| Cost per draw | One whole number between bounds, with the draw recorded, timed over many draws in a Release build on the JIT. | A draw costs under 100 ns, so a value of 100 draws costs under 10 microseconds. |
| Dependencies | What the engine adds to `VerificationGlue.Data`, which [depends on nothing](#generated-data). | No package dependency and no native library, or source that its licence lets us compile into the package, as CSharpAuthor's source is compiled in. |

An engine that fails replay, Native AOT or dependencies cannot serve the design as it is, because seeds, stored cases and the Native AOT acceptance of Goal 2 rest on them. Reduction and cost rank the engines that remain.

The spike also publishes two parts of this design under Native AOT, because [Evidence](#evidence) says they ran under the JIT only:

- The `Where(t => t.Member)` chain, which reads the member's path through `[CallerArgumentExpression]`.
- A Brotli blob of data in a `ReadOnlySpan<byte>` property, expanded on first use.

Each passes when the publish reports no warning and the binary prints the same result as the JIT.

### Results

The spike ran on 2026-12-09 on macOS arm64 with the .NET SDK 10.0.403, and in Docker on Linux arm64 and Linux x64. It did not run on Windows. `spikes/data-engine/results` holds the output of each run.

| Criterion | Our source | CsCheck 5.0.2 | Hegel 0.4.6 |
|---|---|---|---|
| Replay | Passes on the three platforms run | Passes on the three platforms run | Passes on the three platforms run |
| Reduction | Fails the bar: 34 of 40 reduced cases have at most 3 ops, and the rest have 4 | Fails the bar: 2 of 20 at 2,000 runs, 9 of 20 at 20,000 | Fails the bar: 14 of 20, and 2 cases stay at 24 ops |
| Native AOT | Passes: no warning, a 2.5 MB binary | Passes: no warning, a 2.8 MB binary | Fails: IL2104, which is IL2026 and IL2075 in `Property.Run` |
| Cost per draw | Passes: 9.6 ns with SplitMix64, 8.5 ns with PCG32 | Passes: 4.6 ns for `PCG.Next`, 7.2 ns for `Gen.Int[0, 99]` | Fails: 204 ns |
| Dependencies | Passes: none, 313 lines of source | Passes only with its source compiled in: one package with no dependency of its own, a 600 KB DLL, under Apache-2.0, which allows that | Fails: a 297 KB DLL and a native `libhegel` of 4.1 to 5.5 MB for each of five platforms, under MIT, in beta |

**Replay.** For 200 cases of each of 10 seeds, each engine printed the same hash of its numbers and of its sequences on macOS arm64, Linux arm64 and Linux x64. A reduced case of each engine and fault, saved on macOS in the engine's own form, replayed to the same sequence and the same mismatch in a new process on all three. The forms differ. Ours is the choice sequence, CsCheck's is the seed of one case, and Hegel's is a blob that its engine reads. The saved cases are in `spikes/data-engine/results/saved`, so a Windows machine can run the last part of this criterion with `Engines replay results/saved`.

**Reduction.** Each engine found both faults on all 10 seeds, and every one of the 120 reduced cases replayed to the same failure.

| Engine | Fault | Reduced ops, median and max | At most 3 ops | Runs to reduce, median |
|---|---|---|---|---|
| Baseline, `Shrinker` | `FirstSetupWins` | 3, 3 | 10 of 10 | 25 |
| Baseline, `Shrinker` | `CheckConsumesSequences` | 3, 3 | 10 of 10 | 39 |
| Ours, SplitMix64 | `FirstSetupWins` | 3, 4 | 9 of 10 | 629 |
| Ours, SplitMix64 | `CheckConsumesSequences` | 3, 4 | 8 of 10 | 584 |
| Ours, PCG32 | `FirstSetupWins` | 3, 3 | 10 of 10 | 627 |
| Ours, PCG32 | `CheckConsumesSequences` | 3, 4 | 7 of 10 | 600 |
| CsCheck, 2,000 runs | `FirstSetupWins` | 6, 7 | 2 of 10 | 808 |
| CsCheck, 2,000 runs | `CheckConsumesSequences` | 9, 19 | 0 of 10 | 1,138 |
| CsCheck, 20,000 runs | `FirstSetupWins` | 3, 4 | 6 of 10 | 5,881 |
| CsCheck, 20,000 runs | `CheckConsumesSequences` | 4, 6 | 3 of 10 | 7,432 |
| Hegel | `FirstSetupWins` | 3, 4 | 9 of 10 | 7,518 |
| Hegel | `CheckConsumesSequences` | 4, 24 | 5 of 10 | 9,763 |

- The baseline is the only one that meets the bar, because `SequenceGenerator.Reductions` knows the ops: it drops an op, runs a group's statements one after another, and drops a statement inside a group. A reducer of choice sequences sees only numbers and the spans that the generator marks. The builder of the hardening harness is private, so the spike marks one span for each top-level op and none inside it. A generated plan can mark a span for each member and each element, which gives the reducer the nesting that the baseline uses.
- Our reducer took a median of about 600 runs, against 7,518 and 9,763 for Hegel. It deletes spans, deletes blocks of numbers, sets blocks to 0, lowers each number, and lowers equal numbers together, which is a subset of the passes of Hypothesis.
- CsCheck shrinks by drawing new random cases and keeping a failing one that is smaller. Its result depends on the budget, and the search is not repeatable from a seed of the run. On the list property of the Native AOT apps, two equal numbers of at least 10, it stopped at pairs such as `[833, 833]` in 10,000 runs. Our reducer reached `[10, 10]` in 80 runs, and Hegel reached `[10, 10]`.
- Hegel reduced `CheckConsumesSequences` on seeds 3 and 4 to 24 ops after 17,261 and 50,335 runs. A second run gave the same cases, Hegel marked neither as nondeterministic or added a caveat, and its blob replays to the same 24 ops. So 24 ops is the minimum Hegel reports for those seeds. The spike did not find why its reducer stopped there.

**Native AOT.** CsCheck and our source published with no warning, and each binary found and reduced the list property. Hegel's publish reported IL2104. With single warnings shown, they are IL2026 for `StackFrame.GetMethod()` in `Hegel.Runner` and IL2075 for `Type.GetFields` in `Hegel.CallerLocation.UserType`, both reached from `Property.Run`. The Hegel binary still ran and printed the same output as the JIT, and `libhegel.dylib` of 4.8 MB had to sit beside it.

**Cost per draw.** One number from 0 to 99, as the median of 5 runs of 10,000,000 draws on the JIT. `System.Random.Next(100)` took 7.2 ns for scale. Each Hegel draw is a call into `libhegel`, measured as 2,000 cases of 100 draws.

### Recommendation for open decision 6

Recommended: our own recorded source, with SplitMix64. The owner decides open decision 6 when this page is reviewed, and `docs/next-star.md` records the decision then.

- It passes replay on the platforms run, Native AOT, cost and dependencies. CsCheck passes the same four if its source is compiled in, and Hegel fails three.
- Its replay form is the choice sequence that [Stored cases](#stored-cases) needs. A stored case clamps or fills its numbers when a plan changes. CsCheck stores the seed of one case, which gives a different value once a plan draws differently. Hegel's blob is read only by its engine, and the engine is in beta with breaking changes allowed.
- SplitMix64 and PCG32 reduced and cost about the same. SplitMix64 is the smaller of the two, gives 64 bits a step, and needs no stream number, because the design derives one seed for each stream from a hash.
- No engine met the reduction bar, including ours. Step 2 of [Delivery](#delivery) should add the remaining passes of Hypothesis to the reducer, step 3 should mark a span for each member and element in the plans, and part 2 of Goal 2 should hold the 3-op bar on these two faults. If our reducer cannot meet it there, Hegel's reduction is the reference to compare with again.

The choices that are not recommended:

- **CsCheck.** It is fast and works under Native AOT, but it reduces by random search, which reached the bar on 9 of 20 cases with 20,000 runs. Its seed replays one case and not a choice sequence, so stored cases would not survive a change to a plan.
- **Hegel.** Its engine is the model this design copies, and it reduced better than CsCheck. It adds a native library for each platform, has two trim warnings, costs about 20 times as much a draw, and keeps the choice sequence inside its engine.

## Evidence

Two spikes ran on 2026-12-09 outside the repository, on .NET SDK 10.0.403 under the JIT. The [engine spike](#engine-spike) ran both again under Native AOT the same day, in `spikes/data-engine/Aot`.

- **The `Where` chain.** `Where<TValue>(Func<T, TValue>, [CallerArgumentExpression] string)` read the paths `Total`, `Customer.Email` and `Lines[0].Price`, including from `Where( x =>  x.Lines[0].Price )` with extra spaces, and the object was built with the overrides. `Total` was a constructor-only member. Under Native AOT the publish reported no warning, and the binary read the same paths, read `(Order t) => t.Customer.FirstName` as `Customer.FirstName`, threw `ArgumentException` for `t => t.Lines.Count()`, and printed the same output as the JIT.
- **Compression.** 29,088 bytes of sample lists: SimpleFixture's name and address lists, and words from `/usr/share/dict`. Brotli at the smallest size gave 13,832 bytes as one blob and 14,840 as 15 blobs. gzip gave 15,455 and 16,571. Expanding the Brotli blob took about 420 microseconds. The sample is not the curated data, so the real lists will differ.
- **The blob under Native AOT.** 31,174 bytes of words from `/usr/share/dict` compressed with Brotli at quality 11 to 13,630 bytes, compiled in as a `ReadOnlySpan<byte>` property and expanded with `BrotliDecoder.TryDecompress`. The publish reported no warning, and the binary of 2.5 MB expanded the blob to the same 2,950 words as the JIT. The first use took 626 microseconds under Native AOT and 1,818 under the JIT, which includes compiling the code. A second expansion took about 290 microseconds on both.

Prior art: Easy Random's `@Randomizer` and `RandomizerContext`, Instancio's `@Given` and `@Seed`, AutoFixture's `ISpecimenBuilder`, its parameter customizations and its use of validation attributes, AutoBogus and its name conventions, jqwik's `ArbitraryProvider` with `TypeUsage`, Bogus datasets, and Hypothesis's choice sequence and integrated shrinking. Every .NET option of these reads types with reflection.

Projects that generate data from facts read first, worth reading before each step. Each repository was checked on 2026-12-09. Two uses were confirmed with code search: Wasmtime's fuzzing uses `wasm_smith`, and `Ordering.API` in dotnet/eShop has `AbstractValidator` classes. The notes on what each project does are not yet checked against its code.

| Project | Generates from | What to take |
|---|---|---|
| [HypothesisWorks/hypothesis](https://github.com/HypothesisWorks/hypothesis) | Type hints, regular expressions, Django models | The choice sequence, integrated shrinking, edge bias, and model fields read as rules |
| [schemathesis/schemathesis](https://github.com/schemathesis/schemathesis), [python-jsonschema/hypothesis-jsonschema](https://github.com/python-jsonschema/hypothesis-jsonschema) | OpenAPI and JSON Schema | Valid requests and requests one step from valid, from a schema read once |
| [litestar-org/polyfactory](https://github.com/litestar-org/polyfactory) | Pydantic, dataclass, attrs and SQLAlchemy models | Constraints in the declaration become bounds |
| [model-bakers/model_bakery](https://github.com/model-bakers/model_bakery) | Django ORM models | Related objects, foreign keys and unique fields kept consistent |
| [dubzzz/fast-check](https://github.com/dubzzz/fast-check) | Composed generators | Recursive generators, model-based commands, and a failure report with its seed and path |
| [anatine/zod-plugins](https://github.com/anatine/zod-plugins), [json-schema-faker/json-schema-faker](https://github.com/json-schema-faker/json-schema-faker) | Zod and JSON schemas | Schema rules combined with name guessing |
| [brianvoe/gofakeit](https://github.com/brianvoe/gofakeit) | Go struct tags | A tag on a field picks its pattern, as `[Generate(As = ...)]` does |
| [rust-fuzz/arbitrary](https://github.com/rust-fuzz/arbitrary), [proptest-rs/proptest](https://github.com/proptest-rs/proptest), [cksac/fake-rs](https://github.com/cksac/fake-rs) | `derive` at compile time | The nearest match to this generator; values built from a byte stream a fuzzer drives |
| [bytecodealliance/wasm-tools](https://github.com/bytecodealliance/wasm-tools) (`wasm-smith`) | The WebAssembly specification | Complex inputs that are valid by construction |
| [csmith-project/csmith](https://github.com/csmith-project/csmith), [sqlancer/sqlancer](https://github.com/sqlancer/sqlancer), [anse1/sqlsmith](https://github.com/anse1/sqlsmith) | C semantics, a database schema | Read the target first, then make only inputs it accepts |
| [supabase-community/copycat](https://github.com/supabase-community/copycat) | An input value | The same fake for the same input |
| [microsoft/pict](https://github.com/microsoft/pict) | Parameters and their classes | Pairwise coverage |
| [minimaxir/big-list-of-naughty-strings](https://github.com/minimaxir/big-list-of-naughty-strings) | A curated list under the MIT licence | The `hostile` profile |
| [moodmosaic/Fare](https://github.com/moodmosaic/Fare) | Regular expressions in .NET | Strings from an automaton |
| [instancio/instancio](https://github.com/instancio/instancio), [datafaker-net/datafaker](https://github.com/datafaker-net/datafaker), [AnthonyLloyd/CsCheck](https://github.com/AnthonyLloyd/CsCheck) | Bean Validation, locale files, C# generators | Validation annotations honoured, locale files as a model for packs, and a candidate engine for open decision 6 |

## Open questions

1. **The engine.** Open decision 6 of the next star stays open until the owner decides it. This page assumes our own recorded source, and the [engine spike](#engine-spike) recommends it. If CsCheck or Hegel is adopted instead, the plans draw through its generators and the record keeps the shape above.
2. **The names this page proposes.** `IGenerator<T>`, `GenerateContext`, `GenerateSource`, `[GenerateFor]`, `[DoNotGenerate]`, `[GenerateType]`, `GenerateAs`, `[Seed]`, `--vg-seed`, the `generated` section, the `data` line and the `VGD` prefix.
3. **`Where`.** In LINQ it filters, and a reader may expect it to filter the generated values. `For(t => t.Total).Is(30m)` avoids that.
4. **The profiles of the first version.** Recommended: `typical` and `boundary`. The profiles part of step 10 built all four.
5. **Inferred rules under `Invalid`.** Recommended: only declared rules break, and inferred rules need `Breaks(Rule.Inferred)` or `EachInvalid<T>(inferred: true)`.
6. **Null on a non-nullable member as a rule.** Recommended: no, unless `[Required]` or a validator says so.
7. **The analyzer for constants in the code under test.** It is the strongest fact of [Facts from the user's code](#facts-from-the-users-code) and the only one that needs a package in the product project. Recommended: a later, opt-in step.
8. **The defaults.** 1 to 5 items in a collection, a nullable member null one time in ten, `AutoWire` for back references, and one real city in five draws.
9. **The reference date** when a test has no fake clock. The code uses 2026-01-01 00:00 UTC, as `Dates.Reference`, until the owner picks another.
10. **The languages of the first version.** Recommended: English only, with German as the first pack to prove the overrides.
11. **Overrides on `Generate.Many<T>`.** `Many<T>(count)` takes no overrides, so a test that needs three orders with the same total calls `A<T>(overrides)` three times. A `Many<T>(count, overrides)` would apply the same table to each value. An index of the list, such as `[0].Total`, would need a path that starts at the list.
12. **A path for every item.** A path can name `Lines[0].Price`, but no form names the price of every line. `t => t.Lines[*].Price` is not C#. A marker method that the path reader knows, such as `t => t.Lines.Each().Price`, would compile and read as `Lines[*].Price`. The table would then match an index of any value.
13. **An override that lasts for a scope.** No override applies to every `Customer` that a test makes, wherever it is. `Generate.Scope` could take overrides keyed by type and member, such as every `Customer.Email`, in place of a path from one root. That is close to a code provider of [Providers in code](#providers-in-code) that lives for a scope.

## Delivery

Each step says what a user can do when it ends.

1. **The engine spike**, step 9 of the next star. A reader sees our recorded source, CsCheck and Hegel compared against criteria written first, and the `Where` chain and the Brotli blob run under Native AOT.
2. **The source and seeds.** `GenerateSource`, the random number generator, `Generate.Scope` and the seeds of each level. A seed replays the same numbers on Linux, macOS and Windows.
3. **Plans for each type.** The generator, `Generate.A<T>()`, `Many`, `Populate`, constructors, members, null, collections, cycles, and the `VGD` diagnostics. `Generate.A<Order>()` returns a populated order with no data lists yet.
4. **English data and the patterns.** The lists, the combinations, the reserved ranges, the computed values, and the name guessing with paths, shapes and reasons. The order of the scenario looks real and passes its validation attributes.
5. **Facts from the user's code.** Validation attributes, FluentValidation validators, EF Core mappings, regular expressions, examples and constants of the same compilation.
6. **Valid and invalid.** `Validity`, `Invalid()`, `Breaks`, `EachInvalid` and the analyzer warnings. The scenario of every rule reaching a 400 runs.
7. **Overrides and generators.** `Where`, `[GenerateWith<T>]`, `IGenerator<T>`, `[GenerateFor]` and `[assembly: GenerateProviders]`, and the registration across assemblies.
8. **The runner.** `[Generate]`, `[Seed]`, `--vg-seed`, the `generated` section, the `data` line, the broken rule and the rerun line.
9. **Language packs.** The German pack. A test under `[Culture("de-DE")]` that references `VerificationGlue.Data.Locale.De` gets German names, streets, cities, postal codes and phone numbers, and English without it.
10. **Profiles and choosing values.** `boundary`, `realistic`, `hostile`, edge bias, swarm testing and `Pairwise`.
11. **Constants of the code under test**, through the opt-in analyzer, if the owner wants it.

Reduction, stored cases and the code fix that turns a case into a row are parts 2 to 5 of Goal 2, and build on steps 2 and 8.
