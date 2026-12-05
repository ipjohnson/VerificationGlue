using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace VerificationGlue.Specs;

// The byte counts are those of a 64-bit process.
public class AllocatedSpecs
{
    private const long ArrayBytes = 1024;

    private static readonly string Five = new('x', 5);

    [VerifyTest]
    public void Allocated_is_zero_for_code_that_does_not_allocate()
    {
        Assert.Equal(0, Allocated(static () => Keep(int.Parse("12345".AsSpan()))));
    }

    [VerifyTest]
    public void Allocated_counts_an_array()
    {
        Assert.Equal(ArrayBytes, Allocated(static () => Keep(new byte[1000])));
    }

    [VerifyTest]
    public void Allocated_counts_a_string()
    {
        Assert.Equal(48, Allocated(static () => Keep(string.Concat(Five, Five))));
    }

    [VerifyTest]
    public void Allocated_is_exact_while_other_threads_allocate()
    {
        using var noise = Noise.Start(threads: 8);
        noise.WaitUntilRunning();
        var collectionsBefore = GC.CollectionCount(0);
        var clock = Stopwatch.StartNew();
        var measurements = 0;
        var differing = new List<string>();

        while (measurements < 1000 || (GC.CollectionCount(0) - collectionsBefore < 20 && clock.Elapsed < TimeSpan.FromSeconds(10)))
        {
            Expect(0, Allocated(static () => Keep(int.Parse("12345".AsSpan()))));
            Expect(ArrayBytes, Allocated(static () => Keep(new byte[1000])));
            Expect(48, Allocated(static () => Keep(string.Concat(Five, Five))));
            measurements++;
        }

        Assert.Empty(differing);
        Assert.True(GC.CollectionCount(0) > collectionsBefore, "No garbage collection ran during the measurements.");

        void Expect(long expected, long actual)
        {
            if (actual != expected && differing.Count < 10)
            {
                differing.Add($"measurement {measurements}: expected {expected}, measured {actual}");
            }
        }
    }

    [VerifyTest]
    public void Allocated_warms_up_once_and_then_measures_each_run()
    {
        var calls = 0;

        Allocated(() => calls++);

        Assert.Equal(AllocatedRuns + 1, calls);
    }

    [VerifyTest]
    public void Allocated_does_not_count_the_warm_up_call()
    {
        byte[]? cache = null;

        var bytes = Allocated(() => cache ??= new byte[1000]);

        Assert.Equal(0, bytes);
        Assert.NotNull(cache);
    }

    [VerifyTest]
    public void Allocated_returns_the_smallest_run()
    {
        var call = 0;

        var bytes = Allocated(() =>
        {
            Keep(new byte[1000]);
            if (++call == 2)
            {
                Keep(new byte[1000]);
            }
        });

        Assert.Equal(ArrayBytes, bytes);
    }

    [VerifyTest]
    public void Allocated_lets_an_exception_from_the_body_through()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Allocated(static () => throw new InvalidOperationException("body")));

        Assert.Equal("body", thrown.Message);
    }

    [VerifyTest]
    public void Allocated_rejects_a_null_body()
    {
        Assert.Throws<ArgumentNullException>(() => Allocated(null!));
    }

    [VerifyTest]
    public void Allocated_fails_a_check_with_the_bytes()
    {
        var scope = VerifyScope.Begin();
        var line = NextLine();
        Allocated(static () => Keep(new byte[1000])).Should().Be(0);
        var failure = Assert.Single(Assert.Throws<VerifyException>(scope.Dispose).Failures);

        Assert.StartsWith(
            $"check     Allocated(static () => Keep(new byte[1000])).Should().Be(0)\nat        AllocatedSpecs.cs:{line}\nactual    Allocated(static () => Keep(new byte[1000])) = ",
            failure.Message);
        Assert.InRange(long.Parse(failure.Check!.Actual!, CultureInfo.InvariantCulture), 1000, 2000);
        Assert.Equal("0", failure.Check.Expected);
    }

    private static int NextLine([CallerLineNumber] int line = 0) => line + 1;

    // A call the JIT cannot inline, so the value counts as used and its allocation stays.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Keep(object value)
    {
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Keep(int value)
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
