using System;
using System.Globalization;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Marks a test that checks the bytes its body allocates, such as <c>[AllocationTest(0)]</c>. A method with only
/// this attribute is a test. The test runs in the exclusive schedule group <c>allocations</c> with
/// <see cref="ScheduleGroupAttribute.MaxParallel"/> 1, so no other test runs beside it. After the runner creates the
/// test class and awaits <see cref="IAsyncInitializer"/>, it collects garbage, resolves the test's arguments once and
/// calls its body <see cref="WarmUp"/> times, or in batches until its bytes settle when <see cref="UntilStable"/> is
/// true. Then it measures <see cref="VerifySyntax.AllocatedRuns"/> runs of <see cref="Operations"/> calls of the body,
/// sync or async, on every thread its execution context flows to, and keeps the fewest bytes for one call. It
/// discards a run in which a gen2 collection happened and runs it again, up to <see cref="Tries"/> tries a run. The
/// test passes when the fewest bytes equal <see cref="Bytes"/>. Otherwise it fails with the expected and measured
/// bytes, each run, the gen0, gen1 and gen2 collection counts, the tries, the warm-up, the operations, and whether
/// the test assembly was built without optimization. A check in the body runs in each call and counts in the bytes.
/// </summary>
[ScheduleGroup("allocations", Exclusive = true, MaxParallel = 1)]
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class AllocationTestAttribute : Attribute, ITestAttribute, ITestBodyRunner
{
    /// <summary>
    /// The tries of each measured run. A try in which a gen2 collection happened is discarded. When every try of a
    /// run is discarded, the test fails and gives no count.
    /// </summary>
    public const int Tries = 5;

    private int _warmUp = 1;
    private int _operations = 1;

    /// <param name="bytes">The bytes that one warm call of the test's body allocates.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bytes"/> is negative.</exception>
    public AllocationTestAttribute(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        Bytes = bytes;
    }

    /// <summary>
    /// The bytes that one warm call of the test's body allocates. With more than one <see cref="Operations"/>, the
    /// bytes of a run divided by them and rounded to even.
    /// </summary>
    public long Bytes { get; }

    /// <summary>
    /// The calls of the test's body before the measured calls. The default is 1. The runner ignores it when
    /// <see cref="UntilStable"/> is true. A Debug build is not optimized however many calls it makes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int WarmUp
    {
        get => _warmUp;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(WarmUp), value, "WarmUp is the calls of the body before the measured runs, 0 or more.");
            }

            _warmUp = value;
        }
    }

    /// <summary>
    /// True to warm up the test's body until its bytes settle, in place of the <see cref="WarmUp"/> calls, so the
    /// runner measures the code that the JIT optimized. The default is false. The runner calls the body 50 times,
    /// pauses for 200 ms and measures one run. It repeats that batch until two batches in a row measure the same
    /// bytes, from the second batch on, up to 10 batches. When the bytes do not settle in 10 batches, the runner
    /// measures anyway. A failure gives the bytes of each batch, and says whether they settled.
    /// </summary>
    /// <remarks>
    /// A count of calls alone does not reach optimized code. Tiered compilation promotes a method after 30 calls. It
    /// starts counting calls and compiles the promoted method on a background thread only after about 100 ms in which
    /// the runtime compiled no new code. Tiered PGO adds an instrumented tier between the first tier and the optimized
    /// one. So a batch makes 50 calls, which is more than 30, and its pause of 200 ms is twice the delay. Each batch
    /// and its pause leave time for one promotion. The bytes after the first batch are those of the first tier, so the
    /// runner does not compare them, and an instrumented batch that measures the same bytes does not end the warm-up
    /// before the optimized code runs. Ten batches leave room for both promotions and for a body whose bytes change in
    /// its first calls, and their pauses take at most 2 seconds. A Debug build is not optimized however many batches it
    /// runs. Under Native AOT, a body whose bytes do not change settles after 3 batches.
    /// </remarks>
    public bool UntilStable { get; set; }

    /// <summary>
    /// The calls of the test's body in one measured run. The default is 1, the exact bytes of one call. The runner
    /// divides the bytes of a run by <see cref="Operations"/> and rounds to even, and keeps the fewest of the
    /// <see cref="VerifySyntax.AllocatedRuns"/> runs. A gen2 collection during a run discards the whole run. A larger
    /// value suits a body that allocates now and then, such as a cache that refills or a list that grows: a body that
    /// allocates 8,216 bytes once in 1,000 calls measures 8 bytes with <c>Operations = 1000</c>. With 1, it measures
    /// 0 bytes, because at most one of the single-call runs allocates.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int Operations
    {
        get => _operations;
        set
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(Operations), value, "Operations is the calls of the body in one measured run, 1 or more.");
            }

            _operations = value;
        }
    }

    async ValueTask ITestBodyRunner.RunBodyAsync(TestContext context, Func<ValueTask> body)
    {
        if (await AllocationMeasurement.MeasureAsync(context, body, new AllocationSettings(WarmUp, UntilStable, Operations)) is not { } measurement)
        {
            return;
        }

        var test = context.Test;
        CheckReports.Listener?.CheckRan(test.FilePath, test.Line);
        if (!measurement.IsMeasured || measurement.Least != Bytes)
        {
            throw measurement.Failure(test, "[AllocationTest(" + Bytes.ToString(CultureInfo.InvariantCulture) + ")]", Bytes);
        }
    }
}
