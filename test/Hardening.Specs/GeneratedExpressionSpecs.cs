namespace Hardening.Specs;

/// <summary>
/// The generated expression harness of docs/design/hardening.md, step 2. Each expression runs in plain
/// C# and in every form of <see cref="Form"/>, and each form must give the same outcome, trace, final
/// state and skipped calls.
/// </summary>
public class GeneratedExpressionSpecs
{
    [VerifyTest]
    public async Task A_fixed_seed_run_keeps_plain_CSharp_behavior()
    {
        var settings = CampaignSettings.FromEnvironment();
        settings.RecordSeed();

        var report = await Campaign.RunAsync(settings);

        Assert.True(report.Mismatches.Count == 0, report.FailureText());
        if (settings.Case is null)
        {
            Assert.Contains(report.Results, result => result.Baseline.Outcome == "failed");
            Assert.Contains(report.Results, result => result.Baseline.Outcome.StartsWith("throws ", StringComparison.Ordinal));
            Assert.Contains(report.Results, result => result.Baseline.Skipped.Count > 0);
            Assert.Contains(report.Results, result => result.Case.IsAsync);
            Assert.Contains(report.Results, result => result.Baseline.Outcome.StartsWith("throws System.Threading.Tasks.TaskCanceledException", StringComparison.Ordinal));
            Assert.Contains(report.Results, result => result.Form == Form.CheckLoop && result.Baseline.Outcome == "failed 2 times");
        }
    }

    [VerifyTest]
    public async Task A_mismatch_shrinks_to_a_minimal_expression_and_prints_its_replay_command()
    {
        var settings = new CampaignSettings(CampaignSettings.DefaultSeed, 60);

        var report = await Campaign.RunAsync(settings, NoShortCircuit);

        var largest = report.Mismatches.Where(result => result.MismatchKind == "trace").MaxBy(result => result.Case.Tree!.Size)!;
        var minimal = await Campaign.ShrinkAsync(largest, NoShortCircuit);
        Assert.True(largest.Case.Tree!.Size > 3, largest.Case.Text);
        Assert.Equal("p.B(1, false) && p.B(2, true)", minimal.Case.Text);
        Assert.Equal((largest.Form, "trace"), (minimal.Form, minimal.MismatchKind));
        var reductions = Grammar.Reductions(minimal.Case.Tree!).Select((node, i) => new ExpressionCase($"Reduced_{i}", node)).ToList();
        var reduced = await CaseRunner.RunAsync(reductions, NoShortCircuit);
        Assert.DoesNotContain(reduced, result => result.Form == largest.Form && result.MismatchKind == "trace");

        var shrunk = report.Shrunk[0];
        Assert.Contains($"  replay:     HARDENING_SEED={settings.Seed} HARDENING_CASES=60 HARDENING_CASE={shrunk.Index} dotnet test --project test/Hardening.Specs", report.FailureText());
        Assert.Contains($"  regression: add [Row(\"{shrunk.Minimal.Case.Text.Replace("\"", "\\\"", StringComparison.Ordinal)}\")]", report.FailureText());
    }

    [VerifyTest]
    public async Task A_replay_runs_one_case_and_gives_the_same_mismatch()
    {
        var settings = new CampaignSettings(CampaignSettings.DefaultSeed, 60);
        var first = (await Campaign.RunAsync(settings, NoShortCircuit)).Shrunk[0];

        var replay = await Campaign.RunAsync(settings with { Case = first.Index }, NoShortCircuit);

        Assert.All(replay.Results, result => Assert.Equal(first.Original.Case.Text, result.Case.Text));
        Assert.Equal(
            (first.Original.Form, first.Original.MismatchKind, first.Original.Detail, first.Minimal.Case.Text),
            (replay.Shrunk[0].Original.Form, replay.Shrunk[0].Original.MismatchKind, replay.Shrunk[0].Original.Detail, replay.Shrunk[0].Minimal.Case.Text));
    }

    // A change to evaluation inside the assertion: the right side of && runs when the left
    // side is false.
    private static string NoShortCircuit(string text) => text.Replace(" && ", " & ", StringComparison.Ordinal);
}
