# Mock a class

After reading this page you can mock a class with virtual members, pass its constructor arguments, replace a member with a setup, and turn the calls to the base members off.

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
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L7-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-target' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Pass the constructor arguments after the type. The mock calls the constructor that takes them:

<!-- snippet: mocks-class-base -->
<a id='snippet-mocks-class-base'></a>
```cs
var taxes = Mock.Of<TaxTable>(0.2m);

Verify(taxes.TaxOn(100m) == 20m);
Verify(taxes.Gross(100m) == 120m);
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L39-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-base' title='Start of snippet'>anchor</a></sup>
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

Verify(taxes.Gross(100m) == 105m);
Verify(taxes.Gross(50m) == 60m);
Verify(taxes.Calls().TaxOn(Arg<decimal>.Any()) == 2);
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L50-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-setup' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A setup replaces the base call for the arguments it matches. Other arguments still reach the base member, so `Gross(50m)` is 60. `Received()` and `Calls()` count every call, whether a setup or the base member answered it.

A setup in the NSubstitute style, such as `taxes.TaxOn(100m).Returns(5m)`, calls the member to learn what to set up. On a class mock that call runs the base member once, unless one of its arguments is an `Arg` matcher. The typed `Setup()` never calls the member, so use it when the base member has side effects.

A setup or a `Received()` check on a member the mock does not override is error [VGM0006](../diagnostics/VGM0006.md).

## Abstract members and calls from the constructor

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
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L18-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-abstract-target' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: mocks-class-abstract -->
<a id='snippet-mocks-class-abstract'></a>
```cs
var report = Mock.Of<Report>("Sales");

Verify(report.Heading == "Sales (0 rows)");
report.Rows().Returns(3);
Verify(report.Describe("Sales") == "Sales (3 rows)");
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L63-L69' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-abstract' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An abstract member has no base member, so it returns the auto-value an interface mock returns, 0 here. The base constructor's call to `Describe` reaches the mock before `Mock.Of<T>()` returns. The mock records that call, but no setup can answer it yet, so `Describe` calls the base member.

## Turn the base calls off

Pass `MockOptions.NoBase` before the constructor arguments:

<!-- snippet: mocks-class-no-base -->
<a id='snippet-mocks-class-no-base'></a>
```cs
var taxes = Mock.Of<TaxTable>(MockOptions.NoBase, 0.2m);

Verify(taxes.TaxOn(100m) == 0m);
Verify(taxes.Gross(100m) == 100m);
Verify(taxes.Rate == 0.2m);
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L75-L81' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-no-base' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

With `NoBase`, each member the mock overrides answers as an interface mock does, with a setup or an auto-value. The constructor still runs, so `Rate` is set. `NoBase` applies to the calls the base constructor makes too:

<!-- snippet: mocks-class-constructor-calls -->
<a id='snippet-mocks-class-constructor-calls'></a>
```cs
var report = Mock.Of<Report>(MockOptions.NoBase, "Sales");

Verify(report.Heading == "");
report.Received(1).Describe("Sales");
```
<sup><a href='/samples/MocksGuide/ClassMocks.cs#L87-L92' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-class-constructor-calls' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## What a class mock overrides

| Member | What the mock does |
|---|---|
| A public, internal or protected member that is abstract, virtual or a non-sealed override | Overrides it. A test cannot set up or check a protected member, because it cannot call one, so `Setup()` and `Calls()` leave it out. |
| A member that is not virtual, or a `sealed override` | Nothing. The class's code runs. |
| `ToString`, `Equals`, `GetHashCode` and the other members of `object` | Nothing. The class's code runs. |
| An internal virtual member of an assembly that grants the test project no `InternalsVisibleTo` | Nothing. The class's code runs. |
| A member with a `ref struct` or pointer parameter | Overrides it with a member that throws `NotSupportedException`, and reports warning [VGM0003](../diagnostics/VGM0003.md). |

[VGM0001](../diagnostics/VGM0001.md) reports a class that cannot be mocked: a sealed or static class, a record, a class with no constructor the test project can call, and a class with an abstract member internal to another assembly.

A member that returns a class returns the base member's value or `default`. Only an interface return type gets a [recursive mock](recursive-mocks.md).

## Next

- [Generated mocks](generated/mocks.md#a-class-mock) shows the class the generator writes for a class mock.
- [Choose a setup style](choose-a-setup-style.md) compares `Setup()` with the NSubstitute style.
