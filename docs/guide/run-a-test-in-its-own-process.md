# Run a test in its own process

At the end of this page you can run a test that changes process state, such as an environment variable or a static field, in a process of its own, start that process with the environment variables the test needs, run setup and teardown around it in the runner's process, and know what that costs.

`[OwnProcess]` runs a test in a child process of the test executable. Every other test stays in the runner's process. The test's result, output and failure message appear under the same test, as for any other test.

The code on this page is in `samples/TestsOwnProcess`, which `dotnet test` runs with the solution.

## Run one test in its own process

Put `[OwnProcess]` on the test method:

<!-- snippet: own-process-on-a-method -->
<a id='snippet-own-process-on-a-method'></a>
```cs
[ScheduleGroup("region")]
public partial class RegionSettingTests
{
    [VerifyTest]
    [OwnProcess]
    [EnvVar("SHOP_REGION", "eu-west")]
    public void Reads_the_region_from_the_environment() =>
        RegionReader.Region.Should().Be("eu-west");
}
```
<sup><a href='/samples/TestsOwnProcess/RegionTests.cs#L12-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-own-process-on-a-method' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The child process starts with `SHOP_REGION` set to `eu-west`, so `RegionReader` reads it into its static property on first use, with no call to reset it. The variable and the property stay in the child process. A test that runs after it in the runner's process sees neither:

<!-- snippet: own-process-later-test -->
<a id='snippet-own-process-later-test'></a>
```cs
[ScheduleGroup("after-region")]
[RunAfter("region")]
public partial class DefaultRegionTests
{
    [VerifyTest]
    public void Uses_the_default_region()
    {
        Environment.GetEnvironmentVariable("SHOP_REGION").Should().BeNull();
        RegionReader.Region.Should().Be("us-east");
    }
}
```
<sup><a href='/samples/TestsOwnProcess/RegionTests.cs#L24-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-own-process-later-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

On a class, `[OwnProcess]` gives each test of the class a process of its own. It does not run the class in one process. Each data row is a test with its own ID, so each row gets a process of its own too. A class that derives from a class with `[OwnProcess]` gets it as well.

## Set an environment variable for the child

`[EnvVar(name, value)]` sets a variable of the child process before the child starts. Code that reads the variable once, such as a static initializer, sees the value. A variable that the test sets in its body with `Environment.SetEnvironmentVariable` comes too late for such code.

The attribute goes on the method, the class or the assembly, and more than one can be on each. Values add up from the assembly to the class to the method. A narrower value for the same name replaces a wider one, so a method's `[EnvVar("SHOP_REGION", "eu-west")]` replaces the class's value for `SHOP_REGION`. A null value removes the variable from the child, also when the runner has it.

The attribute applies only to tests with `[OwnProcess]`. On an assembly it applies to each test with `[OwnProcess]` and leaves the other tests alone. On a method or a class that has no test with `[OwnProcess]`, it would never run, so the build fails with [VGT0020](../diagnostics/VGT0020.md).

## Run code in the runner around each child

An attribute that implements `IOwnProcessMiddleware` runs in the runner's process around each child process. Its `InvokeAsync` gets an `OwnProcessContext` and a `next`. Code before `next()` runs before the child starts. `next()` starts the child and returns after the child exits, also after a crash, a timeout or a cancelled run, so code after it is teardown. This attribute creates a folder, passes its path to the child, and deletes it after the child exits:

<!-- snippet: own-process-middleware -->
<a id='snippet-own-process-middleware'></a>
```cs
/// <summary>
/// Creates a folder in the runner's process before the child starts, passes its path to the child in
/// <c>SHOP_EXPORT_FOLDER</c>, and deletes the folder after the child exits.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class TempFolderAttribute : Attribute, IOwnProcessMiddleware
{
    public async ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next)
    {
        var folder = Directory.CreateTempSubdirectory("shop-export-");
        context.Environment["SHOP_EXPORT_FOLDER"] = folder.FullName;
        context.Output.WriteLine($"Created {folder.FullName}");
        try
        {
            await next();
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
```
<sup><a href='/samples/TestsOwnProcess/ExportTests.cs#L6-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-own-process-middleware' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test reads the path from the variable:

<!-- snippet: own-process-middleware-test -->
<a id='snippet-own-process-middleware-test'></a>
```cs
public partial class ExportTests
{
    [VerifyTest]
    [OwnProcess]
    [TempFolder]
    public void Writes_the_export_to_the_folder_from_the_environment()
    {
        var folder = Environment.GetEnvironmentVariable("SHOP_EXPORT_FOLDER")!;
        File.WriteAllText(Path.Combine(folder, "orders.csv"), "id,total\n1,10\n");

        File.ReadAllText(Path.Combine(folder, "orders.csv")).Should().Be("id,total\n1,10\n");
    }
}
```
<sup><a href='/samples/TestsOwnProcess/ExportTests.cs#L31-L45' title='Snippet source file'>snippet source</a> | <a href='#snippet-own-process-middleware-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`OwnProcessContext` gives the test's `Uid` and `DisplayName`, the `Attempt` and `MaxAttempts`, the run's `CancellationToken`, and the test's `Output`, whose lines appear in the test's result. `Environment` holds the variables the child starts with. It starts as the runner's environment from the start of the run, and a change applies only to this child. A null value removes a variable. `WorkingDirectory` is the directory the test runs in. It starts as the test project's output directory. The test's data source reads its rows in the output directory, also when middleware sets another `WorkingDirectory`.

Middleware goes on the method, the class or the assembly, as `[EnvVar]` does, which is itself such middleware. Middleware from the assembly runs outside middleware from the class, which runs outside middleware from the method. A new instance of the attribute runs for each child, so a field holds what setup made for teardown.

A failure in middleware before `next()` fails the test with its exception, and no child starts. A failure after `next()` fails the test too, also when the test passed in the child. Middleware that returns without calling `next()` fails the test, because no child ran it. The time middleware takes counts toward the test's duration, but not toward its `[TimeLimit]`, which starts in the child. No limit applies to middleware, so pass `context.CancellationToken` to what it awaits.

`ITestMiddleware`, `[Use<T>]` and `ITestScopeListener` from [Extending VerificationGlue.Tests](extending.md) run inside the child, as for a test in the runner's process. `IOwnProcessMiddleware` is the only extension point that runs in the runner for a test with `[OwnProcess]`.

## When to use it

Use `[OwnProcess]` for a test that changes state that the whole process shares and that the test cannot put back:

- an environment variable that code reads once and keeps,
- a static field or a static cache with no way to reset it,
- `AppContext` switches, `Console` settings or the current directory,
- code that calls `Environment.Exit` or crashes the process.

Do not use it to keep tests from running at the same time. `[Resource]` and schedule groups from [Scheduling groups and resources](scheduling-groups-and-resources.md) do that in the runner's process at no cost.

## What a test in its own process gets

The child process runs only the one test. It creates the test's assembly scope and class scope, so:

- Static fields start fresh in each child. This is the reason to use `[OwnProcess]`.
- `[Container<T>(Scope = Class)]` and `Scope = Assembly` build their container in the child for this one test, and dispose it when the test ends. Each test with `[OwnProcess]` pays for that container once.
- Each `ITestScopeListener` on the class or the assembly runs in each child. A listener that starts a server starts one for each such test.
- A pool from [Share a fixture across tests](share-a-fixture-across-tests.md) starts in the child, with only the instances its test leases.
- A failure while the child disposes its class or assembly scope fails the test, with `Disposing the class scope Shop.Tests.RegionSettingTests in the child process failed:` before the message.

A test that needs something that other tests also use, such as a database server, reaches it from outside the process, such as by a connection string in an environment variable.

The runner treats the test as any other test when it schedules it. It holds the test's schedule group slot and `[Resource]` keys while the child runs, so `MaxParallel`, `Exclusive` and `[RunAfter]` apply. Several such tests can run at once, each in its own child.

Each child starts with the environment variables that the runner had when the run started, and in the test project's output directory, with the changes that `[EnvVar]` and other middleware make. A test that sets a variable or the current directory in the runner's process therefore does not change a child that starts later. [Current directory](test-lifecycle.md#current-directory) describes the directory of a test in the runner's process.

The runner passes each value of `--test-parameter` to the child, so `TestContext.RunParameters`, `TestRun.Parameters` and `[RunParameter]` read the same values there. [Pass values to a run](pass-values-to-a-run.md#a-test-in-its-own-process) shows it.

`[Skip]`, `[SkipWhen<T>]` with a condition that needs no context, and a data source that fails are decided in the runner's process, and start no child.

## What it costs

Each test with `[OwnProcess]` starts the test executable again, so it pays for the start of a process, the load of the test assembly and MTP, and its own class and assembly scopes. In a small project on an Apple M3 Pro, a child added about 166 ms to a test on the JIT and about 18 ms under Native AOT. A larger test assembly takes longer to start on the JIT. Children run in parallel like other tests, so their costs overlap on a machine with free cores. [Start-up cost](../design/processes.md#start-up-cost) gives the measurements. A project that publishes its tests with Native AOT, as [Run tests under Native AOT](run-tests-under-native-aot.md) shows, pays the least.

## When the child crashes or hangs

A child that crashes fails only its own test. The message gives the exit code, and the start and the end of what the child wrote to standard error and standard output, where the runtime writes the message of `Environment.FailFast` or an unhandled exception:

```text
The child process for this test exited with code 134 before the test ended.

Standard error of the child process:
Process terminated.
The fixture ended its own process.
```

What the test wrote before the crash is in its output.

A test with a time limit, from `[TimeLimit]`, gets one in the child too. The runner also ends a child that has not ended within twice the limit and 15 seconds of the test's start, and the test times out. A test with no limit has no such deadline, so give each test with `[OwnProcess]` a limit when it can hang.

A child that ended its test and has not exited within 5 seconds, such as because the test left a thread running, is ended. The test's output says so, and the test does not fail for it.

When the run is cancelled, with Ctrl+C or `--timeout`, each child cancels its test and runs its cleanup. When the runner itself ends, each child cancels in the same way.

## Retries

With `[Retry]` or `[Repeat]`, each attempt runs in a new child process. `TestContext.Attempt` gives its number. The class and assembly scopes are created again for each attempt, and `IOwnProcessMiddleware` runs again around each child, with `OwnProcessContext.Attempt` set. `--retry-failed-tests` runs the executable again, which starts a new child for each failed test.

## Debugging

A debugger attached to the runner does not reach the child process. To debug the test, remove `[OwnProcess]` for that session, or attach to the child process once it starts.
