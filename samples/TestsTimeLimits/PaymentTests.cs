using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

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
        Verify(await client.AuthoriseAsync(100m, cancellationToken));
    }

    [VerifyTest]
    [TimeLimit(0)]
    public void Runs_without_a_limit(TestContext context) => Verify(context.TimeLimit is null);
}
#endregion
