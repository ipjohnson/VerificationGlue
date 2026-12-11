# The failure record

Status: design, 2026-12-03. Parent: [Goal 1 of the next star](../next-star.md#goal-1-failures-an-agent-can-act-on). Companion: [fluent-checks.md](fluent-checks.md), which defines the checks whose failures start a record. Evidence: [What generating code for each Verify call costs](../research/verify-build-cost.md).

Each failed test in `VerificationGlue.Tests` gets one record. The record holds the failed check with both of its values, the objects the test tracked, the state of the test class, the parameters, what each mock received, and the line that runs the test again. It has fixed sections in a fixed order and stable text, so a coding agent reads it as data. The console shows a short form. A JSON file holds the full one.

No code is generated for a check or for a `Track` call. Generated code is written once for each test class and once for each type whose values the record writes. [Cold-build cost](#cold-build-cost) gives the added seconds of each part.

## What the user gets

```csharp
public class OrderTests
{
    private readonly Cart _cart = new();

    [VerifyTest]
    public void A_refund_restores_the_total(OrderService orders, [Mock] IClock clock)
    {
        var order = orders.Create(_cart);
        Track(order);
        CaptureValue(order);
        order.Total.Should().Be(30);

        orders.ApplyDiscount(order, 0.1m);
        orders.RefundDiscount(order);
        DiffValue(order);
        order.Total.Should().Be(30, "a refund restores the total");
    }
}
```

The console:

```text
FAILED  Shop.OrderTests.A_refund_restores_the_total
  check     order.Total.Should().Be(30)
  at        tests/Shop.Tests/OrderTests.cs:16
  actual    order.Total = 27
  expected  30
  because   a refund restores the total
  history   Order.Total     30 at line 10, 27 at line 15
            Order.Discount  0 at line 10, 0.1 at line 15
  tracked   order (line 9) = { "Id": 7, "Total": 27, "Discount": 0.1, "Lines": [ { "Sku": "A-1", "Quantity": 2 } ] }
  class     _cart = { "Items": 2 }
  params    orders = OrderService (under test)    project src/Shop
            clock = mock of IClock
  mocks     clock  IClock.Now  2 calls
              1  returned "2026-11-17T09:00:00Z"
              2  returned "2026-11-17T09:00:00Z"
  rerun     dotnet run --project tests/Shop.Tests -- --filter-uid "Shop.OrderTests.A_refund_restores_the_total(Shop.OrderService,Shop.IClock)"
```

The JSON file holds the same sections with the larger limits of [Size limits](#size-limits), as properties in the same order. A type is written by the short name the console shows. `actual` and `expected` are the text of the check's values, as the console shows them:

```json
{
  "version": 1,
  "test": { "uid": "Shop.OrderTests.A_refund_restores_the_total(Shop.OrderService,Shop.IClock)", "name": "A_refund_restores_the_total", "attempt": 1, "maxAttempts": 1 },
  "checks": [
    {
      "text": "order.Total.Should().Be(30)", "file": "tests/Shop.Tests/OrderTests.cs", "line": 16,
      "subject": "order.Total", "actual": "27", "expected": "30", "because": "a refund restores the total"
    }
  ],
  "history": [
    { "object": "Order", "path": "Total", "values": [ { "line": 10, "value": 30 }, { "line": 15, "value": 27 } ] },
    { "object": "Order", "path": "Discount", "values": [ { "line": 10, "value": 0 }, { "line": 15, "value": 0.1 } ] }
  ],
  "tracked": [ { "expression": "order", "line": 9, "value": { "Id": 7, "Total": 27, "Discount": 0.1, "Lines": [ { "Sku": "A-1", "Quantity": 2 } ] } } ],
  "class": { "_cart": { "Items": 2 } },
  "params": [
    { "name": "orders", "type": "OrderService", "underTest": true, "assembly": "Shop", "project": "src/Shop" },
    { "name": "clock", "mock": "IClock" }
  ],
  "mocks": [
    {
      "name": "clock", "type": "IClock",
      "members": [ { "member": "Now", "calls": 2, "received": [ { "call": 1, "returned": "2026-11-17T09:00:00Z" }, { "call": 2, "returned": "2026-11-17T09:00:00Z" } ] } ]
    }
  ],
  "rerun": "dotnet run --project tests/Shop.Tests -- --filter-uid \"Shop.OrderTests.A_refund_restores_the_total(Shop.OrderService,Shop.IClock)\"",
  "cut": {}
}
```

The other properties of a record are these:

- `test` has `"superseded": true` for a superseded attempt and `"stillRunning": true` when the state was read while the test still ran.
- An entry of `exceptions` has `kind`, `message` or `error`, then `type`, `message`, `frames` and `inner`. A frame has `method`, and `file` and `line` when the stack trace has them. `"framesHaveNoLines": true` follows under Native AOT when a frame has no file and line.
- `"state": "not read: the test body passed and a later step failed"` takes the place of `history`, `tracked` and `class`.
- In `class`, static fields are under `$shared`, a field that holds a mock is `{ "$mock": "IClock" }`, and `$null` and `$notReadable` list the names of the `null` and `not readable` lines.
- A call of a mock has `call`, its number from 1, then `arguments`, each with `name` and `value`, then `returned` or `threw`.
- An entry of `http` has `number`, `method`, `path`, then `status` and `reason` or `threw`, then `request` and `response`. A body has `contentType`, then `text` or a `note` such as `12 bytes` or `not read: the content was disposed`.
- A value written as its bare type name, because nothing else applies to it, is `{ "$type": "TestContext" }`. The console shows it without quotes.
- A section that could not be read is `{ "$notRead": "<type>: <message>" }`, and reading what the runner holds failed when the record has `readFailure`.
- A record that could not be built has `version`, `test` and `notBuilt`, and its console form is the line `record    not built: ...`.

## The sections and their order

A record has these sections in this order. A section with nothing to show is left out, and the others keep their order. The console labels are the first word of each line, padded to ten columns. The JSON property names are in the last column.

| # | Console label | What it holds | Where it comes from | JSON |
|---:|---|---|---|---|
| 1 | `FAILED` | The test's display name, and `attempt 2 of 3` when the test has more than one attempt | The runner | `test` |
| 2 | `check` | Each failed check of ours: its text, then an `at` line with its file and line, then `actual`, `expected`, `because` and `detail` lines. Failures that the test's `VerifyScope` recorded, from fluent checks, `Check` or `CheckEquivalent`, come in the order they failed, numbered `check 1 of 3`. | The `CheckFailure` of each `VerifyException`, from [fluent-checks.md](fluent-checks.md#the-failure-a-check-gives) | `checks` |
| 3 | `message` or `error` | An exception that is not one of our checks. `message` is an assertion of another library, recognised by a type that implements an interface named `IAssertionException` or a type name that ends in `AssertionException`. `error` is any other exception. Each shows the type, the message, the inner exceptions' types and messages, and the stack frames that [Frames of an exception](#frames-of-an-exception) keeps. | The runner | `exceptions` |
| 4 | `history` | For each `CaptureValue` that a `DiffValue` compared with, each path whose value changed, with its value and the line of the capture and of each kept `DiffValue`. The label is the C# name of the type, with the key when there is one, as in `Order.Total` or `Order["before"].Total`. | [`CaptureValue` and `DiffValue`](#track-capturevalue-and-diffvalue) | `history` |
| 5 | `tracked` | Each object that `Track` recorded, as it is when the record is built. The line that tracked it comes before the value, as in `order (line 9) =`. | [`Track`](#track-capturevalue-and-diffvalue) | `tracked` |
| 6 | `class` | The fields of the test class, then its static fields marked as shared | [The state of the test class](#the-state-of-the-test-class) | `class` |
| 7 | `params` | The test method's parameters, then the class constructor's parameters. A `[Generate]` parameter is marked `(generated)`. | [What the runner already holds](#what-the-runner-already-holds) | `params` |
| 8 | `generated` | Each value that a `Generate.A<T>()`, `Many<T>` or `Populate<T>` call made in the test, as it was generated | [Generated values](#generated-values) | `generated` |
| 9 | `mocks` | Each mock parameter: each member it received calls on, the number of calls, and then each call on a line of its own, with its arguments and what it returned or threw | The mock's call record in `VerificationGlue.Mocks` | `mocks` |
| 10 | `fakes` | Each service that a `[Fake<T>]` replaced, with its state, such as a `FakeTimeProvider`'s current time | The runner | `fakes` |
| 11 | `http` | For an app test, each request the test's `HttpClient` sent and its response, then each call the app sent to the test's [`OutboundHttp`](aspnet.md#outbound-http) | `VerificationGlue.Tests.AspNetCore` | `http` |
| 12 | `log` | The app's log entries that [monitoring.md](monitoring.md#attribution) attributes to the test | `VerificationGlue.Tests.AspNetCore` | `log` |
| 13 | `values` | The named values an observer or the test added to the result, as in [monitoring.md](monitoring.md#values-and-files-on-a-test-result) | The runner | `values` |
| 14 | `data` | When the test generated data: its seed and where the seed came from, the language of the data and the version of `VerificationGlue.Data` | [Generated values](#generated-values) | `data` |
| 15 | `rerun` | The command that runs this test again, with `--vg-seed` when the test generated data with the run's seed | The runner | `rerun` |
| 16 | `hint` | At most one line of advice | The runner | not written |

The order puts what failed first, then what the test controlled, then what the runner supplied, then how to run it again. An agent that reads only the first lines gets the failed check and its values.

`hint` takes the first of these rules that applies:

1. A section was cut in the console: `print the full record: dotnet run --project <project> -- --show-failure <uid>`.
2. The record has no `tracked` and no `class` section: `add Track(...) for a local you want to see here`.

### Where a location goes

No line of the console record has text after a value. A location is either a line of its own, as `at` is for a check, or it comes before the value, as `(line 9)` does for a tracked object. A long value moves to the lines below its label, as [How a value appears in a failure](#how-a-value-appears-in-a-failure) says, and it then takes nothing with it. A reader finds a location at the same place whatever the length of the value.

### Frames of an exception

An `error` often starts in the code under test. A `NullReferenceException` thrown inside `OrderService` is found by the frame in `OrderService`, and not by the line of the test that called it.

- The record keeps each frame in the user's code, from the frame that threw to the test method. The user's code has the edge that rule 1 of the JSON writers uses. Frames of the shared framework, of our packages and of generated registration code are left out, and so are the frames below the test method.
- An inner exception gets its own frames by the same rule.
- A frame is written as its method and, when the stack trace has one, its file and line, with the path relative to the record root. Under Native AOT a frame has no file and line, and the section says so once.
- The `message` section, for an assertion of another library, keeps only the first frame in a file of the test project, because that frame is the check.
- [Size limits](#size-limits) gives the number of frames, counted from the frame that threw.

### Stable text

The same failure gives the same record on every run and every machine.

- The record holds no value the runner makes up: no time of the run, no duration, no thread ID, no address, no hash code, no machine name. A value of the user's own objects is written as it is, so a `DateTime` the test made appears.
- File paths are relative to the record root. The root is the MSBuild property `VerificationGlueRecordRoot`, which defaults to the nearest directory above the project that holds a `.git` entry. A path outside the root is written in full. A path that a deterministic build mapped to `/_/` is written without that prefix.
- Members come out in declaration order. A collection whose order depends on hash codes, such as `ConcurrentDictionary<TKey, TValue>` or `ImmutableHashSet<T>`, is written sorted by the written text of its keys or items.
- Numbers are written with the invariant culture in round-trip form.
- Stack frames are written without IL or native offsets.
- `Eventually` reports its time limit and its first and last values, and not the number of attempts, because that number changes from run to run.

## Size limits

Each limit applies to the console and to the JSON file separately.

| Limit | Console | JSON file |
|---|---:|---:|
| Characters of one string value | 200 | 4,000 |
| Items of one collection | 10 | 100 |
| Depth of one object, counting the tracked or written value as 1 | 3 | 8 |
| Failed checks | 5 | all |
| Tracked objects | 5 | 50 |
| Values of `Generate` calls in `generated` | 5 | 50 |
| Fields of the test class | 20 | 200 |
| Mocks, and members of each mock | 5 and 3 | all and 100 |
| Calls of one member of a mock | 4 | 100 |
| Stack frames of one exception | 8 | 50 |
| Changed paths in `history` | 10 | 100 |
| HTTP exchanges, and characters of each body | 3 and 200 | 20 and 4,000 |
| Log entries, the latest ones | 10 | 200 |
| Lines of the whole console record | 120 | |
| Bytes of one record | | 1,048,576 |

Every cut is stated where it happened, so a reader never mistakes a cut value for the whole value.

- A string ends with `... 1,234 more characters`.
- A collection gets a last item `{ "$cut": 14 }` for 14 more items.
- An object at the depth limit is written as `{ "$cut": "depth", "$type": "Shop.Customer" }`.
- A section that left out whole entries ends with a line such as `... 3 more tracked objects`. In the JSON file the list ends with `{ "$cut": 3 }`, the frames of an exception, the members of a mock and the calls of a member as well. The `cut` object counts the entries each section left out at every level, such as `"cut": { "tracked": 3, "mocks": 148 }`, and has `"values": true` when a limit cut a value or a body. The `class` section, an object, has `"$cut": 3` after its fields.
- The `http` section keeps the latest requests. On the console it starts with a line such as `... 2 earlier requests`, and in the JSON file with `{ "$cut": 2 }`.
- A member of a mock with more calls than the limit shows its first call, a line such as `... 7 more calls`, and its last call. In the JSON file its `received` list is the first call, `{ "$cut": 7 }` and the last call.
- When the console record reaches 120 lines, the remaining sections are named in one line, such as `cut       mocks, http, log`, and `data`, `rerun` and `hint` still follow.
- A JSON record that reaches its byte limit drops the sections from the end of the order first, and `cut` names each with `"dropped"`, such as `"cut": { "http": "dropped" }`. `--show-failure` names them in its `cut` line.

The JSON stays valid at every cut.

## Where the record goes

- **The test result.** The runner reports the console record as the explanation of the failed test's state, so the terminal, the TRX report and an IDE show it. The exception stays attached to the result for its stack trace.
- **A JSON file.** The full record is written to `failures/<test ID>.json` under the results directory, with the folder name rule that `TestContext.AddFile` uses for `files/<test ID>/`, and attached to the result as a file. A test with several failed attempts writes an array with one record for each failed attempt, in order. The runner writes the file when it publishes the test's last attempt. A test with no failed attempt deletes the file of an earlier run, so the folder holds the records of each test's last run. A test with `[OwnProcess]` gets the record its child process built, in the child's `result` line, as [processes.md](processes.md) says.
- **One failure in full.** `--show-failure <uid>` is an option of the test app. It reads the record of that test from the results directory of the last run, prints it in full as text with the JSON file's limits, and runs no test. It prints each failed attempt's record, with no `print the full record` hint, and exits with 0. When the folder has no record of the test, it says so on standard error and exits with 1. The test app reads the option when it creates its test session, prints and ends the process there.
- **A coding agent.** When the run detects an agent, the console prints only the record of each failed test and one summary line. A failed test is one whose last attempt failed, as [Attempts](#attempts) says, and the summary line counts each test once, by its last attempt. Nothing is printed for a test that passed, and no progress is printed. The environment variable `VERIFICATIONGLUE_AGENT`, set to `1` or `0`, decides. When it is not set, the run looks for the variables that agents set, such as `CLAUDECODE`. The list is `AgentVariables.cs` in `src/VerificationGlue.Tests`, so a new agent is one line. A child process of `[OwnProcess]` never prints this output.

The terminal of Microsoft.Testing.Platform writes to a stream it opens on standard output when the app starts, so the runner cannot replace what it prints. The output for a coding agent is made from what the runner publishes:

- A superseded attempt is not published. Its record is in the JSON file.
- A failed test is published with its record as the explanation, and without its exception and its captured output. The terminal then prints a line such as `failed A_check_fails (25ms)`, the record, and no stack trace. The TRX report still gets the stack trace and the output, from its own properties.
- A test that failed and then passed prints `FLAKY   <test>  passed on attempt 2 of 3`, and the run ends with `SUMMARY 4 tests: 1 failed, 1 flaky, 2 passed, 0 skipped`. The runner prints both through the output device. A quarantined test that failed prints `QUARANTINED <test>  failed and is on the quarantine list` and adds `, 1 quarantined` after the skipped count, as [empty-and-flaky-tests.md](empty-and-flaky-tests.md#the-quarantine-list) says. A class or assembly scope whose disposal failed adds `, 1 scope failed to dispose`. Tests that passed and ran no check add `, 2 ran no check` at the end, as [empty-and-flaky-tests.md](empty-and-flaky-tests.md#the-mark-in-the-result) says. No line is printed for each of them, and the run prints no warning that names them.
- The terminal still prints its own summary and the list of attached files. Under `dotnet test` the SDK prints the results, and its output device may drop the `FLAKY` and `SUMMARY` lines.
- **Another runner.** Under xunit, NUnit, MSTest or TUnit, our checks put the `check` section into `VerifyException.Message`. Nothing else of the record exists there.

## When the record is built

- The runner builds the record when the test method ends with a failure, before it disposes the test class, the test's scope and its container. Tracked objects and the class state are read as the failure left them, after the test's own `finally` blocks ran.
- Failures that `Check` recorded are collected until the test ends, and the record lists them all.
- When a test runs past its `TimeLimit`, the runner builds the record when it stops waiting for the test. The test's code may still run on another thread. The header then says `state read while the test still ran`.
- When the test body passed and only a later step failed, such as its cleanup or a container's `IChecksAtTestEnd`, the class state and tracked objects were not read, because reading them on every passing test costs run time. The record says `state not read: the test body passed and a later step failed`.
- When building the record throws, the record has one line, `record    not built: <type>: <message>`, and the test fails with its own exception as before. A failure is never lost to the record.
- Each attempt under `[Retry]` or `[Repeat]` gets its own `TestContext`, so tracked objects and history start empty on each attempt.

### Attempts

A failed attempt that another attempt follows is superseded, as [time-limits-and-attempts.md](time-limits-and-attempts.md) says. It is not the test's result.

- Every failed attempt gets a record in the JSON file, superseded or not.
- A test whose last attempt failed gets one `FAILED` record on the console, for that attempt, with `attempt 3 of 3` in its first line. The earlier attempts are in the JSON file.
- A test that failed and then passed gets no `FAILED` record. In the output for a coding agent it gets one line, `FLAKY   <test>  passed on attempt 2 of 3`, and the summary line counts it as flaky and not as failed. A test that passed in a later process of the MTP Retry extension gets `FLAKY   <test>  passed when --retry-failed-tests ran it again, in process 2`. With `--vg-history`, the line ends with the flaky rate, such as `, flaky in 3 of 40 runs`.
- With `--vg-fail-on-flaky`, a test that failed and then passed is failed. Its explanation is the message of `FlakyTestException`, then the `RETRIED` record of its last failed attempt. The output for a coding agent prints that explanation and counts the test as failed.
- In the terminal of Microsoft.Testing.Platform, a superseded attempt prints as `failed (try 1)` with its record, because the runner publishes each attempt. The output for a coding agent publishes no superseded attempt. That label says the attempt is not the result. The record of a superseded attempt starts with `RETRIED` in place of `FAILED`.

`dotnet test` in .NET SDK 10.0.403 does not read the superseded mark. It prints the attempt as `failed` and its summary says `Failed!`, with exit code 0. ipjohnson/VerificationGlue#362 has the reproduction, and [The cause of #362](empty-and-flaky-tests.md#the-cause-of-362) explains it. Under `dotnet test` the runner writes a warning for each such test, which an SDK that accepts display messages prints. The output for a coding agent is the runner's own, so it must not take its counts from that summary.

## Track, CaptureValue and DiffValue

`Track`, `CaptureValue` and `DiffValue` ship in `VerificationGlue.Tests` in `TrackSyntax`, because only the runner starts and ends a `TestContext`. The package's targets add a global `using static` for `TrackSyntax`, so a test calls them with no `using`.

| Member | Behaviour |
|---|---|
| `T Track<T>(T value, [CallerArgumentExpression(nameof(value))] string? expression = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)` | Adds the value, its source text and its line to the current `TestContext`, and returns the value. When the test passes, the cost is one list entry. When the record is built, it writes the value as it is then. |
| `T CaptureValue<T>(T value, CallSite _ = default, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)` | Writes the value as JSON at the call, keeps it on the current `TestContext` as the capture of `T`, and returns the value. |
| `T CaptureValue<T, TKey>(T value, TKey key, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) where TKey : notnull` | Does the same under `key`, so one test can keep two captures of one type. |
| `IReadOnlyList<ValueChange> DiffValue<T>(T value, CallSite _ = default, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)` | Writes the value as JSON at the call and compares it, path by path, with the capture of `T`. It returns one `ValueChange` for each path whose value differs. |
| `IReadOnlyList<ValueChange> DiffValue<T, TKey>(T value, TKey key, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) where TKey : notnull` | Does the same with the capture of `T` under `key`. |

`CallSite` is an empty public `readonly struct` marked `[EditorBrowsable(EditorBrowsableState.Never)]`. Without it, `CaptureValue(order, "before")` is error CS0121 on C# 12, because the string can bind to the `file` parameter of the unkeyed overload. `[OverloadResolutionPriority]` does not fix that for a consumer on net8.0. A spike on .NET SDK 10.0.403 confirmed both. `CaptureValue` and `DiffValue` take no `[CallerArgumentExpression]`.

`ValueChange` has `Path`, `Captured` and `Current`. `Path` is the path in the value, such as `Total` or `Lines[0].Sku`. `Captured` and `Current` are the two values as JSON text.

Rules:

1. With no test running, each call throws `InvalidOperationException` with a message that names the call and says no test is running, such as `Track(total) adds to the record of the running test, and no test is running on this flow.` This follows the recommendation of open decision 5 of the next star, which the owner has not decided. A call on a flow the test started, such as in a task it awaits, sees the test as `TestContext.Current` does. So a capture made in an awaited helper is found by a later `DiffValue` in the test body.
2. A reference type that `Track` names is read when the record is built. A value type is copied when it is tracked, so the record shows a struct as it was at the `Track` call. The `(line 9)` before the value says when that was.
3. Tracking the same reference again under the same source text keeps one entry with the latest line. A different source text is another entry.
4. The key of a capture is the static type `T`, and for the keyed overloads also `TKey` and the key. `CaptureValue(order, 1)` and `CaptureValue(order, 1L)` are two captures.
5. `CaptureValue` writes the value at once with `ValueWriteLimits.File`. Capturing the same key again replaces the capture.
6. `DiffValue` writes the value with the same limits and compares the leaves of the two JSON values by path. It returns one `ValueChange` for each path that differs, in the order the paths were first written, those of the capture first. It returns an empty list when nothing changed. It does not change the capture, so each `DiffValue` compares with the capture.
7. `DiffValue` with no capture of its key throws `InvalidOperationException` that names the type and the key, such as `DiffValue<Order>("before") found no CaptureValue<Order>("before") in this test.`
8. A path that one side does not have holds `(none)`. A member that rule 6 of the JSON writers left out because it was null or default holds that default, by the kind of its other values: `0` for a number, `false` for a boolean and `null` for anything else.
9. The `history` section keeps its name and its JSON shape. Its label is the C# name of `T`, with the key when there is one, as in `Order.Total` or `Order["before"].Total`. Each changed path shows its value at the capture and at each `DiffValue`, with the line of each call. The record keeps the capture and the latest 19 `DiffValue` snapshots of each key.
10. A captured value does not appear in `tracked`. A test that wants both calls `Track` too.
11. The runner reads the tracked values, the captures and the class state when the test body ends with a failure, or when `Check` recorded one, before it disposes the test class.

Known limits:

- A method named `CaptureValue` or `DiffValue` on the test class hides the one that `using static` imports.
- A member marked `[DoNotWrite]` or `[Redact]` never shows as changed, because its written value does not change.
- A change past the cut of `ValueWriteLimits.File`, such as item 101 of a list, is not reported.
- The record does not show which check first saw a change. It shows the line of each `DiffValue`.

Our checks still report each run through `CheckReports.Listener` in `VerificationGlue`. No runner sets it. Goal 3 of the next star uses it to mark a test that ran no check. A fluent check reports when `Should()` is called, because the calls after it only read the subject. A check that runs code, such as `Throws` or `Should().Throw()`, reports after the code ran. With no listener, a check costs one `AsyncLocal` read.

## The state of the test class

The registration generator of `VerificationGlue.Tests` already visits each test class. It writes one method for each test class that writes the class's fields as JSON, with no reflection and no annotation.

- A `partial` class gets the method as an explicit implementation of `ITestClassState` in `VerificationGlue.Tests`. It reads the members it can reach directly. It reads a private member of a base class, and a member that a derived class hides, through the accessors of the next rule.
- A class that is not `partial` gets a static method in a generated class, which its registration passes to `TestDescriptor` as `writeState`. It reads a public or internal member directly, each other field through an `[UnsafeAccessor(UnsafeAccessorKind.Field)]` method, and each other auto-property through an `[UnsafeAccessor(UnsafeAccessorKind.Method)]` call of its getter. A member whose type only the class can name, such as a private nested type, cannot appear in an accessor's signature, so the section lists it as not readable.
- The method writes the instance fields and auto-properties that the class and its base classes declare in source, in declaration order, those of the furthest base class first. Static fields follow. The console marks each as `(shared)`, as in `s_currency (shared) = "EUR"`. The JSON file puts them under `"$shared"`.
- A field that is null or default is left out, by rule 6 of the JSON writers. The section then names the fields it left out in one line, such as `null      _logger, _cache`, because a null field is often the cause of a failure.
- A field that holds a mock is written as `mock of IClock`, and the `mocks` section shows its calls after those of the mock parameters.
- A primary constructor parameter that a member body of the class names is kept in a field that has no name a generated method can use. A `partial` class writes it by its parameter name. A class that is not `partial` lists it as `not readable: <name>`. A parameter that only an initializer names is not state.
- `[UnsafeAccessor]` reaches a member of a generic type from .NET 9, through an accessor declared in a class with the type's type parameters. A test class is never generic, but its base class can be. On net8.0 a member of a generic base class that the method cannot reach directly is listed as not readable.
- A class with no fields gets no method. A static class gets none either, and a static test of a `partial` class has no instance to read, so its record has no `class` section.
- When the test body passed and only a later step failed, the record has the line `state     not read: the test body passed and a later step failed` in place of the `tracked` and `class` sections.

The method is per class and not per call. It works under Native AOT, as the probe in [section 7 of the build-cost report](../research/verify-build-cost.md#private-fields-as-json-without-reflection) showed for both kinds of class.

## Values: the JSON writers

Every value in a record and in a failure message of our checks is written by one path, the value writers. This replaces `[VerifyFormatter]` of [verification-glue.md](verification-glue.md#formatting-values), which the generator bound at each capture site.

### Which types get a writer

The registration generator writes one writer for each of these types, once, however many calls name it:

- the type argument `T` of each `Track`, `CaptureValue` and `DiffValue` call,
- the type of each field of a test class,
- the type of each test parameter, except mocks,
- the type argument `T` of each `Generate.A<T>()`, `Generate.Many<T>` and `Generate.Populate<T>` call of `VerificationGlue.Data`,
- the types of the members of those types, to the JSON depth limit, stopping at the edge of the user's code.

The user's code is every assembly that is not part of the .NET shared framework. A writer is a static method that writes to a `Utf8JsonWriter`. It only writes. A module initializer registers each writer in `ValueWriters`, a table in `VerificationGlue` keyed by type. No reflection runs, so it works under Native AOT.

Finding the `Track`, `CaptureValue`, `DiffValue` and `Generate` calls is the one place where the generator looks at each call. It needs the call's first type argument and writes nothing for the call. A `Generate` call whose type argument is a type parameter, as in a generic helper, names no type. The second type argument of a keyed call is the type of the key, which gets no writer. [Cold-build cost](#cold-build-cost) states what that look costs.

### Rules for the writers

These are the rules of the next star, with what each one means for a writer.

| # | Rule | What the writer does |
|---:|---|---|
| 1 | Stop at the edge of the user's code. | A primitive, a string, an enum, a `DateTime`, `DateTimeOffset`, `TimeSpan`, `Guid` or `Uri` is written as a JSON value. A collection that implements `ICollection` or `IReadOnlyCollection<T>` is written as an array. A dictionary with string-like keys is written as an object, and one with other keys as an array of key and value pairs. A lazy `IEnumerable<T>` is not enumerated, because enumerating it again can change it, and is written as its type name. A `Task`, a `Task<T>` or a `ValueTask<T>` is written as its status, and with its result when it ran to completion, because its `ToString()` is the name of a compiler-made type (ipjohnson/VerificationGlue#363). The writer does not wait for it. Any other framework type is written as `{ "$type": "System.Net.IPAddress", "$text": "10.0.0.1" }`, from its `ToString()`. |
| 2 | Limit depth and size, and say what was cut. | The limits and the cut markers of [Size limits](#size-limits). |
| 3 | Use the run-time type when a writer for it exists. | The writer looks up `value.GetType()` in `ValueWriters` first, then the declared type. |
| 4 | A getter that throws writes a marker. An attribute leaves a member out. | A member whose getter throws is written as `{ "$threw": "InvalidOperationException" }`, and the writer goes on with the next member. `[DoNotWrite]` on a member leaves it out, for a property that loads data when it is read. |
| 5 | Write a reference for an object already written. | An object written earlier in the same record is written as `{ "$ref": "order.Customer" }`, the path of its first write, so a cycle ends. |
| 6 | Leave out null or default fields. Mark static fields as shared. | A member that is null or default for its type is left out. In the class state, static fields go under `"$shared"`. |
| 7 | An attribute redacts a member. | `[Redact]` on a member writes `"<redacted>"` in place of its value. |

A writer writes the public instance fields and the public properties with a getter and no index parameter, in declaration order. The writer of a test class also writes private members, as [The state of the test class](#the-state-of-the-test-class) says.

`[DoNotWrite]` and `[Redact]` are in `VerificationGlue`, which depends on nothing, so a project with the types under test can reference it. For a type the test project does not own, the assembly attributes `[assembly: DoNotWrite<User>(nameof(User.Orders))]` and `[assembly: Redact<User>(nameof(User.Password))]` in the test project do the same.

### How a value appears in a failure

The writer picks the first of these that applies to a value:

1. A writer the user registered for its run-time type.
2. A generated writer for its run-time type, then for its declared type.
3. The built-in writing of rule 1 for a primitive, a string, a date, a collection or a framework type.
4. Its `ToString()`, when the type overrides it. A record type does. The writer sees an override when `ToString()` returns something other than the type's name, which needs no reflection.
5. Its type name.

The console writes a value as compact JSON on one line. A value longer than 100 columns is written as indented JSON on the lines below its label. Nothing follows a value on its line, as [Where a location goes](#where-a-location-goes) says.

Under another runner, no generated writer exists, because the registration generator is part of `VerificationGlue.Tests`. Our checks there use steps 1, 3, 4 and 5.

### A writer of the user's own

A user changes how a type is written with a class that implements `IValueWriter<T>`:

```csharp
[ValueWriter]
public sealed class MoneyWriter : IValueWriter<Money>
{
    public void Write(Utf8JsonWriter writer, Money value, ValueWriteContext context) =>
        writer.WriteStringValue($"{value.Amount} {value.Currency}");
}
```

The registration generator finds classes marked `[ValueWriter]` with `ForAttributeWithMetadataName`, one class at a time, and registers each one in `ValueWriters`. A writer then applies to every value of that type, in every check, every tracked object and every field. Under another runner, the user registers it once with `ValueWriters.Add(new MoneyWriter())` in a module initializer. `ValueWriteContext` writes a nested value with the writer that applies to it and keeps the depth, the size limits and the references of rule 5.

Nothing binds to a call site, so a writer added or changed causes no work at each call.

## What the runner already holds

- **Parameters.** Each parameter is written by name with the value writers. A mock is written as `mock of IClock`. A service whose type comes from a project the test project references is marked `(under test)`, followed by `project` and the path of that project's folder relative to the record root, such as `project src/Shop`. The package's targets write the name and the path of each project reference into the test assembly's `AssemblyMetadata`, with the record root and the test project's folder, and the runner reads them there. The JSON file holds both the assembly name and the project path. A type declared in the test project itself also gets its file and line. Step 3 does not write that file and line. A type from a referenced project gets no file and line, because a compiled reference has no source location the generator can read.
- **Mocks.** `VerificationGlue.Mocks` already records each call for its call checks. The record reads that list. It shows the members in the order of their first call, and under each member its calls in the order they were received, each with its arguments by parameter name and what it returned or threw. Two calls with different arguments are two lines, so a reader sees which arguments got which answer.
- **Fakes.** Each service that `[Fake<T>]` replaced, written with the value writers. `FakeTimeProvider` is written as its current time.
- **HTTP.** `VerificationGlue.Tests.AspNetCore` records each request the test's `HttpClient` sent: the method, the path and query, the status, the content type and the start of each body. While the test runs, each request costs one list entry that holds the request and its response. The bodies are read when the record is built, so a body that the test disposed or read as a stream is shown as not read.
- **Log.** The app's log entries at `Information` or above that the attribution of [monitoring.md](monitoring.md#attribution) gives to the test.
- **Generated parameters.** A `[Generate]` parameter is written as `order (generated) = { ... }`, with its value as it was generated, which [Generated values](#generated-values) explains. The JSON file marks it `"generated": true`.
- **Rerun.** `dotnet run --project <project> -- --filter-uid "<uid>"`. The project's folder comes from the same metadata, written relative to the record root. When the attempt generated data and its seed came from the run's seed, the command ends with `--vg-seed` and that seed.

## Generated values

[generated-data.md](generated-data.md#the-failure-record) defines what the record adds for generated data. The record part of its step 8 built it.

```text
  params    buyer (generated) = { "Name": "Liam Okafor", "Email": "liam.okafor@example.org" }
  generated Generate.A<Shop.Parcel>(overrides) at ParcelTests.cs:14 = { "Email": "ava.harrison@example.com", "Weight": 7 }
  data      seed 1840023391 from run seed 81723, en, VerificationGlue.Data 1.0.0
  rerun     dotnet run --project tests/Shop.Tests -- --filter-uid "Shop.ParcelTests.Ships(Shop.Buyer)" --vg-seed 81723
```

- While the test runs, `GenerateReports.Listener` receives each value of a `Generate` call or a `[Generate]` parameter before its plan makes it. The runner keeps the list for the attempt. A passing test pays that list and the numbers each value drew.
- When the attempt fails, the record makes each value again with `GeneratedValue.Replay()`, which reads the numbers the value drew through the same plan. A test that changed the value afterwards still shows what it was given. A unique member gets the answers that the scope gave when the value was made, and a shared value of `[Generate(Shared = true)]` counts only when the scope held it then. A replay that throws writes `not replayed: <type>: <message>` in place of the value.
- A value of `Generate.Populate` is an instance the test made. The record writes it as it is when the record is built, after `, as it is now`, and the JSON file marks it `"filled": true`.
- The console names the file of a call by its name, because a long path would move every value below its label. The JSON file holds the path from the record root.
- A value that breaks a rule adds a line after it, `invalid   Customer.Email breaks [EmailAddress]`, with the path of the member, or the parameter's name for a rule of the value itself, and what declared the rule. A case of `Generate.EachInvalid<T>()` is in `generated` as `Generate.EachInvalid<Shop.CreateOrder>()`, because the test made its value when it read it. The JSON file holds the rule in both forms as `broken`, an object with `path`, `rule`, `from` and `text`, after `value`.
- The JSON file adds, for each value and each generated parameter: `seed`, the seed of its stream; `overridden`, the paths that its `Where` overrides set; `members`, each member that a rule of its plan filled, with its `path`, `pattern` and `reason` from the table above the plan; and `choices`, the numbers it drew. A replay that drew past the end of its numbers adds `"overran": true`.
- The `data` object holds `seed`, then `runSeed` or `"fixed": true` when `[Seed]` fixed it, then `culture` and `version`. The console line says `from run seed 81723` or `from [Seed]`.
- Each attempt replays the same seed, so a `RETRIED` record and the `FAILED` record show the same values.
- A record past the byte limit drops `generated` after `mocks` and before `params`.

## Other assertion libraries

A suite can move to `VerificationGlue.Tests` and keep xunit `Assert`, FluentAssertions or Shouldly. Their failures get every section except `check`. The `message` section holds the library's own exception message, unchanged. Its line comes from the first stack frame in a file of the test project, so under the JIT with a PDB it has a line. Under Native AOT the stack trace has no line, and the section says so.

## Cold-build cost

The figures are CPU seconds added to one assembly of `test/ColdBuild`, 3,334 tests with 37,342 checks, the unit of the [build-cost report](../research/verify-build-cost.md#how-to-read-this). A plain build of that assembly costs about 26 CPU seconds, and tier 3 added about 125 before it was removed on 2026-12-04. The benchmark's 10,000 tests are three such assemblies, so the figures for the whole benchmark are about three times these.

| Part | Code generated | Added CPU seconds, one assembly | Measured or estimated |
|---|---|---:|---|
| File, line and text of a check from caller-info attributes | None | 0 | Estimated. The generator-off build of the report already compiles every `Verify` call with `[CallerArgumentExpression]`. Two more caller-info parameters add constants to each call. |
| `Track` calls | None for a call | 0 beyond the fluent checks' 6 | Measured as part of the 6 CPU seconds in [fluent-checks.md](fluent-checks.md#cold-build-cost). The report measured 37,008 fluent checks and 3,334 `Track` calls in one build, so that figure already holds the `Track` calls. At the report's average of about 0.15 ms a call, they are about 0.5 of the 6. |
| `CaptureValue` and `DiffValue` | None beyond `Track` | 0 | Estimated. They compile as `Track` does. Their cost is at run time, one write of the value per call. |
| Class state | One method for each test class | 0 on the benchmark, about 0.3 for 334 classes with fields | Estimated. The benchmark's test classes have no fields, so they get no method. Registration's generated code cost about 13 CPU seconds for 16,670 lambdas in the report, about 0.8 ms each, and one method per class is of that size. |
| Finding the `Track` calls | None | 1.4 at most | Estimated. The report's `ToCall` transform took 62% of 25 generator seconds for 37,342 calls, about 0.4 ms a call with binding, and the benchmark has 3,334 `Track` calls. |
| JSON writers | One writer for each type | about 0.3 wall-clock seconds | Measured on 2026-12-04 with `dotnet run --project test/ColdBuild -c Release -- --writers --tests 3334 --assemblies 1 --repeat 5`: a median of 5.4 seconds with the writers off and 5.7 with them on, on an 11-core Arm64 Mac with .NET SDK 10.0.403. Each of the 334 classes has a field of a nested `Order`, and each test takes a `Basket`, so the build has 4 writers. The difference is within the spread of the single runs, which is 5.1 to 6.1 seconds. The off build defines `VERIFICATIONGLUE_NO_VALUE_WRITERS`, which also skips the walk of the member types. This figure is wall-clock time and the others in this table are CPU seconds. |
| A writer of the user's own | A registration line for each `[ValueWriter]` class | 0 on the benchmark | Estimated. The benchmark has none. |
| What the runner already holds | None | 0 | Estimated. The runner reads parameters, mocks and fakes that registration and the mocks already describe. |
| The record: sections, limits, JSON file, `--show-failure`, agent output | None. It is library code. | 0 | Estimated. |

Beyond the 6 CPU seconds of the fluent checks and the `Track` calls, the record adds about 1.5 CPU seconds to one assembly, all estimated. Most of that is finding the `Track` calls. The fluent checks themselves are in [fluent-checks.md](fluent-checks.md#cold-build-cost).

To turn these estimates into measurements, `test/ColdBuild` gets a configuration that writes the same tests with fluent checks, one `Track` call per test and one field per test class, built with the registration generator of `VerificationGlue.Tests`. Its `--writers` option already builds one field per test class and one parameter per test, with the writers off and on. The rest of that configuration and its budget come with step 5 of the next star's order of work, and the budget is set as open decision 8 says.

## Delivery

The parts land in the steps of the next star's [order of work](../next-star.md#order-of-work).

- **Step 3, the record from what the runner already holds.** The sections `FAILED`, `check`, `message`, `error`, `params`, `mocks`, `fakes`, `http`, `rerun` and `hint`, with the console limits and the rules for attempts. Checks get their file and line from caller-info attributes. `http` is work in `VerificationGlue.Tests.AspNetCore`. Until step 4, a value is written by steps 3 to 5 of [How a value appears in a failure](#how-a-value-appears-in-a-failure), and until step 6 the first `hint` names `--show-failure`, which does not exist yet.
- **Step 4, JSON writers and `Track`.** `ValueWriters`, the generated writers, `[ValueWriter]`, `[DoNotWrite]`, `[Redact]`, `Track`, `CaptureValue`, `DiffValue` and the `tracked`, `history` and `class` sections. The class state is written with the generated writers, so it cannot come before them. From this step a record with a `tracked` or `class` section and nothing cut has no `hint` line.
- **With [monitoring.md](monitoring.md).** The `log` and `values` sections read the attribution and the named values of that design, which is not built. They land with it.
- **Step 8 of [generated-data.md](generated-data.md#delivery), the record part.** The `generated` section, the `(generated)` mark of a parameter, the `data` line, `--vg-seed` in the rerun line, and the writers for the types of `Generate` calls. `test/VerificationGlue.Tests.Specs/GeneratedRecordSpecs.cs` covers them on the fixture's `GeneratedRecordTests.cs`.
- **Step 6, the record for an agent.** The JSON file, its limits, `--show-failure` and the output for a detected agent. Built: the runner reads each section into two models, one with the console's limits and one with the JSON file's, and writes the console text from the model, so `--show-failure` prints a stored record with the same code. `test/VerificationGlue.Tests.Specs/FailureFileSpecs.cs` covers the file, its limits and cuts, `--show-failure`, `[OwnProcess]` and the output for an agent, and compares three JSON records with committed files.

Acceptance is the next star's list for Goal 1. For this page in particular:

- A spec runs one failing test for each section and compares the console record and the JSON file with committed text, so a change to the order or the words shows in review.
- A spec runs the same failing test twice in separate processes and requires the same record both times.
- A spec runs a test that throws inside a referenced project and requires the frame of that project in the `error` section.
- A spec runs a test that fails its first attempt and passes its second, and requires no `FAILED` record and one `FLAKY` line in the output for a coding agent.
- The Native AOT sample prints a record with class state of a `partial` class and of a class that is not `partial`, with tracked objects, and with no trim or AOT warning.

## Open questions

- Open decision 5 of the next star: what `Track` does with no test running. This page follows its recommendation.
- `Track` is the next star's placeholder name. The owner has not confirmed it.
- The names `ValueWriters`, `IValueWriter<T>`, `[ValueWriter]`, `[DoNotWrite]`, `[Redact]`, `--show-failure` and `VERIFICATIONGLUE_AGENT` are proposals of this page.
- `FLAKY` as the word for a test that failed and then passed. The terminal of Microsoft.Testing.Platform uses "flaky" for the same case.
- Whether `[Redact]` should also apply by default to members named like a password or a key. A default protects CI logs, and it also hides a value a reader needed.
