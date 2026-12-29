# Tests in other processes: partitions and a process for one test

Status: partitions built, a process for one test built. Parent: [tests.md](tests.md). Issues: ipjohnson/VerificationGlue#243 (select a partition with `--partition`, and `--shard-count`) and ipjohnson/VerificationGlue#242 (run a test in its own process).

`--partition 2/4` runs the second of four fixed parts of the tests, and four processes with `1/4` to `4/4` run each test exactly once. A class, and every class that shares a resource key, a limited schedule group or a `[RunAfter]` chain with it, stays in one partition. The partition of each such unit comes from a SHA-256 hash of its class names, so it does not depend on discovery order, filters or data rows. `ITestPartitioningCapability` is not declared, so `--shard-count` is not offered yet. `[OwnProcess]` runs one test in a child process of the test executable. The child writes the test's result, output and failures to a file that the parent reads, and the parent publishes them under the test's UID. A child that crashes fails only its own test, and the message gives the exit code.

`src/VerificationGlue.Tests/Partitions.cs` builds the partitions. `src/VerificationGlue.Tests/ChildProcess.cs` builds `[OwnProcess]`: the record file, the middleware around a child, the start of a child, the reading of its records and the child's input. `OwnProcessMiddleware.cs` holds `IOwnProcessMiddleware` and `OwnProcessContext`. `EnvVarAttribute.cs` holds `[EnvVar]`. `ChildProcessOption.cs` registers the hidden options. `TestRunner` and `TestFramework` run a test in a child and run the child's one test.

## What the user gets

A CI job matrix runs one partition in each job:

```yaml
jobs:
  test:
    strategy:
      matrix:
        partition: [1, 2, 3, 4]
    steps:
      - run: dotnet test --project Shop.Tests --partition ${{ matrix.partition }}/4
```

The jobs share nothing but the build. Under Native AOT each job needs only the published test executable, which takes the same option.

A test that changes process state runs in a process of its own:

```csharp
public partial class RegionSettingTests
{
    [VerifyTest]
    [OwnProcess]
    [EnvVar("SHOP_REGION", "eu-west")]
    public void Reads_the_region_from_the_environment() =>
        RegionReader.Region.Should().Be("eu-west");
}
```

The child starts with `SHOP_REGION` set, so the static property of `RegionReader` reads it on first use. A test that runs after it in the runner's process sees neither the variable nor the property's value. Its result, output and failure message appear under the same test as for any other test. `samples/TestsOwnProcess` holds this example, and [Run a test in its own process](../guide/run-a-test-in-its-own-process.md) shows it.

## Partitions

### The option

`--partition <index>/<count>` is a framework option, registered beside `--vg-filter`. `index` and `count` are decimal integers of ASCII digits, and `1 <= index <= count`. A value that does not parse fails the run with exit code 5 before any test runs, as `--vg-filter` does. `1/1` selects every test.

The syntax is the wire contract of `ITestPartitioningCapability` in Microsoft.Testing.Platform, so the option needs no change if the capability is declared later. MSTest registers an option of the same name and meaning, so a CI matrix can pass `--partition` to a solution that mixes MSTest and VerificationGlue.Tests projects. The pinned MTP 2.5.3 has no option of that name.

The option starts no process. Each partition is an ordinary run of its share of the tests, and the CI system or a script decides how many run at once.

### Which tests stay together

A `PartitionUnit` is a set of test classes that must run in one process. Every test of a class is in its class's unit, so every data row of a method, literal or runtime, is in one unit. The runner builds the units from the compile-time fields of each `TestDescriptor` in `TestRegistry.Tests`, before rows are expanded and before any filter applies. Two classes are in the same unit when any of these links them, directly or through other classes:

| Link | Reason |
|---|---|
| A test of each holds the same `[Resource]` key. | Tests that hold the same key must never overlap, and the scheduler can only hold a key inside one process. |
| A test of each is in the same schedule group, the group is not `default`, and its `MaxParallel` is not 0. | The limit holds only inside one process. A limit usually guards something outside the process, such as a database that takes two connections. |
| A test of one is in a group that a test of the other names in `[RunAfter]`. | The order holds only inside one process. Every class of both groups joins the unit. |

These do not link classes:

- The `default` group. Its limit is the processor count unless the assembly sets one, and it is a per-process limit. Linking it would put every test in one partition.
- An `Exclusive` group with no limit. `Exclusive` keeps other tests of the process from running beside the group, because the group changes process state. Another process does not share that state. An exclusive group with `MaxParallel = 1`, as in the scheduling guide, is linked by its limit.
- A lease from [Fixtures, pools and leases](fixtures-and-leases.md). A pool is per process, and its `Size` is per process, as its section [Across processes](fixtures-and-leases.md#across-processes) decides.

A `[RunAfter]` that names `default`, or a group that most classes use, puts most tests in one unit. The runner reports it, as [What a partition reports](#what-a-partition-reports) shows.

### How a unit is assigned

The key of a unit is its assembly's simple name and the `TestDescriptor.FullTypeName` of each of its classes, sorted with ordinal comparison. `FullTypeName` is the type part of each test's UID, which [tests.md](tests.md#naming-and-identity) keeps stable across renames of display names and reorders of rows. The runner encodes these fields in order:

1. The constant `verificationglue.partition.v1`.
2. The assembly's simple name, from `TestDescriptor.TestClass.Assembly.GetName().Name`.
3. Each class name of the unit.

Each field is its UTF-8 bytes, with no byte order mark, after its byte length as a big-endian `UInt32`. Then:

```text
partition(unit, count) = 1 + (UInt64BE(SHA256(encoded fields)[0..8]) mod count)
```

The rule follows the deterministic assignment of MSTest in `docs/decisions/test-partitioning.md` of microsoft/testfx, with its own constant, so the two frameworks do not claim to place a class the same way. `SHA256.HashData` works under Native AOT.

Each test runs exactly once across `1/n` to `n/n`:

- Each class is in exactly one unit, and each unit has exactly one partition for a given `count`.
- The units come from compile-time fields that every process reads the same way, so every process computes the same split.
- A runtime row belongs to its method's class, so its partition does not depend on its key or its position. The row's identity follows the replay contract of [tests.md](tests.md#naming-and-identity) inside its one partition.
- The partition is chosen before `--vg-filter`, `--filter` and `--filter-uid` apply. A filter then narrows the partition, so `1/n` to `n/n` with the same filter run each selected test once.

The assignment does not balance the number of tests. A large unit, or a count close to the number of units, gives uneven partitions, and a count above the number of units leaves some partitions empty. Adding a class to a unit changes the unit's key, so the whole unit can move.

The runner expands the runtime data sources of the partition's own classes only. A source of another partition does not run.

### Retries

A retry runs in the partition of the test it retries:

- `[Retry]` and `[Repeat]` from [Time limits and attempts](time-limits-and-attempts.md) run again in the same process.
- The MTP Retry extension starts the executable again with the same arguments and `--filter-uid` for the failed tests. The new process keeps `--partition`, computes the same units from the whole registry, and finds each failed test in its own partition. The units are never built from the failed tests alone.

### Scopes, fixtures and pools in a partition

- A class is in one partition, so its class scope and its `Scope = Class` container are built once in the run, in that partition.
- Each partition is a process with its own assembly scope. An assembly scope, a `Scope = Assembly` container and an assembly fixture are built once in each partition that runs a test that uses them.
- `[Resource]` keys, groups with a limit and `[RunAfter]` hold across partitions, because the classes they link are in one partition.
- `Exclusive` holds inside each partition.
- Each partition has its own pools. With four partitions on one machine, `[Pool<T>(Size = 4)]` can start sixteen instances.
- A run-wide parallel limit from ipjohnson/VerificationGlue#237 applies to each partition. Four partitions on one machine can run four times that many tests.
- A custom `ITestScheduler` receives only the partition's tests. The `ShardScheduler` sample in [Extending](../guide/extending.md) stays as an example of a scheduler. Its split by position is not stable when a test is added, and `--partition` replaces it for CI.

### What a partition reports

The runner writes one line to the output device before the first test starts:

```text
Partition 2/4 runs 5 of 17 units with 212 of 830 tests. The largest unit has 9 classes and 140 tests.
```

The counts are before filters and before rows are expanded. A method with a runtime data source counts as one test, because only its own partition reads its rows. `--list-tests --partition 2/4` lists the tests of that partition, so a user can see the split without running it.

An empty partition is an empty run, with exit code 8 as MTP gives today, or 9 when `--minimum-expected-tests` is not met. The runner does not change that policy, so a run in which every partition is empty still fails. The CI guide tells the user to keep the count well below the number of units.

Each partition writes its own TRX file. Nothing merges reports across partitions.

### --shard-count and ITestPartitioningCapability

Decision: VerificationGlue.Tests does not declare `ITestPartitioningCapability` now.

- microsoft/testfx#12625, merged on 2026-11-26, adds `--shard-count`. MTP registers the option only for a framework whose capabilities include `ITestPartitioningCapability` with `IsSupported` true. It then starts one child process for each partition with `--partition <index>/<count>`, forwards the other arguments, gives each child its own results directory, and joins their exit codes.
- The interface carries `[Experimental("TPEXP")]`. [tests.md](tests.md#the-mtp-adapter) rules out experimental MTP APIs, so an MTP major cannot break the framework.
- The pinned MTP 2.5.3 does not have that change, and neither does 3.0.0-preview.26566.9. Their `Microsoft.Testing.Platform.dll` has no `ITestPartitioningCapability` and no `--shard-count` or `--partition` option.

Without the capability, MTP does not register `--shard-count`, and a run that passes it fails as an unknown option with exit code 5. A user who wants several partitions on one machine starts one process for each, as the CI matrix does.

Declare the capability when both hold:

1. The repository pins an MTP version that has it.
2. The interface is no longer marked `TPEXP`, or a maintainer records an exception to the rule in this section.

The change is then one class that implements `ITestPartitioningCapability` with `IsSupported` true, added to `TestFrameworkCapabilities` beside `TrxCapability`. `--partition` already meets the contract: a one-based index, and each test in exactly one partition. Specs then run `--shard-count 4` against the fixture and check that each test runs once and the run reports one exit code. MTP distributes only with its .NET 10 platform asset, so the net8.0 build of VerificationGlue.Tests would not fan out.

## A test in its own process

### The attribute

| Attribute | Placement | Meaning |
|---|---|---|
| `[OwnProcess]` | Class, method | Each test runs in a child process of the test executable. Every other test stays in the runner's process. |
| `[EnvVar(name, value)]` | Assembly, class, method, more than once | Sets or, with a null value, removes a variable of the child process of each test with `[OwnProcess]` it applies to. Under [Middleware in the parent](#middleware-in-the-parent). |

On a class, each test of the class gets its own child process, not one process for the class. Each data row is a test with its own UID, so each row gets its own child process. The generator writes the flag into `TestDescriptor.OwnProcess`, as it writes the schedule group, and `ScheduledTest.OwnProcess` shows it to a custom scheduler. The runner reads no attribute to find it.

### What the parent does

The scheduler treats the test as any other test. The parent holds the test's group slot and `[Resource]` keys while the child runs, so `MaxParallel`, `Exclusive` and `[RunAfter]` apply as they do in process. Several such tests can run at once, each with its own child.

`TestRunner.RunAsync` then:

1. Publishes the test's source failure, `[Skip]` and the `None` skip conditions in the parent, as it does today. A skipped test starts no process.
2. Runs each `IOwnProcessMiddleware` of the test, under [Middleware in the parent](#middleware-in-the-parent). The innermost `next` starts the child and waits for it to exit.
3. Reads the child's record file and publishes the result under the test's UID, with the failures of the middleware.

The parent creates no class or assembly scope for the test, and does not count it in the class's remaining tests. When every selected test of a class runs in its own process, the parent never creates that class scope.

### Starting the child

The parent starts its own executable. It is `Environment.ProcessPath`. When that file is the `dotnet` host, the entry assembly's path is the first argument. The child gets these arguments and nothing else from the parent's command line:

| Argument | Meaning |
|---|---|
| `--filter-uid <uid>` | Selects the one test. |
| `--vg-child <path>` | Hidden. Turns on child mode and names the record file. |
| `--vg-child-attempt <n>/<max>` | Hidden. Only for a test with `[Retry]` or `[Repeat]`. |
| `--results-directory <path>` | The parent's results directory, so `TestContext.AddFile` copies a file where the parent's report looks for it. |
| `--no-banner` | Keeps MTP's banner out of the child's console. |

The child gets no `--report-trx`, `--retry-failed-tests`, `--partition`, `--filter` or `--vg-filter`. The parent publishes the result, so TRX, the exit code and the Retry extension see it once. `--vg-child` needs exactly one `--filter-uid`, and `--vg-child-attempt` needs `--vg-child`. Either mistake fails the run with exit code 5. A `--vg-time-limit` option from [Time limits and attempts](time-limits-and-attempts.md) does not exist yet. When it does, the parent passes it to the child.

The parent reads the environment variables and the current directory once, in `CreateTestSessionAsync`, before any test runs. It has already changed the current directory to the output directory, as [The MTP adapter](tests.md#the-mtp-adapter) describes. Each child starts with that environment and in that directory, with the changes its middleware makes to `OwnProcessContext.Environment` and `OwnProcessContext.WorkingDirectory`. An in-process test that sets a variable while a child starts therefore does not change the child. The variables whose names start with `TESTINGPLATFORM_` are left out, because MTP sets them to connect its own processes, such as the test host to its controller, and a child that inherits them would connect to the parent's host.

The parent redirects the child's standard input, output and error. It reads output and error as they arrive, so a full pipe cannot block the child, and keeps the first 8 KB and the last 8 KB of each for a crash report, with a line that counts the characters left out between them. The start holds the message of `Environment.FailFast` or of an unhandled exception, which the runtime writes before a long stack. Standard input is for cancellation, under [Cancellation](#cancellation).

The record file is in a folder of the parent's process ID under `Path.GetTempPath()`. The parent deletes each file after it reads it, and the folder in `CloseTestSessionAsync`. A file was chosen over a pipe because it keeps what the child wrote when the child dies, and needs no reader thread.

### What the child does

In child mode the framework runs the selected test as any run does, with these differences:

1. It expands only the runtime data sources of the method that the UID names. A runtime row's UID starts with its method's UID and `#`. It reads them in the output directory, as the parent does, so a source that opens a file by a relative path returns the same rows in both. It then goes back to the directory it was started in, so the test runs in the `OwnProcessContext.WorkingDirectory` that middleware set.
2. When the UID selects no test, it writes a `missing` record and ends. A runtime source that returns other rows in the child causes this.
3. It creates the assembly and class scopes and the shared containers that the test uses before it creates the test scope. The test is the only test, so it would wait for them anyway. The test's time limit then starts when the test scope is created, with nothing to pause for.
4. It writes a `start` record, then runs the test through its test scope as in process.
5. While the test runs, each line written through `ITestOutput`, `Console.Out` or `Console.Error` becomes an `output` record as it is written. In process, the runner routes a console write to the test whose flow made it, and a write from any other flow reaches the terminal. In a child, the whole process belongs to the test, so every write goes to the result.
6. It writes the `result` record with the state that `TestFramework.State` computes, so the child, where the real exception types exist, decides between failed and error.
7. It disposes the class and assembly scopes and writes a `scope` record for each one whose disposal failed.
8. It writes the `end` record and returns from the session.

The child also publishes its result to its own MTP message bus, as any run does. Nothing reads that copy.

### The record file

The file holds one JSON object per line. The child writes each with `Utf8JsonWriter` and flushes it to the operating system at once, so a record survives a crash of the process. The parent reads them with `JsonDocument` while the child runs, and keeps a line the child has not finished for the next read. Neither uses a serializer, so both work under Native AOT.

```text
{"record":"start","version":1,"uid":"Shop.RegionSettingTests.Reads_the_region_from_the_environment()","attempt":1}
{"record":"output","text":"region set to eu-west\n"}
{"record":"output","text":"written to standard error\n","error":true}
{"record":"file","path":"/repo/TestResults/files/Shop.RegionSettingTests.Reads_the_region_from_the_environment__/region.txt","description":null}
{"record":"result","state":"failed","start":"2026-12-01T10:00:00.000Z","duration":"00:00:00.0123000","skipReason":null,"explanation":"FAILED  Reads_the_region_from_the_environment\n  check     RegionReader.Region.Should().Be(\"eu-west\")\n...","failures":[{"type":"VerificationGlue.VerifyException","name":"VerifyException","message":"check     RegionReader.Region.Should().Be(\"eu-west\")\nat        RegionSettingTests.cs:37\nactual    RegionReader.Region = \"us-east\"\nexpected  \"eu-west\"","stackTrace":"   at Shop.RegionSettingTests..."}]}
{"record":"scope","kind":"class","uid":"Shop.RegionSettingTests","failures":[]}
{"record":"end"}
```

- An `output` record holds whole lines. The child keeps a line until it ends, and writes what is left when the test ends. `error` is true for standard error.
- A `file` record is a copy that `TestContext.AddFile` made. The parent attaches it to the result.
- `state` is `passed`, `failed`, `error`, `skipped` or `timedOut`. Each maps to the `TestNodeStateProperty` that the child would publish. A `timedOut` result also has `timeLimit` in milliseconds.
- `explanation` is the failure record that the child would publish as the explanation, or null when the explanation is the failure's message. The parent publishes the same text. For an attempt that another attempt follows, it replaces `FAILED  ` at its start with `RETRIED `.
- `failures` holds each failure in the order it happened, with its full type name, its name without the namespace, its message and its stack trace. A fluent check's message, with its actual and expected values, is in `message` as the child's `VerifyException` wrote it.
- `failureRecord` follows `failures` when the test failed. It is the record of the JSON file of [failure-record.md](failure-record.md#where-the-record-goes), with that file's limits. The parent writes it to `failures/<test ID>.json` with the records of the other attempts, and marks it superseded when another attempt follows. A child that ended before its `result` record gives none, and the parent builds a record from the failures it found.
- A parent that reads a `version` it does not know fails the test. Parent and child are the same executable, so this means a bug.

The parent builds a `ChildTestFailureException` for each failure. Its `Message` is the child's message, its `StackTrace` is the child's stack trace, `TypeName` holds the child's full type name and `Name` the name without the namespace. `TestFailuresException`, the list of earlier attempts and the cancelled-run output write `Name` for it in place of the .NET type name, so a test with several failures reads as it would in process. A failure that the parent finds itself, such as a crash, is a `ChildProcessException`.

### What the parent reports

The parent decides from the records, and uses the exit code only when the records end early:

| What the parent finds | Published state | Failure message |
|---|---|---|
| `result` and `end` | The child's state | The child's failures, then the failures of each `scope` record, as "Disposing the class scope Shop.RegionSettingTests in the child process failed". The scopes served only this test, so their failures belong to it and no scope node is published. |
| `result` and no `end` | The child's state, or failed when it passed | The child's failures, then `The child process exited with code 139 after the test ended and before its class and assembly scopes were disposed.` |
| `start` and no `result` | Error | `The child process for this test exited with code 134 before the test ended.` |
| No `start` | Error | `The child process exited with code 134 before the test started.` A crash while a class or assembly scope is created is in this case. |
| `missing` | Error | `The child process found no test with the ID <uid>. A runtime data source may return other rows in a new process.` |
| The process did not start | Error | The exception from `Process.Start`, with the path it tried. |
| The parent's deadline passed | Timed out | Under [Hangs and time limits](#hangs-and-time-limits). |

A child that passed or skipped and then failed to dispose a scope is published as an error, as the scope's node would be in process. Its message, or its failure record, ends with each scope's failure.

The output of the published result is the text of the `output` records, in order. When the records end early, the message also holds the start and the end of the child's standard error and standard output, under `Standard error of the child process:` and `Standard output of the child process:`. The runtime writes an unhandled exception, a stack overflow or the message of `Environment.FailFast` there. On Windows the exit code is also given in hexadecimal, such as `-1073741571 (0xC00000FD)`.

The timing of the result covers the middleware and the child from its start to its exit, because the run pays for the start-up too.

### Hangs and time limits

The child enforces the test's `[TimeLimit]` or `--vg-time-limit` as [Time limits and attempts](time-limits-and-attempts.md) describes, with two differences:

- After a timeout, cleanup gets one window of the larger of the limit and 2 seconds for all of its steps. A step that has not finished by then is recorded as a failure, and the child goes on to write its records.
- When the timed code has not stopped, the child does not leave it running. It writes `result` and `end` and returns, and the process ends with the code. The child's result does not carry the "is still running" paragraph.

The parent keeps a deadline as a backstop, for a child that cannot write its records. With a limit `L`, the deadline is `2 × L + 15 s` after the `start` record arrives, so the time that middleware in the parent takes does not count. The child needs at most `L`, then 2 seconds, then `max(L, 2 s)` for cleanup, which is never more than `2 × L + 4 s`. The rest covers the end of the process. At the deadline the parent calls `Process.Kill(entireProcessTree: true)` and publishes the test as timed out:

```text
The child process for this test did not end within 2 × 2000 ms + 15 s of the test's start, so the runner ended it.
```

The parent applies no deadline while a debugger is attached to it.

A test with no limit has no deadline, as a test in process has none. A hang then lasts until the run is cancelled, by the user or by MTP's `--timeout`, as under [Cancellation](#cancellation). The guide recommends `--vg-time-limit` for a project that uses `[OwnProcess]`. Until [Time limits and attempts](time-limits-and-attempts.md) is built, no test has a limit, so only cancellation ends a hung child.

A child that wrote `end` and has not exited within 5 seconds keeps a foreground thread alive. The parent ends its process tree and publishes the result it read. It adds one line to the output, `The child process did not exit within 5 s of the end of the test, so the runner ended it.`, and the test does not fail for it.

### Cancellation

The child reads its standard input with `Console.OpenStandardInput()` on a thread of its own, and sets `Console.In` to `TextReader.Null`, so test code reads no input. A `cancel` line, or the end of the stream, cancels the child's run as Ctrl+C does. The test's token is cancelled and every cleanup step runs, under the rules of [tests.md](tests.md#scopes).

When the parent's run is cancelled, it writes `cancel` to each child and closes its input. A child that has not exited within 10 seconds is ended with its process tree. When the parent itself dies, the operating system closes the pipe, and the child cancels on the end of the stream. A child therefore does not outlive its parent and still cleans up.

MTP drops results published after a cancellation. The parent writes each such test's failures to the output device, as `DisplayIfCancelledAsync` does today, with `The child process was cancelled with the run.` first.

### What a class or assembly scope means in a child

The child is a run of one test, so the test gets its own assembly scope and class scope. Nothing is shared with the parent or with another child.

- `[Container<T>(Scope = Class)]` and `Scope = Assembly` build their container in the child for this one test, and dispose it when the test ends. The test still gets a child of that container, so a test that passes in process passes in a child. Each test with `[OwnProcess]` pays for the shared container once.
- Each `ITestScopeListener` on the class or the assembly runs `OnCreatedAsync` and `OnDisposingAsync` in each child. A listener that starts a server starts one for each such test.
- A fixture of [Fixtures, pools and leases](fixtures-and-leases.md) starts in the child. The child has its own pool and starts only the instances that its test leases. The parent takes no lease for the test.
- Static fields start fresh in each child. This is the reason to use `[OwnProcess]`.
- A failure while the child creates a scope or builds its container fails the test, as in process. A failure while it disposes one is added to the test's failures, as the table above shows.
- A skip while the child creates a scope skips the test with the same reason.

A test that needs one instance that other tests also use, such as a database server, uses a fixture that reaches it from outside the process, such as by a connection string in an environment variable. It does not share a container with the parent.

### Attempts

Each attempt of a test with `[Retry]` or `[Repeat]` runs in a new child. The parent passes `--vg-child-attempt`, so `TestContext.Attempt` and `TestContext.MaxAttempts` are right in the child. The child runs one attempt and publishes no `RetryAttemptProperty`. The parent decides whether another attempt starts, with the rules of [When another attempt starts](time-limits-and-attempts.md#when-another-attempt-starts), and publishes each attempt with `RetryAttemptProperty` as an in-process test does.

Two rules differ, because each attempt has a new process:

- The class and assembly scopes are created again for each attempt, where in process they are shared by every attempt.
- A timeout does not stop further attempts, because ending the child stopped the code. A crash is a failed attempt too.

Each attempt runs the test's `IOwnProcessMiddleware` again, with `OwnProcessContext.Attempt` set. A failure in middleware is a failed attempt.

### Middleware in the parent

Nothing the user writes runs in the parent around a child otherwise. `ITestScopeListener`, `ITestMiddleware` and `[Use<T>]` run inside the child, and a test that sets a variable in its body is too late for a static initializer. Two features close that gap.

```csharp
public interface IOwnProcessMiddleware
{
    ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next);
}
```

`IOwnProcessMiddleware` has the shape of `ITestMiddleware`. An attribute that implements it, on the assembly, the class or the method, applies to the tests it covers. The parent creates the assembly, class and method attributes of the test for each attempt, as the child does for its scopes, and runs each that implements the interface. Assembly middleware runs outside class middleware, which runs outside method middleware, as `[Use<T>]` orders them. Each attempt gets new instances, so a field can hold what setup made for teardown. When an attribute cannot be created, the parent runs no middleware and starts the child, which creates the same attribute and fails the test with that failure.

The middleware runs in the parent only, once for each child. The innermost `next` starts the child and returns after the child exits, also after a crash, a timeout or a cancelled run. It does not throw for a failure of the test, so code after `next()` is teardown. A second call of `next` throws `InvalidOperationException`.

`OwnProcessContext` holds:

| Member | Meaning |
|---|---|
| `Uid`, `DisplayName` | The test's ID and name. |
| `Attempt`, `MaxAttempts` | The attempt the child runs, from 1, and the most attempts. |
| `CancellationToken` | The run's token. No time limit applies to middleware. |
| `Output` | The test's `ITestOutput`. A line written to it appears in the test's result, before or after the child's output. |
| `Environment` | A mutable `IDictionary<string, string?>` seeded from the snapshot of the session. A null value removes the variable from the child. A change applies only to this child. Names ignore case on Windows. |
| `WorkingDirectory` | The directory the child's test runs in, seeded from the snapshot with the output directory. The child's arguments are absolute paths, so a change does not break its start. |

`[EnvVar(string name, string? value)]` is the built-in middleware, with `AllowMultiple` on the assembly, the class and the method. It sets one entry of `Environment` before `next()`. Because assembly middleware runs first and method middleware last, values combine from the assembly to the class to the method, and a narrower value for the same name replaces a wider one, as `[AppSetting]` does. A null value removes the variable. On a class, the attribute applies to the tests of derived classes too.

Failures:

| Where middleware fails | Result |
|---|---|
| Before `next()` | The test fails with the exception, published as an error. No child starts. |
| After `next()` | The exception is added after the child's failures, as a failed scope disposal in the child is. A test that passed or skipped in the child is published as an error. A failure record ends with the exception's type and message. |
| It returns without calling `next()` | The test fails with `No child process started, because an IOwnProcessMiddleware returned without calling next.` |

`samples/TestsOwnProcess` runs both features in CI. `RegionTests.cs` holds the example at the top of this page, and `ExportTests.cs` holds middleware that creates a folder in the parent, passes its path to the child and deletes it after the child exits:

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

The time middleware takes counts toward the test's duration. It does not count toward `[TimeLimit]`, which starts when the child creates the test scope, or toward the parent's deadline, which starts at the `start` record.

The analyzer reports [VGT0020](../diagnostics/VGT0020.md), an error, for `[EnvVar]` or any `IOwnProcessMiddleware` attribute on a test method or class none of whose tests runs with `[OwnProcess]`, because it would never run. It follows `[OwnProcess]` as the generator does: on the method, on the class or on a base class it inherits from. An attribute on a class with some tests that have `[OwnProcess]` runs for those tests and is not reported. An attribute on the assembly is never reported, because it applies only to the tests with `[OwnProcess]`.

The MTP Retry extension starts the parent again with `--filter-uid`, and the new parent starts a new child as before.

### Partitions and children

A test with `[OwnProcess]` is in its class's unit like any test. The parent of a partition starts the child with `--filter-uid` and no `--partition`, so the child finds the test.

### Start-up cost

Measured on 2026-12-04 on an Apple M3 Pro with 11 cores, macOS, .NET 10.0.403, a Release build. The project had 10 tests with `[OwnProcess]` and 10 without, each a single `Verify` call, and nothing else. Each figure is the median wall time of 9 runs of the executable, from its start to its exit, or of 15 runs for a child alone.

| | JIT | Native AOT |
|---|---|---|
| 10 tests in process, one at a time (`--vg-max-parallel 1`) | 209 ms | 20 ms |
| 10 tests with `[OwnProcess]`, one at a time | 1,871 ms | 195 ms |
| Cost of each child, one at a time | 166 ms | 18 ms |
| 10 tests in process, in parallel | 188 ms | 35 ms |
| 10 tests with `[OwnProcess]`, in parallel | 477 ms | 44 ms |
| One child alone, started with `--vg-child` | 154 ms | 14 ms |

A child costs about what a start of the executable costs, because it is one. On the JIT most of it is the start of the runtime and the JIT compilation of MTP and the runner, so a larger test assembly pays more: the fixture project, with about 260 tests, starts in 1.2 to 1.7 s in a Debug build. Native AOT cuts the cost of a child by about nine times. Children run in parallel as other tests do, so on a machine with free cores the cost of each overlaps the others.

## Shared plumbing

#243 needs no child process of its own. `--partition` starts none, and MTP starts the children for `--shard-count` once the capability is declared. The code that starts a child, passes the environment snapshot, reads the pipes, cancels and ends a process tree, and reads the record file serves `[OwnProcess]` only. A later fan-out of our own could use it, but this design does not plan one.

## What changes

| Area | Change |
|---|---|
| `TestFramework` | Registers `--partition`, `--vg-child` and `--vg-child-attempt`. Builds the units, selects the partition before the filters, writes the partition line, and expands only the needed data sources. Snapshots the environment and the directory. In child mode, writes the records and reads standard input. |
| `PartitionUnit` | New internal type. Builds the units from the descriptors and computes the hash. |
| `TestRunner` | Starts a child for a test with `OwnProcess`, applies the deadline, and turns the records into a `TestOutcome`. Leaves such tests out of `_remaining`. In child mode, creates the shared scopes first and captures console output. |
| `TestOutcome` | Carries the state that a child reported. |
| `ChildTestFailureException` | New internal type for a failure read from a child. `TestFailuresException` writes its `TypeName`. |
| `OwnProcessAttribute` | New public attribute in `VerificationGlue.Tests`. |
| `IOwnProcessMiddleware`, `OwnProcessContext`, `EnvVarAttribute` | New public types in `VerificationGlue.Tests`. `ChildProcesses.RunAsync` runs the middleware around the child. |
| `TestAnalyzer` | Reports VGT0020. |
| `TestDescriptor`, `ScheduledTest` | `OwnProcess`. |
| Generator | Reads `[OwnProcess]` and writes the flag into the descriptor. |
| `TestFrameworkCapabilities` | No change now. Gets the partitioning capability under the conditions of the decision above. |

## Delivery

### Partitions

- [x] `--partition`, its validation with exit code 5, `PartitionUnit`, the hash, the selection before the filters, the partition line and `--list-tests` with a partition.
- [x] Specs against `test/VerificationGlue.Tests.Fixture`: the partitions `1/n` to `n/n` together run each test exactly once, for literal rows and for runtime rows, for several values of `n`. Tests that share a `[Resource]` key, a limited group or a `[RunAfter]` chain land in one partition. The test vectors of the hash are fixed in the spec. `--partition` with `--retry-failed-tests` runs a failed test again in its own partition.
- [x] Pages: a job matrix in [CI setup with TRX and retries](../guide/ci-setup-with-trx-and-retries.md), the rule of the units in [Scheduling groups and resources](../guide/scheduling-groups-and-resources.md), and `src/VerificationGlue.Tests/llms.txt`.

### A test in its own process

- [x] `OwnProcessAttribute`, the descriptor field, the generator change, the child mode, the record file, the parent's reading of it, the deadline and cancellation.
- [x] Specs in `test/VerificationGlue.Tests.Specs/OwnProcessSpecs.cs`: a test with `[OwnProcess]` changes an environment variable and a static field, and a test that runs after it sees neither. A child that calls `Environment.FailFast` fails only its own test, with the exit code in the message. A child that hangs is ended at the deadline. A tier 3 failure message reads the same in a child as in process. A cancelled run cancels the child, and the child's cleanup runs, and so does a child whose runner is killed. No line of MTP's terminal reaches the test's output. Each attempt and each row runs in its own child, a row that a new process does not return fails with its ID, a skipped test starts no child, a scope that fails to dispose in the child fails the test, a child that does not exit after its test is ended, and the hidden options are checked. `test/VerificationGlue.Tests.Generator.Specs/OwnProcessSpecs.cs` checks the descriptor flag.
- [x] The start-up cost of a child for each test, measured on the JIT and under Native AOT, recorded under [Start-up cost](#start-up-cost).
- [x] Pages: [Run a test in its own process](../guide/run-a-test-in-its-own-process.md), with `samples/TestsOwnProcess`, and `src/VerificationGlue.Tests/llms.txt`.
- [x] [Middleware in the parent](#middleware-in-the-parent): `IOwnProcessMiddleware`, `OwnProcessContext`, `[EnvVar]` and VGT0020. Specs in `test/VerificationGlue.Tests.Specs/OwnProcessSpecs.cs`: a static field in the child reads a variable that `[EnvVar]` sets, a method value replaces a class value and a class value an assembly value, and a null value removes a variable of the runner. Middleware sets up before the child and tears down after it, also after a crash, a deadline and a cancelled run, and hands the child a value. Middleware that throws before `next()` fails the test and starts no child, middleware that throws after it fails a passed test, middleware that does not call `next()` fails the test, and each attempt under `[Retry]` runs the middleware again. `test/VerificationGlue.Tests.Generator.Specs/AnalyzerSpecs.cs` checks VGT0020. The guide and `samples/TestsOwnProcess` show both features.

## Not decided here

- How a debugger reaches the child. MTP reads `TESTINGPLATFORM_WAIT_ATTACH_DEBUGGER`, which the parent could set for a child while a debugger is attached to it. A later step checks it in each IDE.
- An exit code that a test expects, for code that calls `Environment.Exit` or `Environment.FailFast`. The exit code of `FailFast` differs between Windows and Unix, so the attribute would need a form for each.
- One child process for a whole class, with its class scope shared by its tests.
- MTP's CrashDump and HangDump for a child. The child gets none of the parent's extension options.
- A partition count from configuration, or a total for pools across partitions. [Fixtures, pools and leases](fixtures-and-leases.md#across-processes) leaves the second to the user.
