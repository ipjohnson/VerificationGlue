# Run a test in its own process

At the end of this page you can run a test that changes process state, such as an environment variable or a static field, in a process of its own, and know what that costs.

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
    public void Reads_the_region_from_the_environment()
    {
        Environment.SetEnvironmentVariable("SHOP_REGION", "eu-west");
        RegionReader.Clear();

        RegionReader.Region.Should().Be("eu-west");
    }
}
```
<sup><a href='/samples/TestsOwnProcess/RegionTests.cs#L16-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-own-process-on-a-method' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test sets `SHOP_REGION` and clears the static cache of `RegionReader`. Both changes stay in the child process. A test that runs after it sees neither:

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
<sup><a href='/samples/TestsOwnProcess/RegionTests.cs#L32-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-own-process-later-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

On a class, `[OwnProcess]` gives each test of the class a process of its own. It does not run the class in one process. Each data row is a test with its own ID, so each row gets a process of its own too. A class that derives from a class with `[OwnProcess]` gets it as well.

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

Each child starts with the environment variables and the current directory that the runner had when the run started. A test that sets a variable in the runner's process therefore does not change a child that starts later.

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

With `[Retry]` or `[Repeat]`, each attempt runs in a new child process. `TestContext.Attempt` gives its number. The class and assembly scopes are created again for each attempt. `--retry-failed-tests` runs the executable again, which starts a new child for each failed test.

## Debugging

A debugger attached to the runner does not reach the child process. To debug the test, remove `[OwnProcess]` for that session, or attach to the child process once it starts.
