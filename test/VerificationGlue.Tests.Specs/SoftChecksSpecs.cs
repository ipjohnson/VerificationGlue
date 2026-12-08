namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[SoftChecks]</c> through the fixture's SoftChecksTests.cs: under it, a failed fluent check records its failure
/// in the runner's scope of the attempt and the test goes on, and the nearest attribute wins.
/// </summary>
public class SoftChecksSpecs
{
    /// <summary>The fixture's tests in SoftChecksTests.cs. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Keeps_both_checks_and_the_exception",
        "Stops_at_the_first_failed_check",
        "Reports_both_checks_under_its_own_attribute",
    ];

    private static readonly string Filter = string.Join('|', Explicit.Select(name => "Name=" + name));

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged("--filter", Filter));

    [Fact]
    public void A_class_attribute_keeps_every_failed_check_and_the_exception_thrown_after_them()
    {
        var result = Run.Value.Results["Keeps_both_checks_and_the_exception"];

        Assert.Equal("Failed", result.Outcome);
        var positions = new[]
        {
            "  check 1 of 2  total.Should().Be(3)",
            "  check 2 of 2  total.Should().BeGreaterThan(5)",
            "  error     System.InvalidOperationException: The test threw after two failed checks.",
        }.Select(text => result.Message.IndexOf(text, StringComparison.Ordinal)).ToArray();
        Assert.True(positions.All(position => position >= 0), result.Message);
        Assert.Equal(positions.Order().ToArray(), positions);
    }

    [Fact]
    public void A_method_attribute_keeps_every_failed_check()
    {
        var result = Run.Value.Results["Reports_both_checks_under_its_own_attribute"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("  check 1 of 2  total.Should().Be(3)", result.Message);
        Assert.Contains("  check 2 of 2  total.Should().BeGreaterThan(5)", result.Message);
    }

    [Fact]
    public void SoftChecks_false_on_a_method_makes_a_check_throw_at_once_under_a_soft_class()
    {
        var result = Run.Value.Results["Stops_at_the_first_failed_check"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains("total.Should().Be(3)", result.Message);
        Assert.DoesNotContain("BeGreaterThan(5)", result.Message);
        Assert.DoesNotContain("The test went on after a failed check.", result.Message);
    }
}
