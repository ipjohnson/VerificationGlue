using VerificationGlue.Fluent;
using VerificationGlue.Tests;

#region tests-time-limit-on-the-assembly
[assembly: TimeLimit(30_000)]
#endregion

namespace TestsTimeLimits;

public sealed class PaymentClient
{
    public async Task<bool> AuthoriseAsync(decimal amount, CancellationToken cancellationToken)
    {
        await Task.Delay(10, cancellationToken);
        return amount > 0m;
    }
}

#region tests-time-limit
public partial class PaymentTests
{
    [VerifyTest]
    [TimeLimit(2_000)]
    public async Task Authorises(CancellationToken cancellationToken)
    {
        var client = new PaymentClient();
        (await client.AuthoriseAsync(100m, cancellationToken)).Should().BeTrue();
    }

    [VerifyTest]
    [TimeLimit(0)]
    public void Runs_without_a_limit(TestContext context) => context.TimeLimit.Should().BeNull();
}
#endregion
