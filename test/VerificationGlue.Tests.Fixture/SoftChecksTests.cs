using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace Fixture;

/// <summary>
/// Tests for SoftChecksSpecs that fail two fluent checks and then throw. They are explicit, so a run with no filter
/// leaves them out.
/// </summary>
[Explicit]
[SoftChecks]
public partial class SoftChecksTests
{
    [VerifyTest]
    public void Keeps_both_checks_and_the_exception()
    {
        var total = 2;
        total.Should().Be(3);
        total.Should().BeGreaterThan(5);
        throw new InvalidOperationException("The test threw after two failed checks.");
    }

    [VerifyTest]
    [SoftChecks(false)]
    public void Stops_at_the_first_failed_check()
    {
        var total = 2;
        total.Should().Be(3);
        total.Should().BeGreaterThan(5);
        throw new InvalidOperationException("The test went on after a failed check.");
    }
}

/// <summary>A test for SoftChecksSpecs whose own <c>[SoftChecks]</c> makes its fluent checks soft.</summary>
[Explicit]
public partial class SoftChecksMethodTests
{
    [VerifyTest]
    [SoftChecks]
    public void Reports_both_checks_under_its_own_attribute()
    {
        var total = 2;
        total.Should().Be(3);
        total.Should().BeGreaterThan(5);
    }
}
