# Measure allocations

At the end of this page you can check how many bytes a block of sync or async code allocates, know what each measurement leaves out, and know when to use `[AllocationTest]` in its place.

`Allocated(action)` measures sync code on the calling thread. `AllocatedAsync(func)` measures the async flow of `func`, on every thread that flow runs on. Both call the code once to warm up, then measure it `AllocatedRuns` times, one run after the other, and return the smallest run. Both work on the JIT and under Native AOT.

The code on this page is in `samples/VerifyAot`, which CI publishes and runs under Native AOT and on the JIT. The byte counts are those of a 64-bit process.

## Measure sync code

<!-- snippet: allocated-sync -->
<a id='snippet-allocated-sync'></a>
```cs
var input = "12345";
Allocated(() => Keep(int.Parse(input.AsSpan()))).Should().Be(0);
Allocated(() => Keep(new byte[1000])).Should().Be(1024);
```
<sup><a href='/samples/VerifyAot/AllocationChecks.cs#L13-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocated-sync' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Allocated` reads `GC.GetAllocatedBytesForCurrentThread` before and after each run, so it counts only what the calling thread allocates. `test/VerificationGlue.Specs/AllocatedSpecs.cs` checks it while eight other threads allocate short-lived arrays and strings, which cause gen0 collections only.

## While other tests run

`Allocated` and `AllocatedAsync` are not exact while other tests run in parallel. Another test can cause a gen2 collection during a run. A background gen2 collection can add bytes to the count. A gen2 collection also trims `ArrayPool<T>.Shared`, so the measured code's next `Rent` allocates a new array. Neither method checks for a gen2 collection, so a wrong count looks like any other.

Use [`[AllocationTest]`](allocation-tests.md) for a count that must be exact. It runs the test with no other test beside it, and it measures a run again when a gen2 collection happened during it. A test that keeps `Allocated` can run in an [exclusive schedule group](scheduling-groups-and-resources.md#run-a-group-alone) with `MaxParallel = 1`, which keeps other tests out but does not retry a run after a gen2 collection.

## Measure async code

<!-- snippet: allocated-async -->
<a id='snippet-allocated-async'></a>
```cs
(await AllocatedAsync(() => Task.CompletedTask)).Should().Be(0);
(await AllocatedAsync(() => Task.Run(() => Keep(new byte[100_000])))).Should().BeGreaterThanOrEqualTo(100_024);
```
<sup><a href='/samples/VerifyAot/AllocationChecks.cs#L19-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocated-async' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Code that awaits can resume on another thread, so the counter of one thread does not measure it. `AllocatedAsync` counts what each thread allocates while it runs with the execution context of `func`. That covers the part of `func` that runs before its first await, each continuation after an await, and work such as `Task.Run` that carries the execution context.

## Several flows at the same time

Each call of `AllocatedAsync` counts its own flow. The bytes of other flows, including other calls of `AllocatedAsync`, do not count in its result. Here nine flows run at the same time, and each one allocates `k` arrays in each of three stages:

<!-- snippet: allocated-three-stages -->
<a id='snippet-allocated-three-stages'></a>
```cs
private static async Task ThreeStages(int arrays)
{
    await Task.Yield();
    Allocate(arrays);
    await Task.Run(() => Allocate(arrays));
    await Task.Delay(1);
    Allocate(arrays);
}
```
<sup><a href='/samples/VerifyAot/AllocationChecks.cs#L68-L77' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocated-three-stages' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: allocated-parallel-flows -->
<a id='snippet-allocated-parallel-flows'></a>
```cs
// Each flow allocates k arrays of 1,024 bytes in each of its three stages.
var runs = new List<(int K, Task<long> Bytes)>();
for (var k = 0; k <= 8; k++)
{
    var arrays = k;
    runs.Add((arrays, AllocatedAsync(() => ThreeStages(arrays))));
}

await Task.WhenAll(runs.Select(run => run.Bytes));

var baseline = runs[0].Bytes.Result;
foreach (var (k, bytes) in runs)
{
    var expected = baseline + (3 * k * ArrayBytes);
    bytes.Result.Should().BeInRange(expected - 64, expected + 64, $"k = {k}");
}
```
<sup><a href='/samples/VerifyAot/AllocationChecks.cs#L48-L65' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocated-parallel-flows' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each flow's total is the total of the flow with `k = 0` plus its own arrays, within 64 bytes. Most runs match exactly. A flow that awaits `Task.Delay` sometimes counts 32 bytes more, because the timer allocates inside the flow at times. `AllocatedAsync` returns the smallest of its runs, so the difference rarely shows. `test/VerificationGlue.Specs/AllocatedAsyncSpecs.cs` runs 20 flows at a time for 10 rounds, while eight other threads allocate, with the same tolerance.

## Limits

`Allocated` counts only the calling thread. It misses what `action` allocates on another thread, and it gives a wrong count for code that awaits. Use `AllocatedAsync` for that code.

`AllocatedAsync` misses work that does not carry the execution context, such as `ThreadPool.UnsafeQueueUserWorkItem` or a callback that is queued inside `ExecutionContext.SuppressFlow`. Here the 100,024 bytes of the array are not counted:

<!-- snippet: allocated-unsafe-queue -->
<a id='snippet-allocated-unsafe-queue'></a>
```cs
var notCarried = await AllocatedAsync(() =>
{
    var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    ThreadPool.UnsafeQueueUserWorkItem(state =>
    {
        Keep(new byte[100_000]);
        state.SetResult();
    }, done, preferLocal: false);
    return done.Task;
});
notCarried.Should().BeLessThan(1024);
```
<sup><a href='/samples/VerifyAot/AllocationChecks.cs#L26-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocated-unsafe-queue' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`AllocatedAsync` counts the bytes the runtime allocates to suspend an async method. An await of a task that is already complete does not suspend, so the same code allocates less when its tasks are complete:

<!-- snippet: allocated-suspend -->
<a id='snippet-allocated-suspend'></a>
```cs
(await AllocatedAsync(async () => await Task.CompletedTask)).Should().Be(0);
(await AllocatedAsync(async () => await Task.Yield())).Should().BeGreaterThan(0);
```
<sup><a href='/samples/VerifyAot/AllocationChecks.cs#L40-L43' title='Snippet source file'>snippet source</a> | <a href='#snippet-allocated-suspend' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`AllocatedAsync` throws an `InvalidOperationException` when it is called inside `ExecutionContext.SuppressFlow`, because the flow cannot be followed there.

When the task of `func` completes, `AllocatedAsync` waits for each thread that still runs in the flow to leave it, so their bytes are counted. Work that `func` starts and does not await, and that runs longer, holds the measurement. After `AllocatedAsyncWaitSeconds` seconds, `AllocatedAsync` throws an `InvalidOperationException` that says so. Await all of the work in `func`. `test/VerificationGlue.Specs/AllocatedAsyncSpecs.cs` checks this wait, the failure after it, and the call inside `ExecutionContext.SuppressFlow`.

## The bytes in a failure

A fluent check on the result of `Allocated` or `AllocatedAsync` gives the bytes as its actual value. The [messages page](messages.md#the-bytes-in-the-message) shows the message.
