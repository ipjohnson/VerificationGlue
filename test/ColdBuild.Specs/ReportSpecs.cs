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
        var generated = new Dictionary<Configuration, GeneratedCounts>
        {
            [Configuration.GeneratorOff] = new(0, 0, 0),
            [Configuration.GeneratorOn] = new(0, 2, 10),
        };

        var report = new Report(2, 1_000, 50_000, 1_000, runs, generated, "");

        var generatorOn = report.Results.Single(result => result.Configuration == Configuration.GeneratorOn);
        Assert.Equal(32, generatorOn.MedianSeconds);
        Assert.Equal(10, generatorOn.AddedSeconds);
        Assert.Equal(20, generatorOn.AddedSecondsAt100000Calls);
        Assert.Equal(32.0 / 22, generatorOn.RatioToGeneratorOff, 6);
        Assert.Contains("| Generator on | 32.0 | 10.0 | 20.0 | 1.45 | 0 | 10 |", report.ToMarkdown(), StringComparison.Ordinal);
        Assert.Contains("1,000 tests and 50,000 calls in 2 assemblies, of which 1,000 are `VerifyEquivalent`", report.ToMarkdown(), StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_configuration_over_either_limit_fails_the_budget()
    {
        Run[] runs =
        [
            new(Configuration.GeneratorOff, 0, [10]),
            new(Configuration.GeneratorOn, 0, [60]),
        ];
        var generated = Enum.GetValues<Configuration>().ToDictionary(configuration => configuration, _ => new GeneratedCounts(0, 0, 0));
        var report = new Report(1, 1_000, 100_000, 0, runs, generated, "");
        var budgets = new Budgets(new ConfigurationBudget(72, 5), 30);

        var checks = budgets.Check(report);

        Assert.Equal(
            [(Configuration.GeneratorOn, "Added seconds at 100,000 calls", true), (Configuration.GeneratorOn, "Ratio to generator off", false)],
            checks.Select(check => (check.Configuration, check.Measure, check.Passed)));
        Assert.Contains("| Generator on | Ratio to generator off | 5.00 | 6.00 | Over budget |", Budgets.ToMarkdown(checks), StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_generator_on_build_passes_with_no_interceptor_and_comparers_registered_in_each_assembly()
    {
        Program.Check(ReportWith(new GeneratedCounts(0, 3, 15)));
    }

    [VerifyTest]
    [Row(1_000, 3, 15)]
    [Row(0, 2, 15)]
    [Row(0, 3, 0)]
    public void The_generator_on_build_fails_with_an_interceptor_or_an_assembly_without_registrations(int interceptors, int initializers, int comparers)
    {
        var report = ReportWith(new GeneratedCounts(interceptors, initializers, comparers));

        var thrown = Assert.Throws<InvalidOperationException>(() => Program.Check(report));

        Assert.StartsWith("Generator on built with unexpected generator output", thrown.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_generator_off_build_fails_with_registrations()
    {
        var report = new Report(3, 1_000, 11_000, 1_000, [new(Configuration.GeneratorOff, 0, [10]), new(Configuration.GeneratorOn, 0, [20])], new Dictionary<Configuration, GeneratedCounts>
        {
            [Configuration.GeneratorOff] = new(0, 3, 15),
            [Configuration.GeneratorOn] = new(0, 3, 15),
        }, "");

        var thrown = Assert.Throws<InvalidOperationException>(() => Program.Check(report));

        Assert.StartsWith("Generator off built with unexpected generator output", thrown.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_committed_budget_is_the_approved_one()
    {
        var budgets = Budgets.Load(Path.Combine(AppContext.BaseDirectory, "budgets.json"));

        Assert.Equal(new Budgets(new ConfigurationBudget(72, 3.2), 30), budgets);
    }

    /// <summary>A report of three assemblies whose generator-off build has no generated code and whose generator-on build has <paramref name="generatorOn"/>.</summary>
    private static Report ReportWith(GeneratedCounts generatorOn) =>
        new(3, 1_000, 11_000, 1_000, [new(Configuration.GeneratorOff, 0, [10]), new(Configuration.GeneratorOn, 0, [20])], new Dictionary<Configuration, GeneratedCounts>
        {
            [Configuration.GeneratorOff] = new(0, 0, 0),
            [Configuration.GeneratorOn] = generatorOn,
        }, "");
}
