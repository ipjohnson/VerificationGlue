using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsDataRows;

#region tests-row-source-replay
public sealed record Receipt(string Code, int Total);

public partial class ReceiptTests
{
    public static IEnumerable<(Receipt Receipt, bool Free)> Receipts() =>
    [
        (new Receipt("HALF", 50), false),
        (new Receipt("GIFT", 0), true),
    ];

    [VerifyTest]
    [RowSource(nameof(Receipts), DeterministicReplay = true)]
    public void Is_free_at_zero(Receipt receipt, bool free) => (receipt.Total == 0).Should().Be(free);
}
#endregion
