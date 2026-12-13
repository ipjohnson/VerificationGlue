using Checkout;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VerificationGlue.Tests;

namespace MigrateFromMSTest;

#region migrate-from-mstest-keep-assert-file
public partial class KeptAssertTests
{
    [VerifyTest]
    public async Task Prints_the_total(TestContext context)
    {
        Assert.AreEqual("Total: 20", await new Receipts().PrintAsync(20, context.CancellationToken));
    }
}
#endregion
