# Extending VerificationGlue.Tests

At the end of this page you can write a test attribute, a container bootstrap, a parameter provider, middleware, a scope listener, a data source, a name formatter and a scheduler for `VerificationGlue.Tests`.

Every extension point is a public interface in the `VerificationGlue.Tests` namespace. The runner finds them through the test's attributes, which the generator creates without reflection, so extensions work under Native AOT. A breaking change to any of these interfaces needs a major version.

## Test attributes

An attribute marks a test, as `[VerifyTest]` does, when its class implements `ITestAttribute` and both its class name and the name written for it end in `Test` or `TestAttribute`. A method with only that attribute is a test. This attribute marks smoke tests and puts them in their own schedule group:

<!-- snippet: tests-custom-test-attribute -->
<a id='snippet-tests-custom-test-attribute'></a>
```cs
/// <summary>Marks a smoke test. A method with only <c>[SmokeTest]</c> is a test, and its tests run in the group <c>smoke</c>.</summary>
[ScheduleGroup("smoke", MaxParallel = 1)]
[AttributeUsage(AttributeTargets.Method)]
public sealed class SmokeTestAttribute : Attribute, ITestAttribute;

public partial class StartupTests
{
    [SmokeTest]
    public void Has_a_processor_to_run_on() => Environment.ProcessorCount.Should().BeGreaterThan(0);
}
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L161-L172' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-custom-test-attribute' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`ITestAttribute` has no members. The class can also implement `ITestMiddleware` or `ITestParameterProvider`, and the runner calls it for each of its tests as for any attribute of the test. A `[ScheduleGroup]` on the class gives its tests that group, as [Declare a group on an attribute class](scheduling-groups-and-resources.md#declare-a-group-on-an-attribute-class) shows. `[BenchmarkTest<T>]` of VerificationGlue.Tests.Benchmarks is written this way.

The generator reads the syntax of each method first. It keeps a method when one of its attributes is written with a name whose last part ends in `Test` or `TestAttribute`, such as `[SmokeTest]`, `[SmokeTestAttribute]`, `[Shop.SmokeTest]` or `[TypedTest<int>]`. Then it keeps the method when that attribute's class implements `ITestAttribute` and the class name ends in `Test` or `TestAttribute`. So an attribute named `[Smoke]` does not mark a test, even when its class implements the interface, and the build warns with [VGT0024](../diagnostics/VGT0024.md). A using alias that drops the suffix, such as `using Quick = Shop.SmokeTestAttribute;` written as `[Quick]`, is not discovered either, and gets VGT0024 too. An attribute named `Test` that does not implement the interface, such as NUnit's `[Test]`, does not mark a test either, and [VGT0023](../diagnostics/VGT0023.md) reports it.

A method with two test attributes, such as `[VerifyTest]` and `[SmokeTest]`, registers once. The analyzers check it as they check a `[VerifyTest]` method.

## Containers

A container supplies test parameters and the services they need. It has two parts:

- `ITestContainerBootstrap` has one static method, `BuildAsync`, which builds a container from a `TestContainerContext`. `[Container<T>]` names the bootstrap, and the generated registration calls `T.BuildAsync`.
- `ITestContainer` exposes `Services`, supplies a parameter in `TryResolve`, creates a child for one test in `CreateChildAsync`, and is disposed with `DisposeAsync`.

`TestContainerContext` holds the scope that will own the container, the scope's attributes, the test, the test's constructor and method parameters, the overrides, the parent container, the test's output and a cancellation token. `Test` is the test's `TestContext` for a test container and for a child, and null for a class or assembly container.

A service the container creates can read the running test from `TestContext.Current`. It is set from the start of the test until the test ends, and it flows across `await`. It is null in a class or assembly container's `BuildAsync`, and null once `TestContext.IsRunning` is false, even on a task the test started. `test/VerificationGlue.Tests.Generator.Specs/ContainerBindingSpecs.cs` runs each of these cases.

This container wraps a `Microsoft.Extensions.DependencyInjection` service provider:

<!-- snippet: tests-service-provider-container -->
<a id='snippet-tests-service-provider-container'></a>
```cs
/// <summary>An <see cref="ITestContainer"/> over a service provider. A child is a scope, so it adds no registrations.</summary>
public sealed class ServiceProviderContainer(IServiceProvider services, IAsyncDisposable? owner = null) : ITestContainer
{
    public IServiceProvider Services => services;

    /// <summary>
    /// Registers each override as an instance, so the container returns it and does not dispose it.
    /// A keyed override is registered under its key.
    /// </summary>
    public static void AddOverrides(IServiceCollection collection, IReadOnlyList<TestOverride> overrides)
    {
        foreach (var entry in overrides)
        {
            if (entry.Key is null)
            {
                collection.AddSingleton(entry.ServiceType, entry.Instance);
            }
            else
            {
                collection.AddKeyedSingleton(entry.ServiceType, entry.Key, entry.Instance);
            }
        }
    }

    public bool TryResolve(TestParameter parameter, out object? value)
    {
        value = parameter.ServiceKey is null
            ? services.GetService(parameter.Type)
            : (services as IKeyedServiceProvider)?.GetKeyedService(parameter.Type, parameter.ServiceKey);
        return value is not null;
    }

    public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context)
    {
        var scope = services.CreateAsyncScope();
        return new(new ServiceProviderContainer(scope.ServiceProvider, scope));
    }

    public ValueTask DisposeAsync() => (owner ?? services as IAsyncDisposable)?.DisposeAsync() ?? default;
}
```
<sup><a href='/samples/TestsContainers/Bootstraps.cs#L22-L63' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-service-provider-container' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Follow these rules in a container:

- Return each override's instance for its `ServiceType` and `Key`. An override with a key goes in as a keyed service.
- Do not dispose an override. The test that added it owns it.
- Dispose every instance the container creates.

### Children of a shared container

Under `Scope = ContainerScope.Class` or `Scope = ContainerScope.Assembly`, the runner calls `CreateChildAsync` on the shared container for each test. When the child must return the test's overrides, the bootstrap implements `ISupportsChildOverrides`, and the child applies `context.Overrides` itself. [Containers and scopes](containers-and-scopes.md#overrides-under-a-shared-container) shows `SharedStoreBootstrap`, which does this with `Microsoft.Extensions.DependencyInjection`.

A bootstrap without `ISupportsChildOverrides` never receives overrides in `CreateChildAsync`. A test that would need them fails with [VGT0008](../diagnostics/VGT0008.md).

## Parameter providers

An attribute that implements `ITestParameterProvider` supplies parameters. On a parameter it supplies that parameter. On a method, class or assembly it is asked for every parameter of those tests, narrowest first. [Parameters and where they come from](test-parameters.md) gives the full order.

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

## Middleware

`ITestMiddleware` runs around each test, after the container is built. Its `next` creates the test class, resolves the parameters, runs the test and disposes an instance the runner created. `[Use<T>]` adds it, and a new instance runs for each test:

<!-- snippet: tests-middleware -->
<a id='snippet-tests-middleware'></a>
```cs
public sealed class LogMiddleware : ITestMiddleware
{
    public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        Steps.Write("middleware entered");
        try
        {
            await next();
        }
        finally
        {
            Steps.Write("middleware left");
        }
    }
}
```
<sup><a href='/samples/TestsLifecycle/LifecycleTests.cs#L55-L71' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-middleware' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[Use<T>]` can go on the assembly, a class or a method, more than once. Middleware from the assembly runs outside middleware from the class, which runs outside middleware from the method.

An attribute that implements `ITestMiddleware` runs around each test it applies to, in the same order as `[Use<T>]`. The runner creates the attributes for each test, so the attribute's fields hold the state of one test. An attribute that is also a parameter provider and a scope listener can open something in `InvokeAsync`, supply it as a parameter and close it in `OnDisposingAsync` of the test scope. `[Browser]` in [Test an app in a browser](test-an-app-in-a-browser.md) does this with a Playwright page. `test/VerificationGlue.Tests.Fixture/Support.cs` has `MiddlewareAndListenerAttribute`, which `ContainerSpecs` runs. An exception that `next` throws reaches the middleware, and the runner reports it whether or not the middleware catches it. An exception the middleware throws on leaving is reported after it.

A test that calls `Skip` throws `SkipException`, and the exception passes through middleware as any other exception does. A middleware that catches exceptions should let `SkipException` through. When it throws another exception in its place, such as one that wraps it, the test is reported as failed and not as skipped. A middleware can also call `Skip` before it calls `next`, to skip the test. [Skip a test](test-lifecycle.md#skip-a-test) gives the rules.

For a test with `[OwnProcess]`, `ITestMiddleware` runs inside the child process. An attribute that implements `IOwnProcessMiddleware` runs in the runner's process around the child instead, as [Run code in the runner around each child](run-a-test-in-its-own-process.md#run-code-in-the-runner-around-each-child) shows.

## Scope listeners

An attribute that implements `ITestScopeListener` is told when each scope it applies to is created and before it is disposed. An assembly attribute hears about the assembly scope, each class scope and each test scope. A class attribute hears about its class scope and its test scopes.

<!-- snippet: tests-scope-listener -->
<a id='snippet-tests-scope-listener'></a>
```cs
/// <summary>Writes a step when each assembly, class and test scope is created and before it is disposed.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class LogScopesAttribute : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope)
    {
        Steps.Write($"{Name(scope)} created");
        return default;
    }

    public ValueTask OnDisposingAsync(TestScope scope)
    {
        Steps.Write($"{Name(scope)} disposing");
        return default;
    }

    private static string Name(TestScope scope) => scope.Kind switch
    {
        TestScopeKind.Assembly => "assembly scope",
        TestScopeKind.Class => "class scope " + scope.Uid.Split('.')[^1],
        _ => "test scope " + scope.Uid[..scope.Uid.IndexOf('(')].Split('.')[^1],
    };
}
```
<sup><a href='/samples/TestsLifecycle/LifecycleTests.cs#L29-L53' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-scope-listener' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`OnCreatedAsync` for a test scope runs before the runner creates mocks and builds the container. A listener can add an override there with `TestScope.AddOverride`, or a configuration setting with `TestScope.AddSetting`. On a class or assembly scope, an override or a setting reaches each container under that scope. After `OnCreatedAsync` of the scope's listeners, `AddOverride` and `AddSetting` throw. A listener also holds a value for the narrower scopes with `TestScope.SetValue`, and reads one with `TestScope.GetValue`. [Share a fixture across tests](share-a-fixture-across-tests.md) shows `[Fixture<T>]`, which starts a value once for a scope.

`OnDisposingAsync` runs before the scope's containers are disposed. It runs for each listener whose `OnCreatedAsync` returned, in reverse order, even when the test failed. For a test scope, `TestContext.Current.Failed` says whether the test failed: its setup, its body, a fluent check or a check at its end. A skipped test has not failed. The test is still running, so a listener can keep a file for a failed test with `TestContext.AddFile`. The values that the scope started with `GetOrStartAsync`, such as fixtures, are disposed after the containers.

## Data sources

An attribute that implements `ITestDataSource` gives the rows of the test methods it is placed on. The runner calls `GetRowsAsync` at discovery, in every process that runs tests, and each `TestRow` it returns is its own test. `TestDataContext` passes the method's `Uid`, `TestClass`, `MethodName` and `Parameters`, and a `CancellationToken` that is cancelled when the session is cancelled.

This source gives one row per stored customer. Each row's `Key` is the customer's name:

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

The `Values` of a `TestRow` go to the method's first parameters, in order. The other parameters resolve as usual. The runner checks each value against its parameter type at discovery, because the attribute's values are not known at compile time. A `TestRow` can also set the row's `DisplayName`, `Skip` and `Traits`, as [the Data rows guide](data-rows.md#a-rows-own-name-skip-reason-and-traits) shows.

A row's test ID must select the same data in a fresh process, such as a retry. Give each row a `Key` that no other row of the test has, and that stays the same when the source adds, removes or reorders rows. A row whose values are all primitives, strings or enums can leave `Key` unset, and takes its ID from its values. When the source gives the same rows in the same order in every process, it can declare that instead by returning `true` from `DeterministicReplay`. Its unkeyed rows then take their IDs from their positions. [Data rows](data-rows.md#test-ids-of-runtime-rows) gives the full rules.

When `GetRowsAsync` throws, gives no rows, gives two rows the same key, or gives a row that fits none of these rules, the test method fails discovery with the reason and runs no row. [Data rows](data-rows.md#a-source-that-fails) lists the cases.

A method can have several data source attributes and `[RowSource]` members. Their rows are read in that order: the `[RowSource]` members first, then the attributes.

## Name formatters

An `ITestNameFormatter` writes the display name that a test explorer and the TRX report show. It has one static method, `Format`, which takes a `TestNameContext`:

- `TypeName` and `MethodName` name the test method.
- `MethodTypeArguments` holds the type arguments of a [generic test method](data-rows.md#generic-tests), such as `Int32`. It is empty for a method that is not generic.
- `Parameters` holds the method's parameters.
- `Arguments` holds the row values, which go to the first parameters in order. It is empty for a test without [data rows](data-rows.md).
- `ConstructorParameters` holds the parameters of the constructor that the runner calls. `ClassArguments` holds the values of the [class row](data-rows.md#rows-on-a-test-class), which go to the first constructor parameters, and `ClassDisplayName` holds the class row's `DisplayName`. `ClassArguments` is empty for a class without class rows. `DefaultNameFormatter.FormatClassRow` writes the class row as the default name does, in square brackets.

This formatter writes the row values without the parameter names. `DefaultNameFormatter.FormatValue` writes each value as the default name does:

<!-- snippet: tests-name-formatter -->
<a id='snippet-tests-name-formatter'></a>
```cs
/// <summary>Writes the method name and the row values, without the parameter names.</summary>
public sealed class ValuesOnlyNameFormatter : ITestNameFormatter
{
    public static string Format(in TestNameContext context) =>
        context.Arguments.Count == 0
            ? context.MethodName
            : context.MethodName + " " + string.Join(" / ", context.Arguments.Select(DefaultNameFormatter.FormatValue));
}
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L140-L149' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-name-formatter' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[NameFormatter<T>]` names the formatter. It can go on the assembly, a class or a method, and the narrowest one applies:

<!-- snippet: tests-name-formatter-usage -->
<a id='snippet-tests-name-formatter-usage'></a>
```cs
[NameFormatter<ValuesOnlyNameFormatter>]
public partial class ShippingTests
{
    [VerifyTest]
    [Row(1, "standard")]
    [Row(5, "express")]
    public void Ships(int days, string speed)
    {
        days.Should().BeGreaterThan(0);
        speed.Length.Should().BeGreaterThan(0);
    }
}
```
<sup><a href='/samples/TestsDataRows/PricingTests.cs#L151-L164' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-name-formatter-usage' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The two rows show as `Ships 1 / "standard"` and `Ships 5 / "express"`. Without the attribute, `DefaultNameFormatter` writes `Ships(days: 1, speed: "standard")`.

The generator calls `Format` directly, so a formatter works under Native AOT. The runner calls it when it first needs the name. When `Format` throws, the test gets the default name. The display name does not change the test ID, so a new formatter keeps every filter and retry working.

## Schedulers

A scheduler decides when each selected test runs. `DefaultTestScheduler` runs the rules in [Scheduling groups and resources](scheduling-groups-and-resources.md). To replace it, implement `ITestScheduler` and name the type on the assembly. The type needs a public parameterless constructor:

<!-- snippet: tests-scheduler-attribute -->
<a id='snippet-tests-scheduler-attribute'></a>
```cs
[assembly: Scheduler<TestsScheduling.ShardScheduler>]
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L8-L10' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-scheduler-attribute' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The runner calls `RunAsync` once per run with these arguments:

- `tests` is every selected test, ordered by UID. Each `ScheduledTest` has its `Uid`, `DisplayName`, `TestClass`, `Group`, the group's `MaxParallel`, `Exclusive` and `RunAfter`, and its `Resources`. `MaxParallel` is at least 1, and every test of a group has the same `MaxParallel`, `Exclusive` and `RunAfter`. A scheduler that honours `Exclusive` runs the group after every group that is not exclusive, with no test of another group beside it.
- `run` runs one test through its scopes and reports its result. Call it at most once for each test. A failed test does not make it throw, but a second call for the same test throws `InvalidOperationException`.
- `cancellationToken` is cancelled when the run is cancelled. Start no more tests after that.

Return after every call to `run` has finished, because the runner disposes the class and assembly scopes when `RunAsync` returns. A test the scheduler never runs is reported as skipped. When `RunAsync` throws, each test it did not run fails with its message.

With `--vg-max-parallel <n>`, each group's `MaxParallel` is at most `n`, and a call to `run` waits while `n` tests run. So the cap holds for a custom scheduler too.

This scheduler splits the tests between machines. It picks its share, and passes it to `DefaultTestScheduler`, so groups, resources and `[RunAfter]` still apply within the share:

<!-- snippet: tests-shard-scheduler -->
<a id='snippet-tests-shard-scheduler'></a>
```cs
/// <summary>
/// Runs every n-th test when <c>VG_SHARD</c> is set to "index/count", such as "0/2" on one machine and
/// "1/2" on another, and leaves the rest to the default scheduler's rules.
/// </summary>
public sealed class ShardScheduler : ITestScheduler
{
    private readonly DefaultTestScheduler _default = new();

    public ValueTask RunAsync(IReadOnlyList<ScheduledTest> tests, Func<ScheduledTest, ValueTask> run, CancellationToken cancellationToken)
    {
        if (Environment.GetEnvironmentVariable("VG_SHARD")?.Split('/') is not [var index, var count])
        {
            return _default.RunAsync(tests, run, cancellationToken);
        }

        var shard = tests.Where((test, position) => position % int.Parse(count) == int.Parse(index)).ToArray();
        return _default.RunAsync(shard, run, cancellationToken);
    }
}
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L174-L194' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-shard-scheduler' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Tests are ordered by UID, so every machine computes the same split. `test/VerificationGlue.Tests.Specs/SchedulerSpecs.cs` runs the sample with `VG_SHARD` set to `0/2` and `1/2`, and checks that each test runs on exactly one of them.

The split by position moves tests between shards when a test is added, and it can put two tests that share a `[Resource]` key on different machines. For CI, use `--partition` instead, as [Split the tests across jobs](ci-setup-with-trx-and-retries.md#split-the-tests-across-jobs) shows.

## Next

- [Containers and scopes](containers-and-scopes.md)
- [Data rows](data-rows.md)
- [Test lifecycle](test-lifecycle.md)
- [Scheduling groups and resources](scheduling-groups-and-resources.md)
