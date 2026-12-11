using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>--vg-seed</c> and <c>[Seed]</c>, run on the fixture's SeedTests.cs: the run's seed is random and printed when a
/// test generated data, the same <c>--vg-seed</c> gives the same <c>[Generate]</c> values, a test in its own process
/// gets the run's seed, <c>[Seed]</c> keeps its own seed, and a value that is not a whole number fails the run before
/// any test runs.
/// </summary>
public class SeedSpecs
{
    /// <summary>The fixture's tests that log their seeds. All are explicit.</summary>
    internal static readonly string[] Explicit = ["Logs_its_buyer", "Logs_its_buyer_in_its_own_process", "Logs_a_fixed_seed"];

    private static readonly string[] Selected = ["--vg-filter", "trait:Feature=Seeds"];

    private static readonly Lazy<TrxRun> Seeded = new(() => TrxReport.RunLogged([.. Selected, "--vg-seed", "81723"]));

    private static readonly Lazy<TrxRun> Random = new(() => TrxReport.RunLogged(Selected));

    [Fact]
    public void A_test_s_seed_is_the_hash_of_the_run_seed_and_its_ID()
    {
        var run = Seeded.Value;

        Assert.Equal("Passed", run.Results["Logs_its_buyer"].Outcome);
        var line = Assert.Single(run.Log, line => line.StartsWith("buyer ", StringComparison.Ordinal));
        var match = Regex.Match(line, @"run seed (?<run>-?\d+) test seed (?<test>-?\d+) expected (?<expected>-?\d+)$");
        Assert.True(match.Success, line);
        Assert.Equal("81723", match.Groups["run"].Value);
        Assert.Equal(match.Groups["expected"].Value, match.Groups["test"].Value);
    }

    [Fact]
    public void The_same_seed_gives_the_same_values_in_another_run()
    {
        var first = Seeded.Value.Log.Single(line => line.StartsWith("buyer ", StringComparison.Ordinal));
        var again = TrxReport.RunLogged([.. Selected, "--vg-seed", "81723"]).Log.Single(line => line.StartsWith("buyer ", StringComparison.Ordinal));

        Assert.Equal(first, again);
    }

    [Fact]
    public void A_run_without_the_option_prints_its_random_seed_and_that_seed_replays_it()
    {
        var run = Random.Value;
        var printed = Regex.Match(run.Result.Output, @"Generated data used the run seed (?<seed>-?\d+)\. Run with --vg-seed \k<seed> to get the same values\.");
        Assert.True(printed.Success, run.Result.Output);

        var replayed = TrxReport.RunLogged([.. Selected, "--vg-seed", printed.Groups["seed"].Value]);

        Assert.Equal(
            run.Log.Single(line => line.StartsWith("buyer ", StringComparison.Ordinal)),
            replayed.Log.Single(line => line.StartsWith("buyer ", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_test_in_its_own_process_gets_the_run_seed()
    {
        var run = Seeded.Value;

        Assert.Equal("Passed", run.Results["Logs_its_buyer_in_its_own_process"].Outcome);
        Assert.Contains(run.Log, line => line.StartsWith("own process buyer ", StringComparison.Ordinal) && line.EndsWith(" run seed 81723", StringComparison.Ordinal));
    }

    [Fact]
    public void A_seed_attribute_keeps_its_seed_under_the_option()
    {
        Assert.Contains("fixed seed 81723", Seeded.Value.Log);
        Assert.Contains("fixed seed 81723", Random.Value.Log);
    }

    [Fact]
    public void A_seed_that_is_not_a_whole_number_fails_the_run_before_any_test_runs()
    {
        var result = Fixture.Run([.. Selected, "--vg-seed", "abc"]);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("The --vg-seed value 'abc' is not valid: it must be a whole number, such as 81723.", result.Output);
    }
}
