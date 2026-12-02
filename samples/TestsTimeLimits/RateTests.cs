using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace TestsTimeLimits;

/// <summary>Stands in for a sandbox rate service that drops the first request of the process.</summary>
public static class SandboxRates
{
    private static int s_requests;

    public static async Task<decimal> RateAsync(string code)
    {
        await Task.Yield();
        return Interlocked.Increment(ref s_requests) == 1 ? 0m : 1.1m;
    }
}

public sealed record BasketLine(int Number, string Product);

public sealed class Basket
{
    public IReadOnlyList<BasketLine> Lines { get; } = [new(1, "tea"), new(2, "milk"), new(3, "bread")];
}

#region tests-retry-and-repeat
public partial class RateTests
{
    [VerifyTest]
    [Retry(2)]
    public async Task Reads_the_sandbox_rate() => Verify(await SandboxRates.RateAsync("GBP") > 0m);

    [VerifyTest]
    [Repeat(20)]
    public void Orders_lines_by_number()
    {
        var basket = new Basket();
        Verify(basket.Lines.SequenceEqual(basket.Lines.OrderBy(line => line.Number)));
    }
}
#endregion
