# Test lifecycle

At the end of this page you know when the runner creates and disposes each scope, container and test class, when it awaits a test class's async setup, how it reports a test that fails more than once, how it reports a test that skips, which directory a test runs in, and where a test's console output and files go.

## Scopes

There are three scope levels: the assembly, each test class, and each test. A scope is created when its first selected test starts, so a test that a filter leaves out creates nothing. A scope is disposed after its last selected test, and the assembly scope is disposed last.

Tests run at the same time, as [Scheduling groups and resources](scheduling-groups-and-resources.md) describes. When two tests of one class start together, the first one creates the class scope and the other waits for it, whichever schedule group each test is in. The class scope is still disposed once, after the last of its tests ends.

Each test runs these steps in order:

```mermaid
flowchart TD
    subgraph setup[Setup]
        A["Assembly and class scopes"] --> T["Test scope and OnCreatedAsync"] --> M["Mocks, fakes and overrides"] --> B["Test container"]
    end
    subgraph body[Run]
        W["Middleware enters"] --> R["Class created"] --> I["InitializeAsync awaited"] --> Q["Parameters resolved"] --> X["Test runs"]
    end
    subgraph teardown[Cleanup]
        D["Runner-owned instance disposed"] --> E["Middleware leaves"] --> L["OnDisposingAsync"] --> C["Test container disposed"] --> F["Fakes disposed"] --> P["Failed checks, result"]
    end
    setup --> body --> teardown
```

## A sample that logs every step

`samples/TestsLifecycle` has an assembly-level [scope listener](extending.md#scope-listeners), [middleware](extending.md#middleware), a class container whose children log what they do, and a test class that logs when it is created, set up and disposed:

<!-- snippet: tests-lifecycle-sample -->
<a id='snippet-tests-lifecycle-sample'></a>
```cs
[Container<LoggingBootstrap>(Scope = ContainerScope.Class)]
[Use<LogMiddleware>]
public sealed partial class LifecycleTests : IAsyncInitializer, IAsyncDisposable
{
    public LifecycleTests() => Steps.Write("test class created");

    public ValueTask InitializeAsync()
    {
        Steps.Write("test class set up");
        return default;
    }

    [VerifyTest]
    public void First([Mock] IClock clock, Basket basket)
    {
        Steps.Write("first test runs");
        basket.Clock.Should().BeSameAs(clock);
    }

    [VerifyTest]
    public void Second([Mock] IClock clock, Basket basket)
    {
        Steps.Write("second test runs");
        basket.Clock.Should().BeSameAs(clock);
    }

    public ValueTask DisposeAsync()
    {
        Steps.Write("test class disposed");
        return default;
    }
}
```
<sup><a href='/samples/TestsLifecycle/LifecycleTests.cs#L110-L143' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-lifecycle-sample' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The sample also sets `[assembly: ScheduleGroup("default", MaxParallel = 1)]`, so its two tests run one after the other and their steps do not mix in the log. Running it writes these steps to `lifecycle.log`:

<!-- snippet: LifecycleSampleSpecs.Logs_every_step.verified.txt -->
<a id='snippet-LifecycleSampleSpecs.Logs_every_step.verified.txt'></a>
```txt
assembly scope created
class scope LifecycleTests created
test scope First created
class container built
test container built with overrides for IClock
middleware entered
test class created
test class set up
parameter basket resolved from the test container
first test runs
test class disposed
middleware left
test scope First disposing
test container disposed
test scope Second created
test container built with overrides for IClock
middleware entered
test class created
test class set up
parameter basket resolved from the test container
second test runs
test class disposed
middleware left
test scope Second disposing
test container disposed
class scope LifecycleTests disposing
class container disposed
assembly scope disposing
```
<sup><a href='/test/VerificationGlue.Tests.Specs/Snapshots/LifecycleSampleSpecs.Logs_every_step.verified.txt#L1-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-LifecycleSampleSpecs.Logs_every_step.verified.txt' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The log shows these rules:

- The class container is built while the first test is set up, after that test's scope is created. The second test reuses it.
- Each test gets its own child container with its own `IClock` mock.
- The runner creates the test class inside the middleware and disposes it before the middleware leaves.
- The runner awaits `InitializeAsync` after it creates the test class and before it resolves the test's parameters.
- The class scope and its container are disposed after the class's last test. The assembly scope is disposed after the last test of the run.

`test/VerificationGlue.Tests.Specs/LifecycleSampleSpecs.cs` runs the sample and fails when its log differs from the steps above.

A test that takes nothing from its container skips the container steps. It builds no container, gets no child and runs no startup attribute of a module container. A class or assembly container is built only when the first test that takes from it starts. [A test that takes nothing from the container](containers-and-scopes.md#a-test-that-takes-nothing-from-the-container) gives the rule.

## Async setup

A test class that implements `IAsyncInitializer` gets its `ValueTask InitializeAsync()` awaited before each of its tests. The runner awaits it inside the middleware, after it creates the class or takes it from the container, and before it resolves the test method's parameters and runs the test. Each test gets a new instance, so the setup runs once per test and once per data row. Put setup that the constructor cannot await here, and undo it in `DisposeAsync`.

When `InitializeAsync` throws, the test fails with that exception and its body does not run. Every cleanup step still runs: the runner disposes the instance it created, the middleware leaves, and the test scope and container are disposed. A `Skip` call in `InitializeAsync` skips the test. `InitializeAsync` takes no parameters. Take a `CancellationToken` or `TestContext` in the constructor to stop the setup when the run is cancelled.

`test/VerificationGlue.Tests.Specs/LifecycleSpecs.cs` checks these rules against `AsyncSetupTests` and `FailingSetupTests` in `test/VerificationGlue.Tests.Fixture/ScopeTests.cs`.

## Who disposes what

Each instance has one owner, and only that owner disposes it:

- A container disposes the instances it creates.
- The runner disposes a test class instance it created. A test class that the container returns belongs to the container.
- An override, such as a `[Mock]` parameter's mock, belongs to whoever added it. The container returns it and does not dispose it.
- The runner creates the fake of a `[Fake<TService>]` parameter, so it disposes the fake after the test container is disposed. [Control time in a test](control-time-in-a-test.md) shows the attribute.

Cleanup always runs every step. When one step fails, the next step still runs.

## A test with more than one failure

The runner keeps every failure of a test. The result's message lists the failed checks first, then each other failure in the order it happened. A test whose body throws, whose instance fails to dispose, whose middleware fails on leaving, whose container fails to dispose and which has a failed `CheckEquivalent` reports:

```text
FAILED  Keeps_every_failure
  check     CheckEquivalent(total is not equivalent to 3)
  at        test/VerificationGlue.Tests.Fixture/ScopeTests.cs:237
  detail    expected 3, found 2
  error     System.InvalidOperationException: The test threw after a failed check.
  at        test/VerificationGlue.Tests.Fixture/ScopeTests.cs:238  Fixture.MultipleFailuresTests.Keeps_every_failure
  error     System.InvalidOperationException: The test instance failed to dispose.
  at        test/VerificationGlue.Tests.Fixture/ScopeTests.cs:241  Fixture.MultipleFailuresTests.Dispose
  error     System.InvalidOperationException: The middleware failed on leaving.
  at        test/VerificationGlue.Tests.Fixture/Support.cs:381  Fixture.ThrowOnLeaveMiddleware.Fail
  at        test/VerificationGlue.Tests.Fixture/Support.cs:377  Fixture.ThrowOnLeaveMiddleware.InvokeAsync
  at        test/VerificationGlue.Tests.Fixture/SchedulingTests.cs:34  Fixture.InFlightMiddleware.InvokeAsync
  error     System.InvalidOperationException: The container failed to dispose.
  at        test/VerificationGlue.Tests.Fixture/Support.cs:157  Fixture.FixtureContainer.DisposeAsync
  params    service = { "Clock": "SystemClock" }
  rerun     dotnet run --project test/VerificationGlue.Tests.Fixture -- --filter-uid "Fixture.MultipleFailuresTests.Keeps_every_failure(Fixture.OrderService)"
  hint      add Track(...) for a local you want to see here
```

The fixture class in `test/VerificationGlue.Tests.Fixture/ScopeTests.cs`, `MultipleFailuresTests`, produces this message.

A failed check or a cleanup failure fails a test that otherwise passed. A failed fluent check throws and ends the test, unless the test opened its own `VerifyScope` or has `[SoftChecks]`. A failed `CheckEquivalent` or `CheckSnapshot` records its failure in a `VerifyScope` that the runner opens for each attempt, and the test goes on. The runner reports the failures with the test that made them and never with the next test.

A class or assembly scope that fails to dispose is reported as a failed node of its own, such as `Shop.OrderTests#class-scope`.

## Skip a test

`Skip.When(condition, reason)`, `Skip.Unless(condition, reason)` and `Skip.Test(reason)` stop the test and report it as skipped with the reason. They throw `SkipException`. The runner still runs every cleanup step, and the skipped result keeps the test's output and timing. [Migrate from xunit](migrate-from-xunit.md#skipped-tests) shows each call.

A failure beats a skip. The test is reported as failed, with the failure and without the skip, when it also has one of these:

- a fluent check that failed before the skip
- another exception, such as one that middleware throws on leaving
- a failure while the runner disposes the test class, the test scope or the test's container

A skip can come from anywhere the test's setup runs code. A skip from the test class constructor, from middleware, from a parameter provider or while the test's container is built skips that test. Each data row is its own test, so a skip in one row leaves the other rows to run.

A skip while a class or assembly scope is created skips every test of that scope with the reason, and nothing is reported as failed. That includes a scope listener's `OnCreatedAsync` and the build of a class or assembly container. This class container skips its class when its database is not set:

<!-- snippet: tests-skip-shared-container -->
<a id='snippet-tests-skip-shared-container'></a>
```cs
/// <summary>Builds the class's container only when <c>ORDER_DATABASE_URL</c> names a database.</summary>
public sealed class OrderDatabaseBootstrap : ITestContainerBootstrap
{
    public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context)
    {
        var url = Environment.GetEnvironmentVariable("ORDER_DATABASE_URL");
        Skip.Unless(url is not null, "Set ORDER_DATABASE_URL to run the order database tests.");

        var services = new ServiceCollection();
        services.AddSingleton<IOrderStore, InMemoryOrderStore>();
        return new(new ServiceProviderContainer(services.BuildServiceProvider()));
    }
}

[Container<OrderDatabaseBootstrap>(Scope = ContainerScope.Class)]
public partial class OrderDatabaseTests
{
    [VerifyTest]
    public void Starts_empty(IOrderStore store) => store.Orders.Should().BeEmpty();
}
```
<sup><a href='/samples/TestsContainers/SkipTests.cs#L7-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-skip-shared-container' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The runner builds a shared container once, so the bootstrap runs once and each test of the class is reported as skipped with its reason.

`[Skip(reason)]` and `[SkipWhen<T>]` skip a test before its body runs. The runner asks a condition that takes nothing before it creates any scope, so a class whose tests all skip this way creates no class scope and builds no container. It asks a condition that takes `TestContext`, `CancellationToken` or `ITestOutput` right after it creates the test scope, before the test scope's `OnCreatedAsync`, the test's container and the test class. A condition that throws fails the test. [Skip a test](skip-a-test.md) shows each form and the order several conditions are asked in.

A skipped test is not retried. [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md#skipped-tests) shows how a skip appears in the TRX file and why a run of skipped tests passes.

`test/VerificationGlue.Tests.Specs/SkipSpecs.cs` checks each rule in this section against `test/VerificationGlue.Tests.Fixture/SkipTests.cs`.

## Failures outside the test

- An attribute constructor that throws fails only the scope that owns it. A failing class attribute fails every test of that class with `The class scope Shop.OrderTests could not be created:` and the attribute's message. Tests in other classes still run.
- A class or assembly container that fails to build fails each test that uses it, with the scope named in the message. The runner does not try to build it again. A container that skips while it is built skips those tests instead, as [Skip a test](#skip-a-test) describes.
- When the run is cancelled during setup, such as by `--timeout`, the runner disposes what setup created, including the test scope's listeners and the class container, and starts no more tests.
- A cancelled run is reported as aborted with exit code 3. MTP drops the results that arrive after the cancellation, so a test or scope that fails after it, such as in cleanup, is not in the TRX file or the summary's counts. The runner writes those failures to the console output instead, under the test or scope they belong to and in the order they happened. Each failure's stack trace follows its type and message:

  ```text
  Shop.OrderTests.Ships(Shop.Order) failed after the run was cancelled. The test run summary does not count this failure.
    OperationCanceledException: The operation was canceled.
     at Shop.OrderTests.Ships(Order order) in OrderTests.cs:line 42
    InvalidOperationException: The connection is already closed.
     at Shop.Database.Dispose() in Database.cs:line 17
  ```

## A test that runs no check

A test that makes no check passes when the code returns a wrong value. The build warns about such a test with [VGT0021](../diagnostics/VGT0021.md), and the runner marks one that passed and ran no check.

```csharp
public partial class StartupTests
{
    [VerifyTest]
    public async Task Starts(AppHost host) => await host.StartAsync();

    [VerifyTest]
    [AllowNoChecks]
    public async Task Starts_without_configuration(AppHost host) => await host.StartAsync();
}
```

The build reports `warning VGT0021: Starts makes no check.` for the first test. The warning reads the test's body and the methods of its project that the body calls. A call to a fluent check, a `Received()` check, an `Assert` of another library, a helper whose name starts with `Assert`, `Verify`, `Check`, `Expect` or `Should`, a method with `[CountsAsCheck]`, or CsCheck's `Sample` with a `bool` predicate counts. The diagnostics page lists what it cannot see.

When the run passes, the output of `Starts` starts with the line `Ran no check.`, and the run ends with this warning:

```text
1 test passed and ran no check: StartupTests.Starts.
```

- The runner counts each check that `VerificationGlue` and `VerificationGlue.Mocks` run while the test method runs, including a check in a method it calls or awaits and in a task it starts. A check in the constructor, `InitializeAsync`, middleware, a listener, a scope or a container does not count, because it runs for every test of its class or assembly.
- A test that failed or skipped is not marked. A data row is its own test with its own count.
- With `[Retry]` or `[Repeat]`, the count of the last attempt decides, and the mark follows the line on the attempts, such as `Passed on attempt 2 of 3.`.
- A test with `[OwnProcess]` counts its checks in its child process.
- The warning names up to 20 tests. In the output for a coding agent, the summary line ends with `, 1 ran no check` instead.
- The mark does not fail the test.
- The runner cannot count the checks of FluentAssertions, Shouldly, xunit, NUnit, MSTest, NSubstitute, Moq or Playwright's `Expect`. So a test assembly that references one of them gets no mark. The build warning still runs there.
- The runner cannot count a call to a `[CountsAsCheck]` helper, to CsCheck's `Sample` with a `bool` predicate, or to a helper that the warning counts by its name. A test that checks only through such calls gets no mark. A test that also makes a check of `VerificationGlue` or `VerificationGlue.Mocks` is marked by its count.
- A check on a flow that drops the execution context, such as under `ExecutionContext.SuppressFlow()`, does not reach the count, and the test is marked although it checked.

`[AllowNoChecks]` turns off both the warning and the mark for a test that checks only that the code does not throw. It applies to a test, a class or an assembly, and the attribute nearest the test wins. `[AllowNoChecks(false)]` turns them back on below a wider attribute. Setting VGT0021 to `none` in `.editorconfig` turns off the warning and leaves the mark.

`test/VerificationGlue.Tests.Specs/NoCheckSpecs.cs` checks the mark against `test/VerificationGlue.Tests.Fixture/NoCheckTests.cs`, and `test/VerificationGlue.Tests.Generator.Specs/NoCheckSpecs.cs` checks the warning.

## Current directory

Tests and data sources run in the test project's output directory, `AppContext.BaseDirectory`, whatever directory the run was started from. So a relative path such as `File.ReadAllText("orders.json")` finds a file that the build copies there with `CopyToOutputDirectory`. This holds under `dotnet test`, under `dotnet run` and when the test executable is started directly. No option turns it off.

A relative path on the command line resolves from the directory the run was started from. That covers `--results-directory`, `--vg-history` and `--vg-quarantine`, and the TRX report, which goes to the results directory.

The current directory belongs to the whole process, so a test that changes it changes it for every test that runs at the same time or later. A test that needs another directory takes `[OwnProcess]`, and [middleware around the child process](run-a-test-in-its-own-process.md#run-code-in-the-runner-around-each-child) sets `WorkingDirectory`.

`test/VerificationGlue.Tests.Specs/OutputDirectorySpecs.cs` starts a run from another directory and checks these rules against `test/VerificationGlue.Tests.Fixture/OutputDirectoryTests.cs`.

## Console output and files

A test's result holds what the test writes through `ITestOutput`, `Console.Out` and `Console.Error`. The runner sets `Console.Out` and `Console.Error` to its own writers while the run lasts, and restores the previous writers after the run. Each write goes to the test whose code made it, so two tests that run at the same time each get only their own lines. Standard output and `ITestOutput` lines share one text, in the order they were written. Standard error is kept apart.

A write belongs to a test when it runs on the test's async flow. That flow starts before the test's skip conditions and covers the test's scope, the middleware, the test class, the test body, cleanup, and work the test starts with `await`, `Task.Run` or a thread pool item. The first test of a class or of the run also creates the class or assembly scope and builds its shared containers, so what those write goes to that test. A write goes to the console instead when it comes from:

- work that does not carry the test's execution context, such as work started under `ExecutionContext.SuppressFlow()`
- the disposal of a class or assembly scope, which runs after its last test has ended
- work the test started that writes after the test has ended

In the TRX file, standard output is in `Output/StdOut` and standard error is in `Output/StdErr`.

`TestContext.AddFile(path, description)` attaches a file to the test's result, such as a screenshot or a log. It copies the file at once to `files/<test ID>/` under the results directory, so the test's cleanup may delete the original. A character of the test ID that is not an ASCII letter, a digit, `.`, `-` or `_` becomes `_` in the folder name. When the folder already has a file of that name, the copy gets `_1`, `_2` and so on before its extension. The runner publishes each copy with the result. The console's run summary lists it, and the TRX report copies it again into its own folder and lists it under the result's `ResultFiles`.

`AddFile` throws `FileNotFoundException` when the file does not exist, which fails the test unless it catches the exception. It throws `InvalidOperationException` after the test has ended. A test takes `TestContext` as a parameter to call it. Code without the parameter uses `TestContext.Current?.AddFile(path)`.

`test/VerificationGlue.Tests.Specs/OutputSpecs.cs` checks these rules against `test/VerificationGlue.Tests.Fixture/OutputTests.cs`.

## Time limits

`[TimeLimit(milliseconds)]` fails a test that runs past its limit, and the run goes on with the next test. It goes on a method, a class or the assembly. The narrowest wins, so a method's limit beats its class's, and the class's beats the assembly's. `[TimeLimit(0)]` means no limit, so it turns off a wider limit for one test or class.

<!-- snippet: tests-time-limit-on-the-assembly -->
<a id='snippet-tests-time-limit-on-the-assembly'></a>
```cs
[assembly: TimeLimit(30_000)]
```
<sup><a href='/samples/TestsTimeLimits/PaymentTests.cs#L4-L6' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-time-limit-on-the-assembly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: tests-time-limit -->
<a id='snippet-tests-time-limit'></a>
```cs
public partial class PaymentTests
{
    [VerifyTest]
    [TimeLimit(2_000)]
    public async Task Authorises(CancellationToken cancellationToken)
    {
        var client = new PaymentClient();
        (await client.AuthoriseAsync(100m, cancellationToken)).Should().BeTrue();
    }

    [VerifyTest]
    [TimeLimit(0)]
    public void Runs_without_a_limit(TestContext context) => context.TimeLimit.Should().BeNull();
}
```
<sup><a href='/samples/TestsTimeLimits/PaymentTests.cs#L19-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-time-limit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The limit covers the test's scope, its `Context` skip conditions, `OnCreatedAsync`, its mocks and overrides, its container, the middleware entering, the test class and the test body. It does not cover the class and assembly scopes. The clock stops while the test waits for a class or assembly container, because every test of that class or assembly shares it. The clock stops when the body returns or throws, so cleanup is not timed when the test ends before its limit.

At the limit the runner:

1. cancels the test's token
2. waits up to 2 seconds for the test's code to return or throw
3. records a `TestTimeLimitException` as the test's first failure
4. runs every cleanup step

The test's token is cancelled at its limit and when the run is cancelled. `TestContext.CancellationToken`, a `CancellationToken` parameter, the test scope's `TestScope.CancellationToken` and the `TestContainerContext.CancellationToken` of the test's container all receive it. A class or assembly scope keeps the run's token. `TestContext.TimeLimit` gives the limit as a `TimeSpan`, or null when none applies. A negative limit is build error [VGT0014](../diagnostics/VGT0014.md).

The failure's message names the limit and where it came from:

```text
The test ran past its time limit of 2000 ms, set by [TimeLimit] on TestsTimeLimits.PaymentTests.Authorises.
```

A limit on the class names the class, and a limit on the assembly names the assembly. Other failures follow the timeout in the order they happened, as in [A test with more than one failure](#a-test-with-more-than-one-failure). A fluent check that failed before the limit is still reported. The runner drops an `OperationCanceledException` that the test's code throws on the test's token after the limit, because the timeout already says why the test ended. A skip after the limit is dropped too, because a failure beats a skip.

The innermost `next` of [middleware](extending.md) throws the `TestTimeLimitException` at the limit, after the runner disposes the test class instance. Middleware sees the failure pass through as it sees any failure. Then every cleanup step runs in its usual order: the middleware leaves, each test scope listener's `OnDisposingAsync` runs, the test's container is disposed, and the test's failed checks are added. After a timeout, the runner waits for each cleanup step for the larger of the test's limit and 2 seconds. A step that has not finished by then is left running and fails the test with a message that names it, and the next step runs:

```text
TestCleanupTimeoutException: Disposing the test class instance did not finish within 2000 ms after the test's time limit, so it is still running. The runner went on with the next cleanup step.
```

### Code that ignores the token

.NET cannot stop a thread, so the runner does not try. A test with a limit runs on a thread pool task, and the runner waits for that task or the limit, whichever comes first. A synchronous body that blocks therefore does not block the run. When the test's code has not stopped 2 seconds after the limit, the runner leaves it running, runs the cleanup steps, and goes on. The message says so:

```text
The test ran past its time limit of 300 ms, set by [TimeLimit] on Shop.ImportTests.Imports_the_file.

Its code did not stop within 2 s of the limit, so it is still running. It can change state that later tests use. Pass TestContext.CancellationToken to the code it waits on, or run the test in a process of its own.
```

When that code throws later, the runner writes the exception to the console under the test's ID, because the test's result is already published. The test run summary does not count it. When the run ends, the runner lists the tests whose code is still running. Their code ends with the process. A fluent check that the code makes after the test ended throws its `VerifyException` into that code, and its output is not in the test's result.

### The result

A timed-out test is published as timed out. The terminal shows it as `failed (canceled)`. The TRX report gives it the outcome `Failed`, and counts it in the `timeout` attribute of `Counters`, not in `failed` or `executed`. A CI job that reads `executed` from the TRX file must add `timeout`.

While a debugger is attached, the runner applies no limit, so a test stopped at a breakpoint does not fail. The test's output says `The time limit of 2000 ms was not applied because a debugger is attached.`

`test/VerificationGlue.Tests.Specs/LifecycleSpecs.cs` checks these rules against `test/VerificationGlue.Tests.Fixture/TimeLimitTests.cs`.

## Retry or repeat a test in process

`[Retry(count)]` runs a failed test again in the same process, up to `count` more times. The test passes when an attempt passes. `[Repeat(count)]` runs a test `count` times in all, and stops at the first failed attempt, so you can find out whether a test is flaky. Each goes on a method, a class or the assembly. The two count as one setting, and the narrowest wins, so `[Repeat(20)]` on a method beats `[Retry(2)]` on its class. `[Retry(0)]` and `[Repeat(1)]` turn off a wider setting.

<!-- snippet: tests-retry-and-repeat -->
<a id='snippet-tests-retry-and-repeat'></a>
```cs
public partial class RateTests
{
    [VerifyTest]
    [Retry(2)]
    public async Task Reads_the_sandbox_rate() => (await SandboxRates.RateAsync("GBP")).Should().BeGreaterThan(0m);

    [VerifyTest]
    [Repeat(20)]
    public void Orders_lines_by_number()
    {
        var basket = new Basket();
        basket.Lines.Should().Equal(basket.Lines.OrderBy(line => line.Number));
    }
}
```
<sup><a href='/samples/TestsTimeLimits/RateTests.cs#L25-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-retry-and-repeat' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Reads_the_sandbox_rate` runs up to three times. `Orders_lines_by_number` runs 20 times. `[Retry]` takes `Delay`, the milliseconds to wait after one attempt's cleanup and before the next attempt, such as `[Retry(2, Delay = 500)]`. A negative count or delay, a `[Repeat]` below 1, and `[Retry]` with `[Repeat]` on one target are build error [VGT0015](../diagnostics/VGT0015.md).

Each attempt gets a new test scope, a new `TestContext`, new mocks and overrides, a new test container or child container, new middleware, a new test class instance, the full time limit and its own output. A failed fluent check belongs to the attempt that made it. `TestContext.Attempt` gives the attempt's number from 1, and `TestContext.MaxAttempts` the most attempts the test can have. Every attempt shares the class and assembly scopes, their containers and static state. Every cleanup step of one attempt runs before the next attempt starts, and the class scope is disposed once, after the last attempt.

The runner asks the skip conditions that take nothing, and `[Skip]`, once before the first attempt. It asks the others in each attempt. No other attempt starts after:

- a skip. The test is reported as skipped when no earlier attempt failed, and as failed with the earlier failure when one did.
- a timeout whose code did not stop, because that code can still change state the next attempt uses.
- a cancelled run.
- a failure while the class or assembly scope is created, or while its container is built.

A timed-out attempt whose code stopped is a failed attempt, so `[Retry]` runs the test again.

The runner publishes each attempt under the test's ID. Every attempt but the last is marked as superseded, so the TRX report, the exit code and the MTP Retry extension see one result per test. The terminal prints each failed attempt with `(try n)`, counts the tests that ran more than once as retried, and lists a test that failed and then passed as flaky. That is the output of the test project run with `dotnet run`. `dotnet test` prints a summary of its own, as [Flaky tests](#flaky-tests) says. The last attempt is the test's result. Its output starts with one line that says how the attempts went, then each earlier attempt's failures, then each attempt's output:

```text
Passed on attempt 2 of 3.

Attempt 1 failed:
VerifyException: 1 check failed

check     await SandboxRates.RateAsync("GBP").Should().BeGreaterThan(0)
at        RateTests.cs:30
actual    await SandboxRates.RateAsync("GBP") = 0
expected  greater than 0

Output of attempt 1:
...

Output of attempt 2:
...
```

A test that failed each attempt starts with `Failed on each of 3 attempts.` and fails with the last attempt's failure. A repeated test that failed starts with `Failed on attempt 4 of 20. Attempts 1 to 3 passed.` A repeated test that passed starts with `Passed each of 20 attempts.`

`test/VerificationGlue.Tests.Specs/LifecycleSpecs.cs` checks these rules against `test/VerificationGlue.Tests.Fixture/AttemptTests.cs`.

### Flaky tests

A test is flaky when it passed and an earlier attempt of it in the same run failed. That attempt is a `[Retry]` attempt in the same process, or a process of the MTP Retry extension before this one. A `[Repeat]` test that passed is not flaky, because every attempt passed.

| Where | What a flaky test shows |
| --- | --- |
| Terminal of `dotnet run` | `failed (try 1)` with the attempt's record, then the pass. The summary says `Passed!` and lists the test under `Flaky tests`. |
| TRX report | One `Passed` row. Its `Output/StdOut` starts with `Passed on attempt 2 of 3.`, or with `Passed when --retry-failed-tests ran it again, in process 2.` when an earlier process failed it. |
| Exit code | 0 |
| Output for a coding agent | `FLAKY   Reads_the_sandbox_rate  passed on attempt 2 of 3`, and the `SUMMARY` line counts it as flaky |
| `dotnet test` | `failed Reads_the_sandbox_rate`, then the pass, and `Test run summary: Failed!`. The exit code is still 0. |

`dotnet test` in .NET SDK 10.0.403 and 11.0.100-preview.7 counts the failed attempt as a failed test, because the SDK does not read the mark that says another attempt followed it. The exit code comes from the test app, so it is right, and so are TRX, the Retry extension and the report extensions. The runner writes a warning under `dotnet test` for each flaky test: `Reads_the_sandbox_rate passed on attempt 2 of 3. dotnet test counts its failed attempt as a failure; the exit code does not.` SDK 11.0.100-preview.7 prints it. SDK 10.0.403 drops it. Run the test app with `dotnet run` to see the flaky summary. [The cause of #362](../design/empty-and-flaky-tests.md#the-cause-of-362) explains the gap.

`--vg-fail-on-flaky` fails each flaky test:

```sh
dotnet test --project tests/Shop.Tests --vg-fail-on-flaky
```

The test is published as failed with `FlakyTestException`. Its message is `Passed on attempt 2 of 3. --vg-fail-on-flaky fails a test that passed only after a failed attempt.`, and the record of the last failed attempt follows it. The failure of that attempt is the inner exception. Every report then shows a failed test, `dotnet test` included, and the run exits with 2. The failure file keeps each failed attempt, as before. With `--retry-failed-tests`, a test that the option failed runs again in a new process, passes there and is flaky again, so it fails again. Do not combine the two.

`test/VerificationGlue.Tests.Specs/FlakySpecs.cs` checks these rules.

[Track flaky tests and quarantine a test](track-flaky-tests.md) keeps the result of each test across runs with `--vg-history`, and keeps a known failure from failing the run with `--vg-quarantine`.

## Retries in a new process

Each attempt of the [MTP Retry extension](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-retry) runs in a new process. A retried test gets new static state, new scopes and a new container, and each attempt disposes its own. [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md#retry-one-test-in-process) says when to use it and when `[Retry]`.

`test/VerificationGlue.Tests.Specs/LifecycleSpecs.cs` checks each rule on this page against `test/VerificationGlue.Tests.Fixture`.

## Next

- [Skip a test](skip-a-test.md)
- [Containers and scopes](containers-and-scopes.md)
- [Parameters and where they come from](test-parameters.md)
- [Scheduling groups and resources](scheduling-groups-and-resources.md)
- [Extending VerificationGlue.Tests](extending.md)
