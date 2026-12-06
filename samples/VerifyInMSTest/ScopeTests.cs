using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shop;
using VerificationGlue;
using VerificationGlue.Fluent;
using static VerificationGlue.VerifySyntax;

namespace VerifyInMSTest;

[TestClass]
public partial class ScopeTests
{
    [TestMethod]
    public async Task Failed_checks_are_reported_when_the_scope_ends()
    {
        var order = new Order(Id: 7, Total: 40);

        var failure = await ThrowsAsync<VerifyException>(async () =>
        {
            using var scope = VerifyScope.Begin();
            order.Total.Should().Be(30);
            await Task.Yield();
            order.Id.Should().Be(8);
        });

        failure.Message.Should().Be("""
            2 checks failed

            check     order.Total.Should().Be(30)
            at        ScopeTests.cs:20
            actual    order.Total = 40
            expected  30
            detail    10 more than expected

            check     order.Id.Should().Be(8)
            at        ScopeTests.cs:22
            actual    order.Id = 7
            expected  8
            detail    1 less than expected
            """);
    }
}
