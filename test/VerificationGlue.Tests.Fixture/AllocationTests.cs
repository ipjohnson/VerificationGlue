using System.Buffers;
using System.Runtime.CompilerServices;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// <c>[AllocationTest]</c> tests for AllocationTestSpecs, with sync, <c>Task</c> and <c>ValueTask</c> bodies. Some fail
/// on purpose, so all are explicit and a run with no filter leaves them out. The byte counts are those of a 64-bit
/// process: a <c>byte[1000]</c> is 1024 bytes.
/// </summary>
[Explicit]
public partial class AllocationTests
{
    public const long ArrayBytes = 1024;

    // 8192 arrays of 8216 bytes, 64 MiB in all, is more than one gen0 budget.
    public const int ManyArrays = 8192;
    public const long ManyArraysBytes = ManyArrays * 8216L;

    // A byte[8192] is 8216 bytes, and 8216 bytes over 1000 calls round to 8.
    public const long OnceIn1000CallsBytes = 8;

    private int _calls;

    [AllocationTest(ArrayBytes)]
    public void Sync_body_allocates_an_array() => Allocation.Keep(new byte[1000]);

    [AllocationTest(ArrayBytes)]
    public Task Task_body_allocates_an_array()
    {
        Allocation.Keep(new byte[1000]);
        return Task.CompletedTask;
    }

    [AllocationTest(ArrayBytes)]
    public ValueTask ValueTask_body_allocates_an_array()
    {
        Allocation.Keep(new byte[1000]);
        return default;
    }

    [AllocationTest(0)]
    public void Sync_body_fails_with_the_bytes() => Allocation.Keep(new byte[1000]);

    [AllocationTest(0, WarmUp = 3)]
    public Task Task_body_fails_with_the_bytes()
    {
        Allocation.Keep(new byte[1000]);
        return Task.CompletedTask;
    }

    [AllocationTest(2000)]
    public ValueTask ValueTask_body_fails_with_the_bytes()
    {
        Allocation.Keep(new byte[1000]);
        return default;
    }

    [AllocationTest(0)]
    public void Empty_sync_body() { }

    [AllocationTest(0)]
    public Task Empty_task_body() => Task.CompletedTask;

    [AllocationTest(Allocation.AsyncStateMachineBytes)]
    public async Task Empty_async_body() => await Task.CompletedTask;

    [AllocationTest(0)]
    [Row(1)]
    [Row(2)]
    public void Empty_body_with_a_row(int quantity) { }

    [AllocationTest(0)]
    public void Fails_a_gen2_collection_on_every_try() => GC.Collect();

    [AllocationTest(ManyArraysBytes)]
    [LogsCollections(nameof(Measures_the_same_bytes_through_gen0_collections))]
    public void Measures_the_same_bytes_through_gen0_collections()
    {
        for (var i = 0; i < ManyArrays; i++)
        {
            Allocation.Keep(new byte[8192]);
        }
    }

    [AllocationTest(ArrayBytes)]
    [TimeLimit(10_000)]
    public void Measures_its_body_on_the_thread_pool_under_a_time_limit() => Allocation.Keep(new byte[1000]);

    [AllocationTest(0, WarmUp = 20)]
    [TimeLimit(300)]
    public void Stops_measuring_at_its_time_limit()
    {
        Log.Write("allocation call");
        Thread.Sleep(100);
    }

    [AllocationTest(OnceIn1000CallsBytes, Operations = 1000)]
    public void Allocates_once_in_1000_calls_over_1000_operations() => AllocateOnceIn1000Calls();

    [AllocationTest(0)]
    public void Allocates_once_in_1000_calls_in_one_operation() => AllocateOnceIn1000Calls();

    [AllocationTest(0, UntilStable = true, Operations = 1000)]
    public void Fails_with_UntilStable_and_Operations() => AllocateOnceIn1000Calls();

    [AllocationTest(0, UntilStable = true)]
    public void Settles_after_its_first_60_calls()
    {
        if (++_calls <= 60)
        {
            Allocation.Keep(new byte[1000]);
        }
    }

    [AllocationTest(0, UntilStable = true)]
    public void Fails_when_its_bytes_do_not_settle() => Allocation.Keep(new byte[++_calls]);

    [AllocationTest(0, Operations = 0)]
    public void Refuses_0_operations() { }

    private void AllocateOnceIn1000Calls()
    {
        if (++_calls % 1000 == 0)
        {
            Allocation.Keep(new byte[8192]);
        }
    }
}

/// <summary>
/// An <c>[AllocationTest]</c> with <see cref="AllocationTestAttribute.UntilStable"/> whose body allocates in its first
/// 60 calls only, and which expects those bytes, so it fails with the batches. It logs its calls when it is disposed.
/// </summary>
[Explicit]
public partial class AllocationUntilStableTests : IDisposable
{
    private int _calls;

    [AllocationTest(AllocationTests.ArrayBytes, UntilStable = true)]
    public void Fails_with_the_batches_it_took_to_settle()
    {
        if (++_calls <= 60)
        {
            Allocation.Keep(new byte[1000]);
        }
    }

    public void Dispose() => Log.Write($"until stable calls={_calls}");
}

/// <summary>
/// An <c>[AllocationTest]</c> whose class allocates in its constructor, <see cref="IAsyncInitializer"/> and
/// <see cref="IDisposable.Dispose"/>, and whose parameters the runner resolves and boxes. Only the empty body counts.
/// </summary>
[Explicit]
public partial class AllocationAroundTheBodyTests : IAsyncInitializer, IDisposable
{
    private readonly byte[] _created = new byte[1000];
    private byte[]? _initialized;

    public ValueTask InitializeAsync()
    {
        _initialized = new byte[1000];
        return default;
    }

    [AllocationTest(0)]
    public void Empty_body_of_a_class_that_allocates_around_it(TestContext context, CancellationToken cancellationToken, ITestOutput output) { }

    public void Dispose() => Allocation.Keep(new byte[1000 + _created.Length + _initialized!.Length]);
}

/// <summary>
/// An <c>[AllocationTest]</c> that rents a <c>char[4096]</c> from <see cref="ArrayPool{T}.Shared"/> and returns it,
/// 20 times, while <see cref="Noise"/> threads cause gen2 and background collections. Each attempt starts the noise in
/// <see cref="InitializeAsync"/>, waits for a gen2 collection it caused, and logs what the collector did.
/// </summary>
[Explicit]
public partial class AllocationNoiseTests : IAsyncInitializer, IDisposable
{
    private Noise? _noise;
    private int _gen2;
    private long _background;

    public ValueTask InitializeAsync()
    {
        _gen2 = GC.CollectionCount(2);
        _background = GC.GetGCMemoryInfo(GCKind.Background).Index;
        _noise = Noise.Start();
        _noise.WaitForGen2(_gen2);
        Log.Write($"noise before the body gen2={GC.CollectionCount(2) - _gen2}");
        return default;
    }

    [AllocationTest(0)]
    [Repeat(20)]
    public void Rents_and_returns_under_noise()
    {
        var buffer = ArrayPool<char>.Shared.Rent(4096);
        ArrayPool<char>.Shared.Return(buffer);
    }

    public void Dispose()
    {
        _noise?.Dispose();
        Log.Write($"noise background={GC.GetGCMemoryInfo(GCKind.Background).Index > _background}");
    }
}

/// <summary>An <c>[AllocationTest]</c> that rents from <see cref="ArrayPool{T}.Shared"/> and returns across an await that moves to the thread pool.</summary>
[Explicit]
public partial class AllocationAcrossAnAwaitTests
{
    // The continuation lands on pool threads that set up an ArrayPool cache on first use, which WarmUp calls can miss.
    [AllocationTest(Allocation.YieldBytes, UntilStable = true)]
    [Repeat(20)]
    public async Task Rents_and_returns_across_an_await()
    {
        var buffer = ArrayPool<char>.Shared.Rent(4096);
        await Task.Yield();
        ArrayPool<char>.Shared.Return(buffer);
    }
}

/// <summary>Logs the collections of each generation during the test, middleware and body included.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class LogsCollectionsAttribute(string test) : Attribute, ITestMiddleware
{
    public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        var gen0 = GC.CollectionCount(0);
        var gen1 = GC.CollectionCount(1);
        var gen2 = GC.CollectionCount(2);
        await next();
        Log.Write($"collections {test} gen0={GC.CollectionCount(0) - gen0} gen1={GC.CollectionCount(1) - gen1} gen2={GC.CollectionCount(2) - gen2}");
    }
}

public static class Allocation
{
#if DEBUG
    // A Debug build compiles the state machine of an async method as a class, and each call allocates one.
    public const long AsyncStateMachineBytes = 48;

    // The state machine class and the box that holds it when the method suspends at Task.Yield.
    public const long YieldBytes = 136;
#else
    public const long AsyncStateMachineBytes = 0;

    // The box that holds the state machine when the method suspends at Task.Yield.
    public const long YieldBytes = 104;
#endif

    // A call the JIT cannot inline, so the value counts as used and its allocation stays.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Keep(object value)
    {
    }
}

/// <summary>
/// Threads that allocate and keep what they allocate alive long enough to reach gen2, with an array on the large
/// object heap now and then, so the collector runs gen2 and background collections.
/// </summary>
public sealed class Noise : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly List<Thread> _threads = [];

    public static Noise Start(int threads = 4)
    {
        var noise = new Noise();
        for (var i = 0; i < threads; i++)
        {
            var thread = new Thread(noise.Run) { IsBackground = true, Name = $"noise-{i}" };
            noise._threads.Add(thread);
            thread.Start();
        }

        return noise;
    }

    /// <summary>Waits up to 10 seconds for the gen2 collection count to pass <paramref name="gen2"/>.</summary>
    public void WaitForGen2(int gen2)
    {
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (GC.CollectionCount(2) == gen2 && DateTime.UtcNow < limit)
        {
            Thread.Sleep(1);
        }
    }

    private void Run()
    {
        var kept = new object[16_384];
        var next = 0;
        while (!_stop.IsCancellationRequested)
        {
            kept[next % kept.Length] = next % 64 == 0 ? new byte[128 * 1024] : new byte[1024];
            next++;
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        foreach (var thread in _threads)
        {
            thread.Join();
        }

        _stop.Dispose();
    }
}
