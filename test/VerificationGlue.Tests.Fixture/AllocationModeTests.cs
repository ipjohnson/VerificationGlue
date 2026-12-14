using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// <c>[AllocationTest]</c> tests for AllocationModeSpecs with <see cref="AllocationTestAttribute.Mode"/>,
/// <see cref="AllocationTestAttribute.Tolerance"/>, <see cref="AllocationTestAttribute.Runs"/> and
/// <see cref="AllocationTestAttribute.MeasureAfterGen0"/>. Some fail on purpose, so all are explicit. The byte counts
/// are those of a 64-bit process: a <c>byte[1000]</c> is 1024 bytes.
/// </summary>
[Explicit]
public partial class AllocationModeTests
{
    // A Task.Delay that suspends allocates its timer, its task and the box of the async state machine. On macOS a run
    // measures from 264 to 328 bytes in a Release build and from 296 to 360 bytes in a Debug build.
    public const long DelayBytes = 300;
    public const long DelayTolerance = 150;

    private readonly WeakReference<byte[]> _weakCache = new(null!);
    private byte[]? _cache;
    private int _calls;

    [AllocationTest(2000, Mode = AllocationMode.AtMost)]
    public void Allocates_below_its_ceiling() => Allocation.Keep(new byte[1000]);

    [AllocationTest(AllocationTests.ArrayBytes, Mode = AllocationMode.AtMost)]
    public void Allocates_at_its_ceiling() => Allocation.Keep(new byte[1000]);

    [AllocationTest(1000, Mode = AllocationMode.AtMost)]
    public void Allocates_over_its_ceiling() => Allocation.Keep(new byte[1000]);

    [AllocationTest(1000, Mode = AllocationMode.AtLeast)]
    public void Allocates_above_its_floor() => Allocation.Keep(new byte[1000]);

    [AllocationTest(AllocationTests.ArrayBytes, Mode = AllocationMode.AtLeast)]
    public void Allocates_at_its_floor() => Allocation.Keep(new byte[1000]);

    [AllocationTest(2000, Mode = AllocationMode.AtLeast)]
    public void Allocates_under_its_floor() => Allocation.Keep(new byte[1000]);

    [AllocationTest(1000, Tolerance = 100)]
    public void Allocates_inside_its_tolerance() => Allocation.Keep(new byte[1000]);

    [AllocationTest(1124, Tolerance = 100)]
    public void Allocates_at_the_low_edge_of_its_tolerance() => Allocation.Keep(new byte[1000]);

    [AllocationTest(924, Tolerance = 100)]
    public void Allocates_at_the_high_edge_of_its_tolerance() => Allocation.Keep(new byte[1000]);

    [AllocationTest(900, Tolerance = 100)]
    public void Allocates_over_its_tolerance() => Allocation.Keep(new byte[1000]);

    [AllocationTest(1200, Tolerance = 100)]
    public void Allocates_under_its_tolerance() => Allocation.Keep(new byte[1000]);

    [AllocationTest(DelayBytes, Tolerance = DelayTolerance)]
    public async Task Awaits_a_delay_within_its_tolerance() => await Task.Delay(1);

    [AllocationTest(0, Tolerance = 16)]
    public async Task Awaits_a_delay_outside_its_tolerance() => await Task.Delay(1);

    [AllocationTest(AllocationTests.ArrayBytes, Mode = AllocationMode.AtMost, Tolerance = 10)]
    public void Combines_a_tolerance_with_a_ceiling() => Allocation.Keep(new byte[1000]);

    [AllocationTest(0, Tolerance = -1)]
    public void Refuses_a_negative_tolerance() { }

    [AllocationTest(AllocationTests.OnceIn1000CallsBytes, Mode = AllocationMode.AtMost, Operations = 1000)]
    public void Allocates_at_its_ceiling_per_operation() => AllocateOnceIn1000Calls();

    [AllocationTest(AllocationTests.OnceIn1000CallsBytes - 1, Mode = AllocationMode.AtMost, Operations = 1000)]
    public void Allocates_over_its_ceiling_per_operation() => AllocateOnceIn1000Calls();

    [AllocationTest(0, Runs = 5)]
    public void Measures_5_runs() => Allocation.Keep(new byte[1000]);

    [AllocationTest(0, MeasureAfterGen0 = true)]
    public void Keeps_its_cache_through_a_gen0_collection() => Allocation.Keep(_cache ??= new byte[1000]);

    [AllocationTest(0, MeasureAfterGen0 = true)]
    public void Rebuilds_its_cache_after_a_gen0_collection()
    {
        if (!_weakCache.TryGetTarget(out var buffer))
        {
            buffer = new byte[1000];
            _weakCache.SetTarget(buffer);
        }

        Allocation.Keep(buffer);
    }

    [AllocationTest(0, MeasureAfterGen0 = true)]
    public void Allocates_in_each_run_before_a_gen0_collection() => Allocation.Keep(new byte[1000]);

    private void AllocateOnceIn1000Calls()
    {
        if (++_calls % 1000 == 0)
        {
            Allocation.Keep(new byte[8192]);
        }
    }
}
