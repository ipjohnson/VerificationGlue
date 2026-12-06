using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>Two parameters with two values each. Each combination logs "Converts({amount}, {currency}) ran".</summary>
public partial class CombinedValueTests
{
    [VerifyTest]
    public void Converts([Values(1, 100)] int amount, [Values("EUR", "USD")] string currency, TestContext context)
    {
        Log.Write($"Converts({amount}, {currency}) ran");
        amount.Should().BePositive();
        context.DisplayName.Should().Contain(currency);
    }
}
