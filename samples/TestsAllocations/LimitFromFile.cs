using System.Text.Json;
using VerificationGlue.Tests;

namespace TestsAllocations;

#region allocations-policy
/// <summary>Passes when the fewest bytes are at most the limit that allocation-limits.json gives for <c>args[0]</c>.</summary>
public sealed class LimitFromFile : IAllocationPolicy
{
    private long _limit;

    public AllocationSettings Configure(IReadOnlyList<string> args, TestContext context, AllocationSettings settings)
    {
        using var limits = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "allocation-limits.json")));
        _limit = limits.RootElement.GetProperty(args[0]).GetInt64();
        return settings with { Runs = 5 };
    }

    public AllocationVerdict Check(IReadOnlyList<string> args, TestContext context, AllocationMeasurement measurement) =>
        measurement.Least <= _limit
            ? AllocationVerdict.Pass
            : AllocationVerdict.Fail(
                $"at most {_limit} bytes, the limit of \"{args[0]}\" in allocation-limits.json",
                $"{measurement.Least - _limit} more than the limit");
}
#endregion

public partial class PolicyTests
{
    #region allocations-policy-test
    [AllocationTest<LimitFromFile>("label")]
    public void Formats_a_label_within_its_limit() => OrderLine.Label("SKU-1", 4);
    #endregion
}
