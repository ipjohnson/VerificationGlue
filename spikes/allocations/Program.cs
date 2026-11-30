using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AllocationSpike;

// Question: can a test know how many bytes its own code allocated while other tests run in parallel?
//
// Three counters are compared while 8 other threads allocate without pause:
//   process: GC.GetTotalAllocatedBytes, which counts every thread
//   thread:  GC.GetAllocatedBytesForCurrentThread, read before and after on the calling thread
//   flow:    AllocationFlow below, which adds up the thread counter for each stretch of time that a
//            thread runs under one async flow
internal static class Program
{
    private const int ArrayBytes = 1024; // new byte[1000]: 24 bytes of header and length, then 1000

    private static async Task<int> Main()
    {
        Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.ProcessArchitecture}, " +
            $"JIT: {RuntimeFeature.IsDynamicCodeSupported}, processors: {Environment.ProcessorCount}");

        var noise = Noise.Start(threads: 8);
        long processStart = GC.GetTotalAllocatedBytes();
        var failures = 0;

        Console.WriteLine();
        Console.WriteLine("1. Sync code while 8 other threads allocate, 1000 calls each, bytes per call");
        Console.WriteLine("   case                      expected   thread     flow    process");
        failures += Sync("int.Parse of a span", 0, static () => Sink.Keep(int.Parse("12345".AsSpan())));
        failures += Sync("new byte[1000]", ArrayBytes, static () => Sink.Keep(new byte[1000]));
        failures += Sync("string concat (10 chars)", 48, static () => Sink.Keep(string.Concat(Sink.Five, Sink.Five)));
        failures += SyncAcrossCollections();

        Console.WriteLine();
        Console.WriteLine("2. Async code that changes threads, measured by flow. 20 flows run at the same time, 50 rounds.");
        Console.WriteLine("   Each flow allocates k arrays of 1,024 bytes per stage. 4 flows have k = 0, and 16 have k = 1..16.");
        Console.WriteLine("   scenario                        k=0 bytes   runs equal to expected   other runs");
        failures += await ParallelFlows("Yield, Task.Run and Delay", stages: 3, static k => Scenario(k));
        failures += await ParallelFlows("await Task.Yield() only", stages: 1, static k => YieldOnly(k));
        failures += await ParallelFlows("await Task.Run only", stages: 1, static k => RunOnly(k));
        failures += await ParallelFlows("await Task.Delay(1) only", stages: 1, static k => DelayOnly(k));

        Console.WriteLine();
        Console.WriteLine("3. The naive way: read the thread counter before and after an await (k = 4, expected 12,288 more than k = 0)");
        for (var i = 0; i < 4; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            await Scenario(4);
            long after = GC.GetAllocatedBytesForCurrentThread();
            Console.WriteLine($"   run {i + 1}: {after - before,14:N0} bytes");
        }

        Console.WriteLine();
        Console.WriteLine("4. Work that leaves the flow (100,024 bytes allocated on another thread)");
        await AllocationFlow.MeasureAsync(static () => ViaTaskRun()); // warm up
        await AllocationFlow.MeasureAsync(static () => ViaUnsafeQueue());
        Console.WriteLine($"   Task.Run, which carries the execution context:            {await AllocationFlow.MeasureAsync(static () => ViaTaskRun()),10:N0} bytes");
        Console.WriteLine($"   ThreadPool.UnsafeQueueUserWorkItem, which does not:       {await AllocationFlow.MeasureAsync(static () => ViaUnsafeQueue()),10:N0} bytes");

        double gigabytes = (GC.GetTotalAllocatedBytes() - processStart) / (1024.0 * 1024 * 1024);
        noise.Dispose();

        Console.WriteLine();
        Console.WriteLine("5. The first scenario of part 2 again, with no other thread allocating");
        Console.WriteLine("   scenario                        k=0 bytes   runs equal to expected   other runs");
        failures += await ParallelFlows("Yield, Task.Run and Delay", stages: 3, static k => Scenario(k));

        Console.WriteLine();
        Console.WriteLine("6. The same async method allocates less when its await finds the task complete");
        await AllocationFlow.MeasureAsync(static () => AwaitIt(Task.CompletedTask)); // warm up
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<long> suspended = AllocationFlow.MeasureAsync(() => AwaitIt(gate.Task));
        gate.SetResult();
        Console.WriteLine($"   the task is still running, so the method suspends:  {await suspended,4:N0} bytes");
        Console.WriteLine($"   the task is complete, so the method runs through:   {await AllocationFlow.MeasureAsync(static () => AwaitIt(Task.CompletedTask)),4:N0} bytes");

        Console.WriteLine();
        Console.WriteLine($"The whole process allocated {gigabytes:N1} GB during parts 1 to 4. Checks that failed: {failures}");
        return failures == 0 ? 0 : 1;
    }

    private static int Sync(string name, long expected, Action body)
    {
        const int Calls = 1000;
        for (var i = 0; i < 100; i++)
        {
            body(); // warm up, so the JIT has compiled the body before it is measured
        }

        long processBefore = GC.GetTotalAllocatedBytes();
        long threadBefore = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < Calls; i++)
        {
            body();
        }

        long thread = GC.GetAllocatedBytesForCurrentThread() - threadBefore;
        long process = GC.GetTotalAllocatedBytes() - processBefore;

        long flow = AllocationFlow.Measure(() =>
        {
            for (var i = 0; i < Calls; i++)
            {
                body();
            }
        });

        bool ok = thread == expected * Calls && flow == expected * Calls;
        Console.WriteLine($"   {name,-25} {expected,8:N0} {thread / (double)Calls,8:N1} {flow / (double)Calls,8:N1} {process / Calls,10:N0}   {(ok ? "exact" : $"DIFFERS: thread total {thread:N0}, flow total {flow:N0}")}");
        return ok ? 0 : 1;
    }

    // Does a garbage collection in the middle of a measurement change the thread counter?
    private static int SyncAcrossCollections()
    {
        const int Chunks = 3000;
        const int Calls = 1000;
        int collectionsBefore = GC.CollectionCount(0);
        var differing = 0;
        for (var chunk = 0; chunk < Chunks; chunk++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < Calls; i++)
            {
                Sink.Keep(new byte[1000]);
            }

            if (GC.GetAllocatedBytesForCurrentThread() - before != (long)Calls * ArrayBytes)
            {
                differing++;
            }
        }

        Console.WriteLine($"   new byte[1000] in {Chunks:N0} measurements of 1,000 calls: {differing} differ from 1,024,000 bytes. " +
            $"{GC.CollectionCount(0) - collectionsBefore:N0} collections ran meanwhile.");
        return differing == 0 ? 0 : 1;
    }

    private static async Task<int> ParallelFlows(string name, int stages, Func<int, Task> scenario)
    {
        const int Rounds = 50;
        const int Flows = 16;
        const int Baselines = 4;
        var baselines = new List<long>();
        var over = new List<(int K, long Bytes)>();

        await Task.WhenAll(Enumerable.Range(0, Flows + 1).Select(k => AllocationFlow.MeasureAsync(() => scenario(k)))); // warm up

        for (var round = 0; round < Rounds; round++)
        {
            var tasks = new List<(int K, Task<long> Bytes)>();
            for (var k = 1; k <= Flows; k++)
            {
                int count = k;
                tasks.Add((count, AllocationFlow.MeasureAsync(() => scenario(count))));
            }

            for (var b = 0; b < Baselines; b++)
            {
                tasks.Add((0, AllocationFlow.MeasureAsync(() => scenario(0))));
            }

            await Task.WhenAll(tasks.Select(t => t.Bytes));
            foreach (var (k, bytes) in tasks)
            {
                if (k == 0)
                {
                    baselines.Add(await bytes);
                }
                else
                {
                    over.Add((k, await bytes));
                }
            }
        }

        // Every run is compared with the most common k = 0 run plus what its own k arrays weigh.
        // The check passes when 95 of 100 runs match, because part 6 shows that async code itself varies.
        long baseline = baselines.GroupBy(b => b).OrderByDescending(g => g.Count()).First().Key;
        var extra = baselines.Select(b => b - baseline)
            .Concat(over.Select(o => o.Bytes - baseline - (long)stages * o.K * ArrayBytes))
            .ToList();
        int exact = extra.Count(e => e == 0);
        string others = string.Join(", ", extra.Where(e => e != 0).GroupBy(e => e).OrderBy(g => g.Key).Select(g => $"{g.Key:+#,0;-#,0} x{g.Count()}"));
        bool ok = exact * 100 >= extra.Count * 95;
        Console.WriteLine($"   {name,-30} {baseline,10:N0}   {exact,5:N0} of {extra.Count:N0}            {(others.Length == 0 ? "none" : others)}{(ok ? "" : "   DIFFERS")}");
        return ok ? 0 : 1;
    }

    private static async Task Scenario(int k)
    {
        await Task.Yield();
        Allocate(k);
        await Task.Run(() => Allocate(k));
        await Task.Delay(1);
        Allocate(k);
    }

    private static async Task YieldOnly(int k)
    {
        await Task.Yield();
        Allocate(k);
    }

    private static async Task RunOnly(int k)
    {
        await Task.Run(() => Allocate(k));
    }

    private static async Task DelayOnly(int k)
    {
        await Task.Delay(1);
        Allocate(k);
    }

    private static async Task AwaitIt(Task task) => await task;

    private static void Allocate(int arrays)
    {
        for (var i = 0; i < arrays; i++)
        {
            Sink.Keep(new byte[1000]);
        }
    }

    private static Task ViaTaskRun() => Task.Run(static () => Sink.Keep(new byte[100_000]));

    private static Task ViaUnsafeQueue()
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ThreadPool.UnsafeQueueUserWorkItem(static state =>
        {
            Sink.Keep(new byte[100_000]);
            state.SetResult();
        }, done, preferLocal: false);
        return done.Task;
    }
}

/// <summary>Adds up the bytes that threads allocate while they run under one async flow.</summary>
internal sealed class AllocationFlow
{
    // The runtime calls OnChanged on a thread each time the flow that thread runs under changes:
    // when a continuation or a Task.Run body starts on it, and when that work ends.
    private static readonly AsyncLocal<AllocationFlow?> s_current = new(OnChanged);

    [ThreadStatic]
    private static long t_enteredAt;

    private long _bytes;
    private int _threadsInside;

    public long Bytes => Interlocked.Read(ref _bytes);

    public static long Measure(Action body)
    {
        var flow = new AllocationFlow();
        ExecutionContext outer = ExecutionContext.Capture() ?? throw new InvalidOperationException("The execution context does not flow here.");
        s_current.Value = flow; // allocates a new context before OnChanged runs, so that is not counted
        try
        {
            body();
        }
        finally
        {
            ExecutionContext.Restore(outer); // allocates nothing, and OnChanged adds what this thread allocated
        }

        return flow.Bytes;
    }

    public static Task<long> MeasureAsync(Func<Task> body)
    {
        var flow = new AllocationFlow();
        ExecutionContext outer = ExecutionContext.Capture() ?? throw new InvalidOperationException("The execution context does not flow here.");
        Task task;
        s_current.Value = flow;
        try
        {
            task = body(); // the body's continuations capture the flow here
        }
        finally
        {
            ExecutionContext.Restore(outer); // what this method allocates from here on is not counted
        }

        return Result(task, flow);

        static async Task<long> Result(Task task, AllocationFlow flow)
        {
            await task.ConfigureAwait(false);

            // The thread that completed the task adds its bytes when it leaves the flow.
            // This continuation can start on another thread before that, so wait for it.
            var spin = new SpinWait();
            while (Volatile.Read(ref flow._threadsInside) != 0)
            {
                spin.SpinOnce();
            }

            return flow.Bytes;
        }
    }

    private static void OnChanged(AsyncLocalValueChangedArgs<AllocationFlow?> change)
    {
        // Read the thread-static first. Under Native AOT its first use on a thread allocates its storage,
        // and that must happen before the counter is read.
        long enteredAt = t_enteredAt;
        long now = GC.GetAllocatedBytesForCurrentThread();
        if (change.PreviousValue is { } left)
        {
            Interlocked.Add(ref left._bytes, now - enteredAt);
            Interlocked.Decrement(ref left._threadsInside);
        }

        if (change.CurrentValue is { } entered)
        {
            Interlocked.Increment(ref entered._threadsInside);
        }

        t_enteredAt = now;
    }
}

internal static class Sink
{
    public static readonly string Five = new('x', 5);

    // A call the compiler cannot inline, so the value counts as used and its allocation stays.
    // It stores nothing: a thread-static here would allocate its storage on each new thread.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Keep(object value)
    {
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Keep(int value)
    {
    }
}

/// <summary>Threads that allocate until disposed, standing in for other tests.</summary>
internal sealed class Noise : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly List<Thread> _threads = [];

    public static Noise Start(int threads)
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

    private void Run()
    {
        while (!_stop.IsCancellationRequested)
        {
            Sink.Keep(new byte[4096]);
            Sink.Keep(new string('n', 64));
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        foreach (Thread thread in _threads)
        {
            thread.Join();
        }
    }
}
