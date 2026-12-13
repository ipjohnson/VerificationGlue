# Research spikes

These are the research spikes behind `docs/research/`. They are not product code. Nothing in `src/` may reference them, they are not packaged or tested in CI, and they are kept unchanged as evidence. The names in them (`VerifyGlue`, `Glue.Mocks`, `VerificationGlue` in the runner spike) are placeholders.

Each spike was copied from its temporary directory without `bin/` and `obj/`. The `generated/` and `Generated/` folders hold the generator output from the spike's own run. The `#line` paths in them point at the original temporary directory. Each spike pins the .NET SDK 10.0.403 in its `global.json`, or builds on .NET 10 when it has none.

Some projects fail to build on purpose. `assertions/Dup` has a type error inside a `[Verify]` method. `assertions/Name` shows error CS0119. `mocks/Scratch` triggers GM002.

## `assertions/`

The assertion rewrite spike from `docs/research/design-report.md` section 3. `Gen/VerifyGenerator.cs` clones each `[Verify]` method with every `Verify(...)` statement rewritten, and `Lib/VerifyGlue.cs` is the runtime.

It proved:

- The clone reports the value of every sub-expression. It calls each operand once and prints `<not evaluated>` for a short-circuited right side (`App`).
- `out var` and `await` inside `Verify(...)` work, and `#line` keeps stack traces on the original line (`App`).
- A Native AOT publish of `App` has no warnings and is 1.35 MB.
- Expression trees cannot compile ten C# forms, such as `is` patterns and `?.` (`Expr`).
- An interpolated message's holes run only on failure (`Msg`).
- An error inside a `[Verify]` body is reported twice (`Dup`).
- `Verify.Throws<T>` cannot coexist with `using static` `Verify(...)` (`Name`).
- About 2000 `[Verify]` methods with 6000 calls add about 4 s to a build, roughly 0.7 ms per call (`Perf`).

## `closure/`

The spike behind `Verify(() => ...)`, ipjohnson/VerificationGlue#118. `Gen/ClosureGenerator.cs` intercepts each `Verify(() => ...)` call and writes a copy of the lambda's body that reads the captured variables from the delegate's target. `Lib/Checks.cs` is the runtime. Build with `-p:ClosureGlueMode=rerun` for the first design, which runs the delegate and then the copy on failure. The default runs the copy once in place of the delegate.

It proved:

- Captured locals, parameters, `this`, loop scopes, async methods, primary constructor parameters and private members can be read back on SDK 10.0.403 (`App`, 27 cases).
- A Native AOT publish keeps the closure fields when each copy carries `[DynamicDependency(All, typeof(ContainingType))]`, and its output matches the JIT run. Without it, every read fails and the call falls back (`App`).
- It works in a TUnit test body under JIT and Native AOT (`TUnitApp`).
- Running the copy once fixes the second run of a side effect, such as `queue.Dequeue()` (`App`).
- With one captured `int`, a passing call cost 8 to 24 ns and 24 bytes, against 2 to 3 ns for the rerun design and about 1 ns for `Verify(bool)` (`App --perf`).
- A cached `FieldInfo.GetValue` costs 14 to 27 ns. An `[UnsafeAccessor]` with `[UnsafeAccessorType]` costs 0.35 ns, but it needs the compiler's display class name, which the generator cannot know (`Bench`).

## `ide/`

The Phase 0 IDE spike from `docs/research/ide-report.md`. One source set in `src/` builds against MTP 2.5.3 (`Mtp2`) and MTP 3.0.0-preview.26566.9 (`Mtp3`). `src/Generated` holds hand-written tier 3 copies with `#line` spans, test registration and a mock. `PdbCheck` prints the sequence points of the copies, and `tools/server_probe.py` drives the test host in server mode. Unlike the other spikes, its `global.json` sets `rollForward` to `disable`.

It proved:

- Discovery, UID-filtered runs and server-mode navigation data work on both MTP versions with no source change.
- A Native AOT publish has no trim or AOT warnings on both versions.
- Every visible sequence point of a copy maps to its original statement, and a passing `Verify` line takes one step.

The IDE results are recorded in the report.

## `mtp2/`

The MTP 2.5.3 build check from `docs/research/mtp-2-report.md`. Unlike the other spikes, it is a patch to the repository and not a project of its own. `mtp2.patch` moves the product to MTP 2.5.3 from nuget.org, `MtpProbe` is a test project with one test per result kind, and `compare.sh` and `ci-steps.sh` run the checks. `mtp2/README.md` says how to apply the patch and repeat them.

It proved:

- The product builds on MTP 2.5.3 with no source change and no new warning.
- Every test step of CI passes on MTP 2.5.3 on macOS arm64.
- The user-visible behaviour the report compares is the same on both versions, apart from the differences it lists.

## `flaky-reports/`

The check behind [Flaky results in the MTP report extensions](../docs/design/empty-and-flaky-tests.md#flaky-results-in-the-mtp-report-extensions). Unlike the other spikes, it builds a sample of the repository. `Reports.targets` adds `Microsoft.Testing.Extensions.GitHubActionsReport` 2.5.3 to `samples/TestsTimeLimits`, and `run.sh` runs its `[Retry(2)]` test four times with one history file. `flaky-reports/README.md` has the output.

It proved:

- The GitHub Actions report extension records the test as flaky from the runner's superseded attempt, in a direct run and under `dotnet test`.
- With no superseded attempt published, the extension records the test as not flaky.
- `dotnet test` on .NET SDK 10.0.403 counts the superseded attempt as a failure and exits with 0.

## `mocks/`

The mock spike from `docs/research/mocking-report.md`. `src/Glue.Mocks` is the 633-line runtime and `src/Glue.Mocks.Generator` is the 887-line generator.

It proved:

- A generated mock per interface supports `Returns`, `Arg.Any<T>()`, `Received()`, `Throws`, `When(...).Do(...)`, properties, indexers and events. A Native AOT publish of `Demo` has no trim or AOT warnings, is 1.9 MB and passes 28 of 28 checks.
- A generated module initializer that fills `MockFactory<T>` creates mocks without reflection or interceptors.
- An interceptor per `Arg` call site binds `calc.Add(0, Arg.Any<int>())` to the right argument.
- `[Mock]` on a parameter needs a hook of 7 to 12 lines per framework. It works with xunit v3, NUnit, MSTest and TUnit on the JIT (`Fx.*`).
- Interfaces from a compiled assembly can be mocked (`DllConsumer`, with `DllLib` as the source of `libs/Vendor.Contracts.dll`).
- A model that compares too little leaves a stale mock and CS0535 in a long-lived generator driver (`GenTests`).
- Unmockable types are reported as GM001 and GM002 (`Scratch`).

## `runner/`

The runner spike from `docs/research/design-report.md` section 2. `Core.cs` is a hand-written runtime and `Generated.cs` is a hand-written version of the code the test generator would emit for `UserTests.cs`.

It proved that the generated shape builds against Microsoft.Testing.Platform 2.5.3 alone, and that `--list-tests` and `--filter-uid` work. A Native AOT publish has no trim warnings, is 10.9 MB and runs 2 tests in 32 ms. The north star treats this MTP 2.5.3 result as historical evidence only.

## `aspnet/`

The app testing spike from `docs/research/aspnet-report.md`. `ShopApi.Tests/WebApp.cs` is an `ITestContainerBootstrap` that starts an ASP.NET Core app for a test, a class or the assembly. Unlike the other spikes, it references the projects under `src/`, so it uses the real names. It ran against commit 670d373.

Run `dotnet run` in `ShopApi.Tests` for the JIT results. Set `WEBAPP_WATCH_CONFIG=1` to leave the configuration watcher on, and pass `-p:ShowFailure=true` to add the test that fails on purpose. Run `dotnet publish -c Release -o bin/aot` in `ShopApi.Aot.Tests` for the Native AOT binary.

It proved:

- An unchanged top-level `Program.cs` starts inside the test process with no reflection. The bootstrap calls the compiler-written entry point through `UnsafeAccessor` and takes the host from the hosting `DiagnosticListener`.
- A `[Mock]` parameter reaches a minimal API endpoint and an MVC controller, and the app's log reaches the test's output.
- 46 tests with 45 app starts run in about 400 ms, with a median start of 3.1 ms. With the configuration watcher on, the median start is 64 ms or more.
- The app runs on TestServer by default and on a free Kestrel port with `Kestrel = true`.
- A Native AOT publish of `ShopApi.Aot.Tests` has no warnings, is 15.8 MB and runs 3 tests in 14 to 29 ms.
- A controller returns 404 unless the bootstrap passes the app's assembly name as `--applicationName`.

## `aspnet/Shapes/`

The entry point shapes spike from the "Entry point shapes", "An app that stops before it builds a host" and "Apps that start at once" sections of `docs/research/aspnet-report.md`. `Apps/` holds one app for each shape: `VoidApp`, `IntApp`, `TaskApp`, `TaskIntApp`, `MainApp`, `InternalApp`, `InternalIvtApp` and `StartupApp`, plus `ThrowApp` and `ReturnApp`, which stop before they build a host. `EntryGenerator` writes the entry type for each app from a `[WebAppEntry]` class in `Shapes.Tests`. `SymbolProbe` prints what a referencing compilation sees of each app's entry point. `ConcurrentBuild` builds hosts on many threads with no test bootstrap. Like `aspnet/`, it references the projects under `src/`.

Run `dotnet run --project Shapes.Tests` and `dotnet run --project SymbolProbe` in `aspnet/Shapes` for the JIT results. Pass `-p:ShowFailure=true` to add the two tests that fail on purpose, and `-p:ShowCompileError=true` to add the hand-written entry type that fails with CS0122. Run `dotnet publish Shapes.Aot.Tests -c Release -o <dir>` for the Native AOT binary, and set `WEBAPP_SERIAL_BUILD=1` when you run it to build one host at a time. Run `ConcurrentBuild <threads> slim|startup|mixed` after a publish to build hosts at once.

It proved:

- The bootstrap starts top-level statements that return `void`, `int`, `Task` and `Task<int>`, an explicit `Main` in a static class, an internal `Program` with and without `InternalsVisibleTo`, and a `Startup` app built with `Host.CreateDefaultBuilder`. Each shape's test passes on the JIT and under Native AOT. Under Native AOT the `Startup` app's test passes only when hosts build one at a time.
- A generator in the test project can read every shape after it sets `MetadataImportOptions.All`. In a build it sees only the PE entry point, which is the compiler's `<Main>` for an async shape. The generated accessor names the app's type as a string and needs no `InternalsVisibleTo`.
- An accessor for a method that does not exist throws `MissingMethodException` on the JIT and under Native AOT.
- An app that throws before it builds a host fails the test with the app's exception. An app that returns first fails it with the exit code.
- 16 apps that start at once on 16 threads each get their own host and their own mock.
- Under Native AOT, hosts with a `Startup` class that build at once can fail with a `NullReferenceException` in `ActivatorUtilities.CreateInstance`, with no test bootstrap involved. A Native AOT publish of `ConcurrentBuild` fails in 3 of 100 runs with `Startup` hosts only, in 14 of 100 with mixed hosts, and in 0 of 100 with `CreateSlimBuilder` hosts.

## `allocations/`

The spike behind allocation checks, ipjohnson/VerificationGlue#245. `Program.cs` measures the bytes that a block of code allocates while 8 other threads allocate without pause. It compares three counters: the process counter, the thread counter, and `AllocationFlow`, which adds up the thread counter for each stretch that a thread runs under one async flow.

Run `dotnet run -c Release` for the JIT results, and `dotnet publish -c Release -o bin/aot` for the Native AOT binary.

It proved, in 3 runs on the JIT and 3 under Native AOT:

- `GC.GetAllocatedBytesForCurrentThread`, read before and after sync code, is exact while the other threads allocate about 20 GB. The three cases gave 0, 1,024 and 48 bytes a call. 3,000 measurements of 1,000 calls were exact with about 3,000 garbage collections between them.
- The same two reads around an `await` are wrong, because the method resumes on another thread. The results ran from -7,954,952 to 7,871,920 bytes where about 12,800 were expected.
- An `AsyncLocal` with a change handler counts the bytes of one async flow across threads. With 20 flows at once, 990 to 1,000 of every 1,000 runs matched the expected bytes exactly. The other runs were 24 to 64 bytes high, and one of 6,000 was 584 bytes high.
- Async code itself varies. The same method allocates 104 bytes when its `await` has to wait and 0 bytes when the task is already complete.
- Work that does not carry the execution context is not counted. A 100,024-byte array counted through `Task.Run` and did not count through `ThreadPool.UnsafeQueueUserWorkItem`.
- `ExecutionContext.Restore` leaves the flow without allocating. Setting the `AsyncLocal` back allocates, which added about 100 bytes to each measurement in the first version of the spike.
- The total can be read only after the thread that completed the task has left the flow. A read before that missed 3,072 bytes in 1 of 1,000 runs under Native AOT.
- Under Native AOT the first use of a thread-static on a thread allocates its storage. The handler reads its thread-static before it reads the counter.
- A Native AOT publish has no warnings and is 1.7 MB.

## `mock-span/`

The spike behind `Span<T>` parameters on a mock, ipjohnson/VerificationGlue#246. `Program.cs` holds two mocks written by hand in a shape the mock generator could emit. One mocks `ISpanFormattable` from the BCL. The other mocks an interface with a `ReadOnlySpan<byte>` parameter and a `ReadOnlySpan<byte>` return value.

Run `dotnet run -c Release` for the JIT results, and `dotnet publish -c Release -o bin/aot` for the Native AOT binary.

It proved, with 10 checks that pass on the JIT and under Native AOT:

- A matcher for a span parameter can hold a predicate or a copy of the expected items, and never a span. `Func<ReadOnlySpan<char>, bool>` compiles on .NET 10.
- A handler delegate for a member can write into the caller's stack buffer and set an `out` parameter.
- String interpolation calls the mock through `ISpanFormattable.TryFormat`.
- A call record can keep a copy of a read-only span, so calls are counted by content.
- A span return value can come from an array that the setup holds.
- A generic method with `allows ref struct` takes a span as its type argument and returns it by value. `Arg.Any<T>()` returns `ref T`, which needs a place to store a `T`, so a span needs a method like this one.
- A Native AOT publish has no warnings and is 1.1 MB.

## `telemetry/`

The spike behind attributing telemetry to tests. `Program.cs` runs 200 tests, 32 at a time, against one app on TestServer. Each test sets an `AsyncLocal` test id, starts a root span tagged `test.id`, and sends 3 requests at once. The app makes spans and measurements in its middleware, its endpoint, after an `await`, in `Task.Run`, in `ThreadPool.UnsafeQueueUserWorkItem` and in a `BackgroundService`. It tags each one with the test that sent the request, read from a header, so every attribution is checked against the truth. An `ActivityListener` and a `MeterListener` attribute what they see in two ways. `async-local` reads the test id on the thread that starts the span or records the measurement. `trace-id` finds the test whose root span has the same trace id as the span, or as `Activity.Current` when the measurement is recorded.

The spike runs eight modes. They turn on or off `TestServerOptions.PreserveExecutionContext`, a client handler that writes a `traceparent` header, and starting the host with `ExecutionContext.SuppressFlow`. Run `dotnet run -c Release` for the results, and pass a number to change the test count. The program exits with 1 when any span or measurement has a different outcome from the one recorded here.

It proved, in 5 runs of 200 tests and 1 of 1,000 on the JIT:

- With `PreserveExecutionContext = true`, both ways attribute every request span and measurement to the right test. That covers the hosting span `Microsoft.AspNetCore.Hosting.HttpRequestIn`, the app's own spans before and after an `await` and in `Task.Run`, the app's `shop.orders` counter and the hosting `http.server.request.duration` histogram. No span or measurement went to the wrong test.
- With `PreserveExecutionContext = true`, the hosting span joins the trace of the test's root span with no `traceparent` header.
- `http.server.request.duration` is recorded while the hosting span is still `Activity.Current`, so `trace-id` works for it.
- TestServer does not flow the execution context by default. With `PreserveExecutionContext = false`, `async-local` attributes nothing inside the app, and the hosting span starts a new trace.
- With `PreserveExecutionContext = false`, a client handler that writes a `traceparent` header from `Activity.Current` makes `trace-id` attribute every request span and measurement. `async-local` still attributes nothing inside the app.

Attribution fails in two places:

- Work that does not carry the execution context cannot be attributed by either way. Every span started from `ThreadPool.UnsafeQueueUserWorkItem` was missed in every mode.
- A host started inside a test captures that test's execution context. Its `BackgroundService` spans and measurements went to the wrong test in every mode that started the host this way, by both ways. Starting the host inside `ExecutionContext.SuppressFlow` leaves them with no test.

## `registration/`

The spike behind "Compact registration" in [docs/design/tests.md](../docs/design/tests.md#compact-registration). It measured what `VerificationGlue.Tests.Generator` writes for each test and what a shape with data and one hook class would cost instead. It ran on 2026-12-07 from `samples/GenSize` in a worktree, with the scripts in a temporary directory, and SDK 10.0.403. `Scenarios/GenSize.csproj` references `src/` from that location.

- `Scenarios` holds 13 test classes, one for each shape: a sync test, an async test, `[Row]`, `[Values]`, `[RowSource]`, `[Mock]`, settings attributes, class rows, an inherited test, ten tests, a fluent check, `VerifyEquivalent` and `Mock.Of<T>()`. `Scenarios/generated` holds the files the three generators wrote for them in a Debug build.
- `bulk/make.py` writes 10 classes of 100 tests in three variants: plain methods, `[VerifyTest]` methods for today's generator, and the compact shape with a UTF-8 literal of data and a hook class. `bulk/make2.py` writes two more variants of the compact shape: the row values as C#, and the data as C# object creation with the row values as C#. `bulk/Stubs.cs` stands in for the runtime types, which do not exist.
- `harness` compiles each variant's sources in process with Roslyn 4.14 and reports the minimum and median of several compiles. `bulk/run.sh` built the variants with `dotnet build` for the DLL sizes.
- `hook-sketch` is one test class with a constructor service, a sync test, an async test, two rows, a `[Mock]` parameter, settings attributes, a user attribute and `[RowSource]`, and its registration in the compact shape. It compiles against `hook-sketch/Stubs.cs`. The sketch uses an interface for the hooks, and the design uses the abstract class `TestClassHooks`.

It proved:

- Today a test costs about 20 generated lines and 1.1 KB of source, and 1.2 KB of a Release DLL. Each `[Row]` repeats the whole descriptor, so a method with three rows of two `int` values costs 5.2 KB of DLL (`bulk`, 1,000 tests).
- The compact shape cut the DLL of 1,000 tests from 1,147 KB to 55 KB, and with three rows each from 4,946 KB to 93 KB (`bulk`).
- Writing the row values as C# and writing the data as C# object creation compiled in the same time as the UTF-8 literal, within the spread of the runs (`harness`).

The compile times are not exact. Other builds loaded the machine during every run, with a load average between 44 and 132 on 11 cores. Today's registration of 1,000 tests with three rows each took 4,020 ms against 85 ms for the compact shape in one run, as wall time on all cores, and 4,938 ms against 901 ms in another, as CPU time on one thread.

## `data-engine/`

The engine spike of the generated data design, ipjohnson/VerificationGlue#466. It compares our own recorded source with CsCheck 5.0.2 and Hegel 0.4.6 against criteria written before it ran, which [Engine spike](../docs/design/generated-data.md#engine-spike) states. `Source` is our source and reducer, `Engines` drives the mock sequence generator of `test/Hardening.Specs` from each engine, and `Aot`, `AotCsCheck` and `AotHegel` are the Native AOT apps. `data-engine/README.md` says how to run each part, and `results/` holds the output.

It proved, on macOS arm64 and in Docker on Linux arm64 and x64:

- Each engine gives the same numbers, the same sequences and the same replay of a saved case on the three platforms. Windows was not run.
- Each engine finds `ModelFault.FirstSetupWins` and `ModelFault.CheckConsumesSequences` on 10 of 10 seeds. Only the hand-written `Shrinker` reduces every case to at most 3 ops. Ours reduces 34 of 40 to at most 3 ops and the rest to 4, in about 600 runs.
- Our source and CsCheck publish under Native AOT with no warning. Hegel reports IL2026 and IL2075 and needs its native library beside the binary.
- A draw costs 8.5 to 9.6 ns on our source, 4.6 to 7.2 ns on CsCheck and 204 ns on Hegel.
- The `Where(t => t.Member)` chain read through `[CallerArgumentExpression]` and a Brotli blob in a `ReadOnlySpan<byte>` publish under Native AOT with no warning, and print the same as the JIT.

## `benchmarks/`

The spike behind [VerificationGlue.Tests.Benchmarks](../docs/design/benchmarks.md#the-spike). It is a `VerificationGlue.Tests` test project that runs BenchmarkDotNet 0.15.8 with the in-process toolchain from inside its tests. Like `aspnet/`, it references the projects under `src/`. `Benchmarks.cs` holds the BenchmarkDotNet classes, and each test writes its answers to `results/<name>.<configuration>.txt`.

Run `./run.sh` for every test in Release and the Debug tests in Debug. It writes `results/run.log`.

It proved, on 2026-12-13 on a loaded 11-core machine:

- `BenchmarkRunner.Run<T>` with `InProcessEmitToolchain` or `InProcessNoEmitToolchain` works inside a test under Microsoft.Testing.Platform 2.5.3, in the test's process.
- Two methods take 12.88 s to 14.51 s with `Job.ShortRun`, 4.50 s to 10.41 s with one warmup and 15 iterations of 50 ms, and 219.93 s with `Job.Default`.
- `DebuggableAttribute.IsJITOptimizerDisabled` is true for the test assembly and its project references in Debug, and false in Release. In Debug, BenchmarkDotNet's `JitOptimizationsValidator` lets a run go on with `ManualConfig.CreateEmpty()` and stops it with `DefaultConfig`.
- Our code can run BenchmarkDotNet's statistical test, `new SimpleEquivalenceTest(MannWhitneyTest.Instance).Perform(...)` from Perfolizer 0.6.1, on `new Sample(report.ResultStatistics.OriginalValues)`. At its default significance level of 1E-05 it needs 10 iterations on each side, unless the shift between the samples is larger than the faster sample's median.
- A report exposes the mean, median, error, percentiles, iterations, allocated bytes, Gen0, Gen1 and Gen2 collections and the parameters of each case through public members. A `[Params]` on the class multiplies the `[Arguments]` cases of every method.
