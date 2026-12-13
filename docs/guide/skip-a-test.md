# Skip a test

At the end of this page you can skip a test from its body or with an attribute, run a test only when a condition holds, share the reason a test skips as a condition type, and know what each kind of condition costs.

A skipped test is reported as skipped with its reason, in the console and in the TRX file. It is still listed by `--list-tests`, and `--filter`, `--vg-filter` and `--filter-uid` still select it. Do not skip a test with an early `return`, because a test that returns is reported as passed.

The code on this page is in `samples/TestsSkipping`, which `dotnet test` runs with the solution.

## Skip from the test body

`Skip.When(condition, reason)`, `Skip.Unless(condition, reason)` and `Skip.Test(reason)` stop the test where they are called:

<!-- snippet: skip-in-a-body -->
<a id='snippet-skip-in-a-body'></a>
```cs
[VerifyTest]
public void Reads_the_sandbox_catalog()
{
    var url = Environment.GetEnvironmentVariable("CATALOG_SANDBOX_URL");
    Skip.Unless(url is not null, "Set CATALOG_SANDBOX_URL to run the catalog tests.");
    url.Length.Should().BeGreaterThan(0);
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L9-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-in-a-body' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Skip.When<T>()` and `Skip.Unless<T>()` ask a condition type instead of a `bool`. `T` implements `ISkipCondition` and has a parameterless constructor. `Skip.WhenAsync<T>()` and `Skip.UnlessAsync<T>()` take an `IAsyncSkipCondition`. Without a reason, `Skip.When<T>()` shows the condition's `Description`:

<!-- snippet: skip-when-of-a-condition-in-a-body -->
<a id='snippet-skip-when-of-a-condition-in-a-body'></a>
```cs
[VerifyTest]
public void Writes_a_unix_path()
{
    Skip.When<OnWindows>("Windows paths use backslashes.");
    Path.Combine("a", "b").Should().Be("a/b");
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L19-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-of-a-condition-in-a-body' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

These forms read `TestContext.Current`. Outside a test they throw an `InvalidOperationException`. [Test lifecycle](test-lifecycle.md#skip-a-test) gives the rules for a skip from the body, including why a failure beats a skip.

## Skip with an attribute

`[Skip(reason)]` always skips. The runner creates nothing for the test:

<!-- snippet: skip-attribute -->
<a id='snippet-skip-attribute'></a>
```cs
[VerifyTest]
[Skip("Gift cards are not supported yet.")]
public void Pays_with_a_gift_card()
{
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L31-L37' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-attribute' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[SkipWhen<T>]` skips when the condition type `T` answers true. `T` has a member named `Skip` that returns `bool`, or `SkipAsync` that returns `Task<bool>` or `ValueTask<bool>`. It needs no interface and no base class. The generator finds the member at build time and calls it without reflection:

<!-- snippet: skip-when-static-members -->
<a id='snippet-skip-when-static-members'></a>
```cs
public sealed class SlowDisk
{
    public static bool Skip => Environment.GetEnvironmentVariable("SLOW_DISK") == "1";
}

[SkipWhen<SlowDisk>]
public partial class ImportTests
{
    [VerifyTest]
    public void Imports_a_large_file() => new string('x', 1000).Length.Should().Be(1000);

    [VerifyTest]
    public void Imports_many_small_files() => Enumerable.Range(0, 100).Count().Should().Be(100);
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L52-L67' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-static-members' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An attribute on the class applies to every test of the class, and an attribute on the method applies to every row of the method. C# does not accept a `static class` as a type argument, so a condition whose members are all static is a class without the `static` keyword.

## The shape of a condition type

The generator collects the members of `T` and its base classes named `Skip`, `SkipAsync`, `Description` and `DescriptionAsync`:

- `T` has exactly one `Skip` or `SkipAsync`. Two of them, such as two overloads or both names, are an error.
- `Description` returns `string`, and `DescriptionAsync` returns `Task<string>` or `ValueTask<string>`. They are optional, and `T` has at most one of them.
- Each is a method or a property, static or instance. A method can take `TestContext`, `CancellationToken` and `ITestOutput`, the built-in values a test can take. Any other parameter is a service from the test's container.
- For an instance member, the generated code creates `T` with the accessible constructor that has the most parameters, as it does for a test class. Its parameters are built-in values and services too. A `[Mock]` parameter is not supported.

A type that does not fit is build error [VGT0013](../diagnostics/VGT0013.md), reported at the attribute with the reason.

A type that implements `ISkipCondition` or `IAsyncSkipCondition` fits through the interface when it has no `Skip` or `SkipAsync` of its own. Its `Description` may be the interface's default, which names the test. The same type works in the attribute and in a body:

<!-- snippet: skip-when-interface -->
<a id='snippet-skip-when-interface'></a>
```cs
public sealed class SandboxOffline : ISkipCondition
{
    public bool Skip(TestContext context) => Environment.GetEnvironmentVariable("SANDBOX_OFFLINE") == "1";

    public string Description(TestContext context) => $"{context.DisplayName} needs the payment sandbox, which is offline.";
}

public partial class SandboxTests
{
    [VerifyTest]
    [SkipWhen<SandboxOffline>]
    public void Charges_a_card()
    {
    }

    [VerifyTest]
    public void Refunds_a_card()
    {
        Skip.When<SandboxOffline>();
    }
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L69-L91' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-interface' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## The reason

The result shows the attribute's reason when it has one. Without one, it shows the condition's `Description`, and without a `Description` it shows a sentence that names the condition, such as `Skipped because SlowDisk is true.`

An attribute derived from `SkipWhenAttribute<T>` works too, and can set the reason in its constructor:

<!-- snippet: skip-when-derived-attribute -->
<a id='snippet-skip-when-derived-attribute'></a>
```cs
public sealed class NotOnWindowsAttribute() : SkipWhenAttribute<OnWindows>("The test needs a POSIX file system.");

public partial class FileTests
{
    [VerifyTest]
    [NotOnWindows]
    public void Sets_the_executable_bit()
    {
    }
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L153-L164' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-derived-attribute' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Run only when a condition is true

`[RunWhen<T>]` runs the test only when `T` answers true, and skips it otherwise. It works for every `T` that `[SkipWhen<T>]` accepts. `T`'s `Description` says when `T` skips, so `[RunWhen<T>]` does not show it. It shows the attribute's reason, or a sentence such as `Runs only when HasDockerHost is true.`

`[RunWhen<T>]` is the short form of `[SkipWhen<Not<T>>]`, which skips when `T` answers false. `Not<T>` has no members. The generator asks `T` and negates its answer. Without a reason, `[SkipWhen<Not<T>>]` shows a sentence such as `Skipped because HasDockerHost is false.` `Not<Not<T>>` and `[RunWhen<Not<T>>]` are VGT0013, because each is `[SkipWhen<T>]`.

`EnvironmentVariableCondition` turns an environment variable into a condition in one line. It answers true when the variable is set and not empty:

<!-- snippet: skip-when-not -->
<a id='snippet-skip-when-not'></a>
```cs
public sealed class HasDockerHost() : EnvironmentVariableCondition("DOCKER_HOST");

public partial class ContainerTests
{
    [VerifyTest]
    [RunWhen<HasDockerHost>]
    public void Pulls_an_image()
    {
    }
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L93-L104' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-not' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test with several `[RunWhen<T>]` and `[SkipWhen<T>]` attributes, on the test or its class, runs only when each `[RunWhen<T>]` holds and no `[SkipWhen<T>]` does.

In a test body, `Skip.Unless<T>()` is the negated form, because `Not<T>` implements no interface.

`EnvironmentVariableCondition(variable, value)` answers true when the variable equals `value`. CI systems do not agree on one variable, so the package ships no CI condition. Write the one your CI sets:

<!-- snippet: skip-when-ci -->
<a id='snippet-skip-when-ci'></a>
```cs
public sealed class OnCi() : EnvironmentVariableCondition("CI", "true");

public partial class LocalTests
{
    [VerifyTest]
    [SkipWhen<OnCi>("CI has no display.")]
    public void Opens_the_report_in_a_browser()
    {
    }
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L106-L117' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-ci' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Share a condition

A condition type is an ordinary class, so another project can declare it, and many test projects can share it. A condition with static members needs no reference to `VerificationGlue.Tests`. `samples/TestsSkippingConditions` declares this one:

<!-- snippet: skip-shared-condition -->
<a id='snippet-skip-shared-condition'></a>
```cs
/// <summary>True in the nightly build, which sets <c>NIGHTLY</c> to 1.</summary>
public sealed class Nightly
{
    public static bool Skip => Environment.GetEnvironmentVariable("NIGHTLY") == "1";

    public static string Description => "Skipped in the nightly build.";
}
```
<sup><a href='/samples/TestsSkippingConditions/Nightly.cs#L3-L11' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-shared-condition' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test project that references it uses it as any other condition:

<!-- snippet: skip-when-shared -->
<a id='snippet-skip-when-shared'></a>
```cs
public partial class ReportTests
{
    [VerifyTest]
    [SkipWhen<Nightly>]
    public void Renders_the_summary()
    {
    }

    [VerifyTest]
    [RunWhen<Nightly>("The full report runs only in the nightly build.")]
    public void Renders_every_page()
    {
    }
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L119-L134' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-shared' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## The shipped conditions

`VerificationGlue.Tests` ships these conditions. Each has static members that take nothing, and each implements `ISkipCondition`, so it works in an attribute and in a body:

| Condition | True when |
|---|---|
| `OnWindows` | the test runs on Windows |
| `OnLinux` | the test runs on Linux |
| `OnMacOS` | the test runs on macOS |
| `NativeAot` | the test runs in a Native AOT binary, where `RuntimeFeature.IsDynamicCodeSupported` is false |
| `EnvironmentVariableCondition` | the variable is set, or equals the given value. It is abstract, so derive a condition from it |
| `RunParameterCondition` | the run parameter from `--test-parameter` is set, or equals the given value. It is abstract, so derive a condition from it. [Pass values to a run](pass-values-to-a-run.md#skip-a-test-on-a-run-parameter) shows it |

<!-- snippet: skip-when-shipped -->
<a id='snippet-skip-when-shipped'></a>
```cs
[VerifyTest]
[SkipWhen<OnWindows>("The fixture cancels the run with SIGINT.")]
public void Cancels_the_run()
{
}

[VerifyTest]
[SkipWhen<NativeAot>]
public void Compiles_an_expression() => System.Linq.Expressions.Expression.Lambda<Func<int>>(System.Linq.Expressions.Expression.Constant(1)).Compile()().Should().Be(1);
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L39-L49' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-shipped' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## What a condition costs

The generator knows from the shape what a condition takes, so the runner asks it at the earliest point it can:

- A condition that takes nothing is asked before the runner creates any scope. That includes `[Skip]`, a static member without parameters, and an instance member of a type with a parameterless constructor. When every selected test of a class skips this way, the runner creates no class scope and builds no class or assembly container.
- A condition that takes `TestContext`, `CancellationToken` or `ITestOutput`, through `Skip`, `Description` or the constructor, is asked once the test's scope exists. The runner has not yet built the test's container or created the test class:

<!-- snippet: skip-when-takes-the-context -->
<a id='snippet-skip-when-takes-the-context'></a>
```cs
public sealed class MarkedSlow
{
    public static bool Skip(TestContext context) =>
        Environment.GetEnvironmentVariable("SKIP_SLOW") == "1" && context.DisplayName.EndsWith("_slowly", StringComparison.Ordinal);
}

public partial class ExportTests
{
    [VerifyTest]
    [SkipWhen<MarkedSlow>]
    public void Exports_every_order_slowly()
    {
    }
}
```
<sup><a href='/samples/TestsSkipping/SkipTests.cs#L136-L151' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-takes-the-context' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A condition through `ISkipCondition` takes `TestContext`, so the runner asks it in the test's scope. The shipped conditions take nothing, because their static members answer for the attribute.

- A condition that takes a service, through `Skip`, `SkipAsync`, `Description` or the constructor, is asked once the test's container is built. The runner has not yet created the test class or run middleware. The service comes from the test's container as a test class constructor's parameter does:

<!-- snippet: skip-when-takes-a-service -->
<a id='snippet-skip-when-takes-a-service'></a>
```cs
public sealed class NoDockerDaemon(IDockerClient docker)
{
    public async ValueTask<bool> SkipAsync(TestContext context) => !await docker.PingAsync(context.CancellationToken);

    public static string Description => "The Docker daemon does not answer.";
}

public sealed class DockerServices
{
    public static void Configure(IServiceCollection services)
    {
        services.AddSingleton<IDockerClient, DockerHostClient>();
        services.AddTransient<ImageStore>();
    }
}

[ServiceCollection<DockerServices>]
public partial class ImageTests
{
    [VerifyTest]
    [SkipWhen<NoDockerDaemon>]
    public async Task Pulls_an_image(ImageStore store, CancellationToken cancellationToken) =>
        (await store.PullAsync("alpine", cancellationToken)).Should().Be("alpine");
}
```
<sup><a href='/samples/TestsSkipping/ServiceConditionTests.cs#L25-L50' title='Snippet source file'>snippet source</a> | <a href='#snippet-skip-when-takes-a-service' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A test whose only use of the container is such a condition still gets its container. When the test has no container, the condition is [VGT0013](../diagnostics/VGT0013.md). Under a shared container with `Scope = Class` or `Scope = Assembly`, the condition resolves from the test's child container. When the container resolves the condition type itself, the runner uses that instance. Otherwise it creates one.

| The condition takes | The runner asks it | What the runner has created when it asks |
|---|---|---|
| nothing | before any scope | nothing |
| `TestContext`, `CancellationToken` or `ITestOutput` | in the test's scope | the class and test scopes |
| a service | after the test's container is built | the scopes and the test's container |

When a condition skips the test, the runner disposes what it created, as for any test. A failure there fails the test. The runner disposes a condition instance it created when the instance implements `IDisposable` or `IAsyncDisposable`, after it has asked it, and a failure there fails the test too. An instance the container created belongs to the container.

A condition that answers synchronously and needs no disposal costs no async state machine in the generated code. The generator writes one invoker for each condition type, which every test that names the type shares.

## The order of several conditions

A test can have several skip attributes. The runner asks them in this order and stops at the first that skips:

1. Each `[Skip]`.
2. The conditions that take nothing.
3. The conditions that take built-in values.
4. The conditions that take a service.

Within each step, the class's attributes come before the method's, in source order. The result shows the reason of the first condition that skips. A condition that throws fails the test with its exception, and the test is not skipped.

## Next

- [Test lifecycle](test-lifecycle.md)
- [Pass values to a run with --test-parameter](pass-values-to-a-run.md)
- [Migrate from xunit](migrate-from-xunit.md#skipped-tests)
- [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md#skipped-tests)
