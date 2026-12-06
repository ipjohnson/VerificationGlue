# Per-test monitoring in VerificationGlue.Tests

Status: design. Parent: [tests.md](tests.md). Issue: ipjohnson/VerificationGlue#249. Evidence: [`spikes/telemetry`](../../spikes/telemetry/Program.cs) and [`spikes/allocations`](../../spikes/allocations/Program.cs), described in [`spikes/README.md`](../../spikes/README.md).

A test can see what the code under test did beyond its return values: its spans, its metric measurements, its log entries and the time each phase took. It asks for one by taking an observer as a parameter. The observer gets what the test caused while other tests run in parallel, and it can add named values and files to the test's result. A test that takes no observer pays nothing.

The design has three parts, and every observer is built on them:

1. [Attribution](#attribution). A callback that sees a span, a measurement or a log entry finds the test that caused it.
2. [Values and files on a test result](#values-and-files-on-a-test-result). An observer or a test adds a named value or a file, and the terminal, TRX and a run file show it.
3. [Opt-in by parameter](#opt-in-by-parameter). An observer is a test parameter, as a `[Mock]` is.

## What the user gets

```csharp
[assembly: Observe<TestTrace>]

public partial class OrderTests
{
    [VerifyTest]
    [WebApp<Program>]
    public async Task Places_an_order(HttpClient client, TestMetrics metrics, TestLog log)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder("SKU-7", 2));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        metrics.Sum("shop.orders").Should().Be(1);
        log.Entries.Count(entry => entry.Level == LogLevel.Warning).Should().Be(0);
    }
}
```

- When any test of the assembly fails, its output lists the spans of the requests it sent, as a tree with names, durations and status.
- `metrics` holds only the measurements this test caused, so `shop.orders` is 1 while other tests place orders at the same time.
- `log` holds the log entries of this test. An entry at `LogLevel.Error` or above fails the test unless the test expects it.
- Every result carries the time the test spent waiting for its class scope, building its container, running and cleaning up.

The names `TestTrace`, `TestMetrics`, `TestLog`, `Observe<T>` and `ITestObserver` are placeholders. Each follow-up issue settles its own.

## Decisions

- An observer belongs to one test. It starts before the test's container is built and ends after the container is disposed, so it sees the app start and stop.
- `TestContext.Current` is the first way to find the test. The test's trace id is the second, for work that carries a `traceparent` header and not the execution context.
- The bootstrap sets `TestServerOptions.PreserveExecutionContext` for every TestServer app, not only shared ones.
- Work that belongs to no test is dropped. No observer sees it, and it is not guessed.
- A named value goes into the test's output and into one run file. It does not use `TestMetadataProperty`, which MTP uses for traits.
- No listener exists until the first test that takes an observer starts.

## Attribution

### The rule

An observer's callback runs on the thread that does the work. It finds the test in two steps:

1. `TestContext.Current`, the `AsyncLocal` the runner sets for the test's flow.
2. When that is null, the trace id of `Activity.Current`, or of the span itself in `ActivityStarted`. The runner keeps a map from the trace id of each test's root span to its `TestContext`.

A span is attributed when it starts, and a measurement when it is recorded. `TestContext.Current` is null once a test ends, even on a flow it started, so late work does not reach an ended test. The runner removes the test's trace id from the map at the same point.

### The root span

When an observer that needs a trace id is on, the runner starts an `Activity` from its own `ActivitySource`, named `VerificationGlue.Tests`, as the root of the test. It is tagged `test.id` with the test's UID. It starts after `TestContext.Enter` and stops after the test's container is disposed. Without such an observer, no listener samples the source, `StartActivity` returns null, and nothing is allocated.

### What the spike shows

`spikes/telemetry` runs 200 tests, 32 at a time, against one app on TestServer. Each test sends 3 requests at once. The app makes spans and measurements in its middleware, its endpoint, after an `await`, in `Task.Run`, in `ThreadPool.UnsafeQueueUserWorkItem` and in a `BackgroundService`. It ran 5 times with 200 tests and once with 1,000.

- With `PreserveExecutionContext = true`, `TestContext.Current` and the trace id both attribute every request span and measurement to the right test **(verified)**. That covers the hosting span `Microsoft.AspNetCore.Hosting.HttpRequestIn`, the app's spans before and after an `await` and in `Task.Run`, a counter of the app, and the `http.server.request.duration` histogram. No span or measurement went to the wrong test.
- With `PreserveExecutionContext = true`, the hosting span joins the trace of the test's root span with no `traceparent` header **(verified)**.
- `http.server.request.duration` is recorded while the hosting span is still `Activity.Current`, so the trace id works for it **(verified)**.
- With `PreserveExecutionContext = false`, the default, `TestContext.Current` attributes nothing inside the app **(verified)**. A client handler that writes `traceparent` from `Activity.Current` makes the trace id attribute every request span and measurement **(verified)**.

### What the runner and the bootstrap change

- `HostCapture` sets `PreserveExecutionContext = true` for every TestServer app. Today it sets it only for a shared app. A per-test app writes its log to the test's own output, so it did not need the setting. A listener is process-wide, so a per-test app's spans now need it too.
- `BuildSharedAsync` calls `TestContext.Leave()` today, so a shared container does not see the test that started its build. It also sets `Activity.Current` to null. Otherwise the trace id would attribute the shared app's background work to that test. The spike found that a host started inside a test sends its `BackgroundService` spans and measurements to that test by both ways **(verified)**. Starting the host without the test's context leaves them with no test **(verified)**.
- An app on Kestrel does not get the test's execution context. `HttpClient` writes a `traceparent` header from `Activity.Current`, so the trace id should attribute its request spans **(not verified)**. The trace issue adds a spec for this.

### The limit

Work that does not carry the test's execution context and sends no `traceparent` header is attributed to no test. The known cases:

- `ThreadPool.UnsafeQueueUserWorkItem` and other APIs that drop the execution context. The telemetry spike missed every span started this way in every mode. The allocations spike missed a 100,024-byte array.
- A `BackgroundService`, a timer or a channel reader of a shared app. Its work started with the app and not with a test.
- A request that Kestrel serves, for an observer that uses only `TestContext.Current`, such as the log. `SharedAppSpecs.A_request_to_a_shared_app_on_Kestrel_logs_to_no_test` shows it for the log today.
- A message that another process handles, such as a container under Testcontainers.

A guide page lists these cases with what a test can do instead: use a per-test app, or run the test in an `Exclusive` schedule group and read process-wide totals.

### Listeners that are not covered yet

`ActivityListener` and `MeterListener` are verified by the telemetry spike. `ILogger` is verified for a shared app on TestServer by `SharedAppSpecs`. `DiagnosticListener`, which SQL client libraries and Entity Framework Core use, is not verified. An observer of SQL commands needs a spike first.

## Values and files on a test result

### The API

`TestContext` gets two methods. A test calls them through `TestContext.Current`, and an observer through the context it is given.

| Member | Meaning |
|---|---|
| `AddValue(string name, string value)` | A named value of this test, such as `allocated.bytes` = `48120`. A second value with the same name replaces the first. |
| `AddFile(string path, string? description = null)` | Copies the file under the results directory now and attaches the copy to the result. |

The file is copied when `AddFile` is called, because the test's cleanup may delete the original. ipjohnson/VerificationGlue#269 built `AddFile` with console capture. It copies to `files/<test ID>/` under the results directory. This design adds `AddValue` and the run file.

Both throw `InvalidOperationException` once the test has ended. Each attempt of a retried test has its own values and files, as each attempt has its own output in [time-limits-and-attempts.md](time-limits-and-attempts.md#results-and-trx).

### How a value reaches a report

- The output. The runner appends a `Values:` block with one `name = value` line each to the test's output. The terminal shows it for a failed test, and TRX keeps it as `StdOut`, as it keeps all output today.
- The run file. When any test of the run added a value, the runner writes `values.csv` under the results directory at the end of the run, with one row for each test UID, name and value. It publishes the file as a `SessionFileArtifact`. A run report, such as the tests that allocate most, reads this file.

`TestMetadataProperty` is not used. MTP carries traits in it, and Test Explorer would show each value as a trait.

### How a file reaches a report

The runner publishes each file as a `FileArtifactProperty` on the test's result. The TRX extension reads `FileArtifactProperty`, copies the file into its own folder and lists it under `ResultFiles`. `OutputSpecs` checks that a TRX report lists the file.

### Phases

The runner already times each test with one `Stopwatch` and publishes a `TimingProperty`. It adds a `StepTimingInfo` for each phase of `TestRunner.RunAsync`:

| Step id | From | To |
|---|---|---|
| `scope` | the start | the class scope is ready, including a shared build the test waits on |
| `container` | after the skip conditions | the test's container or app is built |
| `body` | the first middleware | the test class instance is disposed |
| `cleanup` | `OnDisposingAsync` of the listeners | the container is disposed and the checks are read |

The steps are on for every test, because they cost four clock reads. The TRX extension does not read step timings, so the runner also writes them to the run file, with names such as `phase.container`. They are not added to the test's output.

## Opt-in by parameter

### The observer type

An observer implements `ITestObserver`:

```csharp
public interface ITestObserver
{
    ValueTask OnStartedAsync(TestContext context);
    ValueTask OnEndedAsync(TestContext context, IReadOnlyList<Exception> failures);
}
```

The runner creates each observer of a test after `TestContext.Enter` and before `NotifyCreatedAsync`, and calls `OnStartedAsync`. It calls `OnEndedAsync` after the container is disposed and the checks are read, and before `TestContext.End`. `failures` holds the test's failures so far, so an observer can write only on failure. An observer can add a failure by throwing, as a disposal failure does. `OnEndedAsync` runs on every path: a pass, a failure, a skip from the body, a cancelled run and a timed-out attempt. When `OnStartedAsync` throws, the test fails, and `OnEndedAsync` still runs for every observer that started.

### How a test asks for one

- A test method parameter whose type implements `ITestObserver`. The generator recognizes it, as it recognizes `TestContext`, `CancellationToken` and `ITestOutput`. It is not resolved from the container.
- `[Observe<T>]` on the method, the class or the assembly, for an observer the test body does not read, such as the trace on failure.

The generator writes the observer types of each test into its `TestDescriptor`, with a `new T()` factory for each, so the runner reads no attribute and uses no reflection. A parameter and an `[Observe<T>]` of the same `T` share one instance. A type without a public parameterless constructor is a build error with the next free VGT ID.

### What a test that takes no observer pays

- The generator writes an empty observer list for it.
- The runner adds one check of that list to `RunAsync`.
- No `ActivityListener` and no `MeterListener` exists until the first test that takes such an observer starts. After that, a callback for a span or measurement of a test without an observer reads `TestContext.Current` or the trace-id map and returns. The `ActivityListener`'s `Sample` returns `None` for it, so its spans are not created by this listener.

The cost of the listeners once they exist is measured in the trace issue, with 1,000 tests of which one takes an observer.

### Observers of a shared app

An observer belongs to the test. It sees a shared app's work for the requests of its test. It does not see the app start, because the app is started outside any test. A class-scoped or assembly-scoped observer is [not in this design](#not-in-this-design).

## The first observers

| Observer | Package | What it gives | Issue |
|---|---|---|---|
| The base | `VerificationGlue.Tests` | `ITestObserver`, `[Observe<T>]`, the attribution map and root span, `AddValue`, the run file and the `PreserveExecutionContext` change | ipjohnson/VerificationGlue#299 |
| `TestTrace` | `VerificationGlue.Tests` | The test's spans. It writes them as a tree to the output of a failed test. | ipjohnson/VerificationGlue#300 |
| `TestMetrics` | `VerificationGlue.Tests` | The test's measurements, by instrument name and tags, with `Sum` and `Count` | ipjohnson/VerificationGlue#301 |
| `TestLog` | `VerificationGlue.Tests.AspNetCore` | The test's log entries. An entry at `LogLevel.Error` or above fails the test unless the test expects it. | ipjohnson/VerificationGlue#302 |
| Phases | `VerificationGlue.Tests` | The `StepTimingInfo` of each phase on every result | ipjohnson/VerificationGlue#303 |

`TestTrace` and `TestMetrics` use only `System.Diagnostics`, which every target framework of `VerificationGlue.Tests` has. `TestLog` needs `Microsoft.Extensions.Logging`, which only the ASP.NET Core package references, and it reads entries from the `OutputLoggerProvider` the bootstrap already installs. A log observer for a container from `VerificationGlue.Tests.DependencyInjection` waits until that package adds a logger provider.

The order is the base, then the trace and the phases, then the metrics and the log. The trace issue verifies Kestrel and the listener cost. The phases do not depend on the base and can ship first.

### Observers that come later

- The bytes a test allocates in all. It needs the flow counter of ipjohnson/VerificationGlue#245 and adds `allocated.bytes` as a value, so the run file lists the tests that allocate most.
- The SQL commands a test runs. It needs a spike of `DiagnosticListener` for `Microsoft.Data.SqlClient` and Entity Framework Core.
- Console output for each test. ipjohnson/VerificationGlue#269 built it without an observer: the runner routes `Console.Out` and `Console.Error` to the running test.

## Not in this design

- An observer for a class or assembly scope, such as the spans of a shared app's start.
- Export to an OpenTelemetry collector. A user who wants one configures OpenTelemetry in the app, and its spans carry the `test.id` tag of the root span through the trace.
- A typed MTP property for values. The run file stands in for it until MTP has one.
- Attribution of work in another process.

## Delivery

- [ ] The base: `ITestObserver`, `[Observe<T>]`, the generator's observer list and diagnostic page, the trace-id map and root span, `AddValue`, the run file, `PreserveExecutionContext` for every TestServer app and `Activity.Current` cleared for a shared build. Lifecycle specs for each path in [The observer type](#the-observer-type).
- [ ] The phases, with a spec that reads the `StepTimingInfo` of a test with a slow container.
- [ ] `TestTrace`, with a spec of parallel tests on one shared app, each with its own spans, and a Kestrel spec.
- [ ] `TestMetrics`, with the same parallel spec for a counter and a histogram.
- [ ] `TestLog`, with specs for an error that fails a test and one that the test expects.
- [ ] Pages: a guide page for each observer, a page on the limit, sections in [the test lifecycle](../guide/test-lifecycle.md), and `src/VerificationGlue.Tests/llms.txt`.
