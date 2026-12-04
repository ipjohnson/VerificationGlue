using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>Two parameters with two values each. Each combination logs "Converts({amount}, {currency}) ran".</summary>
public partial class CombinedValueTests
{
    [VerifyTest]
    public void Converts([Values(1, 100)] int amount, [Values("EUR", "USD")] string currency, TestContext context)
    {
        Log.Write($"Converts({amount}, {currency}) ran");
        Verify(amount > 0 && context.DisplayName.Contains(currency, StringComparison.Ordinal));
    }
}
