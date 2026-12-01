using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

// The other fixture tests keep the switch on the assembly. UnusedSetupTests turns the check back on.
[assembly: AllowUnusedSetups]

namespace Fixture;

public interface IPrices
{
    int PriceOf(string sku);

    void Reset();
}

/// <summary>
/// The unused setup check for UnusedSetupSpecs. UnusedSetupSpecs finds each unused setup by the
/// "unused setup" comment on its line.
/// </summary>
[AllowUnusedSetups(false)]
public partial class UnusedSetupTests
{
    [VerifyTest]
    public void Fails_with_an_unused_setup([Mock] IPrices prices)
    {
        prices.PriceOf("apple").Returns(3);
        prices.PriceOf("pear").Returns(4); // unused setup

        Verify(prices.PriceOf("apple") == 3);
    }

    [VerifyTest]
    public void Fails_with_each_unused_setup_of_each_mock([Mock] IPrices prices, [Mock] IClock clock)
    {
        prices.Setup().PriceOf("kiwi").Returns(1); // unused setup
        prices.When(p => p.Reset()).Do(_ => { }); // unused setup
        clock.Now.Returns(new DateTime(2026, 12, 1)); // unused setup
    }

    [VerifyTest]
    public void Passes_when_each_setup_answered_a_call([Mock] IPrices prices)
    {
        prices.PriceOf("apple").Returns(3);
        prices.Setup().PriceOf("pear").Returns(4);

        Verify(prices.PriceOf("apple") + prices.PriceOf("pear") == 7);
    }

    [VerifyTest]
    [AllowUnusedSetups]
    public void Passes_with_the_test_switch([Mock] IPrices prices) => prices.PriceOf("pear").Returns(4);

    [VerifyTest]
    public void Passes_with_the_setup_switch([Mock] IPrices prices) => prices.PriceOf("pear").Returns(4).AllowUnused();

    [VerifyTest]
    public void Passes_with_an_unused_setup_on_a_mock_it_made()
    {
        var prices = Mock.Of<IPrices>();
        prices.PriceOf("pear").Returns(4);
    }

    [VerifyTest]
    public void Reports_only_its_own_failure([Mock] IPrices prices)
    {
        prices.PriceOf("pear").Returns(4);
        throw new InvalidOperationException("The test failed before it priced the pear.");
    }
}

public partial class AssemblySwitchTests
{
    [VerifyTest]
    public void Passes_with_the_assembly_switch([Mock] IPrices prices) => prices.PriceOf("pear").Returns(4);
}
