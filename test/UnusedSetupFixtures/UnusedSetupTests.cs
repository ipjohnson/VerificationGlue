// The tests of the four fixtures in this folder. Each fixture defines its framework's constant and compiles
// the hook of its sample, so each runs these tests through UnusedSetups.Check as a user's project would.
// UnusedSetupSpecs finds the unused setup by the "unused setup" comment on its line.
using Billing;
using VerificationGlue.Mocks;
#if XUNIT
using MocksInXunit;
using TestAttribute = Xunit.TheoryAttribute;
#elif NUNIT
using MockAttribute = MocksInNUnit.MockAttribute;
using TestAttribute = NUnit.Framework.TestAttribute;
#elif MSTEST
using MocksInMSTest;
using TestAttribute = MocksInMSTest.MockTestMethodAttribute;
using TestClassAttribute = Microsoft.VisualStudio.TestTools.UnitTesting.TestClassAttribute;
#elif TUNIT
using MocksInTUnit;
using TestAttribute = TUnit.Core.TestAttribute;
#endif

[assembly: AllowUnusedSetups]

namespace UnusedSetupsFixture;

#if !MSTEST
[AttributeUsage(AttributeTargets.Class)]
internal sealed class TestClassAttribute : Attribute;
#endif

#if NUNIT
[AttributeUsage(AttributeTargets.Method)]
internal sealed class MockDataAttribute : Attribute;
#endif

[TestClass]
[AllowUnusedSetups(false)]
public class CheckedTests
{
    [Test, MockData]
    public void Fails_with_an_unused_setup([Mock] IPriceList prices)
    {
        prices.PriceOf("apple").Returns(3);
        prices.PriceOf("pear").Returns(4); // unused setup

        Expect(new Quote(prices).Total("apple") == 3);
    }

    [Test, MockData]
    public void Passes_when_each_setup_answered_a_call([Mock] IPriceList prices)
    {
        prices.PriceOf("apple").Returns(3);
        prices.PriceOf("pear").Returns(4);

        Expect(new Quote(prices).Total("apple", "pear") == 7);
    }

    [Test, MockData, AllowUnusedSetups]
    public void Passes_with_the_test_switch([Mock] IPriceList prices)
    {
        prices.PriceOf("pear").Returns(4);
    }

    [Test, MockData]
    public void Passes_with_the_setup_switch([Mock] IPriceList prices)
    {
        prices.PriceOf("pear").Returns(4).AllowUnused();
    }

    private static void Expect(bool condition)
    {
        if (!condition)
        {
            throw new InvalidOperationException("The quote was wrong.");
        }
    }
}

[TestClass]
public class AssemblySwitchTests
{
    [Test, MockData]
    public void Passes_with_the_assembly_switch([Mock] IPriceList prices)
    {
        prices.PriceOf("pear").Returns(4);
    }
}
