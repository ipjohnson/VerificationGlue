using System.Runtime.CompilerServices;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

// The code in docs/guide/measure-allocations.md, run on the JIT and under Native AOT. The byte counts
// are those of a 64-bit process.
public static class AllocationChecks
{
    private const long ArrayBytes = 1024;

    public static async Task Run()
    {
        #region allocated-sync
        var input = "12345";
        Allocated(() => Keep(int.Parse(input.AsSpan()))).Should().Be(0);
        Allocated(() => Keep(new byte[1000])).Should().Be(1024);
        #endregion

        #region allocated-async
        (await AllocatedAsync(() => Task.CompletedTask)).Should().Be(0);
        (await AllocatedAsync(() => Task.Run(() => Keep(new byte[100_000])))).Should().BeGreaterThanOrEqualTo(100_024);
        #endregion

        await ParallelFlows();

        #region allocated-unsafe-queue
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
        #endregion

        #region allocated-suspend
        (await AllocatedAsync(async () => await Task.CompletedTask)).Should().Be(0);
        (await AllocatedAsync(async () => await Task.Yield())).Should().BeGreaterThan(0);
        #endregion
    }

    private static async Task ParallelFlows()
    {
        #region allocated-parallel-flows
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
        #endregion
    }

    #region allocated-three-stages
    private static async Task ThreeStages(int arrays)
    {
        await Task.Yield();
        Allocate(arrays);
        await Task.Run(() => Allocate(arrays));
        await Task.Delay(1);
        Allocate(arrays);
    }
    #endregion

    private static void Allocate(int arrays)
    {
        for (var i = 0; i < arrays; i++)
        {
            Keep(new byte[1000]);
        }
    }

    // A call the compiler cannot inline, so the value counts as used and its allocation stays.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Keep(object value)
    {
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Keep(int value)
    {
    }
}
