using System.Runtime.CompilerServices;
using VerificationGlue;
using VerificationGlue.Fluent;

namespace VerificationGlue.Specs;

/// <summary>
/// <see cref="ShouldSite"/>, with which a check of another package raises a fluent failure, and the
/// <see cref="ShouldSite.Detail"/> lines that each failure at a site adds.
/// </summary>
public class ShouldSiteSpecs
{
    [VerifyTest]
    public void Fail_gives_the_check_section_with_the_call_the_values_and_the_detail_of_the_site()
    {
        var speed = new Speed(140, "Parse: 140 ns, 15 iterations");
        var line = NextLine();
        var failure = FailureOf(() => speed.Should().BeUnder(100, "the budget is {0} ns", 100));

        Assert.Equal(
            "check     speed.Should().BeUnder(100)\n" +
            $"at        ShouldSiteSpecs.cs:{line}\n" +
            "actual    speed = 140 ns\n" +
            "expected  under 100 ns\n" +
            "because   the budget is 100 ns\n" +
            "detail    40 ns over\n" +
            "          Parse: 140 ns, 15 iterations",
            failure.Message);
        var check = failure.Check!;
        Assert.Equal("speed.Should().BeUnder(100)", check.Text);
        Assert.Equal("speed", check.SubjectText);
        Assert.Equal("140 ns", check.Actual);
        Assert.Equal("under 100 ns", check.Expected);
        Assert.Equal(["40 ns over", "Parse: 140 ns, 15 iterations"], check.Detail);
    }

    [VerifyTest]
    public void The_numeric_checks_of_a_site_add_its_detail_after_their_own()
    {
        var speed = new Speed(140, "Parse: 140 ns, 15 iterations");

        var failure = FailureOf(() => speed.Nanoseconds().Be(100));

        Assert.Equal("speed.Nanoseconds().Should().Be(100)", failure.Check!.Text);
        Assert.Equal(["40 more than expected", "Parse: 140 ns, 15 iterations"], failure.Check.Detail);
    }

    [VerifyTest]
    public void A_site_without_detail_adds_no_line()
    {
        var site = new ShouldSite("speed", "Speed.cs", 3);

        Assert.Null(site.Detail);
        Assert.Null(site.WithDetail("").Detail);
        Assert.Equal("one", site.WithDetail("one").Detail);
        Assert.Equal(("speed", "Speed.cs", 3), (site.WithDetail("one").Text, site.WithDetail("one").File, site.WithDetail("one").Line));
        var failure = FailureOf(() => site.Fail("BeUnder(100)", "140 ns", "under 100 ns"));
        Assert.Empty(failure.Check!.Detail);
    }

    [VerifyTest]
    public void Fail_throws_when_no_scope_records_fluent_failures()
    {
        var speed = new Speed(140, "Parse");
        Exception? thrown = null;
        using (ExecutionContext.SuppressFlow())
        {
            var thread = new Thread(() =>
            {
                try
                {
                    speed.Should().BeUnder(100);
                }
                catch (Exception failure)
                {
                    thrown = failure;
                }
            });
            thread.Start();
            thread.Join();
        }

        Assert.Equal("speed.Should().BeUnder(100)", Assert.IsType<VerifyException>(thrown).Check!.Text);
    }

    [VerifyTest]
    public void Fail_records_in_an_open_scope_and_returns()
    {
        var speed = new Speed(140, "Parse");
        var reached = false;
        var scope = VerifyScope.Begin();
        speed.Should().BeUnder(100);
        speed.Should().BeUnder(120);
        reached = true;

        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.True(reached);
        Assert.Equal(["speed.Should().BeUnder(100)", "speed.Should().BeUnder(120)"], failure.Failures.Select(item => item.Check!.Text));
    }

    private static int NextLine([CallerLineNumber] int line = 0) => line + 1;

    private static VerifyException FailureOf(Action check)
    {
        var scope = VerifyScope.Begin();
        try
        {
            check();
            return Assert.Single(scope.Failures);
        }
        finally
        {
            try
            {
                scope.Dispose();
            }
            catch (VerifyException)
            {
            }
        }
    }
}

/// <summary>A value of another package with checks of its own, built on <see cref="ShouldSite"/>.</summary>
internal readonly record struct Speed(double Value, string Measured);

internal readonly struct SpeedShould(Speed subject, ShouldSite site)
{
    public ShouldResult<SpeedShould> BeUnder(double limit, string because = "", params object[] becauseArgs)
    {
        if (subject.Value >= limit)
        {
            site.Fail($"BeUnder({limit})", $"{subject.Value} ns", $"under {limit} ns", because, becauseArgs, $"{subject.Value - limit} ns over");
        }

        return new(this);
    }
}

internal static class SpeedChecks
{
    public static SpeedShould Should(this Speed subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line).WithDetail(subject.Measured));

    public static NumericShould<double> Nanoseconds(this Speed subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject.Value, new ShouldSite(subjectText + ".Nanoseconds()", file, line).WithDetail(subject.Measured));
}
