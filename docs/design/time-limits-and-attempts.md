# Time limits and attempts in VerificationGlue.Tests

Status: design. Parent: [tests.md](tests.md). Issues: ipjohnson/VerificationGlue#256 (a time limit for one test) and ipjohnson/VerificationGlue#266 (retry or repeat one test in process).

`[TimeLimit]` fails a test that runs past its limit, and the run goes on. `[Retry]` runs a failed test again in the same process, and `[Repeat]` runs a test a set number of times. Each attempt is its own test scope with its own container, mocks and `Check` failures. Each attempt is published under the test's UID with MTP's `RetryAttemptProperty`, so TRX, the exit code and the MTP Retry extension see one result per test. Every cleanup step of the test runs after a timeout and between attempts.

## What the user gets

```csharp
[assembly: TimeLimit(30_000)]

public partial class PaymentTests
{
    [VerifyTest]
    [TimeLimit(2_000)]
    public async Task Authorises(PaymentClient client, CancellationToken cancellationToken)
    {
        var result = await client.AuthoriseAsync(100m, cancellationToken);
        result.Approved.Should().BeTrue();
    }

    [VerifyTest]
    [Retry(2)]
    public async Task Reads_the_sandbox_rate(RateFeed feed) => (await feed.RateAsync("GBP")).Should().BePositive();

    [VerifyTest]
    [Repeat(20)]
    public void Orders_lines_by_number(Basket basket) => basket.Lines.Should().Equal(basket.Lines.OrderBy(line => line.Number));
}
```

- `Authorises` fails when it runs for more than 2 seconds. Every other test of the assembly has 30 seconds.
- `Reads_the_sandbox_rate` runs up to three times. It passes when one attempt passes.
- `Orders_lines_by_number` runs 20 times. It fails when any attempt fails.

## The attributes

| Attribute | Placement | Meaning |
|---|---|---|
| `[TimeLimit(int milliseconds)]` | Assembly, class, method | The time limit for each attempt of each test. `0` means no limit. |
| `[Retry(int count)]` | Assembly, class, method | After a failed attempt, run the test again, up to `count` more times. `Delay` sets the milliseconds to wait between attempts. |
| `[Repeat(int count)]` | Assembly, class, method | Run the test `count` times in all. Stop at the first failed attempt. |

Each attribute is single-valued, so the method's wins over the class's, and the class's over the assembly's, as [tests.md](tests.md#attributes) gives for every single-valued attribute. `[Retry]` and `[Repeat]` count as one setting for this rule. A method with `[Repeat(20)]` in a class with `[Retry(2)]` repeats and does not retry. `[Retry(0)]` and `[Repeat(1)]` turn off the setting of a wider level.

`[Retry]` counts as `--retry-failed-tests` does. `[Retry(2)]` and `--retry-failed-tests 2` both mean at most two more runs after the first.

The generator writes the narrowest limit and attempt setting into the test's `TestDescriptor`, as it does for the schedule group. The runner reads no attribute to find them. A new analyzer reports, with the next free VGT ID, a negative `[TimeLimit]`, `[Retry]` or `Delay`, a `[Repeat]` below 1, and `[Retry]` with `[Repeat]` on the same method, class or assembly.

The names avoid `Timeout`, which xunit, NUnit and MSTest use, so a project in the middle of a migration does not get CS0104 for the attribute. `Retry` and `Repeat` match NUnit, MSTest and TUnit, because no shorter name says what they do. A project that imports NUnit or MSTest beside VerificationGlue.Tests needs a `using` alias for them. The [migration guide from xunit](../guide/migrate-from-xunit.md) shows it when the feature ships.

## Time limits

### What a limit covers

The limit covers the test's own setup and its body. It does not cover the class and assembly scopes, or cleanup.

```mermaid
flowchart TD
    subgraph shared[Not timed]
        A["Assembly and class scopes, shared containers"]
    end
    subgraph timed[Timed by the limit]
        T["Test scope, Context skip conditions, OnCreatedAsync"] --> M["Mocks and overrides"] --> B["Test container, Services skip conditions"] --> W["Middleware enters"] --> R["Class created, parameters resolved"] --> X["Test runs"]
    end
    subgraph cleanup[Cleanup, not timed]
        D["Runner-owned instance disposed"] --> E["Middleware leaves"] --> L["OnDisposingAsync"] --> C["Test container disposed"] --> P["Check failures, result"]
    end
    shared --> timed --> cleanup
```

- The clock starts when the runner creates the test scope.
- The clock stops when the body returns or throws.
- A class or assembly scope, and a class or assembly container, belongs to every test that uses it. The first test to need one would pay for it alone. So the clock does not run while the test waits in `ClassScopeAsync` or `SharedContainerAsync`. The runner starts the limit's timer again with the time that is left. A hung class scope is a case for MTP's `--timeout`.
- Cleanup is not timed when the test ends before its limit. A slow `DisposeAsync` does not make a test fail.

The narrowest limit applies to each attempt on its own. Each data row is its own test, so a method's limit applies to each row on its own. A limit for one row waits on the row properties of ipjohnson/VerificationGlue#268. When they come, a row's limit is narrower than the method's.

### At the limit

1. The runner cancels the test's token.
2. It waits up to 2 seconds for the timed step to return or throw.
3. It records a `TestTimeLimitException` as the test's first failure and goes on with cleanup.

The test's token is a linked token. It is cancelled when the run is cancelled or when the test's limit passes. `TestContext.CancellationToken`, the test scope's `TestScope.CancellationToken`, the `TestContainerContext.CancellationToken` of the test's container and a `CancellationToken` parameter all receive it. A class or assembly scope keeps the run's token. `TestContext.TimeLimit` gives the limit as a `TimeSpan?`, or null when there is none.

The message names the limit and where it came from:

```text
The test ran past its time limit of 2000 ms, set by [TimeLimit] on Shop.PaymentTests.Authorises.
```

When the limit comes from the command line, the message ends with `set by --vg-time-limit`.

The runner drops an `OperationCanceledException` that the body throws on the test's token after the limit, because the timeout failure already says why the test ended. Every other failure stays, in the order it happened, after the timeout. A `Check` that failed before the limit is still reported. A skip after the limit is dropped, because a failure beats a skip.

A timeout during setup ends setup as a cancellation does today. Cleanup disposes what setup created and nothing more. When a test container's build returns after the limit, the runner disposes that container when it arrives and records a failure from its disposal.

When the run is cancelled before the limit, the run's cancellation rules in [tests.md](tests.md#scopes) apply, and the test is not reported as timed out.

### Code that ignores cancellation

The runner never aborts a thread. .NET cannot abort one, and a thread stopped at a random point leaves locks and state broken.

A test with a limit runs its timed steps on a thread pool task. The runner waits for that task or for the limit, whichever comes first. A synchronous body that blocks therefore does not block the runner. A test without a limit runs as it does today.

When the timed step has not stopped 2 seconds after the limit, the runner leaves it running and goes on. The test's result says so:

```text
The test ran past its time limit of 2000 ms, set by [TimeLimit] on Shop.PaymentTests.Authorises.

Its code did not stop within 2 s of the limit, so it is still running. It can change state that later tests use. Pass TestContext.CancellationToken to the code it waits on, or run the test in a process of its own.
```

The runner keeps each task it left running:

- When such a task later throws, the runner writes the exception to the MTP output device under the test's UID. The test's result is already published, so the failure is not in it.
- Output that the task writes after the result is published is not in the result.
- A `Check` that the task makes after the test's `VerifyScope` ended throws its `VerifyException` into that task, as `Check` does outside a scope.
- `CloseTestSessionAsync` writes the UIDs of the tasks still running to the output device. They end with the process.

A test whose code ignores the token should run in a child process, which ipjohnson/VerificationGlue#242 proposes. Ending that process stops the code. This design does not depend on it.

### Cleanup after a timeout

Every cleanup step runs after a timeout, in the order of [the test lifecycle](../guide/test-lifecycle.md#scopes):

1. The runner disposes the test class instance it created.
2. Middleware leaves. The runner's innermost `next` throws the `TestTimeLimitException` at the limit, so middleware sees the failure pass through, as it sees any failure.
3. Each test-scope listener's `OnDisposingAsync` runs, newest first.
4. The test's container is disposed. A mock passed in as an override is not disposed, as for any test.
5. The test's `VerifyScope` ends, and its `Check` failures are added.
6. The result is published.
7. When this was the class's last selected test, `CompleteAsync` disposes the class scope.

A step can wait on the timed code, such as a `DisposeAsync` that waits for a request the body started. So after a timeout the runner waits for each cleanup step for the larger of the test's limit and 2 seconds. A step that has not finished by then is left running and recorded as a failure that names the step, and the next step runs. This is the only case in which a cleanup step is timed.

The runner runs cleanup even while the timed code is still running. A disposed container can make that code throw `ObjectDisposedException`. The runner prefers that to a container that holds a database, a port or a host for the rest of the run.

Later tests run as usual. A test that times out does not stop the class or the run.

### The result, the terminal and TRX

A timed-out test is published with `TimeoutTestNodeStateProperty`, with the `TestTimeLimitException` and the message above. More than one failure is reported as one `TestFailuresException`, as today, with the timeout first. The pinned MTP 3.0.0-preview.26566.9 has this state, and it is not marked `TPEXP`.

The TRX extension of that version writes a timed-out result with the outcome `Failed`. It counts it in the `timeout` attribute of `Counters` and not in `failed` or `executed`. A CI job that reads `executed` from the TRX file must add `timeout`. The CI guide says so when the feature ships.

The Retry extension runs a timed-out test again, as it does a failed one.

### A debugger

When `Debugger.IsAttached` is true as a test starts, the runner applies no limit to it. It writes one line to the test's output, such as `The time limit of 2000 ms was not applied because a debugger is attached.` A test stopped at a breakpoint would otherwise fail, which microsoft/testfx#291 asked to avoid.

### A default from the command line

`--vg-time-limit <duration>` sets the limit of each test that has no `[TimeLimit]` at any level. It takes the format of MTP's `--timeout`, such as `90s` or `2m`. A `[TimeLimit]` at any level wins over it. A value that does not parse fails the run with exit code 5 before any test runs, as `--vg-filter` does.

## Attempts

### What each attempt gets

An attempt is one run of the test through its test scope. Each attempt gets:

- a new test scope and a new `TestContext`, with `TestContext.Attempt` set to its number from 1 and `TestContext.MaxAttempts` set to the most it can have
- a new `VerifyScope`, so a `Check` failure belongs to the attempt that made it
- new mocks for its `[Mock]` parameters and new overrides
- a new test container, or a new child of the class or assembly container
- new middleware instances from `[Use<T>]`
- a new test class instance
- the full time limit
- its own output

Each attempt asks the `Context` and `Services` skip conditions again, because they run inside the test scope. The runner asks the `None` conditions and `[Skip]` once, before the first attempt.

These are shared by every attempt, because they belong to the class or the assembly:

- the class and assembly scopes and their listeners
- the class and assembly containers
- static state

A flaky test whose cause is shared state should use the MTP Retry extension, which starts a new process.

### When another attempt starts

`[Retry(n)]` starts another attempt when an attempt fails and fewer than `n` retries have run. `[Repeat(n)]` starts another attempt when an attempt passes and fewer than `n` attempts have run.

No other attempt starts after:

- a skip. The test is reported as skipped when no earlier attempt failed, and as failed when one did.
- a timeout whose code did not stop. That code can still change state the next attempt uses. The Retry extension can still run the test in a new process.
- a cancelled run. The running attempt runs its cleanup, and the run's cancellation rules apply.
- a failure while the class or assembly scope is created, or while its container is built. The runner does not try those again, as [tests.md](tests.md#scopes) says.

`Delay` waits after the cleanup of one attempt and before the scope of the next. The wait ends early when the run is cancelled.

### Cleanup between attempts

Every cleanup step of one attempt runs before the next attempt starts:

1. The runner disposes the test class instance it created.
2. Middleware leaves.
3. Each test-scope listener's `OnDisposingAsync` runs, newest first.
4. The attempt's test container, or child container, is disposed.
5. The attempt's `VerifyScope` ends, and its `Check` failures fail the attempt.
6. The attempt's result is published.

The runner does not dispose the class or assembly scope between attempts. It calls `CompleteAsync` once, after the last attempt. A cleanup failure fails the attempt it belongs to, so `[Retry]` can run the test again after it.

For a test that fails its first attempt and passes its second, the lifecycle sample's log would hold these steps:

```text
test scope Second created
test container built with overrides for IClock
middleware entered
test class created
parameter basket resolved from the test container
second test runs
test class disposed
middleware left
test scope Second disposing
test container disposed
test scope Second created
test container built with overrides for IClock
middleware entered
test class created
parameter basket resolved from the test container
second test runs
test class disposed
middleware left
test scope Second disposing
test container disposed
class scope LifecycleTests disposing
class container disposed
```

### Results and TRX

The runner publishes a `TestNodeUpdateMessage` for each attempt, under the test's UID. Each one carries a `RetryAttemptProperty` with the attempt's number. Its `IsSuperseded` is true when another attempt follows. The pinned MTP 3.0.0-preview.26566.9 has this property, and it is not marked `TPEXP`. A test with no `[Retry]` or `[Repeat]` publishes no `RetryAttemptProperty`.

The runner knows whether another attempt follows before it publishes, because the rules above decide it from the attempt's outcome. A superseded message holds that attempt's state, failure, timing and output.

The last attempt's message is the test's result:

- Its state is the state of the last attempt for `[Retry]`. For `[Repeat]` it is failed when an attempt failed.
- Its timing covers the last attempt.
- Its output starts with one line that says how the attempts went, then each earlier attempt's failures, then each attempt's output under its number.

A test that passed on its second attempt has this output:

```text
Passed on attempt 2 of 3.

Attempt 1 failed:
VerifyException: 1 check failed

Check failed: await feed.RateAsync("GBP") > 0m
  await feed.RateAsync("GBP") → 0

Output of attempt 1:
...

Output of attempt 2:
...
```

A test that failed each attempt starts its output with `Failed on each of 3 attempts.`. Its failure is the last attempt's. A repeated test that failed starts it with `Failed on attempt 4 of 20. Attempts 1 to 3 passed.`.

These consumers skip a message whose `IsSuperseded` is true, so each sees one result per test:

- The TRX extension. Its `TrxReportGenerator.ConsumeAsync` checks `IsSupersededRetryAttempt` in the pinned version. The TRX result is the last attempt, with the earlier attempts in its `Output/StdOut`.
- The process exit code.
- The Retry extension. Its `RetryDataConsumer` checks the same in the pinned version.

The property's documentation says that MTP's terminal keeps every message and counts the retried tests. The specs pin the terminal text that the pinned version prints.

### Beside the MTP Retry extension

The two work at different levels and compose.

- `[Retry]` runs again in the same process, for one test, with the class scope, the class container and static state kept.
- `--retry-failed-tests` runs again in a new process, for every test whose last in-process attempt failed, with `--filter-uid`.

A test passes when its last in-process attempt in its last process passes. A test that passes on an in-process retry is not run again by the extension, because the extension reads only the attempt that is not superseded. A test that fails each in-process attempt is run again by the extension, and the new process runs each of its attempts again. `[Retry(2)]` with `--retry-failed-tests 1` can run a test up to six times. The `RetryAttemptProperty` documentation calls the process attempt the major number and `AttemptNumber` the minor one.

The [CI setup guide](../guide/ci-setup-with-trx-and-retries.md) says which to use:

- Use `[Retry]` for a test known to be flaky, such as one that calls a sandbox service. Its other tests do not run again, and it does not pay for a new process.
- Use the extension for a whole run, for a crash or a hang that ends the process, and for flakiness that comes from static or shared state.
- Use `[Repeat]` on a branch to find out whether a test is flaky. With the extension on, a test that fails one of its repeats runs again in a new process, with all its repeats.

### Time limits and attempts together

Each attempt has the full limit. A timed-out attempt is a failed attempt, so `[Retry]` runs the test again when its code stopped. It does not when the code is still running, as [When another attempt starts](#when-another-attempt-starts) says. A test that timed out on each attempt is published with `TimeoutTestNodeStateProperty`.

## Not in this design

- A limit for a class or assembly scope's setup. MTP's `--timeout` ends a run that hangs there.
- A retry only for some exception types. The first version retries any failure. A `Check` failure and a cleanup failure have no exception type the user picks, so a filter would leave them unclear.
- A mark for a known flaky test that reports it without failing the run, as microsoft/testfx#8761 proposes. `[Retry]` keeps such a test from failing the run, and the terminal counts it as retried. A mark that reports without retrying waits on that proposal.
- A factor for every limit, for slow CI machines. `--vg-time-limit` sets a default only.

## Delivery

`[TimeLimit]` is built: the attribute, the descriptor fields, VGT0014 for a negative limit, the linked token, the paused clock, the 2-second wait, the timed cleanup, the tasks left running, `TimeoutTestNodeStateProperty`, `TestContext.TimeLimit`, no limit under a debugger, the lifecycle specs for a time limit and the [lifecycle guide](../guide/test-lifecycle.md#time-limits) section. `[Retry]` and `[Repeat]` are built: the attributes and `Delay`, the descriptor fields `retry`, `retryDelay` and `repeat`, VGT0015, a new test scope and container for each attempt, the rules for when another attempt starts, `RetryAttemptProperty` on each attempt, the result's output, `TestContext.Attempt` and `TestContext.MaxAttempts`, the lifecycle specs for attempts, the [lifecycle guide](../guide/test-lifecycle.md#retry-or-repeat-a-test-in-process) section and the [CI guide](../guide/ci-setup-with-trx-and-retries.md#retry-one-test-in-process) section. `--vg-time-limit` and the hardening cases are not built yet. The migration guide from xunit needs no `using` alias, because it already tells a project to reference no other test framework.

- [ ] `TimeLimitAttribute`, `RetryAttribute` and `RepeatAttribute`, the descriptor fields the generator writes, and the analyzer with its diagnostic page.
- [ ] The linked token, the clock that stops while the test waits for a shared scope, the thread pool task for a test with a limit, the 2-second wait at the limit, the timed cleanup after a timeout, and the tasks left running.
- [ ] `TimeoutTestNodeStateProperty` for a timed-out test, and `RetryAttemptProperty` on each attempt.
- [ ] `--vg-time-limit`, and no limit when a debugger is attached.
- [ ] `TestContext.TimeLimit`, `TestContext.Attempt` and `TestContext.MaxAttempts`.
- [ ] Lifecycle specs, in `test/VerificationGlue.Tests.Specs/LifecycleSpecs.cs` against `test/VerificationGlue.Tests.Fixture`:
  - an async test whose token is cancelled at its limit, and the next test runs
  - a synchronous test that blocks, whose result says its code is still running, and the next test runs
  - each cleanup step of the [list above](#cleanup-after-a-timeout) after a timeout, with a failure injected at each step
  - a cleanup step that hangs after a timeout, and the next step runs
  - a test that fails once and then passes, reported as passed, with the attempts in its output and two container builds and disposals in the log
  - `[Retry]` and `[Repeat]` on a class and on the assembly
  - a TRX file with one result per test, and a `timeout` counter
  - `[Retry]` with `--retry-failed-tests`, where a test that passes on an in-process retry is not run in a new process
- [ ] Hardening cases in `test/Hardening.Lifecycle.Specs` that inject a timeout at each step, as they inject a cancellation today.
- [ ] Pages: sections in [the test lifecycle](../guide/test-lifecycle.md) and [CI setup with TRX and retries](../guide/ci-setup-with-trx-and-retries.md), the diagnostic page, and `src/VerificationGlue.Tests/llms.txt`.
