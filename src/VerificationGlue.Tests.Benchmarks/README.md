![VerificationGlue](https://raw.githubusercontent.com/ipjohnson/VerificationGlue/main/assets/logo/lockup-card.png)

# VerificationGlue.Tests.Benchmarks

Runs a [BenchmarkDotNet](https://benchmarkdotnet.org) class from a `VerificationGlue.Tests` test and gives the test what BenchmarkDotNet measured. A method marked `[BenchmarkTest<T>]` is a test. It runs the `[Benchmark]` methods of `T` once, with no other test beside it. A `BenchmarkResult` parameter binds to the `[Benchmark]` method of its name, ignoring case, so `parse` binds to `Parse`.

<!-- snippet: benchmark-test -->
<a id='snippet-benchmark-test'></a>
```cs
[BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), nameof(ParserBenchmarks.ParseLegacy))]
public void Parse_allocates_nothing_and_the_old_parser_does(BenchmarkResult parse, BenchmarkResult parseLegacy)
{
    parse.Allocated.Should().Be(0);
    parse.Gen0.Should().Be(0);
    parseLegacy.Allocated.Should().BeGreaterThan(0);
}
```
<sup><a href='/test/VerificationGlue.Tests.Benchmarks.Fixture/BenchmarkTests.cs#L8-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmark-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The strings of the attribute name the methods that run. With none, every `[Benchmark]` method of `T` runs. Tests that run the same methods of `T` share one run in a test session. A `BenchmarkRun` parameter binds to the whole run, whatever its name, and holds BenchmarkDotNet's `Summary`.

`BenchmarkResult` has `Mean`, `Median`, `StdDev` and `Error` in nanoseconds, `Iterations`, `Allocated` in bytes for each operation, and `Gen0`, `Gen1` and `Gen2` collections for each 1,000 operations. A method with `[Params]` or `[Arguments]` values runs once for each case, and `Cases` holds a `BenchmarkCaseResult` for each. On such a method the single values throw and list the cases. Each case keeps BenchmarkDotNet's `BenchmarkReport` in `Report`.

<!-- snippet: benchmark-cases -->
<a id='snippet-benchmark-cases'></a>
```cs
[BenchmarkTest<CaseBenchmarks>]
public void Has_a_case_for_each_value_of_Params_and_Arguments(BenchmarkResult allocate, BenchmarkResult repeat)
{
    allocate.Cases.Should().HaveCount(2);
    foreach (var size in allocate.Cases)
    {
        size.Allocated.Should().Be(24 + (4 * (int)size.Parameters["Size"]!));
    }

    repeat.Cases.Select(item => $"{item.Parameters["Size"]}/{item.Parameters["count"]}").Order()
        .Should().Equal(["16/10", "16/20", "32/10", "32/20"]);
}
```
<sup><a href='/test/VerificationGlue.Tests.Benchmarks.Fixture/BenchmarkTests.cs#L76-L89' title='Snippet source file'>snippet source</a> | <a href='#snippet-benchmark-cases' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each test writes BenchmarkDotNet's report to its output and attaches the report and BenchmarkDotNet's log to its result. The run uses BenchmarkDotNet's in-process emit toolchain and a job of 15 iterations of 50 ms. `Job = BenchmarkJob.Short` or `BenchmarkJob.Default` picks BenchmarkDotNet's own jobs.

A `BenchmarkResult` parameter that names no method of the run fails the build with [VGT0025](https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/VGT0025.md), and the message lists the `[Benchmark]` methods of `T`. A run with a validation error, or a case that throws, fails each test that shares it with BenchmarkDotNet's messages.

A benchmark measures nothing useful in a non-optimized build, so the test skips in a Debug build and says to build with `-c Release`. `RunNonOptimized = true` runs it anyway. The test also skips in a Native AOT binary, because the in-process toolchain needs the JIT.

Each value, such as `parse.Allocated` or `parse.Ratio`, gets the checks of a number. `parse.Should()` compares the method with another: `BeFasterThan`, `BeSlowerThan` and `NotBeSlowerThan` run BenchmarkDotNet's statistical test, and `NotAllocateMoreThan` compares the bytes. A failed check adds a `detail` line with the case's mean and error, Gen0, iterations and report.

The test project references this package and `VerificationGlue.Tests` at one version.

## Docs

- [Check a benchmark in a test](../../docs/guide/benchmark-tests.md)
- [The design](../../docs/design/benchmarks.md)
