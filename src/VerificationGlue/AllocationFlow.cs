using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue;

/// <summary>Adds up the bytes that threads allocate while they run under one async flow.</summary>
internal sealed class AllocationFlow
{
    // The runtime calls OnChanged on a thread each time the flow that thread runs under changes:
    // when a continuation or a Task.Run body starts on it, and when that work ends.
    private static readonly AsyncLocal<AllocationFlow?> Current = new(OnChanged);

    [ThreadStatic]
    private static long _enteredAt;

    private long _bytes;
    private int _threadsInside;

    public static async Task<long> MeasureAsync(Func<Task> body, TimeSpan leaveLimit)
    {
        var flow = new AllocationFlow();
        var outer = ExecutionContext.Capture() ?? throw new InvalidOperationException(
            "AllocatedAsync needs the execution context to flow. Call it outside ExecutionContext.SuppressFlow.");
        Task task;
        Current.Value = flow; // allocates a new context before OnChanged runs, so that is not counted
        try
        {
            task = body(); // the body's continuations capture the flow here
        }
        finally
        {
            ExecutionContext.Restore(outer); // allocates nothing, and OnChanged adds what this thread allocated
        }

        await task.ConfigureAwait(false);

        // The thread that completed the task adds its bytes when it leaves the flow. This continuation can
        // start on another thread before that, so wait for it.
        var clock = Stopwatch.StartNew();
        var spin = new SpinWait();
        while (Volatile.Read(ref flow._threadsInside) != 0)
        {
            if (clock.Elapsed > leaveLimit)
            {
                throw new InvalidOperationException(
                    $"AllocatedAsync waited {leaveLimit.TotalSeconds:0} seconds for work that the body started to finish. " +
                    "Await all of the body's work before its task completes.");
            }

            spin.SpinOnce();
        }

        return Interlocked.Read(ref flow._bytes);
    }

    private static void OnChanged(AsyncLocalValueChangedArgs<AllocationFlow?> change)
    {
        // Read the thread-static first. Under Native AOT its first use on a thread allocates its storage,
        // and that must happen before the counter is read.
        var enteredAt = _enteredAt;
        var now = GC.GetAllocatedBytesForCurrentThread();
        if (change.PreviousValue is { } left)
        {
            Interlocked.Add(ref left._bytes, now - enteredAt);
            Interlocked.Decrement(ref left._threadsInside);
        }

        if (change.CurrentValue is { } entered)
        {
            Interlocked.Increment(ref entered._threadsInside);
        }

        _enteredAt = now;
    }
}
