using Checkout;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using VerificationGlue.Tests;

namespace MigrateFromTUnit;

#region migrate-from-tunit-keep-assertions-file
[AllowNoChecks]
public partial class KeptAssertionsTests
{
    [VerifyTest]
    public async Task Prints_the_total(CancellationToken cancellationToken)
    {
        await Assert.That(await new Receipts().PrintAsync(20, cancellationToken)).IsEqualTo("Total: 20");
    }
}
#endregion
