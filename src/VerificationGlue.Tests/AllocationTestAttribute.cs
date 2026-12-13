using System;
using System.Globalization;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Marks a test that checks the bytes its body allocates, such as <c>[AllocationTest(0)]</c>. A method with only
/// this attribute is a test. The test runs in the exclusive schedule group <c>allocations</c> with
/// <see cref="ScheduleGroupAttribute.MaxParallel"/> 1, so no other test runs beside it. After the runner creates the
/// test class and awaits <see cref="IAsyncInitializer"/>, it collects garbage, resolves the test's arguments once and
/// calls its body <see cref="WarmUp"/> times. Then it measures <see cref="VerifySyntax.AllocatedRuns"/> calls of the
/// body, sync or async, on every thread its execution context flows to, and keeps the fewest bytes. It discards a
/// run in which a gen2 collection happened and runs it again, up to <see cref="Tries"/> tries a run. The test passes
/// when the fewest bytes equal <see cref="Bytes"/>. Otherwise it fails with the expected and measured bytes, each
/// run, the gen0, gen1 and gen2 collection counts, the tries, the warm-up, and whether the test assembly was built
/// without optimization. A check in the body runs in each call and counts in the bytes.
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

    /// <param name="bytes">The bytes that one warm call of the test's body allocates.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bytes"/> is negative.</exception>
    public AllocationTestAttribute(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        Bytes = bytes;
    }

    /// <summary>The bytes that one warm call of the test's body allocates.</summary>
    public long Bytes { get; }

    /// <summary>
    /// The calls of the test's body before the measured calls. The default is 1. A Debug build is not optimized
    /// however many calls it makes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int WarmUp
    {
        get => _warmUp;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _warmUp = value;
        }
    }

    async ValueTask ITestBodyRunner.RunBodyAsync(TestContext context, Func<ValueTask> body)
    {
        if (await AllocationMeasurement.MeasureAsync(context, body, WarmUp) is not { } measurement)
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
