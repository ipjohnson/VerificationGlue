using System.Diagnostics;
using System.Runtime.CompilerServices;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

// The byte counts are those of a 64-bit process.
public class AllocatedAsyncSpecs
{
    private const long ArrayBytes = 1024;

    // A flow that awaits Task.Delay can count up to 32 bytes more in a run, because the timer allocates
    // in the flow at times. AllocatedAsync returns the smallest of its runs, so it rarely shows.
    private const long Tolerance = 64;

    [VerifyTest]
    public async Task AllocatedAsync_is_zero_for_a_body_that_returns_a_completed_task()
    {
        Assert.Equal(0, await AllocatedAsync(static () => Task.CompletedTask));
    }

    [VerifyTest]
    public async Task AllocatedAsync_counts_what_the_body_allocates_before_it_returns()
    {
        var bytes = await AllocatedAsync(static () =>
        {
            Keep(new byte[1000]);
            return Task.CompletedTask;
        });

        Assert.Equal(ArrayBytes, bytes);
    }

    [VerifyTest]
    public async Task AllocatedAsync_counts_what_a_continuation_allocates_on_another_thread()
    {
        var none = await AllocatedAsync(static () => YieldThenAllocate(0));
        var four = await AllocatedAsync(static () => YieldThenAllocate(4));

        Assert.Equal(4 * ArrayBytes, four - none);
    }

    [VerifyTest]
    public async Task AllocatedAsync_counts_work_that_carries_the_execution_context()
    {
        var bytes = await AllocatedAsync(static () => Task.Run(static () => Keep(new byte[100_000])));

        Assert.InRange(bytes, 100_024, 100_024 + 1024);
    }

    [VerifyTest]
    public async Task AllocatedAsync_does_not_count_work_that_does_not_carry_the_execution_context()
    {
        var bytes = await AllocatedAsync(static () =>
        {
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            ThreadPool.UnsafeQueueUserWorkItem(static state =>
            {
                Keep(new byte[100_000]);
                state.SetResult();
            }, done, preferLocal: false);
            return done.Task;
        });

        Assert.InRange(bytes, 0, 1024);
    }

    [VerifyTest]
    public async Task Parallel_flows_each_get_their_own_total_while_other_threads_allocate()
    {
        const int Rounds = 10;
        const int Flows = 16;
        const int Baselines = 4;
        using var noise = Noise.Start(threads: 8);
        noise.WaitUntilRunning();
        var differing = new List<string>();

        for (var round = 0; round < Rounds; round++)
        {
            var runs = new List<(int K, Task<long> Bytes)>();
            for (var k = 1; k <= Flows; k++)
            {
                var arrays = k;
                runs.Add((arrays, AllocatedAsync(() => ThreeStages(arrays))));
            }

            for (var b = 0; b < Baselines; b++)
            {
                runs.Add((0, AllocatedAsync(static () => ThreeStages(0))));
            }

            await Task.WhenAll(runs.Select(run => run.Bytes));

            var baseline = runs.Where(run => run.K == 0).Min(run => run.Bytes.Result);
            foreach (var (k, bytes) in runs)
            {
                var expected = baseline + (3 * k * ArrayBytes);
                if (Math.Abs(bytes.Result - expected) > Tolerance && differing.Count < 10)
                {
                    differing.Add($"round {round}, k = {k}: expected {expected}, measured {bytes.Result}");
                }
            }
        }

        Assert.Empty(differing);
    }

    [VerifyTest]
    public async Task AllocatedAsync_warms_up_once_and_then_measures_each_run_in_turn()
    {
        var calls = 0;
        var running = 0;
        var overlapped = false;

        await AllocatedAsync(async () =>
        {
            calls++;
            overlapped |= Interlocked.Increment(ref running) > 1;
            await Task.Yield();
            Interlocked.Decrement(ref running);
        });

        Assert.Equal(AllocatedRuns + 1, calls);
        Assert.False(overlapped);
    }

    [VerifyTest]
    public async Task AllocatedAsync_does_not_count_the_warm_up_call()
    {
        byte[]? cache = null;

        var bytes = await AllocatedAsync(() =>
        {
            cache ??= new byte[1000];
            return Task.CompletedTask;
        });

        Assert.Equal(0, bytes);
        Assert.NotNull(cache);
    }

    [VerifyTest]
    public async Task AllocatedAsync_returns_the_smallest_run()
    {
        var call = 0;

        var bytes = await AllocatedAsync(() =>
        {
            Keep(new byte[1000]);
            if (++call == 2)
            {
                Keep(new byte[1000]);
            }

            return Task.CompletedTask;
        });

        Assert.Equal(ArrayBytes, bytes);
    }

    [VerifyTest]
    public async Task AllocatedAsync_waits_for_work_that_is_still_in_the_flow_and_counts_it()
    {
        var bytes = await AllocatedAsync(static () =>
        {
            using var started = new ManualResetEventSlim();
            _ = Task.Run(() =>
            {
                started.Set();
                Thread.Sleep(50);
                Keep(new byte[100_000]);
            });
            started.Wait();
            return Task.CompletedTask;
        });

        Assert.True(bytes >= 100_024, $"measured {bytes}");
    }

    [VerifyTest]
    public async Task AllocatedAsync_fails_when_work_stays_in_the_flow_past_the_wait()
    {
        using var release = new ManualResetEventSlim();
        var clock = Stopwatch.StartNew();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => AllocatedAsync(() =>
        {
            var started = new ManualResetEventSlim();
            _ = Task.Run(() =>
            {
                started.Set();
                release.Wait();
            });
            started.Wait();
            return Task.CompletedTask;
        }));
        release.Set();

        Assert.Equal(
            $"AllocatedAsync waited {AllocatedAsyncWaitSeconds} seconds for work that the body started to finish. " +
            "Await all of the body's work before its task completes.",
            thrown.Message);
        Assert.True(clock.Elapsed >= TimeSpan.FromSeconds(AllocatedAsyncWaitSeconds));
    }

    [VerifyTest]
    public async Task AllocatedAsync_lets_an_exception_from_the_body_through()
    {
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => AllocatedAsync(static () => throw new InvalidOperationException("body")));

        Assert.Equal("body", thrown.Message);
    }

    [VerifyTest]
    public async Task AllocatedAsync_lets_a_faulted_task_through()
    {
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => AllocatedAsync(static async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("later");
        }));

        Assert.Equal("later", thrown.Message);
    }

    [VerifyTest]
    public async Task AllocatedAsync_lets_a_canceled_task_through()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AllocatedAsync(() => Task.Delay(1000, cancel.Token)));
    }

    [VerifyTest]
    public async Task AllocatedAsync_measures_again_after_a_failed_measurement()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => AllocatedAsync(static () => throw new InvalidOperationException("body")));

        Assert.Equal(ArrayBytes, await AllocatedAsync(static () =>
        {
            Keep(new byte[1000]);
            return Task.CompletedTask;
        }));
    }

    [VerifyTest]
    public async Task AllocatedAsync_rejects_a_suppressed_execution_context()
    {
        Task<long> measuring;
        using (ExecutionContext.SuppressFlow())
        {
            measuring = AllocatedAsync(static () => Task.CompletedTask);
        }

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => measuring);

        Assert.Equal("AllocatedAsync needs the execution context to flow. Call it outside ExecutionContext.SuppressFlow.", thrown.Message);
    }

    [VerifyTest]
    public async Task AllocatedAsync_rejects_a_null_body()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => AllocatedAsync(null!));
    }

    private static async Task YieldThenAllocate(int arrays)
    {
        await Task.Yield();
        Allocate(arrays);
    }

    private static async Task ThreeStages(int arrays)
    {
        await Task.Yield();
        Allocate(arrays);
        await Task.Run(() => Allocate(arrays));
        await Task.Delay(1);
        Allocate(arrays);
    }

    private static void Allocate(int arrays)
    {
        for (var i = 0; i < arrays; i++)
        {
            Keep(new byte[1000]);
        }
    }

    // A call the JIT cannot inline, so the value counts as used and its allocation stays.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Keep(object value)
    {
    }

    private sealed class Noise : IDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly List<Thread> _threads = [];
        private readonly CountdownEvent _running;

        private Noise(int threads) => _running = new CountdownEvent(threads);

        public static Noise Start(int threads)
        {
            var noise = new Noise(threads);
            for (var i = 0; i < threads; i++)
            {
                var thread = new Thread(noise.Run) { IsBackground = true, Name = $"noise-{i}" };
                noise._threads.Add(thread);
                thread.Start();
            }

            return noise;
        }

        public void WaitUntilRunning() => _running.Wait();

        private void Run()
        {
            _running.Signal();
            while (!_stop.IsCancellationRequested)
            {
                Keep(new byte[4096]);
                Keep(new string('n', 64));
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
            _running.Dispose();
        }
    }
}
