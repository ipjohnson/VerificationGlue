namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The failure record of docs/design/failure-record.md, checked against <c>RecordTests</c> in
/// test/VerificationGlue.Tests.Fixture/RecordTests.cs. Each test's record in the TRX report is compared
/// with Snapshots/Records/&lt;test&gt;.txt. Run with <c>VERIFICATIONGLUE_ACCEPT_RECORDS=1</c> to write the
/// fresh records into those files.
/// </summary>
public class RecordSpecs
{
    private const string AcceptVariable = "VERIFICATIONGLUE_ACCEPT_RECORDS";

    private static readonly string[] Tests =
    [
        "A_check_fails",
        "A_fluent_check_fails",
        "Two_checks_fail",
        "Six_checks_fail",
        "Throws_in_the_referenced_project",
        "Throws_deep_in_a_helper",
        "Awaits_a_mock",
        "Another_library_asserts",
        "A_fake_replaced_the_time",
        "A_mock_received_many_calls",
        "A_row_fails",
        "A_nested_value_fails",
        "Fails_each_attempt",
        "Fills_the_line_limit",
    ];

    /// <summary>The display names of the explicit tests in RecordTests, which RunnerSpecs counts.</summary>
    internal static readonly string[] Explicit =
        [.. Tests.Where(name => name != "A_row_fails"), "A_row_fails(number: 1, name: \"one\")"];

    private static readonly Lazy<Dictionary<string, TrxResult>> Results = new(() => Run(Tests), LazyThreadSafetyMode.ExecutionAndPublication);

    [Fact]
    public void Each_record_matches_its_committed_text()
    {
        var stale = new List<string>();
        foreach (var (name, result) in Results.Value)
        {
            var file = Path.Combine(Fixture.RepositoryRoot, "test", "VerificationGlue.Tests.Specs", "Snapshots", "Records", FileName(name) + ".txt");
            var fresh = result.Message.Replace("\r\n", "\n") + "\n";
            var committed = File.Exists(file) ? File.ReadAllText(file).Replace("\r\n", "\n") : null;
            if (fresh == committed)
            {
                continue;
            }

            if (Environment.GetEnvironmentVariable(AcceptVariable) == "1")
            {
                File.WriteAllText(file, fresh);
                continue;
            }

            stale.Add($"{name} gives:\n{fresh}\nThe committed text is:\n{committed ?? "(no file)"}");
        }

        Assert.True(Results.Value.Count == Tests.Length, string.Join(", ", Results.Value.Keys));
        Assert.True(stale.Count == 0, $"Rerun with {AcceptVariable}=1 to update the committed records.\n\n" + string.Join("\n\n", stale));
    }

    [Fact]
    public void The_sections_come_in_the_order_of_the_design()
    {
        var order = new[] { "check", "message", "error", "params", "mocks", "fakes", "http", "cut", "rerun", "hint" };
        foreach (var (name, result) in Results.Value)
        {
            var labels = result.Message.Split('\n')
                .Skip(1)
                .Where(line => line.Length > 2 && line[2] != ' ')
                .Select(line => line.Substring(2).Split(' ')[0])
                .Where(order.Contains)
                .Distinct()
                .ToList();
            Assert.Equal(labels.OrderBy(label => Array.IndexOf(order, label)), labels);
            Assert.StartsWith("FAILED  ", result.Message);
            Assert.Equal("rerun", labels[^2]);
            Assert.Equal("hint", labels[^1]);
        }
    }

    [Fact]
    public void An_error_in_a_referenced_project_keeps_the_frame_of_that_project()
    {
        var record = Results.Value["Throws_in_the_referenced_project"].Message;

        Assert.Contains("  error     System.InvalidOperationException: A posted amount cannot be negative.\n", record);
        Assert.Contains("  at        test/VerificationGlue.Tests.FixtureLedger/Ledger.cs:24  FixtureLedger.Ledger.Post\n", record);
        Assert.Contains("  params    ledger = Ledger (under test)    project test/VerificationGlue.Tests.FixtureLedger\n", record);
    }

    [Fact]
    public void A_cut_section_gives_the_first_hint_and_a_record_with_nothing_cut_gives_the_second()
    {
        Assert.EndsWith(
            "  hint      print the full record: dotnet run --project test/VerificationGlue.Tests.Fixture -- --show-failure \"Fixture.RecordTests.A_mock_received_many_calls(FixtureLedger.Ledger,FixtureLedger.IRates)\"",
            Results.Value["A_mock_received_many_calls"].Message);
        Assert.EndsWith("  hint      add Track(...) for a local you want to see here", Results.Value["A_check_fails"].Message);
    }

    [Fact]
    public void A_parameter_is_written_by_its_generated_writer()
    {
        var record = Results.Value["A_nested_value_fails"].Message;

        Assert.Contains("  params    basket =\n              {\n                \"Owner\": {\n", record);
        Assert.Contains("\"Basket\": {\n                    \"$ref\": \"basket\"\n", record);
        Assert.Contains("\"Password\": \"<redacted>\"", record);
        Assert.Contains("\"Total\": {\n                  \"$threw\": \"InvalidOperationException\"\n", record);
        Assert.DoesNotContain("secret", record);
    }

    [Fact]
    public void A_record_past_the_line_limit_names_the_sections_it_left_out()
    {
        var lines = Results.Value["Fills_the_line_limit"].Message.Split('\n');

        Assert.True(lines.Length == 120, $"The record has {lines.Length} lines.");
        Assert.Equal("  check 1 of 5  Check(i == 0)", lines[1]);
        Assert.Equal("  cut       check, params, mocks", lines[^3]);
    }

    [Fact]
    public void The_same_failure_gives_the_same_record_in_another_process()
    {
        var again = Run(["A_check_fails", "Throws_in_the_referenced_project"]);

        Assert.Equal(Results.Value["A_check_fails"].Message, again["A_check_fails"].Message);
        Assert.Equal(Results.Value["Throws_in_the_referenced_project"].Message, again["Throws_in_the_referenced_project"].Message);
    }

    [Fact]
    public void A_test_that_fails_and_then_passes_gets_no_failed_record()
    {
        var run = TrxReport.RunLogged("--vg-filter", "name:Fixture.AttemptTests.Fails_once_then_passes");

        Assert.Equal("Passed", run.Results["Fails_once_then_passes"].Outcome);
        Assert.DoesNotContain("FAILED  ", run.Result.Output);
        Assert.Contains("RETRIED Fails_once_then_passes  attempt 1 of 3", run.Result.Output);
    }

    [Fact]
    public void The_last_failed_attempt_gives_the_record_with_its_number()
    {
        Assert.StartsWith("FAILED  Fails_each_attempt  attempt 2 of 2\n", Results.Value["Fails_each_attempt"].Message);
    }

    private static Dictionary<string, TrxResult> Run(IEnumerable<string> names)
    {
        var filter = string.Join("|", names.Select(name => "name:Fixture.RecordTests." + name));
        var run = TrxReport.RunLogged("--vg-filter", filter);
        Assert.True(run.Result.ExitCode == 2, run.Result.Output);
        return run.Results;
    }

    private static string FileName(string testName) => new(testName.Select(character => char.IsLetterOrDigit(character) || character == '_' ? character : '_').ToArray());
}
