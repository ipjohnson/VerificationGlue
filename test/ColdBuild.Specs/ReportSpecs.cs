namespace ColdBuild.Specs;

public class ReportSpecs
{
    [VerifyTest]
    public void Added_seconds_are_scaled_to_100000_calls_and_the_ratio_is_to_the_generator_off_median()
    {
        Run[] runs =
        [
            new(Configuration.GeneratorOff, 0, [10, 10]),
            new(Configuration.GeneratorOff, 1, [12, 12]),
            new(Configuration.GeneratorOff, 2, [11, 11]),
            new(Configuration.GeneratorOn, 0, [15, 15]),
            new(Configuration.GeneratorOn, 1, [16, 16]),
            new(Configuration.GeneratorOn, 2, [40, 40]),
        ];
        var interceptors = new Dictionary<Configuration, int> { [Configuration.GeneratorOff] = 0, [Configuration.GeneratorOn] = 1_100 };

        var report = new Report(2, 1_000, 50_000, 1_100, runs, interceptors, "");

        var on = report.Results.Single(result => result.Configuration == Configuration.GeneratorOn);
        Assert.Equal(32, on.MedianSeconds);
        Assert.Equal(10, on.AddedSeconds);
        Assert.Equal(20, on.AddedSecondsAt100000Calls);
        Assert.Equal(32.0 / 22, on.RatioToGeneratorOff, 6);
        Assert.Contains("| Generator on | 32.0 | 10.0 | 20.0 | 1.45 | 1,100 |", report.ToMarkdown(), StringComparison.Ordinal);
        Assert.Contains("1,000 tests and 50,000 calls in 2 assemblies, of which 1,100 are `VerifyEquivalent`", report.ToMarkdown(), StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_build_over_either_limit_fails_the_budget()
    {
        Run[] runs =
        [
            new(Configuration.GeneratorOff, 0, [10]),
            new(Configuration.GeneratorOn, 0, [60]),
        ];
        var interceptors = new Dictionary<Configuration, int> { [Configuration.GeneratorOff] = 0, [Configuration.GeneratorOn] = 0 };
        var report = new Report(1, 1_000, 100_000, 0, runs, interceptors, "");
        var budgets = new Budgets(160, 5);

        var checks = budgets.Check(report);

        Assert.Equal(
            [("Added seconds at 100,000 calls", true), ("Ratio to generator off", false)],
            checks.Select(check => (check.Measure, check.Passed)));
        Assert.Contains("| Generator on | Ratio to generator off | 5.00 | 6.00 | Over budget |", Budgets.ToMarkdown(checks), StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_committed_budget_is_the_approved_one()
    {
        var budgets = Budgets.Load(Path.Combine(AppContext.BaseDirectory, "budgets.json"));

        Assert.Equal(new Budgets(72, 3.2), budgets);
    }
}
