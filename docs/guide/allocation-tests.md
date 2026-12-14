# Allocation tests

At the end of this page you can write a test that fails when its body allocates other than the bytes you expect, from an exact count to a limit that a policy reads from a file. You will know what each setting costs in calls and time, and when to use BenchmarkDotNet instead.

`[AllocationTest(bytes)]` on a method makes it a test. The test runs with no other test beside it. The runner calls the method's body once to warm up, measures three runs of one call each on every thread the body's flow runs on, and compares the fewest bytes with `bytes`. It measures a run again when a gen2 collection happened during it.

The code on this page is in [`samples/TestsAllocations`](../../samples/TestsAllocations). CI builds it in Release and runs its tests with the other samples, on .NET 10 and .NET 8. The byte counts are those of a 64-bit process.

## The exact check

<!-- snippet: allocations-exact -->
<a id='snippet-allocations-exact'></a>
```cs
[AllocationTest(0)]
public void Reads_the_quantity_without_allocating() => OrderLine.Quantity("SKU-1 x4");

[AllocationTest(40)]
public void Allocates_only_the_label() => OrderLine.Label("SKU-1", 4);
```
<sup><a href='/samples/TestsAllocations/OrderLineTests.cs#L12-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-exact' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The first test passes when one warm call of its body allocates nothing. The second passes when it allocates exactly 40 bytes, the string `SKU-1 x4`. `OrderLine.Label` builds the string with an interpolated string handler, which rents a buffer from `ArrayPool<char>.Shared`. The warm-up call puts that buffer in the pool's cache for the thread, so the measured calls rent it with no allocation.

`bytes` is a `long`, as the result of `Allocated` is. A method with only `[AllocationTest]` is a test, and it needs no `[VerifyTest]`. The measurement counts as the test's check, so neither [VGT0021](../diagnostics/VGT0021.md) nor the runner's `Ran no check.` mark reports a test with no check in its body.

## What runs alone, and why

The attribute's class declares `[ScheduleGroup("allocations", Exclusive = true, MaxParallel = 1)]`. `Exclusive` keeps the tests of every other group from running beside an allocation test, and `MaxParallel = 1` runs the allocation tests one at a time. [Declare a group on an attribute class](scheduling-groups-and-resources.md#declare-a-group-on-an-attribute-class) shows how a group on an attribute's class works.

A test that runs beside another can see that test's gen2 collections. A gen2 collection trims `ArrayPool<T>.Shared`, so the measured code's next `Rent` allocates a new array, and a background gen2 collection can add bytes to the count. [Measure allocations](measure-allocations.md#while-other-tests-run) says why `Allocated` is not exact while other tests run. An allocation test still shares its process with the runner, so the runner checks each run for a gen2 collection, as [The gen2 retry](#the-gen2-retry) shows.

## What is measured

The runner creates the test class, awaits `IAsyncInitializer` and resolves the test's parameters once. Then it collects garbage and waits for finalizers, and calls only the method's body for the warm-up and the measured runs. The constructor, `InitializeAsync`, the parameters and `Dispose` are not measured.

The runner measures the body through the flow of its execution context, as `AllocatedAsync` does. It counts what the body allocates on the calling thread, after each `await`, and in work such as `Task.Run` or `Parallel.For` that carries the execution context. It misses work that does not carry it, such as `ThreadPool.UnsafeQueueUserWorkItem`. Under `[TimeLimit]` the body runs on the thread pool, and the count is the same.

A check in the body runs in each call, and what it allocates counts in the bytes:

<!-- snippet: allocations-check-in-the-body -->
<a id='snippet-allocations-check-in-the-body'></a>
```cs
[AllocationTest(0)]
public void Checks_the_quantity_without_allocating() => OrderLine.Quantity("SKU-1 x4").Should().Be(4);
```
<sup><a href='/samples/TestsAllocations/OrderLineTests.cs#L20-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-check-in-the-body' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

This check allocates nothing when it passes. When a check in the body fails, the test fails with that check, and the runner measures no more calls.

## Async bodies

A test method can return `Task` or `ValueTask`. An exact count fits an async body whose awaits complete synchronously, because an `await` of a completed task does not suspend the method:

<!-- snippet: allocations-async-exact -->
<a id='snippet-allocations-async-exact'></a>
```cs
[AllocationTest(0)]
public async Task Reads_a_cached_price_without_allocating() => (await _prices.PriceAsync("SKU-1")).Should().Be(9.50m);
```
<sup><a href='/samples/TestsAllocations/OrderLineTests.cs#L32-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-async-exact' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An `await` that suspends allocates a box for the state machine of each async method that waits, and the awaited work allocates too, such as the timer and task of `Task.Delay`. Those bytes vary from run to run. The body below measured from 400 to 696 bytes a run on macOS with .NET 10, so check it with a ceiling:

<!-- snippet: allocations-async-ceiling -->
<a id='snippet-allocations-async-ceiling'></a>
```cs
[AllocationTest(1024, Mode = AllocationMode.AtMost)]
public async Task Loads_a_price_within_a_ceiling() => (await _prices.PriceAsync("SKU-9")).Should().Be(12.00m);
```
<sup><a href='/samples/TestsAllocations/OrderLineTests.cs#L37-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-async-ceiling' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Mode = AllocationMode.AtMost` passes at `bytes` or fewer, and `Mode = AllocationMode.AtLeast` passes at `bytes` or more. `Tolerance` widens an exact count instead: `[AllocationTest(300, Tolerance = 150)]` passes from 150 to 450 bytes. A test that sets `Tolerance` with `AtMost` or `AtLeast` fails before its body runs, because the two do not combine.

`ArrayPool<T>.Shared` keeps a cache for each thread. A body that rents on one thread and returns after an `await` that resumed on another can miss the cache on a pool thread that has not used the pool yet. [UntilStable](#warm-up-until-the-bytes-settle) shows such a body.

## Rows

A test with `[Row]` or `[RowSource]` is measured once for each row:

<!-- snippet: allocations-rows -->
<a id='snippet-allocations-rows'></a>
```cs
[AllocationTest(0)]
[Row("SKU-1 x4", 4)]
[Row("SKU-22 x120", 120)]
public void Reads_the_quantity_of_each_line(string line, int expected) => OrderLine.Quantity(line).Should().Be(expected);
```
<sup><a href='/samples/TestsAllocations/OrderLineTests.cs#L25-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-rows' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The runner resolves each row's arguments once and passes them to each call of the body, so they are not measured. A row that fails is reported under its own name, as for any row.

## The gen2 retry

The runner reads `GC.CollectionCount(2)` before and after each measured run. When it changed, the runner discards the run, waits for pending finalizers, and runs it again. `AllocationTestAttribute.Tries` is 5, the tries of each run. A gen0 or gen1 collection does not discard a run, because the body's own allocations cause those, and they do not change the count. `test/VerificationGlue.Tests.Specs/AllocationTestSpecs.cs` checks a body that allocates 64 MiB through several gen0 collections, and a body that rents from `ArrayPool<char>.Shared` while four threads cause gen2 and background collections. Both measure the exact bytes.

When each of the 5 tries of a run saw a gen2 collection, the test fails with no count. This message comes from `Fails_a_gen2_collection_on_every_try` in `test/VerificationGlue.Tests.Fixture/AllocationTests.cs`, whose body calls `GC.Collect()`:

<!-- allocation-message: gen2 -->
```text
check     [AllocationTest(0)]
at        test/VerificationGlue.Tests.Fixture/AllocationTests.cs:75
actual    no count
expected  0 bytes
detail    each of the 5 tries of run 1 saw a gen2 collection, so the runner gives no count
          runs: none
          tries: 5, 5 discarded because a gen2 collection ran, at most 5 a run
          collections during the tries: gen0 5, gen1 5, gen2 5
          warm-up: 1 call
          Operations: 1 call a run
          build: VerificationGlue.Tests.Fixture was built with the JIT optimizer enabled
```
<!-- endAllocationMessage -->

The runner gives no count rather than a wrong one. A gen2 collection in every try means that something in the process causes one in every run. Usually it is the body, as here. A body that allocates enough to make the collector collect gen2 does the same, and so does a thread that the test started and left running.

## The failure message

A count that does not pass fails the test with the expected and the measured bytes. This message comes from `Sync_body_fails_with_the_bytes` in the same file, whose body allocates a `byte[1000]` under `[AllocationTest(0)]`:

<!-- allocation-message: exact -->
```text
check     [AllocationTest(0)]
at        test/VerificationGlue.Tests.Fixture/AllocationTests.cs:44
actual    1024 bytes
expected  0 bytes
detail    1024 more than expected
          runs: 1024, 1024, 1024 bytes
          tries: 3, 0 discarded because a gen2 collection ran, at most 5 a run
          collections during the tries: gen0 0, gen1 0, gen2 0
          warm-up: 1 call
          Operations: 1 call a run
          build: VerificationGlue.Tests.Fixture was built with the JIT optimizer enabled
```
<!-- endAllocationMessage -->

`actual` is the fewest bytes of the runs. `detail` gives the difference, each run's bytes, the tries and how many a gen2 collection discarded, the collections of each generation during the tries, the warm-up, the calls in each run, and whether the test assembly was built with the JIT optimizer enabled. The check names each setting that differs from its default, such as `[AllocationTest(0, WarmUp = 3)]`. `test/VerificationGlue.Tests.Specs/AllocationTestSpecs.cs` compares both messages on this page with a fresh run, with the gen0 and gen1 counts left out.

## Pay for more accuracy

The default is cheap: one warm-up call and three measured calls. Three settings buy more accuracy with more calls:

| Setting | Default | What it costs |
|---|---|---|
| `WarmUp = n` | 1 | `n` calls before the measured runs |
| `UntilStable = true` | false | 3 to 10 batches of 50 calls with a 200 ms pause after each, 0.6 s to 2 s, in place of `WarmUp` |
| `Operations = n` | 1 | `n` calls in each measured run, so 3 × `n` measured calls |

`Runs = n` measures `n` runs in place of 3. `MeasureAfterGen0 = true` measures one more run right after `GC.Collect(0)`, which shows code that rebuilds a cache the collector dropped. A run that a gen2 collection discards runs again, up to 5 tries, with each setting.

### Warm up with more calls

`WarmUp` is the calls of the body before the measured runs. Raise it when the body allocates in its first few calls:

<!-- snippet: allocations-warm-up -->
<a id='snippet-allocations-warm-up'></a>
```cs
[AllocationTest(0, WarmUp = 4)]
public void Reuses_the_label_of_each_sku() => _labels.For(Skus[_calls++ % Skus.Length]);
```
<sup><a href='/samples/TestsAllocations/OrderLineTests.cs#L51-L54' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-warm-up' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The body asks for the label of one of four SKUs in turn, and `LabelCache` allocates the label on the first call for each. With one warm-up call, each of the three measured calls asks for a new SKU and allocates, and the test fails at 48 bytes. With four, every label is in the cache before the first measured call.

### Measure many calls in a run

`Operations` is the calls of the body in one measured run. The runner divides the run's bytes by it and rounds to even. Raise it for code that allocates now and then, such as a buffer that is replaced when it is full:

<!-- snippet: allocations-operations -->
<a id='snippet-allocations-operations'></a>
```cs
[AllocationTest(4, Operations = QuantityBatch.BlockSize)]
public void Starts_a_new_block_once_in_1000_adds() => _batch.Add(4);
```
<sup><a href='/samples/TestsAllocations/OrderLineTests.cs#L56-L59' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-operations' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`QuantityBatch` allocates a new `int[1000]`, 4,024 bytes, on every 1,000th call. A run of 1,000 calls holds one of them, so it measures 4 bytes a call. With `Operations = 1`, at most one of the three single calls allocates, and the fewest bytes are 0. A larger `Operations` hides an allocation that happens once in many calls, so keep it at 1 for an exact count of one call.

### Warm up until the bytes settle

`UntilStable = true` warms up in batches until the bytes stop changing. The runner calls the body 50 times, pauses for 200 ms and measures one run. It repeats the batch until two batches in a row measure the same bytes, from the second batch on, up to 10 batches. When the bytes do not settle in 10 batches, the runner measures anyway, and a failure says so and gives the bytes of each batch.

<!-- snippet: allocations-until-stable -->
<a id='snippet-allocations-until-stable'></a>
```cs
[AllocationTest(104, UntilStable = true)]
public async Task Rents_a_buffer_across_an_await()
{
    var buffer = ArrayPool<char>.Shared.Rent(4096);
    await Task.Yield();
    ArrayPool<char>.Shared.Return(buffer);
}
```
<sup><a href='/samples/TestsAllocations/OrderLineTests.cs#L61-L69' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-until-stable' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The continuation after `Task.Yield` runs on a pool thread. The first time a pool thread rents from `ArrayPool<char>.Shared`, the pool sets up that thread's cache, and no count of calls says when every pool thread has done so. After the bytes settle, the run measures only the 104-byte box of the state machine.

`UntilStable` is also the way to measure the code that the JIT optimized, as the next section shows.

## Debug builds, optimized builds and tiering

A Debug build turns the JIT optimizer off, so the body never runs as optimized code, however many calls it makes. The C# compiler also makes the state machine of each async method a class in a Debug build, so each call of an async method allocates it, even when its awaits complete synchronously. `Reads_a_cached_price_without_allocating` measures 0 bytes in an optimized build and 88 bytes in a Debug build on .NET 10. The `build:` line of a failure says whether the test assembly was built with the JIT optimizer enabled, so the reader knows what the count means.

A project of allocation tests can turn the optimizer on in every configuration, so its counts are the same in Debug and Release. `samples/TestsAllocations` does:

<!-- snippet: allocations-optimize -->
<a id='snippet-allocations-optimize'></a>
```csproj
<PropertyGroup>
  <Optimize>true</Optimize>
</PropertyGroup>
```
<sup><a href='/samples/TestsAllocations/TestsAllocations.csproj#L9-L13' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-optimize' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An optimized build does not run optimized code at once. Tiered compilation first compiles a method quickly, and promotes it after 30 calls. Then it waits until the runtime has compiled no new code for about 100 ms, and compiles the method with full optimization on a background thread. Tiered PGO adds an instrumented tier in between. No public API reports a method's tier. So the default warm-up and any `WarmUp` count measure the code of the first tier. `UntilStable` makes 50 calls and pauses for 200 ms in each batch, so each batch leaves time for one promotion. It ignores the first batch, and it needs two equal batches, so an instrumented tier that measures the same bytes does not end the warm-up early.

Under Native AOT the code is compiled ahead of time, and there is no tier to wait for. A body whose bytes do not change settles after 3 batches. The `build:` line says that Native AOT compiled the code.

## A custom policy

`[AllocationTest<TPolicy>(args)]` lets a class decide what passes, such as a limit read from a file. `TPolicy` implements `IAllocationPolicy` and has a public parameterless constructor:

<!-- snippet: allocations-policy -->
<a id='snippet-allocations-policy'></a>
```cs
/// <summary>Passes when the fewest bytes are at most the limit that allocation-limits.json gives for <c>args[0]</c>.</summary>
public sealed class LimitFromFile : IAllocationPolicy
{
    private long _limit;

    public AllocationSettings Configure(IReadOnlyList<string> args, TestContext context, AllocationSettings settings)
    {
        using var limits = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "allocation-limits.json")));
        _limit = limits.RootElement.GetProperty(args[0]).GetInt64();
        return settings with { Runs = 5 };
    }

    public AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement) =>
        measurement.Least <= _limit
            ? AllocationVerdict.Pass
            : AllocationVerdict.Fail(
                $"at most {_limit} bytes, the limit of \"{args[0]}\" in allocation-limits.json",
                $"{measurement.Least - _limit} more than the limit");
}
```
<sup><a href='/samples/TestsAllocations/LimitFromFile.cs#L6-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-policy' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: allocations-policy-test -->
<a id='snippet-allocations-policy-test'></a>
```cs
[AllocationTest<LimitFromFile>("label")]
public void Formats_a_label_within_its_limit() => OrderLine.Label("SKU-1", 4);
```
<sup><a href='/samples/TestsAllocations/LimitFromFile.cs#L30-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocations-policy-test' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`allocation-limits.json` in the sample gives `label` a limit of 64 bytes, and the label allocates 40. For each run of the test, the attribute creates the policy with `new TPolicy()`, so the policy can keep what `Configure` read for `Check`, and no reflection runs under Native AOT.

`Configure` receives the attribute's `args`, the test's `TestContext` and the settings that the attribute's `WarmUp`, `UntilStable`, `Operations`, `Runs` and `MeasureAfterGen0` set. It returns the settings to measure with. Here it measures 5 runs with `settings with { Runs = 5 }`. Its default returns the settings unchanged.

`Check` receives the `AllocationMeasurement`. `Least` is the fewest bytes, `Runs` the bytes of each run, `AfterGen0` the run after a gen0 collection, and `Batches` and `Settled` the warm-up of `UntilStable`. `Tries`, `Discarded`, `Gen0`, `Gen1`, `Gen2` and `Optimized` say what the runner saw. `Check` returns `AllocationVerdict.Pass`, or `AllocationVerdict.Fail(expected, reason)`, whose text the failure gives in its `expected` and first `detail` lines. The runner does not call `Check` when a gen2 collection discarded each try of a run. The test then fails with no count, as above.

A fixed ceiling needs no policy. `[AllocationTest(1024, Mode = AllocationMode.AtMost)]` is one.

## What BenchmarkDotNet does differently

BenchmarkDotNet 0.15.8 measures allocations in another way, read from its `Engine.cs` and `GcStats.cs`:

- It measures allocations in a separate pass after its pilot, warm-up and actual stages, so the code has been optimized by then.
- It counts across the whole process with `GC.GetTotalAllocatedBytes(precise: true)`. That works because nothing else runs in its process, and it includes the body's other threads, whatever their execution context.
- It reports the average bytes of one operation over many calls, rounded.
- It runs `GC.Collect`, `GC.WaitForPendingFinalizers` and `GC.Collect` before the pass, and it reports the gen0, gen1 and gen2 collections.
- It refuses a Debug build.

`[AllocationTest]` gives the bytes of one warm call in every test run, in milliseconds, in the build that the tests run in. Use BenchmarkDotNet, or [`[BenchmarkTest<T>]`](benchmark-tests.md), which runs a BenchmarkDotNet class from a test, when you need one of these:

- time, such as whether one method is faster than another;
- numbers from a Release build at full optimization;
- statistics over many iterations;
- the allocations of work that does not carry the execution context, such as `ThreadPool.UnsafeQueueUserWorkItem`.

## Next

- [Measure allocations](measure-allocations.md) shows `Allocated` and `AllocatedAsync` inside a test.
- [Check a benchmark in a test](benchmark-tests.md) runs BenchmarkDotNet from a test.
- [Scheduling groups and resources](scheduling-groups-and-resources.md) shows exclusive groups.
