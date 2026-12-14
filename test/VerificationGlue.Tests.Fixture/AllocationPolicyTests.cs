using System.Globalization;
using System.Text.Json;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// <c>[AllocationTest&lt;TPolicy&gt;]</c> tests for AllocationPolicySpecs, one that passes and one that fails for each
/// policy. All are explicit, so a run with no filter leaves them out. The byte counts are those of a 64-bit process:
/// a <c>byte[1000]</c> is 1024 bytes.
/// </summary>
[Explicit]
public partial class AllocationPolicyTests
{
    // A Task.Delay that suspends allocates its timer, its task and the box of the async state machine. On macOS a run
    // measures from 264 to 328 bytes in a Release build and from 296 to 360 bytes in a Debug build.
    public const string DelayBytes = "300";
    public const string DelayTolerance = "150";

    private readonly WeakReference<byte[]> _weakCache = new(null!);
    private byte[]? _cache;

    [AllocationTest<CeilingPolicy>("1024")]
    public void Allocates_within_its_ceiling() => Allocation.Keep(new byte[1000]);

    [AllocationTest<CeilingPolicy>("1000", WarmUp = 3)]
    public void Allocates_over_its_ceiling() => Allocation.Keep(new byte[1000]);

    [AllocationTest<TolerancePolicy>(DelayBytes, DelayTolerance)]
    public async Task Awaits_a_delay_within_its_tolerance() => await Task.Delay(1);

    [AllocationTest<TolerancePolicy>("0", "16")]
    public async Task Awaits_a_delay_outside_its_tolerance() => await Task.Delay(1);

    [AllocationTest<FileLimitPolicy>("parse-order")]
    public void Allocates_within_its_limit_from_the_file() => Allocation.Keep(new byte[1000]);

    [AllocationTest<FileLimitPolicy>("format-order")]
    public void Allocates_over_its_limit_from_the_file() => Allocation.Keep(new byte[1000]);

    [AllocationTest<FileLimitPolicy>("missing-order")]
    public void Has_no_limit_in_the_file() => Allocation.Keep(new byte[1000]);

    [AllocationTest<AfterGen0Policy>]
    public void Keeps_its_cache_through_a_gen0_collection() => Allocation.Keep(_cache ??= new byte[1000]);

    [AllocationTest<AfterGen0Policy>]
    public void Rebuilds_its_cache_after_a_gen0_collection()
    {
        if (!_weakCache.TryGetTarget(out var buffer))
        {
            buffer = new byte[1000];
            _weakCache.SetTarget(buffer);
        }

        Allocation.Keep(buffer);
    }

    [AllocationTest<CeilingPolicy>("0")]
    public void Sees_a_gen2_collection_on_every_try() => GC.Collect();
}

/// <summary>Passes when the fewest bytes are at most <c>args[0]</c>. It measures 5 runs in place of 3.</summary>
public sealed class CeilingPolicy : IAllocationPolicy
{
    public AllocationSettings Configure(IReadOnlyList<string> args, TestContext context, AllocationSettings settings) =>
        settings with { Runs = 5 };

    public AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement)
    {
        var ceiling = long.Parse(args[0], CultureInfo.InvariantCulture);
        return measurement.Least <= ceiling
            ? AllocationVerdict.Pass
            : AllocationVerdict.Fail($"at most {ceiling} bytes", $"{measurement.Least - ceiling} more than the ceiling");
    }
}

/// <summary>Passes when each run is within <c>args[1]</c> bytes of <c>args[0]</c>.</summary>
public sealed class TolerancePolicy : IAllocationPolicy
{
    public AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement)
    {
        var expected = long.Parse(args[0], CultureInfo.InvariantCulture);
        var tolerance = long.Parse(args[1], CultureInfo.InvariantCulture);
        var outside = measurement.Runs.Count(bytes => Math.Abs(bytes - expected) > tolerance);
        return outside == 0
            ? AllocationVerdict.Pass
            : AllocationVerdict.Fail($"{expected} bytes within {tolerance}", $"{outside} of {measurement.Runs.Count} runs are more than {tolerance} bytes from {expected}");
    }
}

/// <summary>Passes when the fewest bytes are at most the limit that allocation-limits.json gives for <c>args[0]</c>.</summary>
public sealed class FileLimitPolicy : IAllocationPolicy
{
    private long _limit;

    public AllocationSettings Configure(IReadOnlyList<string> args, TestContext context, AllocationSettings settings)
    {
        using var limits = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "allocation-limits.json")));
        if (!limits.RootElement.TryGetProperty(args[0], out var limit))
        {
            throw new InvalidOperationException($"allocation-limits.json has no limit for \"{args[0]}\".");
        }

        _limit = limit.GetInt64();
        return settings;
    }

    public AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement) =>
        measurement.Least <= _limit
            ? AllocationVerdict.Pass
            : AllocationVerdict.Fail($"at most {_limit} bytes, the limit of \"{args[0]}\" in allocation-limits.json", $"{measurement.Least - _limit} more than the limit");
}

/// <summary>Measures once more after a gen0 collection, and passes when that run allocates no more than the fewest bytes.</summary>
public sealed class AfterGen0Policy : IAllocationPolicy
{
    public AllocationSettings Configure(IReadOnlyList<string> args, TestContext context, AllocationSettings settings) =>
        settings with { MeasureAfterGen0 = true };

    public AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement)
    {
        var afterGen0 = measurement.AfterGen0!.Value;
        return afterGen0 <= measurement.Least
            ? AllocationVerdict.Pass
            : AllocationVerdict.Fail(
                $"at most {measurement.Least} bytes after a gen0 collection",
                $"the run after a gen0 collection allocated {afterGen0 - measurement.Least} more than the fewest bytes",
                afterGen0);
    }
}
