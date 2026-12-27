# Empty and flaky tests in VerificationGlue.Tests

Status: design, 2026-12-07. Parent: parts 1 and 5 of [Goal 3 of the next star](../next-star.md#goal-3-proof-that-a-suite-is-good). Issue: ipjohnson/VerificationGlue#362. Companions: [failure-record.md](failure-record.md), whose output for a coding agent this page extends, and [time-limits-and-attempts.md](time-limits-and-attempts.md), which defines attempts. Evidence: `spikes/flaky-reports` and the code of the packages listed under [Evidence](#evidence).

A test that passed and ran no check is marked in its result, and a build warning names a test whose code holds no check. Our checks already report each run to `CheckReports.Listener`, so the runner sets a listener for each test and needs no reference from `VerificationGlue` to it. The mocks get a hook of the same shape. The warning reads the test's body and the methods of its project that the body calls. It cannot see a check in another project, behind a delegate or in a test's setup, and it cannot tell whether the check runs.

A test that fails and then passes is flaky. The runner already publishes it in the form that Microsoft.Testing.Platform (MTP) defines for a flaky test, and that form reaches the MTP terminal, TRX and the GitHub Actions and Azure DevOps report extensions. `dotnet test` on .NET SDK 10.0.403 counts the failed attempt as a failure, because the SDK skips the two fields that mark it. That is the cause of #362. The SDK reserves the fields and does not read them yet. The runner keeps publishing each attempt, and the fix belongs in the SDK.

This design adds `--vg-fail-on-flaky`, which fails a flaky test, a history file under `--vg-history`, and a quarantine list under `--vg-quarantine`. The GitHub Actions extension keeps a history of its own, and our results feed it. It runs only on GitHub Actions and cannot keep a known flaky test from failing the build, so the runner keeps its own.

## What the user gets

```csharp
public partial class StartupTests
{
    [VerifyTest]
    public async Task Starts(AppHost host) => await host.StartAsync();

    [VerifyTest]
    [AllowNoChecks]
    public async Task Starts_without_configuration(AppHost host) => await host.StartAsync();
}

public partial class RateTests
{
    [VerifyTest]
    [Retry(2)]
    public async Task Reads_the_sandbox_rate(RateFeed feed) => (await feed.RateAsync("GBP")).Should().BePositive();
}
```

The build reports:

```text
StartupTests.cs(4,23): warning VGT0021: Starts makes no check. A test that makes no check passes when the code returns a wrong value. Add a check, or add [AllowNoChecks] when the test checks only that the code does not throw.
```

A run with the history file and the quarantine list:

```sh
dotnet test --vg-history=test-history --vg-quarantine quarantine.txt --vg-fail-on-flaky
```

- `Starts` passes. Its result's output starts with `Ran no check.`, and the run ends with a warning that names it.
- `Starts_without_configuration` passes with no mark.
- `Reads_the_sandbox_rate` passes on its second attempt. It is flaky, so `--vg-fail-on-flaky` fails it, unless `quarantine.txt` lists it.
- `test-history/Shop.Tests.net10.0.json` gets one more run, with a `.` for each test that passed, an `f` for `Reads_the_sandbox_rate`, and the number of checks each test ran.

## Part 1: checks that observe nothing

### How a check tells the runner it ran

`VerificationGlue` already has the hook. `CheckReports.Listener` is an `AsyncLocal<ICheckListener?>` in `src/VerificationGlue/CheckReports.cs`, shipped in its public API and marked `[EditorBrowsable(Never)]`. Each of our checks calls `ICheckListener.CheckRan(file, line)` on the listener of its async flow, whether it passes or fails:

- A fluent check reports when `Should()` is called, through the `ShouldSite` constructor in `src/VerificationGlue/Fluent/FluentFailure.cs`. The calls after `Should()` only read the subject.
- A check that runs code, such as `Should().Throw()` or `Throws`, reports after the code ran.
- `VerifyEquivalent`, `CheckEquivalent`, `VerifySnapshot`, `CheckSnapshot`, `Single`, `Is`, `IsExactly`, `NotNull` and `Fail` report through `VerifyFailure` and `Snapshots`.

No runner sets the listener today. The runner references `VerificationGlue`, and `VerificationGlue` references nothing of the runner. The runner owns the listener and `VerificationGlue` owns the interface, so the dependency stays one way. With no listener, a check costs one `AsyncLocal` read, as [fluent-checks.md](fluent-checks.md) records. A check under xunit, NUnit, MSTest or TUnit therefore pays that read and nothing more.

`VerificationGlue.Mocks` references neither `VerificationGlue` nor the runner, and must not, because a project that uses only the mocks would then build `VerificationGlue`'s generator and analyzers. So the mocks get a hook of the same shape in their own namespace:

```csharp
namespace VerificationGlue.Mocks;

[EditorBrowsable(EditorBrowsableState.Never)]
public interface ICallCheckListener
{
    void CallCheckRan();
}

[EditorBrowsable(EditorBrowsableState.Never)]
public static class CallCheckReports
{
    public static ICallCheckListener? Listener { get; set; }
}
```

A call check reports when it runs, before it compares, so a failed call check counts too:

- `Received()`, `Received(count)`, `DidNotReceive()`, `ReceivedWithAnyArgs()` and `DidNotReceiveWithAnyArgs()` report when the call after them reaches the pending check in `MockAdapter`.
- `Received.InOrder` reports once, before it compares the calls of its block.

A call check takes no caller file or line, so `CallCheckRan` has no parameters. The runner needs only the count.

Three other channels were weighed:

- A `System.Diagnostics.Metrics` counter that both libraries add to and the runner hears with a `MeterListener`. It would need no new public type, and any library could publish to the same meter name. It was not taken because `CheckReports` already ships and the failure record documents it, and because a counter that other tools can export makes the count look like a metric of the code under test.
- A count on `VerifyScope`, which the runner opens for each attempt. It covers `VerificationGlue` only, and the mocks would still need their own hook.
- A reference from the mocks to `VerificationGlue`. It adds `VerificationGlue`'s generator and analyzers to the build of every project that uses the mocks, which principle 10 of the next star rules out.

### What the runner counts

For each attempt, the runner creates one counter that implements both listener interfaces. It sets both listeners on the attempt's flow just before it calls the test method, after it created the test class and ran `IAsyncInitializer.InitializeAsync`. It clears them when the method returns or throws.

- A check in the test method counts, with every check in a method it calls or awaits and in a task it starts. The listeners flow with the `ExecutionContext`.
- A check in the class constructor, `InitializeAsync`, middleware, a test scope listener, a class or assembly scope, a container or cleanup does not count. Each of those runs for every test of its class or assembly, so a check there says nothing about what this test observed.
- The runner's own checks report nothing: unused setups and a container's `IChecksAtTestEnd`.
- A test with `[OwnProcess]` counts in its child process. The child's `result` line carries the count as a new `checks` field of `ChildReport`.
- Each attempt counts on its own. The result uses the count of its last attempt, the attempt that [time-limits-and-attempts.md](time-limits-and-attempts.md) makes the test's result.
- Each data row is its own test and has its own count.

### The mark in the result

A test is marked when its result is passed and its last attempt ran no check. A failed or skipped test is not marked, because its failure or its skip is what a reader needs.

- **The result.** The output of the result starts with the line `Ran no check.`. When the test has attempts, the line comes after the line that says how the attempts went. TRX shows it as the first line of `Output/StdOut`.
- **The end of the run.** The runner writes one warning through the output device: `2 tests passed and ran no check: StartupTests.Starts, OrderTests.Opens.` It names up to 20 tests and then says how many more. The MTP terminal prints it in a direct run. Under `dotnet test` the test app forwards a warning to the SDK only when the SDK accepts display messages. .NET SDK 11.0.100-preview.7 accepts them, and 10.0.403 does not, so the line is lost there.
- **The output for a coding agent.** The summary line gets `, 2 ran no check` at its end when the count is not zero, as it gets `, 1 scope failed to dispose`. No line is printed for each test, because the output for an agent lists what failed.
- **The history file.** Each test's entry holds the number of checks its last attempt ran, as [The history file](#the-history-file) says. The suite report of part 6 reads the tests with no check from there.

The mark does not fail the test. A test that passes without a check can be a deliberate smoke test, and the runtime cannot tell. A run option that fails such a test is not in this design. It would fail every test of a project that checks with another library, as the next section says.

### What the runtime count cannot see

- **Checks of other libraries.** FluentAssertions, Shouldly, xunit's `Assert`, NUnit, MSTest, NSubstitute and Moq do not report to our hooks. A test that checks only with one of them would be marked. So the mark is off in a test assembly that references one of them, for each test. The generator knows the references at build time and writes one flag for the assembly. The build warning still runs there, because it recognises their calls. A project that moves off one of them gets the mark when the reference goes.
- **Flows that drop the `ExecutionContext`.** A check on a thread from `ThreadPool.UnsafeQueueUserWorkItem`, in a callback that was registered before the test started, or under `ExecutionContext.SuppressFlow` does not reach the listener. The test is marked although it checked.
- **Checks of other code that throws.** A call to a `[CountsAsCheck]` helper, to CsCheck's `Sample` with a `bool` predicate, or to a helper that VGT0021 counts by its name reports nothing to the hook. The generator reads the test's body and the methods of its project that the body calls, as VGT0021 does. When they call such a check and make no check of `VerificationGlue` or `VerificationGlue.Mocks`, it writes `allowNoChecks` true for the test, so the test is not marked. A test that also makes one of our checks is marked by its count.
- **Checks after the test method returned.** A check in a task that the test started and did not await counts only when it runs before the runner reads the count.
- **Processes the test starts.** A check in a process that the test starts itself is not counted. `[OwnProcess]` is counted, as above.

### The build warning

VGT0021 is a warning on a `[VerifyTest]` method that makes no check. It lives in its own analyzer, `NoCheckAnalyzer` in `src/VerificationGlue.Tests.Generator`, so that a project that sets its severity to `none` in `.editorconfig` does not run it at all, and so that its cost can be measured alone.

It counts a call as a check when the call is one of these:

- a method of `ShouldExtensions`, `VerifySyntax` or `VerifyFailure` in `VerificationGlue`, except `Allocated` and `AllocatedAsync`, which measure and do not check
- `Received`, `DidNotReceive`, `ReceivedWithAnyArgs`, `DidNotReceiveWithAnyArgs` and `Received.InOrder` in `VerificationGlue.Mocks`
- a method of `Xunit.Assert`, `NUnit.Framework.Assert`, `NUnit.Framework.Legacy.ClassicAssert`, `Microsoft.VisualStudio.TestTools.UnitTesting.Assert`, `CollectionAssert` or `StringAssert`, any method in the `FluentAssertions` or `Shouldly` namespaces, NSubstitute's `Received` family, or Moq's `Verify` family
- a method whose name starts with `Assert`, `Verify`, `Check`, `Expect` or `Should`, so that a helper such as `AssertTotal(order)` counts with no attribute
- a method with `[CountsAsCheck]` from `VerificationGlue.Tests`, for a helper that throws when its check fails and has another name, in this project or another
- `Check.Sample` or `Check.SampleOne` of the `CsCheck` namespace whose predicate returns `bool`, because CsCheck throws when the predicate returns false. The overloads that take an `Action` are not a check, because the action's body is read where it is written.
- a method of the same compilation whose body makes such a call, at any depth

The analyzer reads the body of each method of the compilation once, records whether it makes a check and which methods of the compilation it calls, and decides each test at the end of the compilation. VGT0001 reports at the end of the compilation in the same way.

What it sees:

- every call in the test method's body, including the calls inside a lambda or a local function in it
- every method of the same project that the body reaches through calls

What it cannot see:

- **Whether the check runs.** A check behind an `if` that is never true, or in a loop with no items, counts. The runtime mark catches that case.
- **Other projects.** A helper in a referenced project or package is not read. A check in it counts only when the helper's name or type is in the list above, or it has `[CountsAsCheck]`.
- **Calls it cannot resolve to one body.** A call through a delegate, an interface, an abstract or virtual member, or reflection is not followed. A lambda passed to another method is read where it is written, but the analyzer cannot know whether that method calls it.
- **Setup and cleanup.** Checks in the constructor, `InitializeAsync`, middleware and listeners do not count, as at run time.
- **Generated code.** The analyzer skips generated code, as `TestAnalyzer` does.
- **A check written as a `throw`.** `if (total < 0) throw new InvalidOperationException()` is not a check. The fix is a fluent check, or `Fail` when no check fits. A shared helper that throws gets `[CountsAsCheck]`.

### Turning it off

`[AllowNoChecks]` in `VerificationGlue.Tests` turns off both the warning and the mark for an assembly, a class or a test. It has the shape of `[AllowUnusedSetups]` in `VerificationGlue.Mocks`: the attribute nearest the test wins, and `[AllowNoChecks(false)]` turns the check back on below a wider one. The generator writes the nearest value into the test's `TestDescriptor`, as it does for `[Retry]`, so the runner reads no attribute.

A project can also set VGT0021 to `none` in `.editorconfig`. That turns off the warning and leaves the mark.

`[AllowNoChecks]` says that a test checks nothing. A test that checks through a helper that throws does check, so its helper gets `[CountsAsCheck]` instead. Then a test that later loses its call to the helper is reported again.

### Cost

- **Run time.** Each attempt allocates one counter and writes two `AsyncLocal` values. Each check adds an interface call and an `Interlocked.Increment` to the `AsyncLocal` read it already pays. Not measured yet. The delivery measures a passing fluent check with and without a listener, beside the figures of [fluent-checks.md](fluent-checks.md).
- **Build time.** No code is generated. The generator adds one assembly-level flag, for the references of other check libraries. The analyzer reads each method body of the test project once. The budget is 0.5 CPU seconds added to a cold build at the scale of principle 6 of the north star, 10,000 tests with 10 checks each, measured by `test/ColdBuild` with VGT0021 on and set to `none`. When the measure is over budget, the analyzer reads the test's own body and stops following calls. The generator reads the bodies a second time, for each test whose `allowNoChecks` is not already true, to find a check that the runner cannot count. It reads each method once for each compilation. It binds one call at a time with nullable analysis off and stops at the first check that the runner counts, because binding whole bodies with nullable analysis took 8.4 s of a 14 s compile of a project of 3,334 tests (#593).

## Part 5: flaky as an outcome

### What flaky means

A test is flaky in a run when its result is passed and an earlier attempt of it in the same run failed. The earlier attempt is one of these:

- an attempt of `[Retry]` in the same process, published with `RetryAttemptProperty` and `IsSuperseded` set
- a run of the test app that the MTP Retry extension started earlier, when `--retry-failed-tests` runs the test again. The extension sets `TESTINGPLATFORM_DOTNETTEST_ATTEMPTNUMBER` in each new process, and it runs again only the tests that failed. So a test that passes in a process whose number is above 1 failed in an earlier one.

A test under `[Repeat]` is failed when one attempt failed, so it is never flaky in its own process. A test whose last attempt skipped after a failed attempt is failed, as [time-limits-and-attempts.md](time-limits-and-attempts.md) says.

### How a flaky result reaches each consumer

The runner publishes each attempt under the test's UID with `RetryAttemptProperty`, and the last attempt is the result. MTP 2.5.3 has no state for a flaky test. The XML documentation of `RetryAttemptProperty` in MTP 2.5.3 makes this form the way to report one: consumers that want one row per test skip a superseded message, and consumers that want the history keep it. So the runner changes nothing in what it publishes for a flaky test.

| Consumer | What it shows for a flaky test | Source |
|---|---|---|
| MTP terminal, direct run | `failed (try 1)` with the attempt's record, then the pass. The summary says `Passed!`, `flaky: 1 (passed after retry)` and lists the test under `Flaky tests:`. Exit code 0. | Run in `spikes/flaky-reports`, and ipjohnson/VerificationGlue#362 |
| TRX | One `Passed` row. Its `Output/StdOut` starts with `Passed on attempt 2 of 3.` and lists each failed attempt. | `TrxReportGenerator` skips a superseded message. The [attempts design](time-limits-and-attempts.md#results-and-trx) has the output. |
| Process exit code | 0 | `TestApplicationResult` skips a superseded message |
| MTP Retry extension | Does not run the test again | `RetryDataConsumer` skips a superseded message |
| GitHub Actions report 2.5.3 | Counts the test as flaky in the step summary and in its history file | Run in `spikes/flaky-reports` |
| Azure DevOps report 2.5.3 | Skips the superseded attempt in its annotations. Its results publisher folds the attempts of a test into sub-results of one result. | Read from the package, not run |
| Output for a coding agent | `FLAKY   Reads_the_sandbox_rate  passed on attempt 2 of 3`, and the summary counts it as flaky | [failure-record.md](failure-record.md#attempts) |
| `dotnet test`, SDK 10.0.403 | `failed Reads_the_sandbox_rate`, then the pass. The summary says `Failed!` with `total: 2` and `failed: 1`. Exit code 0. | Run in `spikes/flaky-reports` |

TRX has outcomes such as `Inconclusive` and `Warning`, but the TRX writer of MTP 2.5.3 writes only `Passed`, `Failed` and `NotExecuted`. So TRX cannot carry a flaky outcome. The first line of the output is the mark, and its text is stable: `Passed on attempt <n> of <max>.` A spec pins it. The runner adds no `TestMetadataProperty`, because the TRX writer puts metadata on the test definition and an IDE shows it as a trait of the test.

A test that passed in a later process of the Retry extension gets the first line `Passed when --retry-failed-tests ran it again, in process <n>.`. The runner reads `n` from `TESTINGPLATFORM_DOTNETTEST_ATTEMPTNUMBER`.

### The cause of #362

`dotnet test` talks to the test app over a named pipe. MTP 2.5.3's `DotnetTestDataConsumer` writes each test result with the field `RetryAttemptNumber` and the field `IsSuperseded`, field IDs 9 and 10 of a passed result and 12 and 13 of a failed one. The `TestResultMessagesSerializer` of .NET SDK 10.0.403 knows field IDs 1 to 8 of a passed result and 1 to 9 of a failed one, and skips the others as unknown fields. Its `TestApplicationHandler` then passes each message to the SDK's terminal reporter as a completed test. The reporter counts the superseded failure, prints `failed` for it and says `Failed!`. The SDK's exit code comes from the test app's process, which skipped the superseded message, so it is 0.

So MTP sends the mark and the SDK drops it. It is not a defect of the runner or of MTP. .NET SDK 11.0.100-preview.7 has the same field list. On `main` of dotnet/sdk at commit `0dab5eb`, `eng/vendored-files.json` says the SDK reserves `RetryAttemptNumber` and `IsSuperseded` "so newer peers can send them without conflicting ids", and "does not consume that metadata until its serializers and retry model support framework-level retry attempts". The gap is known to the SDK team and has no fix planned in a release yet.

No state lets the runner keep the superseded attempt from `dotnet test` and give it to the other consumers. `DotnetTestDataConsumer` forwards every state that ends a test, and every consumer in the test app gets the same message.

The runner could publish no superseded attempt under `dotnet test`. It knows it runs there, because MTP's built-in option `--dotnet-test-pipe` is set. Its output for a coding agent already works that way. The spike shows the cost: with no superseded attempt, the GitHub Actions extension records the test as passed and not flaky, and its history loses the test. The report extensions are the main way a team sees flaky tests in CI, and in CI they run under `dotnet test`.

Decision:

1. The runner keeps publishing each attempt under `dotnet test`. The exit code, TRX, the Retry extension and the report extensions stay right, and only the SDK's summary text is wrong.
2. Under `dotnet test`, the runner writes one warning for each flaky test through the output device: `Reads_the_sandbox_rate passed on attempt 2 of 3. dotnet test counts its failed attempt as a failure; the exit code does not.` An SDK that accepts display messages prints it. SDK 10.0.403 drops it.
3. The owner reports the gap to dotnet/sdk, with `samples/TestsTimeLimits` as the reproduction and a request to read the reserved fields. That is outside this repository, so this design does not do it.
4. The [lifecycle guide](../guide/test-lifecycle.md) and the [CI guide](../guide/ci-setup-with-trx-and-retries.md) say what `dotnet test` prints for a flaky test and that the exit code is right.

[Open decisions](#open-decisions) records the other choice.

### Failing a run on a flaky test

`--vg-fail-on-flaky` publishes a flaky test's result as failed. Its exception is `FlakyTestException` with the message `Passed on attempt 2 of 3. --vg-fail-on-flaky fails a test that passed only after a failed attempt.`, and the failure of the last failed attempt as its inner exception. The explanation is the record of that attempt, so the terminal shows which check failed. The JSON file of the failure record holds each failed attempt, as today.

Every consumer then sees a failed test with no new support: the terminal, TRX, `dotnet test`, the exit code and the report extensions.

A run failure was the other way. A test framework can fail a run by returning `CloseTestSessionResult` with `IsSuccess` false, which gives exit code 10. It keeps the test passed in TRX. It was not taken because `dotnet test` on SDK 10.0.403 does not show the reason, so a user sees exit code 10 and no message, and because the MTP Retry extension treats an exit code other than 0 or 2 as an error and stops.

With the Retry extension on, a test that `--vg-fail-on-flaky` failed runs again in a new process. There it passes in a process whose number is above 1, so it is flaky again and fails again. That is the intent: the option fails each test that needed a second attempt, and a team that sets it does not combine it with `--retry-failed-tests`.

A test on the quarantine list is not failed by the option.

### The history file

`--vg-history <directory>` makes the runner read and write one history file for the test assembly and target framework in that directory, such as `test-history/Shop.Tests.net10.0.json`. Each test assembly writes its own file, so the assemblies of one `dotnet test` run do not wait on each other.

```json
{
  "format": 1,
  "assembly": "Shop.Tests",
  "framework": "net10.0",
  "runs": [
    { "start": "2026-12-05T09:12:44Z", "commit": "0718862", "selected": "all" },
    { "start": "2026-12-06T14:03:10Z", "commit": "f7589b9", "selected": "filter" },
    { "start": "2026-12-07T08:30:02Z", "commit": "cf4c82c", "selected": "all", "processes": 2 }
  ],
  "tests": {
    "Shop.OrderTests.Adds_a_line()": { "results": "...", "checks": 3, "ms": 4 },
    "Shop.RateTests.Reads_the_sandbox_rate()": { "results": ".-f", "checks": 1, "ms": 59 },
    "Shop.StartupTests.Starts()": { "results": "...", "checks": 0, "ms": 210 }
  }
}
```

- `runs` lists the runs it holds, oldest first. `start` is the UTC time the session started. `commit` comes from `GITHUB_SHA`, `BUILD_SOURCEVERSION` or `CI_COMMIT_SHA`, and is left out when none is set. `selected` is `filter` when a filter chose the tests, so a reader knows why a test did not run. `processes` is the number of processes of the Retry extension, and is left out when it is 1.
- `tests` has one entry for each test UID, in ordinal order. `results` has one character for each run in `runs`, in the same order:

  | Character | The test in that run |
  |---|---|
  | `.` | passed |
  | `f` | flaky |
  | `F` | failed, timed out or ended with an error |
  | `s` | skipped |
  | `-` | did not run |

- `checks` is the number of checks of the last attempt in the latest run that ran the test. `ms` is its duration in milliseconds.
- The file keeps the last 100 runs. When a run is added to a full file, the oldest run and the first character of each `results` go. A test that did not run in any of the 100 runs leaves the file.
- A quarantined test's `results` holds what happened, such as `F`. The quarantine list is policy, and the history records the code.
- The runner writes the file once, when the session closes. It takes a lock on `<file>.lock`, reads the file, adds the run and replaces the file through a temporary file. When it cannot take the lock within 10 seconds, or when the file does not parse, it writes a warning and leaves the file as it is. A history never fails a run.
- A process of the Retry extension whose number is above 1 changes the latest run instead of adding one. It turns the `F` of a test that now passes into `f`, and adds 1 to `processes`.
- A child process of `[OwnProcess]`, discovery and server mode never write the file.

Size: about 200 bytes for each test with a UID of 60 characters, or 2 MB for 10,000 tests.

When the file holds a test's history, the runner adds its flaky rate to the flaky line of the output for a coding agent and to the warning under `dotnet test`: `FLAKY   Reads_the_sandbox_rate  passed on attempt 2 of 3, flaky in 3 of 40 runs`. The rate counts the runs whose character is not `-`. `--vg-fail-on-flaky` does not read the history, so the same run gives the same result on every machine.

The file is not committed to the repository, because every run changes it. CI keeps it between runs. On GitHub Actions a cache with a new key for each run and a prefix to restore from keeps the latest file:

```yaml
- uses: actions/cache@v4
  with:
    path: test-history
    key: test-history-${{ runner.os }}-${{ github.run_id }}
    restore-keys: test-history-${{ runner.os }}-
```

Three other formats were weighed:

- **One JSON line for each test in each run.** It is easy to append and to join, but it grows with runs times tests, and a reader must group it to get a rate. At 10,000 tests and 100 runs it holds a million lines.
- **The GitHub Actions extension's file.** Its types are internal to the extension, it runs only when `GITHUB_ACTIONS` is `true`, it keys a run on `GITHUB_RUN_ID`, and it holds no check count. The spike found that it drops the whole file without a warning when one sample has no `runnerOs`.
- **A file committed to the repository.** Every run would change it, and two branches would conflict on it.

### The quarantine list

`--vg-quarantine <file>` names a text file of tests that may fail without failing the run. The file is committed and reviewed like code.

```text
# The sandbox drops the first request of each process. ipjohnson/Shop#12
Shop.RateTests.Reads_the_sandbox_rate

# Times out on the Windows runners. ipjohnson/Shop#15
Shop.CheckoutTests.*
```

- The file is UTF-8 with one pattern on each line. Whitespace at either end is trimmed, an empty line is skipped, and a line that starts with `#` is a comment.
- `*` matches any run of characters and `?` matches one character. Every other character matches itself, by ordinal comparison, and a pattern matches the whole name.
- A pattern matches a test when it matches the test's UID, such as `Shop.RateTests.Reads_the_sandbox_rate()`, or its namespace, type and method, such as `Shop.RateTests.Reads_the_sandbox_rate`. An exact UID quarantines one data row. A method name quarantines each row of the method.
- The comment lines directly above a pattern, with no empty line between, are its reason.
- A file that does not exist fails the run with exit code 5 before any test runs, as a `--vg-filter` that does not parse does.

The format is the one that the Azure DevOps report extension reads for `--report-azdo-quarantine-file`: one fully qualified name or pattern on each line, with `*` and `?`, and `#` comments. That extension matches the namespace, type and method that `TestMethodIdentifierProperty` gives, which the runner publishes. So one file serves both. The reason is a comment line above the pattern and not after it on the same line, because the extension would read a comment after a pattern as part of it.

What the list does:

- A quarantined test runs as usual, with its attempts.
- When it passes or is flaky, its result is published as it would be without the list. `--vg-fail-on-flaky` does not fail it.
- When it fails, its result is published as skipped, with the reason `Quarantined by quarantine.txt line 4: The sandbox drops the first request of each process. ipjohnson/Shop#12. It failed: VerifyException: 1 check failed`. The output and the failure record's JSON file keep the failure. The exit code is 0 unless another test failed. TRX writes the row as `NotExecuted` with that reason.
- The output for a coding agent prints `QUARANTINED Reads_the_sandbox_rate  failed and is on the quarantine list`, and the summary line counts it as quarantined and not as skipped or failed.
- At the end of the run, the runner writes a warning for each quarantined test that failed. With a history file, it also names each quarantined test whose last 20 runs all passed, so a team can take it off the list.
- The Retry extension does not run a quarantined failure again, because the result is not failed.

MTP has no state for a failure that does not count. Skipped is the only state that the exit code ignores and that does not say the test passed. The Azure DevOps extension's own quarantine only turns an annotation from an error into a warning and adds a build tag. It is a consumer of results, so it cannot change a state, and the exit code stays 2.

A list in a file, not an attribute, because a change to it needs no build, because a bot can edit it, and because one file serves the runner and the Azure DevOps extension.

### Flaky results in the MTP report extensions

Part 5 of Goal 3 says the MTP report extensions already keep a history for Azure DevOps and GitHub Actions, and asks whether our results feed them. They feed the GitHub Actions extension, as the spike shows, and the Azure DevOps extension by its code. Neither does what part 5 asks for on its own.

| Extension, 2.5.3 | History | Flaky | Quarantine | Feeds from our results |
|---|---|---|---|---|
| `Microsoft.Testing.Extensions.GitHubActionsReport` | A JSON file at `--report-gh-history <path>`, which the workflow must download before the run and upload after it. 1 to 90 days, 30 by default. Only when `GITHUB_ACTIONS` is `true`. | A test that passed after a superseded failed attempt, or in a later process of the Retry extension. Listed in the step summary. The failure annotation of a test adds `flaked 2 of 9 prior runs`. | None | Yes. Run in `spikes/flaky-reports`, direct and under `dotnet test`. |
| `Microsoft.Testing.Extensions.AzureDevOpsReport` | No file. `--report-azdo-flaky-history <days>` reads the passed and failed outcomes of earlier runs from the Azure DevOps test results API, by the test's fully qualified name. | A failure rate across runs, added to a failure's annotation. `--report-azdo-demote-known-flaky` turns the annotation of a test that failed in 25% or more of its runs into a warning. | `--report-azdo-quarantine-file`, which turns the annotation into a warning and leaves the exit code | By its code: it reads `TestMethodIdentifierProperty` and `RetryAttemptProperty`, which the runner publishes. Not run, because it needs an Azure DevOps project. |
| `Microsoft.Testing.Extensions.HtmlReport`, and `CtrfReport` and `JUnitReport` 1.0.0-alpha | None across runs. The HTML and CTRF reports keep the attempts of one run. | CTRF writes a `flaky` flag for each test | None | Not checked by a run |

The runner keeps its own history and list for what the extensions do not do: a history on a developer's machine and on any CI, a check count for part 1 and the suite report of part 6, and a quarantine that keeps the exit code at 0. The CI guide shows how to turn on the extension of the team's CI beside them.

## Not in this design

- A run option that fails a test with no check. See [The mark in the result](#the-mark-in-the-result).
- Counting the checks of FluentAssertions, Shouldly, xunit's `Assert` and the others at run time. Each would need a hook in a library we do not own.
- An end date for a quarantined test. The warning for a test whose last 20 runs passed covers the common case.
- A history that is merged across CI jobs. Each job keeps its own file, as the cache key above does with `runner.os`.
- Reporting the SDK gap to dotnet/sdk. The owner does that, as [The cause of #362](#the-cause-of-362) says.
- The suite report of part 6. It reads the history file that this design defines.

## Open decisions

1. **Under `dotnet test`, publish each attempt, or only the result?** Recommended: each attempt, as [The cause of #362](#the-cause-of-362) decides. Publishing only the result makes the SDK's summary right, and the spike shows that the GitHub Actions extension then loses the flaky test from its step summary and its history. Choose the other way if a wrong `Failed!` on a green run costs more than that.
2. **Is the mark off in an assembly that references another check library?** Recommended: yes, as [What the runtime count cannot see](#what-the-runtime-count-cannot-see) says. The other choice marks those tests too, and asks the project to add `[assembly: AllowNoChecks]` while it moves off the library.

## Evidence

Each claim above about code that is not ours comes from the code of the version named here, decompiled with `ilspycmd`, or from a run in `spikes/flaky-reports`.

- `Microsoft.Testing.Platform` 2.5.3: `RetryAttemptProperty`, `DotnetTestDataConsumer`, `TestResultMessagesSerializer`, `DotnetTestPassthroughOutputDevice`, `TestApplicationResult`, the `dotnet-test-pipe` option and exit code 10.
- `Microsoft.Testing.Extensions.TrxReport` 2.5.3: `TrxReportGenerator`, the outcomes and the metadata of `TrxReportEngine`.
- `Microsoft.Testing.Extensions.Retry` 2.5.3: `RetryOrchestrator` and `RetryTestHostRunner`, which sets `TESTINGPLATFORM_DOTNETTEST_ATTEMPTNUMBER`.
- `Microsoft.Testing.Extensions.GitHubActionsReport` 2.5.3, `Microsoft.Testing.Extensions.AzureDevOpsReport` 2.5.3, `Microsoft.Testing.Extensions.HtmlReport` 2.5.3, and `Microsoft.Testing.Extensions.CtrfReport` and `JUnitReport` 1.0.0-alpha.26561.10, from nuget.org.
- `dotnet.dll` of .NET SDK 10.0.403 and 11.0.100-preview.7.26381.103: the field IDs of the test result messages and the display messages.
- `eng/vendored-files.json` and `src/Cli/dotnet/Commands/Test/MTP/IPC/ObjectFieldIds.cs` on `main` of dotnet/sdk at `0dab5eb`.
- `spikes/flaky-reports/run.sh` at `0718862` on macOS arm64, with the output in its README.

Not checked:

- The Azure DevOps extension in an Azure DevOps pipeline.
- Linux and Windows.
- An SDK later than 11.0.100-preview.7, and whether one reads the reserved fields.
- The run-time cost of the listeners and the build-time cost of VGT0021. Both are measured in the delivery.
- How many tests of this repository's specs and samples make no check. The delivery fixes or marks them.

## Delivery

Part 1 is built, except its cost measures and its hardening entries. Part 5 is built, except its hardening entries.

What the build of part 1 changed from the text above:

- The generator writes no separate assembly flag for other check libraries. It folds the flag into each test's `allowNoChecks`: the nearest `[AllowNoChecks]` decides, and with none the value is true when the compilation references one of those libraries. So `[AllowNoChecks(false)]` turns the mark back on in such a project.
- `Microsoft.Playwright` is one of those libraries, because its `Expect` checks do not report to the hook.
- VGT0021 does not report a test that never passes: `[Skip]` is on it or its class, or its body calls `Skip.Test`.
- The warning at the end of the run is not written in the output for a coding agent. Its summary line carries the count.
- After a move from TUnit, ipjohnson/VerificationGlue#538 found two kinds of real check flagged: a CsCheck property with a `bool` predicate tripped VGT0021 and the mark, and a shared helper that throws tripped the mark, or VGT0021 too when its name did not start with `Assert` or another prefix. `[CountsAsCheck]` and the CsCheck rule were added to the warning's list, and the generator ORs a test that checks only through such calls into its `allowNoChecks`, after the nearest `[AllowNoChecks]` decides. So `[AllowNoChecks(false)]` does not mark such a test, because it checked.
- Of this repository, `test/VerificationGlue.Tests.Fixture`, `test/Hardening.Lifecycle.Fixture`, `test/VerificationGlue.Tests.AspNetCore.Fixture` and `test/VerificationGlue.Tests.Playwright.Fixture` set `[assembly: AllowNoChecks]`, because their specs assert exact output. `NoCheckTests` in the first turns it back on. The placeholder tests of `samples/TestsSkipping` and `samples/TestsRunParameters` and of `test/Inventory.Specs` have `[AllowNoChecks]`. The specs whose check is `Snapshot.Match` or a compiled sample disable VGT0021 with a pragma, because the check is in another project.

- [x] `ICallCheckListener` and `CallCheckReports` in `VerificationGlue.Mocks`, reported from the pending check in `MockAdapter` and from `Received.InOrder`, with their public API entries.
- [x] The counter, the listeners set around the test method, the `checks` field of `ChildReport`, the mark in the result's output, the warning at the end of the run, and `, N ran no check` in the agent's summary line.
- [x] `AllowNoChecksAttribute`, its descriptor field, and the assembly flag for other check libraries in the generator.
- [x] `NoCheckAnalyzer` with VGT0021, its page under `docs/diagnostics`, and the release tracking entry.
- [x] The flaky first line for a process of the Retry extension, the warning for each flaky test under `dotnet test`, and `FlakyTestException` with `--vg-fail-on-flaky`.
- [x] `--vg-history` with the file format, the lock, the 100-run window, the change of the latest run by a later process, and the flaky rate in the agent's flaky line.
- [x] `--vg-quarantine` with the file format, the skipped result, the `QUARANTINED` line, the warnings and exit code 5 for a missing file.
- [x] Specs in `test/VerificationGlue.Tests.Specs` against `test/VerificationGlue.Tests.Fixture`:
  - [x] a test with no check is marked, one with a check is not, and `[AllowNoChecks]` turns the mark off. The generator specs check each level.
  - [x] a check in the constructor or `InitializeAsync` does not count, and a check in an awaited helper and in a started task does. Middleware and listeners are not covered.
  - [x] a test with `[OwnProcess]` carries its count from the child
  - [x] a call check counts with no fluent check in the test
  - [x] the history file after two runs, after a filtered run, after a process of the Retry extension, after the 101st run, with a file that does not parse and with a held lock. `HistorySpecs` covers it, with the flaky rate and discovery.
  - [x] a quarantined test that fails is skipped with its reason and the run exits with 0, and one that passes is passed. `QuarantineSpecs` covers it, with a row ID and a method pattern, the output for a coding agent, exit code 5 and the warning after 20 passed runs.
  - [x] `--vg-fail-on-flaky` fails a flaky test, by `[Retry]` and by a process of the Retry extension, and not a `[Repeat]` test that passed. `FlakySpecs` covers it, with the TRX row, the failure file, the output for a coding agent and `dotnet test`.
  - [x] `--vg-fail-on-flaky` does not fail a quarantined test
  - [x] the TRX of a flaky test starts its output with `Passed on attempt 2 of 3.`, in `LifecycleSpecs`, or with `Passed when --retry-failed-tests ran it again, in process 2.`, in `FlakySpecs`
- [x] Generator specs for VGT0021: each kind of check in the list, a helper at depth two, a helper in another project, a delegate, and `[AllowNoChecks]`.
- [ ] The run-time and build-time measures of [Cost](#cost).

What the build of part 5 changed from the text above:

- The explanation of a test that `--vg-fail-on-flaky` failed is the message of `FlakyTestException`, an empty line, then the `RETRIED` record of the last failed attempt. TRX gets the same text as its message and the stack trace of that attempt.
- `FlakyTestException` is internal, because only the runner creates it.
- The output for a coding agent prints a `FLAKY` line for a test that passed in a later process of the Retry extension too: `FLAKY   <test>  passed when --retry-failed-tests ran it again, in process 2`.
- Under `dotnet test`, SDK 11.0.100-preview.7.26381.103 prints the warning for a flaky test in the error output of the test app, and SDK 10.0.403 drops it. Checked by hand on macOS arm64, because CI has only SDK 10.

- [x] Pages: sections in [the test lifecycle](../guide/test-lifecycle.md) and [CI setup with TRX and retries](../guide/ci-setup-with-trx-and-retries.md), the changes to the output for a coding agent in [failure-record.md](failure-record.md#where-the-record-goes), and `src/VerificationGlue.Tests/llms` fragments.
  - [x] flaky results and `--vg-fail-on-flaky`: [Flaky tests](../guide/test-lifecycle.md#flaky-tests), the CI guide's [Retry one test in process](../guide/ci-setup-with-trx-and-retries.md#retry-one-test-in-process), [Attempts](failure-record.md#attempts) and `280-retry-and-repeat.md`
  - [x] the history file and the quarantine list: [Track flaky tests and quarantine a test](../guide/track-flaky-tests.md) with `samples/TestsFlaky`, which `FlakySampleSpecs` runs, links from the lifecycle and CI guides, the agent's lines in [failure-record.md](failure-record.md#where-the-record-goes), and `285-history-and-quarantine.md` and `135-track-flaky-tests.md`
- [ ] Hardening inventory entries with their evidence.

What the build of the history file and the quarantine list changed from the text above:

- Under `dotnet test`, the option is written `--vg-history=test-history`. .NET SDK 10.0.403 reads a value after a space as a project directory, and stops with `Specifying a directory for 'dotnet test' should be via '--project' or '--solution'.` when the directory exists, as it does after a CI cache restored it.
- `dotnet test` starts the test app with `--server dotnettestcli`. The history is left out only in server mode without `--dotnet-test-pipe`, which is an IDE's run.
- The comment lines above a group of patterns with no empty line between are the reason of each pattern in the group.
- A reason names the list by its file name, without its directory.
- The `.lock` file stays beside the history file after the run.
- A flaky test that `--vg-fail-on-flaky` failed is `f` in the history, because the history records the code.
- A test that the scheduler did not run is `s`, and one it failed to run is `F`.
- The flaky rate counts this run with the earlier runs of the file. A later process of the Retry extension leaves out the latest run of the file, which is this run.
- The warning after 20 passed runs counts the runs that ran the test.
- The warnings for quarantined tests are not written in the output for a coding agent, as the warning for tests with no check is not. Its `QUARANTINED` line and `, 1 quarantined` in the summary line carry the failure.
