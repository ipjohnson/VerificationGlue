using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Marks a test that checks the bytes its body allocates, such as <c>[AllocationTest(0)]</c>. A method with only
/// this attribute is a test. The test runs in the exclusive schedule group <c>allocations</c> with
/// <see cref="ScheduleGroupAttribute.MaxParallel"/> 1, so no other test runs beside it. The runner resolves the
/// test's arguments once and calls its body <see cref="WarmUp"/> times. Then it measures one call of the body,
/// sync or async, on every thread its execution context flows to. It discards a run in which a gen2 collection
/// happened and runs it again. The test passes when the measured bytes equal <see cref="Bytes"/>. Otherwise it
/// fails with the expected and measured bytes, the gen0, gen1 and gen2 collection counts, the retries, and
/// whether the test assembly was built without optimization.
/// </summary>
[ScheduleGroup("allocations", Exclusive = true, MaxParallel = 1)]
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class AllocationTestAttribute : Attribute, ITestAttribute
{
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
    /// The calls of the test's body before the measured call. The default is 1. A Debug build is not optimized
    /// however many calls it makes.
    /// </summary>
    public int WarmUp { get; set; } = 1;
}
