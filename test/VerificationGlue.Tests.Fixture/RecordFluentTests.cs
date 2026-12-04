using FixtureLedger;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;

namespace Fixture;

// In its own file, so the lines that the committed records of RecordTests.cs name do not move.
public partial class RecordTests
{
    [VerifyTest]
    public void A_fluent_check_fails(Ledger ledger, [Mock] IRates rates)
    {
        rates.RateOf("EUR").Returns(2m);
        var total = ledger.Convert(10, "EUR") + ledger.Convert(5, "USD");
        total.Should().Be(30, "the rates add up");
    }
}
