using System.Text.Json;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// <c>[AllocationTest&lt;TPolicy&gt;]</c> tests for AllocationPolicySpecs. All are explicit, so a run with no filter
/// leaves them out. The byte counts are those of a 64-bit process: a <c>byte[1000]</c> is 1024 bytes.
/// </summary>
[Explicit]
public partial class AllocationPolicyTests
{
    [AllocationTest<FileLimitPolicy>("parse-order")]
    public void Allocates_within_its_limit_from_the_file() => Allocation.Keep(new byte[1000]);

    [AllocationTest<FileLimitPolicy>("format-order", Runs = 4, MeasureAfterGen0 = true)]
    public void Allocates_over_its_limit_from_the_file() => Allocation.Keep(new byte[1000]);

    [AllocationTest<FileLimitPolicy>("missing-order")]
    public void Has_no_limit_in_the_file() => Allocation.Keep(new byte[1000]);

    [AllocationTest<DoubledRunsPolicy>(WarmUp = 3, Runs = 2)]
    public void Allocates_in_the_runs_its_policy_doubled() => Allocation.Keep(new byte[1000]);

    [AllocationTest<FileLimitPolicy>("parse-order")]
    public void Sees_a_gen2_collection_on_every_try() => GC.Collect();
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

/// <summary>Measures twice the runs that the attribute sets, and passes when the fewest bytes are 0.</summary>
public sealed class DoubledRunsPolicy : IAllocationPolicy
{
    public AllocationSettings Configure(IReadOnlyList<string> args, TestContext context, AllocationSettings settings) =>
        settings with { Runs = settings.Runs * 2 };

    public AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement) =>
        measurement.Least == 0
            ? AllocationVerdict.Pass
            : AllocationVerdict.Fail("0 bytes", $"{measurement.Least} more than expected");
}
