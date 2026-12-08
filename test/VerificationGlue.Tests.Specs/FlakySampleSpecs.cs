using System.Text.Json;
using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Runs the <c>dotnet test</c> command of samples/TestsFlaky/ci.yml on samples/TestsFlaky with the sandbox down, and
/// checks what docs/guide/track-flaky-tests.md says it does. The command runs from the repository root, where
/// global.json selects MTP, so its relative paths resolve there as they do in the workflow.
/// </summary>
public class FlakySampleSpecs
{
    private static readonly Dictionary<string, string> SandboxDown = new() { ["TESTSFLAKY_SANDBOX"] = "down" };

    [Fact]
    public void The_workflow_command_passes_with_the_quarantine_list_and_adds_each_run_to_the_history()
    {
        var history = Path.Combine("artifacts", "flaky-sample-" + Guid.NewGuid().ToString("N"));
        try
        {
            var arguments = WorkflowCommand(history);

            var first = Fixture.Dotnet(SandboxDown, Fixture.RepositoryRoot, [.. arguments]);

            // The history directory exists now, as it does in a job that restored it from the cache.
            var second = Fixture.Dotnet(SandboxDown, Fixture.RepositoryRoot, [.. arguments]);

            Assert.True(first.ExitCode == 0, first.Output);
            Assert.True(second.ExitCode == 0, second.Output);
            Assert.Contains(
                "Quarantined by quarantine.txt line 8: The sandbox declines every card while it is down. ipjohnson/Shop#15. It failed: VerifyException: ",
                second.Output);
            var file = Path.Combine(Fixture.RepositoryRoot, history, "TestsFlaky." + Fixture.TargetFramework + ".json");
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            Assert.All(document.RootElement.GetProperty("runs").EnumerateArray(), run => Assert.Equal("all", run.GetProperty("selected").GetString()));
            Assert.Equal(
                [
                    ("TestsFlaky.CheckoutTests.Pays_with_the_sandbox_card()", "FF"),
                    ("TestsFlaky.OrderTests.Adds_a_line()", ".."),
                    ("TestsFlaky.RateTests.Reads_the_sandbox_rate()", "ff"),
                ],
                document.RootElement.GetProperty("tests").EnumerateObject().Select(test => (test.Name, test.Value.GetProperty("results").GetString())));
        }
        finally
        {
            Directory.Delete(Path.Combine(Fixture.RepositoryRoot, history), recursive: true);
        }
    }

    [Fact]
    public void Without_the_quarantine_list_the_flaky_test_and_the_declined_card_fail_the_run()
    {
        var history = Path.Combine("artifacts", "flaky-sample-" + Guid.NewGuid().ToString("N"));
        try
        {
            var arguments = WorkflowCommand(history);
            arguments.RemoveRange(arguments.IndexOf("--vg-quarantine"), 2);

            var run = Fixture.Dotnet(SandboxDown, Fixture.RepositoryRoot, [.. arguments]);

            Assert.True(run.ExitCode != 0, run.Output);
            Assert.Contains("Passed on attempt 2 of 3. --vg-fail-on-flaky fails a test that passed only after a failed attempt.", run.Output);
            Assert.Contains("FAILED  Pays_with_the_sandbox_card", run.Output);
        }
        finally
        {
            Directory.Delete(Path.Combine(Fixture.RepositoryRoot, history), recursive: true);
        }
    }

    /// <summary>
    /// The words of the <c>dotnet test</c> line of samples/TestsFlaky/ci.yml after <c>dotnet</c>, with the sample's
    /// project, configuration and quarantine list, the history in <paramref name="history"/>, and a results
    /// directory beside it.
    /// </summary>
    private static List<string> WorkflowCommand(string history)
    {
        var line = File.ReadLines(Path.Combine(Fixture.RepositoryRoot, "samples", "TestsFlaky", "ci.yml"))
            .Select(text => text.Trim())
            .Single(text => text.StartsWith("run: dotnet test ", StringComparison.Ordinal));
        var arguments = Regex.Matches(line["run: dotnet ".Length..], "\"([^\"]*)\"|(\\S+)")
            .Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value)
            .ToList();
        Assert.Equal("tests/quarantine.txt", arguments[arguments.IndexOf("--vg-quarantine") + 1]);
        arguments[arguments.IndexOf("--project") + 1] = Path.Combine("samples", "TestsFlaky");
        arguments[arguments.IndexOf("-c") + 1] = Fixture.Configuration;
        arguments[arguments.IndexOf("--vg-history=test-history")] = "--vg-history=" + history;
        arguments[arguments.IndexOf("--vg-quarantine") + 1] = Path.Combine("samples", "TestsFlaky", "quarantine.txt");
        return [.. arguments, "--results-directory", Path.Combine(history, "TestResults")];
    }
}
