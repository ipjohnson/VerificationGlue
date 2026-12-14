# VerificationGlue.Tests.Benchmarks: run a BenchmarkDotNet benchmark in a test

Status: design, 2026-12-13. [Rollout](#rollout) steps 1 and 2 are built in `src/VerificationGlue.Tests.Benchmarks`, and step 3 is the analyzer `BenchmarkTestAnalyzer` in `src/VerificationGlue.Tests.Generator`, with their specs in `test/VerificationGlue.Tests.Benchmarks.Specs`, the guide [Check a benchmark in a test](../guide/benchmark-tests.md) and its sample `samples/TestsBenchmarks`. Step 4 is not built. Parent: [tests.md](tests.md). Companion: [fluent-checks.md](fluent-checks.md), whose failure format the checks use. Evidence: `spikes/benchmarks`, whose results are in [The spike](#the-spike).

A test marked `[BenchmarkTest<T>]` runs the BenchmarkDotNet class `T` once, with no other test beside it, and takes the results as parameters. The test checks allocations, GC collections and relative speed with fluent checks. A failed check shows the numbers BenchmarkDotNet measured. BenchmarkDotNet measures, and VerificationGlue runs it from a test and checks what it measured.

## Decided on 2026-12-13

The owner decided these on 2026-12-13. This page records them and does not reopen them.

1. **Decided.** We build on BenchmarkDotNet and do not compete with it. BenchmarkDotNet measures, and VerificationGlue runs it from a test and checks the results with fluent checks.
2. **Decided.** The package is `VerificationGlue.Tests.Benchmarks`. A test has no `[VerifyTest]`. The `VerificationGlue.Tests` generator discovers it through the open rule of decision 4, not by the attribute's name. A test looks like this:

   ```cs
   [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), nameof(ParserBenchmarks.ParseLegacy))]
   public void Parser_stays_allocation_free_and_beats_the_old_one(BenchmarkResult parse, BenchmarkResult parseLegacy)
   {
       parse.Allocated.Should().Be(0);
       parse.Should().BeFasterThan(parseLegacy);
   }
   ```

3. **Decided.** `BenchmarkTestAttribute<T>` implements `ITestAttribute`, `ITestMiddleware` and `ITestParameterProvider`. As an `ITestMiddleware` it runs the benchmark, and as an `ITestParameterProvider` it binds the results. Its class carries `[ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]`, which the generator honors, so a benchmark runs with no other test beside it.
4. **Decided, changed at 13:29 UTC.** The generator discovers as a test any method with an attribute whose name ends in `Test` and whose class implements the marker interface `VerificationGlue.Tests.ITestAttribute`. `VerifyTestAttribute` implements it too. The generator keeps a separate path for `[VerifyTest]` only if the cold build shows that the open rule costs time. The first form of decision 2, earlier the same day, had the generator find `[BenchmarkTest<T>]` by its name.

The rest of this page settles the proposals of the same conversation. Where the spike changed a proposal, the section says so and gives the measurement.

## What the user gets

```cs
using VerificationGlue.Fluent;
using VerificationGlue.Tests.Benchmarks;

public class ParserTests
{
    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), nameof(ParserBenchmarks.ParseLegacy))]
    public void Parser_stays_allocation_free_and_beats_the_old_one(BenchmarkResult parse, BenchmarkResult parseLegacy)
    {
        parse.Allocated.Should().Be(0);
        parse.Should().BeFasterThan(parseLegacy);
    }

    [BenchmarkTest<ParserBenchmarks>]
    public void Parse_is_at_most_half_the_time_of_the_baseline(BenchmarkResult parse)
    {
        parse.Ratio.Should().BeLessThan(0.5);
        parse.Gen0.Should().Be(0);
    }

    [BenchmarkTest<CaseBenchmarks>(nameof(CaseBenchmarks.Allocate))]
    public void Allocate_costs_its_array_and_nothing_more(BenchmarkResult allocate)
    {
        foreach (var size in allocate.Cases)
        {
            size.Allocated.Should().Be(24 + (4 * (int)size.Parameters["Size"]!));
        }
    }
}
```

`ParserBenchmarks` and `CaseBenchmarks` are ordinary BenchmarkDotNet classes, the ones in `spikes/benchmarks/Benchmarks.cs`. The first two tests share one run of `ParserBenchmarks`, because the empty filter of the second test selects the same methods as the filter of the first. The third test's check holds in the spike: `Allocate` allocated 88 bytes for `Size = 16` and 4,120 bytes for `Size = 1024`.

A failed check gives the usual fluent failure with one `detail` line of BenchmarkDotNet's numbers:

```text
check     parse.Allocated.Should().Be(0)
at        ParserTests.cs:9
actual    parse.Allocated = 184
expected  0
detail    184 more than expected
          ParserBenchmarks.Parse: 137.7 ns ± 2.1 ns, Gen0 0.0219 per 1,000 operations, 15 iterations; report BenchmarkSpike.ParserBenchmarks-report-github.md
```

[Failure messages](../guide/messages.md#benchmark-checks) shows the real messages, from tests of `test/VerificationGlue.Tests.Benchmarks.Fixture` that fail on purpose.

## Package

`VerificationGlue.Tests.Benchmarks` targets net10.0 and net8.0, as `VerificationGlue.Tests` does. It depends on the exact version of `VerificationGlue.Tests` and on `BenchmarkDotNet` 0.15.8 or later. BenchmarkDotNet 0.15.8 pins `Perfolizer` to exactly 0.6.1, and Perfolizer depends on `Pragmastat` 3.2.4. The statistical test lives in those two packages, as [Question 3](#question-3-the-statistical-test) shows.

The package is not marked AOT compatible, because BenchmarkDotNet is not. A test project that publishes with Native AOT can still reference it. Its benchmark tests skip there, as [Debug builds and Native AOT](#debug-builds-and-native-aot) says.

## The attribute

```cs
namespace VerificationGlue.Tests.Benchmarks;

[AttributeUsage(AttributeTargets.Method)]
[ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]
public sealed class BenchmarkTestAttribute<T> : Attribute, ITestAttribute, ITestMiddleware, ITestParameterProvider
    where T : class
{
    public BenchmarkTestAttribute(params string[] methods);

    public IReadOnlyList<string> Methods { get; }
    public BenchmarkJob Job { get; set; }                  // BenchmarkJob.Test by default
    public bool RunNonOptimized { get; set; }              // false by default
}

public enum BenchmarkJob { Test, Short, Default }
```

- The strings filter which `[Benchmark]` methods of `T` run. An empty list runs all of them. A name that is not a `[Benchmark]` method of `T` fails the test before anything runs, and the message lists the methods of `T`. [VGT0025](../diagnostics/VGT0025.md) reports the name at build time. BenchmarkDotNet applies the filter: a `SimpleFilter` on `BenchmarkCase.Descriptor.WorkloadMethod.Name` ran only `Parse` in the spike.
- The attribute goes on a method only. A class or assembly attribute would make every test of the class a benchmark test, and a test can name only one `T`.
- The generator discovers the method because the attribute's name ends in `Test` and its class implements `ITestAttribute`, the rule of decision 4. It does not know the attribute's name. A method with both `[VerifyTest]` and `[BenchmarkTest<T>]` registers once.
- The generator reads `[ScheduleGroup]` from the attribute's class and uses it as the method's group, narrower than the class and the assembly. A `[ScheduleGroup]` on the method itself still wins, because the method is the narrowest place.
- `Job` picks the BenchmarkDotNet job. [The job](#the-job) gives each one.
- `RunNonOptimized` runs the test in a non-optimized build, where it skips by default.

The attribute follows the pattern of `BrowserAttribute` in `VerificationGlue.Tests.Playwright`. `InvokeAsync` gets or starts the run, keeps it in a field, and calls `next`. `TryProvide` reads the field. The runner creates attribute instances for each test, so the field belongs to one test.

## Parameter binding

| Parameter type | Binds to | When nothing fits |
|---|---|---|
| `BenchmarkResult` | The `[Benchmark]` method whose name equals the parameter's name, ignoring case. `parse` binds to `Parse`, and `parseLegacy` to `ParseLegacy`. | The test fails before its body runs. The message names the parameter and lists the methods the run holds. |
| `BenchmarkRun` | The whole run, by type, whatever the parameter's name. | Never. |
| Any other type | Not bound by the attribute. It goes on to the next provider and the container, as [tests.md](tests.md#parameters) orders them. | As for any parameter. |

A parameter that names a `[Benchmark]` method of `T` outside the filter fails the same way, and the message says the filter left that method out. Two methods whose names differ only in case cannot both bind by name. A parameter that matches both fails and names both. [VGT0025](../diagnostics/VGT0025.md) reports both cases at build time, and a filter string that is no `[Benchmark]` method of `T`. The run-time checks stay for a test that suppresses it.

`BenchmarkRun` holds:

| Member | Holds |
|---|---|
| `Results` | A `BenchmarkResult` for each method that ran, in the order of `T` |
| `this[string method]` | The result of one method, or `KeyNotFoundException` that lists the methods |
| `Baseline` | The result of the `[Benchmark(Baseline = true)]` method, or null |
| `Summary` | BenchmarkDotNet's `Summary`, for anything this page does not wrap |
| `ReportPath` | The path of the GitHub Markdown report in the test's files |

## Cases

A method runs once for each case, and BenchmarkDotNet writes one `BenchmarkReport` for each. A `[Params]` property on the class multiplies the cases of every method of the class. In the spike, `CaseBenchmarks` has `[Params(16, 1024)]` on `Size` and `[Arguments(10)]` and `[Arguments(100)]` on `Repeat`. It gave six reports: two for `Allocate` and four for `Repeat`, one for each pair of `Size` and `count`. The spike expected four and failed on its own check, which is how this rule was found.

`BenchmarkResult.Cases` lists one `BenchmarkCaseResult` for each case, in BenchmarkDotNet's order. A `BenchmarkCaseResult` has the values of [The first checks](#the-first-checks), and:

| Member | Holds |
|---|---|
| `Parameters` | Each `[Params]` and `[Arguments]` value by its name, from `BenchmarkCase.Parameters.Items`. `ParameterInstance.IsArgument` tells the two apart. |
| `DisplayInfo` | BenchmarkDotNet's name of the case, such as `CaseBenchmarks.Allocate: Test5(...) [Size=16]` |
| `Report` | BenchmarkDotNet's `BenchmarkReport` |

`BenchmarkResult` has the same value properties. On a method with one case they return that case's values. On a method with more than one case they throw `InvalidOperationException`, whose message names the method, lists the cases with their parameters, and says to read `Cases`. A check on `BenchmarkResult.Should()` behaves the same way.

## Run once

The middleware runs `T` once for each key in a test session, and every test with that key shares the run. The key is `T`, the set of method names the filter selects, the `Job` and `RunNonOptimized`. The filter is a set, so `("Parse", "ParseLegacy")` and `("ParseLegacy", "Parse")` share a run. An empty filter is the set of every `[Benchmark]` method of `T`, so it shares a run with a filter that names all of them.

The run is a value of the assembly scope, started with `TestScope.GetOrStartAsync<BenchmarkRun>(key, start)`. The scope rules of [fixtures-and-leases.md](fixtures-and-leases.md) then hold:

- The first test with the key starts the run, and its output gets BenchmarkDotNet's log.
- A test that comes while the run starts waits for it. The exclusive group runs one test at a time, so in practice the second test comes after the run ended.
- A run that fails is kept. Each test with its key fails with the same exception, and the run does not start again.
- The run's files stay until the assembly scope is disposed.

Each test that uses the run writes BenchmarkDotNet's summary table to its own output and attaches the run's files with `TestContext.AddFile`. That covers the GitHub Markdown report and BenchmarkDotNet's log, so each test's results hold the numbers its checks read. The run writes its artifacts to a new temporary folder, set with `ManualConfig.WithArtifactsPath`. `TestContext.AddFile` copies each file into the test results folder. In the spike a run wrote its report to `<artifacts>/results/<namespace>.<class>-report-github.md` and its log to `<artifacts>/<namespace>.<class>-<time>.log`, which `Summary.ResultsDirectoryPath` and `Summary.LogFilePath` give.

A run whose summary has a validation error, critical or not, or a report that did not succeed, fails each test of its key. The message gives BenchmarkDotNet's validation messages, or the cases whose reports failed and the exceptions and errors of BenchmarkDotNet's log. The in-process toolchain writes a benchmark's exception to the log and leaves `ExecuteResult` empty, so the log is the only place that holds it.

## The job

The default job is `BenchmarkJob.Test`: one warmup iteration and 15 iterations of 50 ms each, with the in-process emit toolchain. It is the shortest job that gives the statistical test enough iterations at BenchmarkDotNet's significance level, as [Question 3](#question-3-the-statistical-test) shows. `BenchmarkJob.Short` is BenchmarkDotNet's `Job.ShortRun`, and `BenchmarkJob.Default` is its `Job.Default`.

The spike timed each job on `ParserBenchmarks`, two methods, inside one test:

| Job | Iterations | `BenchmarkRunner.Run` wall time |
|---|---|---|
| `Job.Dry` | 1 | 0.04 s |
| Test job, 5 iterations of 50 ms | 5 | 2.46 s and 2.44 s |
| Test job, 7 iterations of 50 ms | 7 | 2.62 s and 2.93 s |
| Test job, 15 iterations of 50 ms (`BenchmarkJob.Test`) | 15 | 4.50 s and 10.41 s |
| `Job.ShortRun`, emit toolchain | 3 | 13.60 s and 14.51 s |
| `Job.ShortRun`, no-emit toolchain | 3 | 12.88 s |
| `Job.Default` | 97 and 98 | 219.93 s |

`Job.ShortRun` takes longer than the test job and gives 3 iterations, which is too few for the statistical test. So the proposal of a short default job holds, but the default is not BenchmarkDotNet's short job. `Job.Default` takes minutes for two methods and is opt-in. Each case costs about the same as one method, so a class with many cases takes longer. `CaseBenchmarks`, six cases, took 10.42 s and 18.45 s with the 5-iteration job. The runner applies no time limit unless the test has `[TimeLimit]` or the run has `--vg-time-limit`.

`Job.Dry` is not offered. It ran in 0.04 s, but its one iteration measured 196,417 ns for a method whose mean is about 140 ns, because the iteration includes the JIT.

## Debug builds and Native AOT

A non-optimized build skips the test with a reason. The middleware reads `DebuggableAttribute.IsJITOptimizerDisabled` on the assembly of `T` and on each assembly it references, before it starts the run, as BenchmarkDotNet's `JitOptimizationsValidator` does. The reason names the first non-optimized assembly:

```text
Skipped because ParserBenchmarks is in a non-optimized build of Spike (Debug). Build with -c Release, or set RunNonOptimized = true on [BenchmarkTest].
```

In the spike's Debug build, `IsJITOptimizerDisabled` was true for the test assembly and for `VerificationGlue`, which a project reference builds in Debug too. It was false for `BenchmarkDotNet` and `System.Private.CoreLib`, which come from packages. In the Release build it was false for all four. [Question 2](#question-2-a-non-optimized-build) has the measurements. The skip happens before the run, so a Debug run of the test project costs nothing for its benchmark tests.

With `RunNonOptimized = true` the test runs. The middleware adds `ConfigOptions.DisableOptimizationsValidator` to the config, because a config with BenchmarkDotNet's default validators runs nothing in a Debug build. The `detail` line of each failure starts with `non-optimized build:`. The numbers of a Debug build are not those of a Release build. In the spike `Parse` took about 425 ns in Debug against about 140 ns in Release, and came out slower than `ParseLegacy`.

Under Native AOT the test skips with `Skipped under Native AOT. BenchmarkDotNet's in-process toolchain needs the JIT.` The middleware reads `NativeAot.Skip` from `VerificationGlue.Tests`. `RunNonOptimized` does not change this. The spike did not publish under Native AOT.

When a debugger is attached, the test runs as usual. The runner already lifts its time limit, as [time-limits-and-attempts.md](time-limits-and-attempts.md#a-debugger) says.

## The first checks

The values below are on `BenchmarkResult` for a method with one case, and on each `BenchmarkCaseResult`. Each is a `BenchmarkValue<T>`, a struct that holds the number and the case it came from, so its check can write the `detail` line. `Allocated` is a `BenchmarkValue<long>`, `Iterations` a `BenchmarkValue<int>`, and the others `BenchmarkValue<double>`. It converts to its number, so a test can also compare it by hand.

| Value | Unit | From the report |
|---|---|---|
| `Allocated` | Bytes for each operation | `GcStats.GetBytesAllocatedPerOperation(benchmarkCase)`, BenchmarkDotNet's `Allocated` column |
| `Gen0`, `Gen1`, `Gen2` | Collections for each 1,000 operations | `GcStats.Gen0Collections` and the others, divided by `GcStats.TotalOperations`, times 1,000. That is the `Gen0Collects` metric and BenchmarkDotNet's `Gen0` column. |
| `Ratio` | The case's time over the baseline's time | `Statistics.Divide(current, baseline).Mean`, of the case and the baseline case with the same parameters. That is BenchmarkDotNet's `Ratio` column. With no baseline it throws and says so. |
| `Mean`, `Median` | Nanoseconds | `ResultStatistics.Mean`, `ResultStatistics.Median` |
| `Error` | Nanoseconds, half of the 99.9% confidence interval | `ResultStatistics.ConfidenceInterval.Margin`, BenchmarkDotNet's `Error` column |
| `Iterations` | Count | `ResultStatistics.N`, after BenchmarkDotNet removed the outliers |

The proposal counted GC collections for each operation. The spike changed that to each 1,000 operations. A collection for each operation is a number such as 0.0000057, while BenchmarkDotNet's table and metric give 0.0057 for the same case, and a failure should match the report the reader opens.

`Ratio` is not the mean over the baseline's mean. BenchmarkDotNet divides the two distributions. In the first run of `ReportTests` the baseline's ratio to itself was 1.16, and `Parse` had a ratio of 0.85 where its mean over the baseline's mean was 0.73.

`Should()` on a `BenchmarkValue<T>` returns the `NumericShould<T>` of [fluent-checks.md](fluent-checks.md#the-first-set-of-calls), so the value gets every numeric check, such as `Be`, `BeLessThan` and `BeInRange`. Its `ShouldSite` carries the case's `detail` line, which each failure adds after the check's own.

`BenchmarkResult.Should()` and `BenchmarkCaseResult.Should()` add the checks that compare two results:

| Check | Passes when |
|---|---|
| `BeFasterThan(other, because = "", threshold = "10%")` | BenchmarkDotNet's statistical test finds the subject faster than `other` by more than the threshold |
| `BeSlowerThan(other, because = "", threshold = "10%")` | The test finds the subject slower than `other` by more than the threshold |
| `NotBeSlowerThan(other, because = "", threshold = "10%")` | The test does not find the subject slower than `other` by more than the threshold |
| `NotAllocateMoreThan(other, because = "")` | The subject allocates no more bytes for each operation than `other` |

`other` is a `BenchmarkResult` with one case or a `BenchmarkCaseResult`. Each check ends with a `[CallerArgumentExpression]` parameter for the text of `other`, so `because` is shown as written and there is no `becauseArgs`, as for `OnlyContain` in [fluent-checks.md](fluent-checks.md#checks-that-take-a-predicate). The threshold is a string that `Threshold.Parse` reads, such as `"25%"` or `"5ns"`, and comes after `because`, so `BeFasterThan(parseLegacy, "the reason")` cannot pass a reason as the threshold. A test names it, as in `threshold: "25%"`.

The speed checks run the test that BenchmarkDotNet's `StatisticalTestColumn` runs: `new SimpleEquivalenceTest(MannWhitneyTest.Instance).Perform(subject, other, threshold, SignificanceLevel.P1E5)`, where `Lesser` means faster and `Greater` means slower. The threshold of 10% and the significance level of 1E-05 are the defaults of `StatisticalTestColumn.CreateDefault()`. So a check and the report's column give the same answer. The proposal to decide by the statistical test and not by comparing means holds.

The speed checks first count the iterations of each side. With fewer than 10, the check fails and says the job has too few iterations to decide at 1E-05, and names `BenchmarkJob.Test`. It does not take the answer that `SimpleEquivalenceTest` gives from the shift alone, because that answer ignores the iterations. In the spike it called two identical methods different on a loaded machine.

Absolute time is opt-in. No check reads `Mean` or `Median` unless the test writes it, as in `parse.Mean.Should().BeLessThan(50)`.

Allocation and GC checks are exact and do not depend on the machine. `Parse` allocated 0 bytes and `ParseLegacy` 184 bytes in every run of the spike, Debug and Release. Time checks do depend on it. The spike ran on an 11-core machine with a load average between 71 and 117 from other builds. In the Release runs with more than one iteration, `Parse` had a mean between 58.64 ns and 945.81 ns. Its mean over the mean of `ParseLegacy` went from 0.19 to 1.48. Running alone in the test process does not protect a benchmark from other processes on the machine. A relative check needs a machine that is not loaded far beyond its cores.

### What a failure shows

A failed check gives the fluent failure of [messages.md](../guide/messages.md#fluent-checks): `check`, `at`, `actual` and `expected`. It adds one `detail` line with the case's name, the mean and its error, Gen0 for each 1,000 operations, the iteration count and the file name of the report. A check that compares two cases adds a line for each. For `BeFasterThan`, the `actual` line gives the result of the test and both means with their errors, and the `expected` line gives the test, its threshold and its significance level:

```text
check     parse.Should().BeFasterThan(parseLegacy)
at        ParserTests.cs:10
actual    parse = not significantly different from parseLegacy: 137.7 ns ± 2.1 ns against 141.2 ns ± 3.0 ns
expected  faster than parseLegacy by more than 10%, Mann-Whitney at 1E-05
detail    ParserBenchmarks.Parse: 137.7 ns ± 2.1 ns, Gen0 0 per 1,000 operations, 15 iterations; report BenchmarkSpike.ParserBenchmarks-report-github.md
          ParserBenchmarks.ParseLegacy: 141.2 ns ± 3.0 ns, Gen0 0.0219 per 1,000 operations, 15 iterations; report BenchmarkSpike.ParserBenchmarks-report-github.md
```

The report part names the file and not its path. The run's folder is a temporary one that the session deletes, and the test attaches a copy of the report with the same name to its result.

The checks raise their failures through `ShouldSite`, which `VerificationGlue.Fluent` makes public for a check of another package, as [Custom checks](fluent-checks.md#custom-checks) says. `ShouldSite.WithDetail` gives the `detail` line of a value, and `ShouldSite.Fail` raises the failure of a comparison. The `Fail` member on each struct that `Should()` returns, which that section also designs, is not built.

## The spike

`spikes/benchmarks` is a `VerificationGlue.Tests` test project that references the projects under `src/` and BenchmarkDotNet 0.15.8. Its tests are `[VerifyTest]` methods that call `BenchmarkRunner.Run<T>(config)` in their body, because the generator does not discover `[BenchmarkTest<T>]` yet. The benchmark tests carry `[ScheduleGroup("benchmarks", Exclusive = true, MaxParallel = 1)]`. Each test writes its answers to `spikes/benchmarks/results/<name>.<configuration>.txt`, because the terminal does not show the output of a test that passes.

It ran on 2026-12-13 on an Apple M3 Pro with 11 cores, macOS, .NET SDK 10.0.403 and Microsoft.Testing.Platform 2.5.3. Other builds loaded the machine during every run, with a load average between 71 and 117. The commands, from `spikes/benchmarks`:

```sh
./run.sh
dotnet run -c Release --no-build -- --no-ansi --progress off --vg-filter 'name:Rules_of_SimpleEquivalenceTest'
dotnet run -c Release --no-build -- --no-ansi --progress off --vg-filter 'name:Writes_each_value_of_each_case'
```

`run.sh` builds in Release and runs every test with `dotnet run -c Release --no-build -- --no-ansi --no-progress`. Then it builds in Debug and runs the Debug tests with `dotnet run -c Debug --no-build -- --no-ansi --no-progress --vg-filter 'name:Reads_DebuggableAttribute | name:Runs_with_validators'`. It writes `results/run.log`. In that run 19 of 20 tests passed in Release, in 343.81 s, and 5 of 5 in Debug, in 8.54 s. The one failure was `Writes_each_value_of_each_case`, which expected four cases where BenchmarkDotNet ran six, as [Cases](#cases) says. The second command ran `EquivalenceTests`, which was added after that run. The third command ran the report test again with the count corrected, and it passed. Every test of the spike passes in its last run.

`ilspycmd` 9.1 read three members of the packages, to explain results the tests printed: `SimpleEquivalenceTest.Perform` in Perfolizer 0.6.1, and `StatisticalTestColumn.GetValue` and `BaselineRatioColumn.GetRatioStatistics` in BenchmarkDotNet 0.15.8.

### Question 1: the in-process toolchain under the test runner

It works. `ToolchainTests` ran `ParserBenchmarks` inside a test under Microsoft.Testing.Platform with `InProcessEmitToolchain.Instance` and with `InProcessNoEmitToolchain.Instance`. Every run had no validation error and a successful report for each method. The run stays in the test's process and flow: every run had the same `Environment.ProcessId`, and `TestContext.Current` was set after `BenchmarkRunner.Run` returned. A run with BenchmarkDotNet's `ConsoleLogger.Default` passed as well. The runner replaces `Console.Out` during a test, in `TestOutput.cs`, so that log goes to the test's output.

A short job takes 12.88 s to 14.51 s for two methods with `Job.ShortRun`. The test job of 15 iterations takes 4.50 s to 10.41 s. [The job](#the-job) has the table of every job.

### Question 2: a non-optimized build

`DebuggableAttribute.IsJITOptimizerDisabled` tells a non-optimized assembly:

| Assembly | Debug build | Release build |
|---|---|---|
| `Spike`, the test assembly | `True`, modes `Default, IgnoreSymbolStoreSequencePoints, EnableEditAndContinue, DisableOptimizations` | `False`, modes `IgnoreSymbolStoreSequencePoints` |
| `VerificationGlue`, a project reference | `True` | `False` |
| `BenchmarkDotNet`, a package | `False` | `False` |
| `System.Private.CoreLib` | `False` | `False` |

`Summary.HostEnvironmentInfo.Configuration` also says `DEBUG` or `RELEASE`, but only after a run.

BenchmarkDotNet's `JitOptimizationsValidator` checks the assembly that defines the benchmarks and each assembly it references. In the Debug build it reported four errors: `Assembly Spike which defines benchmarks is non-optimized`, and one `references non-optimized` error for each of `VerificationGlue.Tests`, `VerificationGlue.Mocks` and `VerificationGlue`. What it did with them depends on the config:

| Config | Errors critical | Reports | Result in Debug |
|---|---|---|---|
| `ManualConfig.CreateEmpty()`, which keeps only BenchmarkDotNet's mandatory validators | No | 2 | The run went on. `Parse` 425.00 ns, `ParseLegacy` 382.79 ns. |
| `CreateEmpty()` and `JitOptimizationsValidator.FailOnError` | Yes | 0 | Nothing ran. |
| `ManualConfig.Union(DefaultConfig.Instance, ...)` | Yes | 0 | Nothing ran. |
| `CreateEmpty()` with `ConfigOptions.DisableOptimizationsValidator` | No errors | 2 | The run went on. `Parse` 429.94 ns, `ParseLegacy` 374.25 ns. |

In Release none of the four configs reported an error, and `Parse` took between 120.82 ns and 161.41 ns. Allocations were the same in both builds.

### Question 3: the statistical test

Yes, our code can run it on two reports. BenchmarkDotNet 0.15.8 runs its statistical test through Perfolizer 0.6.1, and every type involved is public:

- `Perfolizer.Mathematics.SignificanceTesting.SimpleEquivalenceTest`, with `Perform(Sample x, Sample y, Threshold threshold, SignificanceLevel alpha)`, which returns `ComparisonResult.Lesser`, `Indistinguishable`, `Greater` or `Unknown`.
- `Perfolizer.Mathematics.SignificanceTesting.MannWhitney.MannWhitneyTest.Instance` and `Perfolizer.Mathematics.SignificanceTesting.WelchTest.Instance`. Each implements `ISignificanceTwoSampleTest` with `GetPValue(Sample x, Sample y, AlternativeHypothesis alternative, Threshold threshold)`, and each has `Perform`, which returns a result with `PValue`.
- `Perfolizer.Metrology.Threshold.Parse("10%")`, `Perfolizer.Mathematics.Common.SignificanceLevel.P05`, `P001` and `P1E5`, and `Pragmastat.Sample` from Pragmastat 3.2.4.
- `BenchmarkDotNet.Columns.StatisticalTestColumn`, which runs `new SimpleEquivalenceTest(MannWhitneyTest.Instance).Perform(current, baseline, Threshold, SignificanceLevel)` and shows `Faster`, `Same`, `Slower` or `Baseline`. `StatisticalTestColumn.CreateDefault()` has a threshold of 10% and a significance level of 1E-05. A summary with no baseline shows `?`.

A report's sample is not public. `Statistics.Sample` is internal, so our code builds `new Sample(report.ResultStatistics.OriginalValues)`. `OriginalValues` holds the iterations left after BenchmarkDotNet removed the outliers, so it can be shorter than the job's iteration count. The spike saw 4 of 5, 6 of 7, and 13 and 14 of 15.

`SimpleEquivalenceTest.Perform` answers from the shift alone when it is large. It estimates the shift between the samples with `ShiftEstimator`. When the shift is more than 10 times the threshold's effective shift, it answers `Lesser` or `Greater` and runs no significance test. For a 10% threshold that is a shift larger than the faster sample's median, about a factor of 2. Otherwise it runs two one-sided tests and answers `Greater` or `Lesser` when one p-value is below alpha. `EquivalenceTests` showed both paths on fixed samples, with x at about 100 ns and y at about 150 ns:

| Iterations of each | p-value that y is slower by more than 10% | 0.05 | 0.001 | 1E-05 |
|---|---|---|---|---|
| 3 | 0.0500 | Indistinguishable | Indistinguishable | Indistinguishable |
| 5 | 0.0040 | Lesser | Indistinguishable | Indistinguishable |
| 6 | 0.0011 | Lesser | Indistinguishable | Indistinguishable |
| 7 | 0.0003 | Lesser | Lesser | Indistinguishable |
| 10 | 0.0000 | Lesser | Lesser | Lesser |
| 15 | 0.0000 | Lesser | Lesser | Lesser |

With 3 iterations of each and y at about 2,000 ns, the shift took the shortcut, and the answer was `Lesser` at every significance level. So the significance test needs at least 10 iterations on each side at 1E-05, and the shortcut can answer with any number.

On real reports, `StatisticsTests` compared `Parse` with `ParseLegacy`, and `SumA` with `SumB`, which do the same work. The answers at 1E-05 match the fixed samples. With `Job.ShortRun`'s 3 iterations, `Parse` was `Lesser` at every level, from the shortcut. With 15 iterations, `Parse` was `Lesser` and `SumA` was `Indistinguishable` from `SumB`, at every level. With 7 iterations, `SumA` came out `Greater` than `SumB` at every level, with a mean ratio of 2.34. The machine's load made one method twice as slow as the same code, and the shortcut took that as an answer. With 5 iterations, `Parse` was `Indistinguishable` from `ParseLegacy`, with a mean ratio of 1.21. Welch's test gave the same answers as Mann-Whitney's in every run but one: `SumA` against `SumB` with 3 iterations at 0.05.

### Question 4: the values of each case

`ReportTests` wrote what each `BenchmarkReport` of `CaseBenchmarks` and `ParserBenchmarks` exposes. It wrote every value before the check that failed in the run of `run.sh`, so that run's file, `results/report-values.Release.first-run.txt`, is complete. The examples below come from it. The rerun is in `results/report-values.Release.txt`.

| Value | Where | Example: `Allocate`, `Size = 1024` or as noted |
|---|---|---|
| Mean, median, min, max | `ResultStatistics.Mean`, `Median`, `Min`, `Max` | Mean 11.086 ns, median 10.744 ns for `Size = 16` |
| Standard error, standard deviation | `ResultStatistics.StandardError`, `StandardDeviation` | 1.789 ns, 3.579 ns for `Size = 16` |
| Error | `ResultStatistics.ConfidenceInterval.Margin`, at level `L999`. `GetConfidenceInterval(ConfidenceLevel)` gives other levels. | 23.126 ns, which the `Error` column shows as `23.13 ns` |
| Percentiles | `ResultStatistics.Percentiles`: `P0`, `P25`, `P50`, `P67`, `P80`, `P85`, `P90`, `P95`, `P100`, and `Percentile(int)` | P95 14.883 ns for `Size = 16` |
| Iterations | `ResultStatistics.N` and `OriginalValues` | 4 of 5 for `Size = 16` |
| Allocated bytes | `GcStats.GetBytesAllocatedPerOperation(benchmarkCase)` | 4,120 |
| Gen0, Gen1, Gen2 | `GcStats.Gen0Collections`, `Gen1Collections`, `Gen2Collections`, `TotalOperations` | 51 Gen0 collections in 103,664 operations, 0 Gen1, 0 Gen2 |
| Metrics | `Metrics`, by name: `Gen0Collects`, `Gen1Collects`, `Gen2Collects`, each for each 1,000 operations, and `Allocated Memory` | `Gen0Collects` 0.492 |
| Parameters | `BenchmarkCase.Parameters.Items`, each with `Name`, `Value` and `IsArgument` | `Size = 1024 (IsArgument False)` |
| Baseline | `BenchmarkCase.Descriptor.Baseline`, `Summary.IsBaseline(benchmarkCase)` | `True` for `ParseLegacy` |
| Every measurement | `AllMeasurements`, with `IterationMode` and `IterationStage`, and `GetResultRuns()` | Jitting 1, Pilot 6, Warmup 1, Actual 5, Result 4 for `Size = 16` |

Every value of the first checks comes from a public member, and a column object such as `StatisticColumn.Mean` or `BaselineRatioColumn.RatioMean` gives the text the report's table shows.

## Rollout

The generator change of decision 4 comes first, in this phase: the generator registers a method whose attribute ends in `Test` and implements `ITestAttribute`, and honors a `[ScheduleGroup]` on an attribute's class. Then, in order:

1. **The package core.** `src/VerificationGlue.Tests.Benchmarks` with `BenchmarkTestAttribute<T>`, `BenchmarkJob`, `BenchmarkRun`, `BenchmarkResult`, `BenchmarkCaseResult` and the values as plain numbers. The middleware runs `T` once for each key with the in-process emit toolchain and the test job, skips in a non-optimized build and under Native AOT, writes the summary table to the output and attaches the report and the log. Parameter binding with its failure messages. Specs for the run-once rule, a failed run shared by two tests, the filter, cases from `[Params]` and `[Arguments]`, a parameter outside the filter, the skips and `RunNonOptimized`. A guide page and a sample.
2. **The checks and failure messages.** Built. The public `ShouldSite` of [Custom checks](fluent-checks.md#custom-checks) in `VerificationGlue`. `BenchmarkValue<T>` and its numeric checks, `Ratio`, `BeFasterThan`, `BeSlowerThan` and `NotBeSlowerThan` with their iteration count rule, `NotAllocateMoreThan`, and the `detail` line. A failing test for each check in `test/VerificationGlue.Tests.Benchmarks.Fixture`, because a benchmark needs the runner, and their messages in `docs/guide/messages.md`, compared with a fresh run with the numbers left out. The guide and `samples/TestsBenchmarks`, which step 1 left.
3. **An analyzer.** Built. `BenchmarkTestAnalyzer` reports VGT0025 for a `BenchmarkResult` parameter whose name is no `[Benchmark]` method of `T` or one the filter leaves out, and for a name in the attribute's filter that is no `[Benchmark]` method of `T`. It matches the attribute and BenchmarkDotNet's `BenchmarkAttribute` by their metadata names, so the generator references neither package. The specs are in `test/VerificationGlue.Tests.Generator.Specs/BenchmarkTestSpecs.cs`.
4. **The mock generator budgets on benchmark tests.** Built. `test/Generator.Budgets` checks the `Median` of each `MockGeneratorBenchmarks` method against its budget, and the "Check generator budgets" step of `.github/workflows/ci.yml` runs it in Release. The project is not in the solution, so a test run of the solution does not run it beside other test processes. The hand-written runner and its budget file are gone, and `test/Generator.Benchmarks` keeps only the BenchmarkDotNet entry point. The budgets are absolute times, so they use the opt-in `Median` check. The tests run the default job, `BenchmarkJob.Test`. Each method takes longer than its 50 ms iteration time, and the `[IterationSetup]` of `ColdRun` forces one operation for each iteration, so each of the 15 iterations is one operation and the median is that of 15 runs.

## Open questions

- How a `[Config]` on `T` combines with the job the attribute picks. The spike did not try it.
- Whether a test run that selects one benchmark test with `--vg-filter` should run only the methods that test's parameters read. Today's rule runs the whole filter of its attribute, so an empty filter runs every method of `T`.
