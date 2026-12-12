# Generate test data

At the end of this page you can give a test a generated value with `[Generate]`, make more values in its body with `Generate.A<T>()`, fix the members that the test depends on with `Where(...).Is(...)`, get German data under `[Culture("de-DE")]`, check that an app rejects each rule of a request, and rerun a failed test with the values it failed with.

The passing tests on this page are in `samples/TestsGeneratedData` and `samples/TestsRequestRules`, which `dotnet test` runs with the solution. The failing test is in `samples/FailureRecords`, whose tests fail on purpose.

## What you need

VerificationGlue.Tests references VerificationGlue.Data, so a project on the runner needs no other package. The VerificationGlue.Data generator writes a plan for each type that a test generates. A plan fills each member from the member's name, its type and its validation attributes.

The sample generates these types, and tests a shipping rule that is free from 100:

<!-- snippet: generate-types -->
<a id='snippet-generate-types'></a>
```cs
public sealed class Customer
{
    public string Name { get; set; } = "";

    public string Email { get; set; } = "";
}

public sealed class OrderLine
{
    public string Sku { get; set; } = "";

    [Range(1, 10)]
    public int Quantity { get; set; }

    [Range(1, 500)]
    public decimal Price { get; set; }
}

public sealed class Order
{
    public Customer Customer { get; set; } = new();

    public List<OrderLine> Lines { get; set; } = [];
}

public static class Shipping
{
    public const decimal FreeFrom = 100m;

    public const decimal FlatRate = 4.95m;

    public static decimal Cost(Order order) =>
        order.Lines.Sum(line => line.Price * line.Quantity) >= FreeFrom ? 0m : FlatRate;
}
```
<sup><a href='/samples/TestsGeneratedData/Shop.cs#L5-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-types' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Take a generated parameter

`[Generate]` on a test parameter gives it a value from its plan. The test below runs with a new order in each run, with a customer name, an email and one to five lines:

<!-- snippet: generate-parameter -->
<a id='snippet-generate-parameter'></a>
```cs
[VerifyTest]
public void A_receipt_names_the_customer([Generate] Order order)
{
    var receipt = Receipt.For(order);

    receipt.Should().Contain(order.Customer.Name);
}
```
<sup><a href='/samples/TestsGeneratedData/OrderTests.cs#L10-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-parameter' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Quantity` has `[Range(1, 10)]`, so every generated line has a quantity from 1 to 10. A test that holds for any value of the type needs nothing more than the parameter.

## Make more values in the body

`Generate.A<T>()` makes a value in the test's body. Use it when a test needs two values of one type, or a value it can only make after a step of the test:

<!-- snippet: generate-a -->
<a id='snippet-generate-a'></a>
```cs
[VerifyTest]
public void A_merged_order_keeps_every_line([Generate] Order order)
{
    var other = Generate.A<Order>();

    var merged = OrderBook.Merge(order, other);

    merged.Lines.Should().HaveCount(order.Lines.Count + other.Lines.Count);
}
```
<sup><a href='/samples/TestsGeneratedData/OrderTests.cs#L20-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-a' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Generate.Many<T>(count)` makes a list of values, and `Generate.Populate(instance)` fills the members of an object that the test created.

## Fix the members the test depends on

A check that depends on one member needs that member fixed. `Generate.A<T>` takes the overrides as a lambda. `Where` selects a member by its path, and `Is` fixes its value:

<!-- snippet: generate-where-is -->
<a id='snippet-generate-where-is'></a>
```cs
[VerifyTest]
public void An_order_of_100_ships_free()
{
    var order = Generate.A<Order>(o => o
        .Where(t => t.Lines).Count(1)
        .Where(t => t.Lines[0].Quantity).Is(1)
        .Where(t => t.Lines[0].Price).Is(100m));

    Shipping.Cost(order).Should().Be(0m);
}
```
<sup><a href='/samples/TestsGeneratedData/OrderTests.cs#L32-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-where-is' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Count(1)` gives `Lines` one item, so `Lines[0]` is the only line. The customer and the SKU are still generated. `Where` reads the path from the selector's text and never calls the selector. A selector must be a member path from its parameter, such as `t => t.Customer.Email` or `t => t.Lines[0].Price`. Any other selector fails the build with [VGD0007](../diagnostics/VGD0007.md).

`Between` keeps a member generated, inside the bounds the test needs:

<!-- snippet: generate-where-between -->
<a id='snippet-generate-where-between'></a>
```cs
[VerifyTest]
public void An_order_under_100_pays_the_flat_rate()
{
    var order = Generate.A<Order>(o => o
        .Where(t => t.Lines).Count(1)
        .Where(t => t.Lines[0].Quantity).Is(1)
        .Where(t => t.Lines[0].Price).Between(1m, 99.99m));

    Shipping.Cost(order).Should().Be(Shipping.FlatRate);
}
```
<sup><a href='/samples/TestsGeneratedData/OrderTests.cs#L45-L56' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-where-between' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`IsOneOf(...)` picks from the values given, and `Uses(c => ...)` makes the value with your own code from the member's context. A `[Generate]` parameter takes no overrides. Use `Generate.A<T>` in the body when a test needs one.

## Share one value across the test

`[Generate(Shared = true)]` makes one value of its type for the test. Every other value of that type that the test generates is this one, including a member of another generated value. Here the order's `Customer` is the `customer` parameter:

<!-- snippet: generate-shared -->
<a id='snippet-generate-shared'></a>
```cs
[VerifyTest]
public void A_receipt_goes_to_the_customer_who_ordered([Generate(Shared = true)] Customer customer, [Generate] Order order)
{
    var receipt = Receipt.For(order);

    receipt.Should().Contain(customer.Email);
}
```
<sup><a href='/samples/TestsGeneratedData/OrderTests.cs#L58-L66' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-shared' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

[Parameters and where they come from](test-parameters.md#generated-values) lists the other options of `[Generate]`, `As` and `Profile`.

## Draw the edges, real-looking or hostile values

A profile changes which values the plan draws. The plan stays the same, so a profile needs no change to the types. `typical` is the default. `boundary` gives the edges of each rule: the lowest and highest number of a range, the shortest and longest text a length allows, an empty collection when no rule asks for an item and the most items it allows, and null for a nullable member half the time. Here both orders have 0 or 5 lines, each with a quantity of 1 or 10 and a price of 1 or 500:

<!-- snippet: generate-profile -->
<a id='snippet-generate-profile'></a>
```cs
[VerifyTest]
public void A_merged_order_keeps_every_line_at_the_edges(
    [Generate(Profile = Profiles.Boundary)] Order order,
    [Generate(Profile = Profiles.Boundary)] Order other)
{
    var merged = OrderBook.Merge(order, other);

    merged.Lines.Should().HaveCount(order.Lines.Count + other.Lines.Count);
}
```
<sup><a href='/samples/TestsGeneratedData/ProfileTests.cs#L9-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-profile' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`realistic` gives emails at `.com` domains such as `gmail.com` and phone numbers outside the range reserved for fiction, so its values can reach a real person. `hostile` gives free text from the Big List of Naughty Strings, such as quotes, control characters, right-to-left text and script injections, that still fits each length rule. A name, a title, a description or a city is free text. An email, a phone number, a code and a name that the type builds an email from keep their typical values.

`Profile` on `[Generate]` chooses the profile of one value. `Generate.Scope(seed, profile: Profiles.Hostile)` chooses it for every value of the scope, and `[assembly: GenerateProfile(Profiles.Boundary)]` for every value of the test project. A name that is not a profile is [VGD0018](../diagnostics/VGD0018.md). With `Validity.Invalid`, `boundary` breaks the chosen rule one step past its edge, such as a length of 13 for `[StringLength(12)]`.

## How typical values are chosen

A typical value is not spread evenly. Each number and each count takes the lowest or the highest value of its range about one time in sixteen each, because bugs gather at the edges. One value in four turns off a set of features: it has no nulls, the fewest items in each collection, no edges, no negative numbers, or only ASCII in hostile text. A generator reads the set from `context.FeaturesOff`. A price, a total or another amount of money leans to small amounts, and names follow their real frequencies.

`Generate.Many<Order>(10)` shares a few customers between the orders, when `Customer` has a key such as an `Id` property. A member of a type without a key, such as an address, stays each order's own.

`Generate.Scope(seed, size: 0)` gives each collection its fewest items, and `size: 100`, the default, the plan's full range. A search for failures grows the size over its cases, so its first cases are small.

`Generate.From(input)` gives the same fake value for the same input in every run. An email gives an email at a reserved domain, and any other string keeps its form, so `Generate.From("(212) 555-7123")` gives another number in the same form. Use it to replace real values in captured data, such as a snapshot. `Generate.From<Customer>(realId)` gives the same customer for the same input.

Each of these choices is a draw from the value's stream, so `--vg-seed` and `[Seed]` give the same values again.

## Cover every pair of edges

`Generate.Pairwise<T>()` gives a small fixed set of values in which each pair of value classes of two members meets in some value. A member's classes are the edges that `boundary` draws for it and `Typical`: the lowest and highest value of a range, an empty or shortest text and the longest text a length allows, an empty collection or its fewest items and its most items, and null for a nullable member. An email, a bool or an enum has no classes. A booking with 1 to 9 seats, a nullable note of up to 12 characters, a nullable guest aged 18 to 90 and 0 to 4 stops that each weigh 0.5 to 2.5 has 648 combinations of classes, and 19 values cover every pair. Use the cases as rows:

```csharp
public static IEnumerable<PairwiseCase<Order>> Orders() => Generate.Pairwise<Order>();

[VerifyTest]
[RowSource(nameof(Orders))]
public void Prices_every_pair_of_edges(PairwiseCase<Order> order)
{
    var total = Pricing.Total(order.Value);

    total.Should().BeGreaterThanOrEqualTo(0);
}
```

Each case's `Key` names the classes that are not typical, such as `Quantity:Minimum Note:Null`, and the test ID of its row ends with `#key("Quantity:Minimum Note:Null")`. `Classes` gives the class of each member. The cases come from the plan alone, so the same build gives the same keys in every run. A case makes its value when the test reads it, from the test's seed, so the `rerun` line gives the same value again. A member below a null or empty value, such as `Lines[0].Quantity` when `Lines` is empty, has no class in that case.

## Data in another language

The data is English unless the test sets a culture that a language pack covers. `VerificationGlue.Data.Locale.De` is the German pack. Reference it next to VerificationGlue.Tests:

```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Data.Locale.De" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```

The sample formats a German address label:

<!-- snippet: generate-german-types -->
<a id='snippet-generate-german-types'></a>
```cs
public sealed class Address
{
    public string Street { get; set; } = "";

    public string PostalCode { get; set; } = "";

    public string City { get; set; } = "";
}

public static class AddressLabel
{
    public static string German(Address address) => $"{address.Street}\n{address.PostalCode} {address.City}";
}
```
<sup><a href='/samples/TestsGeneratedData/GermanAddressTests.cs#L7-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-german-types' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[Culture("de-DE")]` sets the culture of the test, and the generated address is German:

<!-- snippet: generate-german -->
<a id='snippet-generate-german'></a>
```cs
[VerifyTest]
[Culture("de-DE")]
public void A_german_label_puts_the_postal_code_before_the_city([Generate] Address address)
{
    var label = AddressLabel.German(address);

    address.PostalCode.Should().HaveLength(5);
    label.Should().EndWith($"\n{address.PostalCode} {address.City}");
}
```
<sup><a href='/samples/TestsGeneratedData/GermanAddressTests.cs#L25-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-german' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The street is a German street such as `Lindenstraße 12`, the postal code has five digits, and the city is a name such as `Müllersdorf` or a real city such as `Köln`. Names, states, phone numbers and emails are German too. `de-AT` and `de-CH` also get the pack. Without `[Culture]`, or with the pack not referenced, the data is English. The machine's culture never changes the data, so a seed gives the same values on any machine. [Run a test under a culture](run-a-test-under-a-culture.md) shows `[Culture]` on a class and on the assembly, and [Generated data](../design/generated-data.md#languages) shows how to write a pack.

## Read the failure record

This test from `samples/FailureRecords` finds a defect: a refund does not add the discount back. It takes a generated item and makes another in its body:

<!-- snippet: record-generated -->
<a id='snippet-record-generated'></a>
```cs
[VerifyTest]
public void A_refund_restores_the_total_of_any_items(OrderService orders, [Mock] IClock clock, [Generate] Item item)
{
    var other = Generate.A<Item>();
    var cart = new Cart();
    cart.Prices.AddRange([item.Price, other.Price]);

    var order = orders.Create(cart);
    orders.ApplyDiscount(order, 0.1m);
    orders.RefundDiscount(order);

    order.Total.Should().Be(item.Price + other.Price, "a refund restores the total");
}
```
<sup><a href='/samples/FailureRecords/Orders.Tests/OrderDataTests.cs#L20-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-record-generated' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Run with `--vg-seed 81723`, it fails with this record:

<!-- record: A_refund_restores_the_total_of_any_items -->
```text
FAILED  A_refund_restores_the_total_of_any_items
  check     order.Total.Should().Be(155)
  at        samples/FailureRecords/Orders.Tests/OrderDataTests.cs:32
  actual    order.Total = 139.5
  expected  155
  because   a refund restores the total
  detail    15.5 less than expected
  params    orders = OrderService (under test)    project samples/FailureRecords/Orders
            clock = mock of IClock
            item (generated) = { "Sku": "SP-03658", "Price": 84 }
  generated Generate.A<Orders.Tests.Item>() at OrderDataTests.cs:24 =
              {
                "Sku": "MU-29545",
                "Price": 71
              }
  mocks     clock  IClock.Now  2 calls
              1  returned "0001-01-01T00:00:00.0000000+00:00"
              2  returned "0001-01-01T00:00:00.0000000+00:00"
  data      seed -69719229879989092 from run seed 81723, en, VerificationGlue.Data 1.0.0-dev
  rerun     dotnet run --project samples/FailureRecords/Orders.Tests -- --filter-uid "Orders.Tests.OrderDataTests.A_refund_restores_the_total_of_any_items(Orders.OrderService,Orders.IClock,Orders.Tests.Item)" --vg-seed 81723
  hint      add Track(...) for a local you want to see here
```
<!-- endRecord -->

- `params` marks the `[Generate]` parameter as `(generated)` and shows its value.
- `generated` shows each `Generate.A<T>()`, `Many<T>` and `Populate<T>` value with the file and line of its call.
- `data` names the test's seed, the run seed it came from, the language of the data and the version of VerificationGlue.Data.
- `rerun` runs this test alone with the same run seed.

The record shows each value as it was generated. A test that changes a value afterwards still shows what it was given. The runner makes each value again from the numbers it drew, and only when the test fails. [Failure messages](messages.md#generated-data) shows the record in full, and the JSON file adds the overridden paths, the rule of each member and the numbers each value drew.

## Test how the code rejects bad input

`Generate.A<T>(Validity.Invalid)` gives a value that breaks exactly one rule the generator read, such as `[Range(1, 10)]` on `Quantity`, and keeps every other member valid. A recorded draw picks the rule, so the seed replays it. `Where(...).Invalid()` picks one rule of that member, and `Breaks(Rule.Range)` picks the rule.

<!-- snippet: generate-invalid -->
<a id='snippet-generate-invalid'></a>
```cs
[VerifyTest]
public void A_line_that_breaks_a_range_fails_validation()
{
    var line = Generate.A<OrderLine>(Validity.Invalid);
    var order = Generate.A<Order>(o => o.Where(t => t.Lines[0].Quantity).Breaks(Rule.Range));

    IsValid(line).Should().BeFalse();
    IsValid(order.Lines[0]).Should().BeFalse();
}

private static bool IsValid(object value) =>
    Validator.TryValidateObject(value, new ValidationContext(value), null, validateAllProperties: true);
```
<sup><a href='/samples/TestsGeneratedData/OrderTests.cs#L79-L92' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-invalid' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A rule that the generator inferred from a shape, such as `CheckOut` at or after `CheckIn`, breaks only with `Breaks(Rule.Inferred)`. A nullable annotation is not a rule, so a type with no validation attribute or validator rule has nothing to break, and the call throws. `[Generate(Validity = Validity.Invalid)]` does the same for a parameter.

The build warns before the test runs. `Validity.Invalid` on a type with no rule to break is [VGD0013](../diagnostics/VGD0013.md), and `Invalid()` or `Breaks(rule)` on a member with no such rule is [VGD0014](../diagnostics/VGD0014.md). A valid call whose override sets a constant that breaks a rule, such as `Where(t => t.Quantity).Is(500)` against `[Range(1, 100)]`, is [VGD0015](../diagnostics/VGD0015.md), because the test then does not test the valid path.

When an invalid value fails a test, the record names the rule it broke on a line of its own after the value:

```text
  generated Generate.A<GeneratedData.OrderLine>(Validity.Invalid) at OrderTests.cs:83 = { "Sku": "OL-58213", "Quantity": 11, "Price": 24.99 }
  invalid   Quantity breaks [Range]
```

The JSON file holds it as `broken`, with its `path`, its `rule`, what declared it as `from`, and its `text`.

## Check that each rule of a request reaches a 400

`Generate.EachInvalid<T>()` gives one `InvalidCase<T>` for each rule of `T` and of the types its plan reaches. Each case has a `Value` that breaks one rule, the `Path` of the member, the `Rule` and a `Key` such as `Customer.Email:EmailAddress`. As a `[RowSource]`, each case is a row whose test ID ends with `#key("Customer.Email:EmailAddress")`. Adding a rule adds a row and leaves the other IDs as they were.

The app in `samples/RequestRulesApi` takes this request, and its `[ApiController]` returns 400 when a rule fails:

<!-- snippet: request-rules-types -->
<a id='snippet-request-rules-types'></a>
```cs
public sealed class CreateOrder
{
    [Required]
    public Customer? Customer { get; set; }

    [MinLength(1), MaxLength(10)]
    public List<OrderLine> Lines { get; set; } = [];

    [StringLength(200)]
    public string? Note { get; set; }
}

public sealed class Customer
{
    [Required, StringLength(50)]
    public string Name { get; set; } = "";

    [Required, EmailAddress]
    public string Email { get; set; } = "";
}

public sealed class OrderLine
{
    [Required, RegularExpression("^[A-Z]{3}-[0-9]{4}$")]
    public string Sku { get; set; } = "";

    [Range(1, 100)]
    public int Quantity { get; set; }
}
```
<sup><a href='/samples/RequestRulesApi/Orders.cs#L6-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-request-rules-types' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test in `samples/TestsRequestRules` posts each case to the app:

<!-- snippet: each-invalid -->
<a id='snippet-each-invalid'></a>
```cs
public static IEnumerable<InvalidCase<CreateOrder>> Rejected() => Generate.EachInvalid<CreateOrder>();

[VerifyTest]
[RowSource(nameof(Rejected))]
public async Task Rejects_each_broken_rule(InvalidCase<CreateOrder> invalid, HttpClient client)
{
    var response = await client.PostAsJsonAsync("/orders", invalid.Value);

    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
```
<sup><a href='/samples/TestsRequestRules/CreateOrderTests.cs#L14-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-each-invalid' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test runs once for each of the 11 rules, such as `Rejects_each_broken_rule(invalid: Lines[0].Quantity:Range)`. A rule that the app does not check fails its own row, and its record shows the request and the rule it broke. A case makes its value when the test reads it, from the test's seed, so the `rerun` line gives the same request again.

`EachInvalid` leaves out a rule that construction cannot reach: a rule that a guard clause of the type checks, because the constructor would throw, and a key or a unique index, which needs a value made before. The build names each rule that a guard clause checks as the info [VGD0016](../diagnostics/VGD0016.md). `EachInvalid<T>(inferred: true)` adds a row for each rule the generator inferred.

### Take the rows from the parameter

`[InvalidData]` gives the same rows without a static member. The first parameter is `InvalidCase<T>` or `T`, and the rows are the rules of `T`. A `T` parameter gets the case's value:

<!-- snippet: invalid-data -->
<a id='snippet-invalid-data'></a>
```cs
[VerifyTest, InvalidData(MaxRows = 20)]
public async Task Rejects_each_broken_rule_of_the_request(CreateOrder order, HttpClient client)
{
    var response = await client.PostAsJsonAsync("/orders", order);

    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
```
<sup><a href='/samples/TestsRequestRules/CreateOrderTests.cs#L27-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-invalid-data' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each row's test ID ends with `#key("Path:Rule")`, as with `[RowSource]`, and its name shows the key, such as `Rejects_each_broken_rule_of_the_request(order: Lines[0].Quantity:Range)`. Take `InvalidCase<CreateOrder>` in place of `CreateOrder` to read the case's `Path`, `Rule` and `Key` in the test. Any other first parameter fails the build with [VGT0022](../diagnostics/VGT0022.md). `Inferred = true` adds the inferred rules.

`MaxRows` caps the rows that run. The rows run breadth first: the first rule of each member in plan order, then the second rule of each member, and so on. So `MaxRows = 3` on `CreateOrder` runs `Customer:Required`, `Lines:MinLength` and `Note:StringLength`. Each rule past the cap is reported as a skipped row, with its key and a reason that names `MaxRows`. The rows that run never depend on `--vg-seed`, so a rerun and a retry run the same rows.

A test with no `MaxRows` runs 50 rows. Set another default for the assembly with `InvalidDataDefaults`:

```csharp
[assembly: InvalidDataDefaults(MaxRows = 100)]
```

## Rerun with the same values

Run the `rerun` line from the record. It gives the same values on any machine, because the test's seed is the hash of the run seed and the test's ID. A test gets the same values alone, filtered, in parallel or in another order, and every `[Retry]` attempt of it gets the same values.

A run without `--vg-seed` picks a random run seed. When a test generated data, the run ends with a line that names it:

```text
Generated data used the run seed 81723. Run with --vg-seed 81723 to get the same values.
```

To keep a seed while you fix the defect it found, put `[Seed]` on the test, its class or the assembly. `--vg-seed` does not change a test with `[Seed]`, and its record says `from [Seed]`:

<!-- snippet: generate-seed -->
<a id='snippet-generate-seed'></a>
```cs
[VerifyTest]
[Seed(81723)]
public void A_merged_order_keeps_the_first_customer([Generate] Order order)
{
    var merged = OrderBook.Merge(order, Generate.A<Order>());

    merged.Customer.Should().BeSameAs(order.Customer);
}
```
<sup><a href='/samples/TestsGeneratedData/OrderTests.cs#L68-L77' title='Snippet source file'>snippet source</a> | <a href='#snippet-generate-seed' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Next

- [Parameters and where they come from](test-parameters.md#generated-values), with `As`, `Profile` and the clock that generated dates use
- [Failure messages](messages.md#the-failure-record-in-verificationgluetests)
- [VerificationGlue.Data](../../src/VerificationGlue.Data/README.md), with plans, patterns, generators and `Generate.Scope` outside the runner
- [Generated data](../design/generated-data.md), the design and the steps that are not built yet
