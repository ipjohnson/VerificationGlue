using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsFlaky;

#region tests-flaky-tests
public partial class RateTests
{
    [VerifyTest]
    [Retry(2)]
    public async Task Reads_the_sandbox_rate() => (await Sandbox.RateAsync("GBP")).Should().BeGreaterThan(0m);
}

public partial class CheckoutTests
{
    [VerifyTest]
    public async Task Pays_with_the_sandbox_card() => (await Sandbox.PayAsync(10m)).Should().BeTrue();
}

public partial class OrderTests
{
    [VerifyTest]
    public void Adds_a_line() => new Order().Add("tea").Lines.Should().Equal(["tea"]);
}
#endregion

public sealed class Order
{
    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines => _lines;

    public Order Add(string product)
    {
        _lines.Add(product);
        return this;
    }
}

/// <summary>
/// Stands in for a sandbox payment service. When <c>TESTSFLAKY_SANDBOX</c> is <c>down</c>, it drops the first rate
/// request of each process and declines every card, so the specs can watch a flaky test and a quarantined one.
/// Otherwise every call succeeds, so <c>dotnet test</c> on the solution passes.
/// </summary>
public static class Sandbox
{
    private static readonly bool s_down = Environment.GetEnvironmentVariable("TESTSFLAKY_SANDBOX") == "down";
    private static int s_rateRequests;

    public static async Task<decimal> RateAsync(string code)
    {
        await Task.Yield();
        return s_down && Interlocked.Increment(ref s_rateRequests) == 1 ? 0m : 1.1m;
    }

    public static async Task<bool> PayAsync(decimal amount)
    {
        await Task.Yield();
        return !s_down && amount > 0m;
    }
}
