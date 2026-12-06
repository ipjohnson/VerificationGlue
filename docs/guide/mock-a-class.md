# Mock a class

After reading this page you can mock a class with virtual members, pass its constructor arguments, replace a member with a setup, set up a protected member, and turn the calls to the base members off. You also know what the mock does while the class's constructor runs.

## Create a class mock

`Mock.Of<T>()` mocks a class that is not sealed. This class has one virtual member and one member that is not virtual:

<!-- snippet: mocks-class-target -->
<a id='snippet-mocks-class-target'></a>
```cs
public class TaxTable(decimal rate)
{
    public decimal Rate { get; } = rate;

    public virtual decimal TaxOn(decimal amount) => amount * Rate;

    public decimal Gross(decimal amount) => amount + TaxOn(amount);
}
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L9-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-target' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Pass the constructor arguments after the type. The mock calls the constructor that takes them:

<!-- snippet: mocks-class-base -->
<a id='snippet-mocks-class-base'></a>
```cs
var taxes = Mock.Of<TaxTable>(0.2m);

taxes.TaxOn(100m).Should().Be(20m);
taxes.Gross(100m).Should().Be(120m);
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L60-L65' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-base' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The mock overrides each abstract and virtual member. A member that no setup answers calls the base member, so `TaxOn` returns 20. `Gross` is not virtual, so the class's own code runs, and its call to `TaxOn` reaches the mock.

`Mock.Of<T>()` receives the arguments as `object`, so each one must be an instance of its parameter's type, or null. Write `0.2m` for a `decimal` parameter, because `0.2` is a `double`. [VGM0008](../diagnostics/VGM0008.md) reports arguments that no constructor takes. A protected constructor works, because the mock derives from the class.

Without arguments, the mock uses the parameterless constructor. A `[Mock]` parameter and `MockRegistry.Create(Type)` do the same.

## Replace a member with a setup

<!-- snippet: mocks-class-setup -->
<a id='snippet-mocks-class-setup'></a>
```cs
var taxes = Mock.Of<TaxTable>(0.2m);
taxes.Setup().TaxOn(100m).Returns(5m);

taxes.Gross(100m).Should().Be(105m);
taxes.Gross(50m).Should().Be(60m);
taxes.Calls().TaxOn(Arg<decimal>.Any()).Count.Should().Be(2);
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L71-L78' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-setup' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A setup replaces the base call for the arguments it matches. Other arguments still reach the base member, so `Gross(50m)` is 60. `Received()` and `Calls()` count every call, whether a setup or the base member answered it.

A setup in the NSubstitute style, such as `taxes.TaxOn(100m).Returns(5m)`, calls the member to learn what to set up. On a class mock that call runs the base member once, unless one of its arguments is an `Arg` matcher. The typed `Setup()` never calls the member, so use it when the base member has side effects.

Use `Setup()` or an `Arg` matcher too when the base member calls another member the mock overrides, as `Gross` would if it were virtual. The NSubstitute-style setup binds to the last call the mock received, which is then the inner call. Neither member returns the value you set up.

A setup or a `Received()` check on a member the mock does not override is error [VGM0006](../diagnostics/VGM0006.md).

## Set up a protected member

A test cannot call a protected member, so it cannot set one up in the NSubstitute style or check it with `Received()`. `Setup()` and `Calls()` have each protected member the mock overrides, because they reach the member through the mock and do not call it. `HttpMessageHandler` has the protected abstract member `SendAsync`, which `HttpClient` calls:

<!-- snippet: mocks-class-protected -->
<a id='snippet-mocks-class-protected'></a>
```cs
var handler = Mock.Of<HttpMessageHandler>();
handler.Setup()
    .SendAsync(Arg<HttpRequestMessage>.Is(request => request.RequestUri!.AbsolutePath == "/orders"), Arg<CancellationToken>.Any())
    .Returns(new HttpResponseMessage(HttpStatusCode.Created));
using var client = new HttpClient(handler);

var response = await client.PostAsync("https://shop.test/orders", null, TestContext.Current.CancellationToken);

response.StatusCode.Should().Be(HttpStatusCode.Created);
handler.Calls().SendAsync(Arg<HttpRequestMessage>.Any(), Arg<CancellationToken>.Any()).Count.Should().Be(1);
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L84-L95' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-protected' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The setup answers each request to `/orders`. A request that no setup answers gets the auto-value of `Task<HttpResponseMessage>`, a task whose result is null, and `HttpClient` throws `InvalidOperationException`. `Calls()` counts the calls either way.

A protected virtual member with no setup calls the base member, as a public one does. `MockOptions.NoBase` turns that call off.

`Setup()` and `Calls()` leave out a protected member whose parameter or return type is a protected nested type, because the test cannot name that type. The mock still overrides the member.

## What happens during construction

`Mock.Of<T>(arguments)` creates a class mock in four steps:

1. It picks the constructor that takes the arguments. When no constructor takes them, or more than one does, it throws `ArgumentException`, and the message lists the constructors. No constructor runs.
2. The mock creates the state that records its calls and holds its setups, and gives that state the `MockOptions`. A field initializer of the mock does this. The field initializers of a derived class run before the base constructor, so the state exists when the base constructor starts.
3. The base constructor runs. Each call it makes to a member the mock overrides reaches the mock.
4. `Mock.Of<T>()` returns the mock. From here on the test can add setups.

The generator writes each step as plain C#, with no reflection, so a class mock behaves the same on the JIT and under Native AOT.

This class has an abstract member, and its constructor calls a virtual member:

<!-- snippet: mocks-class-abstract-target -->
<a id='snippet-mocks-class-abstract-target'></a>
```cs
public abstract class Report
{
    protected Report(string title)
    {
        Heading = Describe(title);
    }

    public string Heading { get; }

    public abstract int Rows();

    public virtual string Describe(string title) => title + " (" + Rows() + " rows)";
}
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L20-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-abstract-target' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: mocks-class-abstract -->
<a id='snippet-mocks-class-abstract'></a>
```cs
var report = Mock.Of<Report>("Sales");

report.Heading.Should().Be("Sales (0 rows)");
report.Rows().Returns(3);
report.Describe("Sales").Should().Be("Sales (3 rows)");
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L101-L107' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-abstract' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The base constructor's call to `Describe` reaches the mock in step 3. The mock records that call, and `Received()` and `Calls()` count it. No setup can answer it yet, so `Describe` calls the base member. `Rows` is abstract and has no base member, so it returns the auto-value an interface mock returns, 0 here. After `Mock.Of<T>()` returns, the setup on `Rows` answers the next call to `Describe`.

When the base constructor throws, `Mock.Of<T>()` throws the same exception. The mock calls the constructor directly, so the exception is not wrapped in a `TargetInvocationException`. This class refuses an empty owner:

<!-- snippet: mocks-class-throwing-target -->
<a id='snippet-mocks-class-throwing-target'></a>
```cs
public class Account
{
    public Account(string owner)
    {
        if (owner.Length == 0)
        {
            throw new ArgumentException("An account needs an owner.", nameof(owner));
        }

        Owner = owner;
    }

    public string Owner { get; }

    public virtual string Greeting() => "Hello, " + Owner;
}
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L36-L53' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-throwing-target' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: mocks-class-constructor-throws -->
<a id='snippet-mocks-class-constructor-throws'></a>
```cs
var error = ThrowsExactly<ArgumentException>(() => Mock.Of<Account>(MockOptions.NoBase, ""));

error.ParamName.Should().Be("owner");
Mock.Of<Account>("Ana").Greeting().Should().Be("Hello, Ana");
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L136-L141' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-constructor-throws' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The first call passes [`MockOptions.NoBase`](#turn-the-base-calls-off). The options passed to `Mock.Of<T>()` belong to the mock it creates. A failed `Mock.Of<T>()` drops them, so the next mock gets only its own options and `Greeting` calls the base member.

## Turn the base calls off

Pass `MockOptions.NoBase` before the constructor arguments:

<!-- snippet: mocks-class-no-base -->
<a id='snippet-mocks-class-no-base'></a>
```cs
var taxes = Mock.Of<TaxTable>(MockOptions.NoBase, 0.2m);

taxes.TaxOn(100m).Should().Be(0m);
taxes.Gross(100m).Should().Be(100m);
taxes.Rate.Should().Be(0.2m);
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L113-L119' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-no-base' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

With `NoBase`, each member the mock overrides answers as an interface mock does, with a setup or an auto-value. The constructor still runs, so `Rate` is set. `NoBase` applies to the calls the base constructor makes too:

<!-- snippet: mocks-class-constructor-calls -->
<a id='snippet-mocks-class-constructor-calls'></a>
```cs
var report = Mock.Of<Report>(MockOptions.NoBase, "Sales");

report.Heading.Should().Be("");
report.Received(1).Describe("Sales");
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L125-L130' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-constructor-calls' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## What a class mock overrides

| Member | What the mock does |
|---|---|
| A public, internal or protected member that is abstract, virtual or a non-sealed override | Overrides it. A test sets up and counts a protected member with `Setup()` and `Calls()`, as [Set up a protected member](#set-up-a-protected-member) shows. |
| A member that is not virtual, or a `sealed override` | Nothing. The class's code runs. |
| `ToString`, `Equals`, `GetHashCode` and the other members of `object` | Nothing. The class's code runs. |
| An internal virtual member of an assembly that grants the test project no `InternalsVisibleTo` | Nothing. The class's code runs. |
| A member with a pointer parameter, or a `ref struct` parameter other than `Span<T>` and `ReadOnlySpan<T>` | Overrides it with a member that throws `NotSupportedException`, and reports warning [VGM0003](../diagnostics/VGM0003.md). |

[VGM0001](../diagnostics/VGM0001.md) reports a class that cannot be mocked: a sealed or static class, a record, a class with no constructor the test project can call, and a class with an abstract member internal to another assembly.

A member that returns a class returns the base member's value or `default`. Only an interface return type gets a [recursive mock](recursive-mocks.md).

## Next

- [Generated mocks](generated/mocks.md#a-class-mock) shows the class the generator writes for a class mock.
- [Choose a setup style](choose-a-setup-style.md) compares `Setup()` with the NSubstitute style.
