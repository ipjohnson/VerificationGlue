# Check a benchmark in a test

At the end of this page you can run a BenchmarkDotNet class from a test, check what it allocates and whether one method is faster than another, and read every number BenchmarkDotNet measured when a check fails.

A test marked `[BenchmarkTest<T>]` runs the `[Benchmark]` methods of `T` once, with no other test beside it. A `BenchmarkResult` parameter binds to the `[Benchmark]` method of its name, ignoring case, so `parse` binds to `Parse`. BenchmarkDotNet measures, and the test checks what it measured with `Should()`.

The code on this page is in [`samples/TestsBenchmarks`](../../samples/TestsBenchmarks). CI builds it in Release and runs its tests with the other samples.

## Set up the project

A `VerificationGlue.Tests` project references `VerificationGlue.Tests.Benchmarks` at the same version. The package brings BenchmarkDotNet, so the project can write its benchmark classes with BenchmarkDotNet's attributes:

<!-- snippet: benchmarks-parser-class -->
<a id='snippet-benchmarks-parser-class'></a>
```cs
/// <summary>Two parsers that sum the numbers of a comma-separated line.</summary>
public class ParserBenchmarks
{
    private const string Line = "12345,67890,13579,24680";

    [Benchmark]
    public int Parse() => LineParser.Sum(Line);

    [Benchmark(Baseline = true)]
    public int ParseLegacy() => LineParser.SumLegacy(Line);
}
```
<sup><a href='/samples/TestsBenchmarks/Benchmarks.cs#L6-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmarks-parser-class' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The class is an ordinary BenchmarkDotNet class. `ParseLegacy` is the baseline that `Ratio` divides by.

## One test with two checks

<!-- snippet: benchmarks-first-test -->
<a id='snippet-benchmarks-first-test'></a>
```cs
[BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), nameof(ParserBenchmarks.ParseLegacy))]
public void Parse_allocates_nothing_and_beats_the_old_parser(BenchmarkResult parse, BenchmarkResult parseLegacy)
{
    parse.Allocated.Should().Be(0);
    parse.Should().BeFasterThan(parseLegacy);
}
```
<sup><a href='/samples/TestsBenchmarks/ParserTests.cs#L8-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmarks-first-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The strings of the attribute name the methods that run. With none, every `[Benchmark]` method of `T` runs. A `BenchmarkResult` parameter that names no method of the run, and a string that is no `[Benchmark]` method of `T`, fail the build with [VGT0025](../diagnostics/VGT0025.md), whose message lists the `[Benchmark]` methods of `T`. Write the strings with `nameof`.

`parse.Allocated` is the bytes that one call of `Parse` allocated, BenchmarkDotNet's Allocated column. It does not depend on the machine, so its check gives the same answer on a laptop and in CI.

`parse.Should().BeFasterThan(parseLegacy)` runs the statistical test that BenchmarkDotNet's `StatisticalTestColumn` runs: a Mann-Whitney test at a significance level of 1E-05, which passes when `Parse` is faster than `ParseLegacy` by more than 10%. It does not compare the means. A difference that the test cannot tell from noise fails the check, with both means and their errors:

<!-- benchmark-message: not-significant -->
```text
check     fast.Should().BeFasterThan(run["Fast"])
at        CheckTests.cs:40
actual    fast = not significantly different from run["Fast"]: 31.36 ns ± 16.05 ns against 31.36 ns ± 16.05 ns
expected  faster than run["Fast"] by more than 10%, Mann-Whitney at 1E-05
detail    SpeedBenchmarks.Fast: 31.36 ns ± 16.05 ns, Gen0 0 per 1,000 operations, 15 iterations; report Fixture.SpeedBenchmarks-report-github.md
          SpeedBenchmarks.Fast: 31.36 ns ± 16.05 ns, Gen0 0 per 1,000 operations, 15 iterations; report Fixture.SpeedBenchmarks-report-github.md
```
<!-- endBenchmarkMessage -->

This message comes from a test that compares `Fast` with itself, which the statistical test can never tell apart, so it shows the same numbers on both sides.

The test needs 10 iterations of each method to decide at 1E-05. The default job, `BenchmarkJob.Test`, runs 15. A job with fewer, such as `Job = BenchmarkJob.Short`, fails each speed check and says so. A run that measured one method slower fails with `slower than`:

<!-- benchmark-message: slower -->
```text
check     slow.Should().BeFasterThan(fast)
at        CheckTests.cs:22
actual    slow = slower than fast: 3.262 μs ± 1.833 μs against 31.36 ns ± 16.05 ns
expected  faster than fast by more than 10%, Mann-Whitney at 1E-05
detail    SpeedBenchmarks.Slow: 3.262 μs ± 1.833 μs, Gen0 0 per 1,000 operations, 14 iterations; report Fixture.SpeedBenchmarks-report-github.md
          SpeedBenchmarks.Fast: 31.36 ns ± 16.05 ns, Gen0 0 per 1,000 operations, 15 iterations; report Fixture.SpeedBenchmarks-report-github.md
```
<!-- endBenchmarkMessage -->

`BeSlowerThan(other)` passes when the test finds the subject slower. `NotBeSlowerThan(other)` passes when the test finds it faster or cannot tell the two apart. Each takes `because` and a `threshold`, such as `threshold: "25%"`, or a time, such as `threshold: "5ns"`. Each takes `because` as written, without `becauseArgs`, so that the check can show the text of `other`.

Allocation checks are exact. Speed checks depend on the machine. Running alone in the test process does not protect a benchmark from other processes, so a speed check needs a machine that is not loaded far beyond its cores.

## Share a run across tests

<!-- snippet: benchmarks-shared-run -->
<a id='snippet-benchmarks-shared-run'></a>
```cs
[BenchmarkTest<ParserBenchmarks>]
public void Parse_takes_less_than_half_the_time_of_the_baseline(BenchmarkResult parse, BenchmarkResult parseLegacy)
{
    parse.Ratio.Should().BeLessThan(0.5);
    parse.Gen0.Should().Be(0);
    parse.Should().NotAllocateMoreThan(parseLegacy);
}
```
<sup><a href='/samples/TestsBenchmarks/ParserTests.cs#L17-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmarks-shared-run' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

This test and the first one share one run of `ParserBenchmarks`. The empty filter selects every `[Benchmark]` method, the same set as the filter of the first test. Tests share a run when they name the same class, the same set of methods in any order, the same `Job` and the same `RunNonOptimized`. The first test of the set starts the run. Its output holds BenchmarkDotNet's log, and the run line says how long it took. A run that fails, such as one with a validation error, fails each test of its set with BenchmarkDotNet's messages, and does not start again.

`parse.Should().NotAllocateMoreThan(parseLegacy)` compares the bytes of the two methods.

## The ratio to the baseline

`parse.Ratio` is the time of `Parse` over the time of the `[Benchmark(Baseline = true)]` method, BenchmarkDotNet's Ratio column. `parse.Ratio.Should().BeLessThan(0.5)` passes when `Parse` takes less than half the time of `ParseLegacy`. BenchmarkDotNet divides the two distributions, so `Ratio` is not the mean over the baseline's mean, and the baseline's ratio to itself can differ from 1.

`Ratio` throws when no baseline ran with the method. The message names the baseline and says to add it to the filter, or that the class has none.

## Cases from [Params]

A `[Params]` property on the class gives each method one case for each value. `[Arguments]` on a method multiplies its cases again.

<!-- snippet: benchmarks-line-class -->
<a id='snippet-benchmarks-line-class'></a>
```cs
/// <summary>The same parsers on lines of two lengths: a case of each method for each value of <see cref="Count"/>.</summary>
public class LineBenchmarks
{
    private string _line = "";

    [Params(4, 64)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup() => _line = string.Join(",", Enumerable.Range(10_000, Count));

    [Benchmark]
    public int Parse() => LineParser.Sum(_line);

    [Benchmark(Baseline = true)]
    public int ParseLegacy() => LineParser.SumLegacy(_line);
}
```
<sup><a href='/samples/TestsBenchmarks/Benchmarks.cs#L20-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmarks-line-class' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Cases` holds a `BenchmarkCaseResult` for each case, in BenchmarkDotNet's order. A case has the same values as a result, and `Should()` on a case compares it with another case:

<!-- snippet: benchmarks-cases -->
<a id='snippet-benchmarks-cases'></a>
```cs
[BenchmarkTest<LineBenchmarks>]
public void Parse_allocates_nothing_and_wins_at_every_line_length(BenchmarkResult parse, BenchmarkResult parseLegacy)
{
    for (var i = 0; i < parse.Cases.Count; i++)
    {
        var line = parse.Cases[i];
        line.Allocated.Should().Be(0);
        line.Ratio.Should().BeLessThan(0.8);
        line.Should().BeFasterThan(parseLegacy.Cases[i]);
    }
}
```
<sup><a href='/samples/TestsBenchmarks/ParserTests.cs#L48-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmarks-cases' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The cases of `Parse` and `ParseLegacy` come in the same order, so `parseLegacy.Cases[i]` has the same `Count` as `parse.Cases[i]`. `Ratio` divides by the baseline case with the same parameters. `Parameters` holds each `[Params]` and `[Arguments]` value by its name:

<!-- snippet: benchmarks-case-parameters -->
<a id='snippet-benchmarks-case-parameters'></a>
```cs
[BenchmarkTest<LineBenchmarks>]
public void The_old_parser_allocates_more_for_a_longer_line(BenchmarkResult parseLegacy)
{
    var shortLine = parseLegacy.Cases.Single(line => (int)line.Parameters["Count"]! == 4);
    var longLine = parseLegacy.Cases.Single(line => (int)line.Parameters["Count"]! == 64);

    longLine.Allocated.Should().BeGreaterThan(shortLine.Allocated);
}
```
<sup><a href='/samples/TestsBenchmarks/ParserTests.cs#L62-L71' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmarks-case-parameters' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

On a method with more than one case, `parse.Allocated`, `parse.Ratio` and `parse.Should()` throw. The message lists the cases and says to read each one.

## Times are opt-in

No check reads a time unless the test writes it. `Mean`, `Median`, `StdDev` and `Error` are nanoseconds, and each gets the numeric checks, such as `parse.Mean.Should().BeLessThan(50)` or `parse.Median.Should().BeInRange(10, 50)`. Such a check holds on one machine and can fail on another, so prefer `BeFasterThan` or `Ratio`, which compare two methods of the same run.

Each value converts to its number, so `double mean = parse.Mean;` reads it for code of your own.

## What a failure shows

A failed check on a benchmark value gives the message of any fluent check, as [Failure messages](messages.md#benchmark-checks) shows, and adds one `detail` line. The line gives the case, the mean and its error, the Gen0 collections for each 1,000 operations, the iterations BenchmarkDotNet kept, and the file name of BenchmarkDotNet's report:

<!-- benchmark-message: allocated -->
```text
check     parseLegacy.Allocated.Should().Be(0)
at        CheckTests.cs:63
actual    parseLegacy.Allocated = 104
expected  0
detail    104 more than expected
          ParserBenchmarks.ParseLegacy: 90.38 ns ± 48.21 ns, Gen0 0.0121 per 1,000 operations, 15 iterations; report Fixture.ParserBenchmarks-report-github.md
```
<!-- endBenchmarkMessage -->

A check that compares two cases gives a `detail` line for each. Inside a `VerifyScope`, or in a test with `[SoftChecks]`, a failed benchmark check records its failure and the test goes on, as any fluent check does.

## Debug builds and Native AOT

A benchmark measures nothing useful in a non-optimized build. In a Debug build the test skips before the run starts, and the reason says to build with `-c Release`. `RunNonOptimized = true` runs it anyway:

<!-- snippet: benchmarks-run-non-optimized -->
<a id='snippet-benchmarks-run-non-optimized'></a>
```cs
[BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), RunNonOptimized = true)]
public void Parse_allocates_nothing_in_any_build(BenchmarkResult parse)
{
    parse.Allocated.Should().Be(0);
}
```
<sup><a href='/samples/TestsBenchmarks/ParserTests.cs#L37-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmarks-run-non-optimized' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Allocations are the same in both builds, so an allocation check is the one to run in Debug. The `detail` line of a failure in a non-optimized build starts with `non-optimized build:`, because its times are not those of a Release build. `RunNonOptimized` is part of the run's key, so this test has a run of its own.

Under Native AOT every benchmark test skips, because BenchmarkDotNet's in-process toolchain needs the JIT. A project that publishes with Native AOT can still reference the package.

## The full report

The checks wrap the values most tests read. For the rest, a `BenchmarkRun` parameter holds BenchmarkDotNet's `Summary`, and each result and case holds its `BenchmarkReport` in `Report`:

<!-- snippet: benchmarks-full-report -->
<a id='snippet-benchmarks-full-report'></a>
```cs
[BenchmarkTest<ParserBenchmarks>]
public void Reads_what_the_checks_do_not_wrap(BenchmarkResult parse, BenchmarkRun run)
{
    run.Summary.HostEnvironmentInfo.Configuration.Should().Be("RELEASE");
    parse.Report.GcStats.Gen0Collections.Should().Be(0);
    File.ReadAllText(run.ReportPath!).Should().Contain("ParseLegacy");
}
```
<sup><a href='/samples/TestsBenchmarks/ParserTests.cs#L27-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmarks-full-report' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`run.ReportPath` is BenchmarkDotNet's GitHub Markdown report. Each test of a run writes the report's table to its output, and attaches the report and BenchmarkDotNet's log to its result. The `report` part of a failure's `detail` line names that attached file. The original files stay until the test session ends.

## Next

- [The design](../design/benchmarks.md) gives the job, the run key and the measurements behind each rule.
- [Check values with Should()](fluent-checks.md) lists the numeric checks that each benchmark value gets.
