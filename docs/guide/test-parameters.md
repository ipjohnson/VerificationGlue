# Parameters and where they come from

At the end of this page you can write tests and test classes that take services, mocks, settings and built-in values as parameters, and read the message of a parameter that has no value.

## The order

The runner supplies each parameter of a test method, and each parameter of its class's constructor, from the first source in this list that has a value:

1. The value from the test's [data row](data-rows.md), for a method parameter that a `[Row]`, a `[RowSource]` member or an `ITestDataSource` gives a value.
2. A parameter-level provider: `[Mock]`, which creates `Mock.Of<T>()`, [`[Fake<TService>]`](control-time-in-a-test.md), which creates the parameter's class with its parameterless constructor, [`[RunParameter("name")]`](pass-values-to-a-run.md#take-a-value-as-a-parameter), which takes the value of `--test-parameter name=value` for a `string` parameter, or an attribute on the parameter that implements `ITestParameterProvider`. `[RunParameter]` passes the parameter to the next source when the run does not set the name.
3. Attributes that implement `ITestParameterProvider` on the method, then the class, then the assembly.
4. The test's [container](containers-and-scopes.md).
5. The built-in values: `CancellationToken`, `TestContext` and `ITestOutput`.
6. The [class under test](#the-class-under-test), which the runner constructs with the test's mocks.
7. The parameter's default value.

This test takes a value from each source:

<!-- snippet: tests-parameter-sources -->
<a id='snippet-tests-parameter-sources'></a>
```cs
[Container<ShopBootstrap>]
[Setting("eu")]
public partial class ParameterSourceTests
{
    [VerifyTest]
    public void Takes_a_value_from_each_source(
        string region,
        [Setting("eur")] string currency,
        [Mock] IClock clock,
        OrderService sut,
        TestContext context,
        int quantity = 3)
    {
        clock.Now.Returns(new DateTime(2026, 11, 17));

        var order = sut.Create(quantity, price: 4);

        Verify(region == "eu");
        Verify(currency == "eur");
        Verify(order.Created == clock.Now);
        Verify(order.Total == 12);
        Verify(context.Uid.StartsWith("TestsContainers.ParameterSourceTests.", StringComparison.Ordinal));
    }
}
```
<sup><a href='/samples/TestsContainers/ParameterTests.cs#L20-L45' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-parameter-sources' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `region` comes from `[Setting("eu")]` on the class.
- `currency` comes from `[Setting("eur")]` on the parameter, which comes before the class's provider.
- `clock` is a mock. The runner also registers it in the container, so `sut` receives it.
- `sut` comes from the container.
- `context` is a built-in value.
- `quantity` has no other source, so it gets its default value, 3.

## Write a provider

An attribute that implements `ITestParameterProvider` supplies parameters. It returns `false` for a parameter it does not supply, and the runner tries the next source:

<!-- snippet: tests-parameter-provider -->
<a id='snippet-tests-parameter-provider'></a>
```cs
/// <summary>Supplies the string parameters of the tests, or of the parameter, it is placed on.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Parameter)]
public sealed class SettingAttribute(string value) : Attribute, ITestParameterProvider
{
    public bool TryProvide(TestContext context, TestParameter parameter, out object? provided)
    {
        provided = parameter.Type == typeof(string) ? value : null;
        return provided is not null;
    }
}
```
<sup><a href='/samples/TestsContainers/ParameterTests.cs#L7-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-parameter-provider' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`TestParameter` gives the parameter's name, type, position, attributes and default value, and whether it is a `[Mock]` parameter or a constructor parameter.

## Constructor parameters

A test class can take parameters in its constructor. The runner uses the accessible constructor with the most parameters and supplies each one in the same order as test parameters:

<!-- snippet: tests-constructor-parameters -->
<a id='snippet-tests-constructor-parameters'></a>
```cs
[Container<ShopBootstrap>]
public sealed partial class CheckoutTests([Mock] IClock clock, OrderService sut)
{
    [VerifyTest]
    public void Constructor_and_method_share_one_mock([Mock] IClock sameClock)
    {
        sameClock.Now.Returns(new DateTime(2026, 11, 17));

        Verify(ReferenceEquals(clock, sameClock));
        Verify(sut.Create(quantity: 1, price: 1).Created == new DateTime(2026, 11, 17));
    }
}
```
<sup><a href='/samples/TestsContainers/ParameterTests.cs#L47-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-constructor-parameters' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[Mock]` parameters of the same type and key share one mock within a test, so the constructor, the method and the container all see the same instance.

When the container itself returns the test class, the runner uses that instance and leaves its disposal to the container.

## The class under test

A test can name the class under test as a parameter without registering it anywhere. When no other source supplies the parameter, the runner constructs the class with the test's mocks. The test needs no container:

<!-- snippet: tests-class-under-test -->
<a id='snippet-tests-class-under-test'></a>
```cs
public partial class OrderServiceTests
{
    [VerifyTest]
    public void Creates_an_order_with_the_mocks([Mock] IClock clock, [Mock] IOrderStore store, OrderService sut)
    {
        clock.Now.Returns(new DateTime(2026, 12, 1));

        var order = sut.Create(quantity: 2, price: 5);

        Verify(order.Created == new DateTime(2026, 12, 1));
        store.Received().Save(order);
    }
}
```
<sup><a href='/samples/TestsContainers/ParameterTests.cs#L62-L76' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-class-under-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The generator writes the constructor call into the test's registration, so it runs under Native AOT. It calls the accessible constructor with the most parameters. Each constructor parameter comes from the first source that has a value:

1. The test's `[Mock]` parameters and other overrides of the same type and key.
2. The test's container.
3. The built-in values.
4. The constructor parameter's default value.

The runner constructs a class only when the test's container does not return it. A parameter of a class that the container returns gets the container's instance.

The runner constructs a parameter that is a concrete class outside the `System` and `Microsoft` namespaces, with an accessible constructor. It does not construct a parameter that has a default value or `[FromKeyedServices]`, or a class with a `required` member that the constructor does not set. Parameters of the same class in one test share one instance, so the constructor and the method see the same object. The runner disposes the instance after the test.

When a constructor parameter has no value, the test fails. The message names the test parameter and the constructor parameter:

```text
Test parameter 'sut' of type Shop.OrderService has no value. The runner constructs Shop.OrderService, and its constructor parameter 'clock' of type Shop.IClock has no value. The providers tried were: the test's [Mock] parameters and overrides, the container (none, because no [Container<T>] applies), built-in values (CancellationToken, TestContext, ITestOutput). It has no default value. Add a [Mock] parameter of type Shop.IClock to the test, or register Shop.IClock in the test's container.
```

When the constructor throws, the test fails, and the exception is the `InnerException`. `TestParameter.CanConstruct` is true for a parameter the runner can construct. `test/VerificationGlue.Tests.Generator.Specs/ConstructedParameterSpecs.cs` checks each case.

## A type that another generator writes

A method or constructor parameter can name a type that another source generator writes, such as a configuration interface. The name can stand alone or be a type argument, as in `IOptions<IOrdersOptions>`. Write it as you would anywhere else in the file. You do not need a `global::` name.

The generator cannot see the other generator's type, so it writes the name as the test does. It copies the using directives and namespace declarations of the test's file into the registration, so the name finds the same type there. For a partial class, it combines the using directives of each file that declares such a parameter. A name that two of those namespaces both declare is then ambiguous, and the build fails with CS0104. Write that one type from `global::`.

The test ID names the type fully qualified, as it does for any other type, such as `Shop.Tests.OrderTests.Direct(Shop.Configuration.IOrdersOptions)`. Renaming a using alias does not change it, so `--filter-uid` and retries keep finding the test.

`test/VerificationGlue.Tests.Generator.Specs/GeneratedTypeParameterSpecs.cs` runs a second generator beside VerificationGlue's and checks each case.

## Built-in values

- `CancellationToken` is cancelled when the run is cancelled.
- `TestContext` holds the test ID, its attributes, its scope, its container and the run's `RunParameters`.
- `ITestOutput` writes lines to the test's result. TRX reports show them as standard output.

## When no source has a value

The test fails, and the message names the parameter and every source the runner tried. A test without a container that takes an `IClock` fails with:

```text
Test parameter 'clock' of type Shop.IClock has no value. The providers tried were: the container (none, because no [Container<T>] applies), built-in values (CancellationToken, TestContext, ITestOutput). It has no default value.
```

`test/VerificationGlue.Tests.Specs/ContainerSpecs.cs` checks this message and the order above.

## When a source throws

When a provider or the container throws while it supplies a parameter, the test fails. The message names the parameter and the source that threw, and the exception it threw is the `InnerException`:

```text
Test parameter 'sut' of type Shop.OrderService has no value, because the container (ServiceProviderContainer) threw InvalidOperationException: The container failed to create OrderService.
```

The test body does not run. Cleanup still runs: the middleware leaves, the scope listeners are told, and the container is disposed. `test/VerificationGlue.Tests.Specs/ResolutionSpecs.cs` checks this.

## Next

- [Pass values to a run with --test-parameter](pass-values-to-a-run.md)
- [Containers and scopes](containers-and-scopes.md)
- [Extending VerificationGlue.Tests](extending.md)
