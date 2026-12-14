namespace VerificationGlue.Tests.Specs;

/// <summary>
/// The mark of docs/design/empty-and-flaky-tests.md, run on the fixture's NoCheckTests.cs: a test that passed and
/// whose test method ran no check starts its output with <c>Ran no check.</c>, and the run ends with a warning that
/// names it. A check in the constructor or <c>IAsyncInitializer</c> does not count, and a check in an awaited helper,
/// a started task, a call check and a child process does. A test that checks only through a <c>[CountsAsCheck]</c>
/// helper or a CsCheck property is not marked.
/// </summary>
public class NoCheckSpecs
{
    /// <summary>The fixture's tests in NoCheckTests.cs. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Makes_no_check",
        "Makes_a_check",
        "Allows_no_check",
        "Checks_in_an_awaited_helper",
        "Checks_in_a_started_task",
        "Makes_a_call_check",
        "Makes_an_order_check",
        "Checks_through_a_CountsAsCheck_helper",
        "Checks_through_a_CsCheck_property",
        "Fails_with_no_check",
        "Passes_its_second_attempt_with_no_check",
        "Makes_no_check_in_its_own_process",
        "Makes_a_check_in_its_own_process",
        "Checks_only_in_its_setup",
    ];

    private static readonly string Filter = string.Join('|', Explicit.Select(name => "Name=" + name));

    private static readonly Lazy<TrxRun> Run = new(() => TrxReport.RunLogged("--filter", Filter));

    [Fact]
    public void A_test_that_passed_and_ran_no_check_starts_its_output_with_the_mark()
    {
        var results = Run.Value.Results;

        Assert.Equal("Passed", results["Makes_no_check"].Outcome);
        Assert.Equal("Ran no check.\nran\n", results["Makes_no_check"].Output);
        Assert.Equal("Ran no check.\nran\n", results["Checks_only_in_its_setup"].Output);
        Assert.Equal("Ran no check.\nran\n", results["Makes_no_check_in_its_own_process"].Output);
    }

    [Theory]
    [InlineData("Makes_a_check")]
    [InlineData("Allows_no_check")]
    [InlineData("Checks_in_an_awaited_helper")]
    [InlineData("Checks_in_a_started_task")]
    [InlineData("Makes_a_call_check")]
    [InlineData("Makes_an_order_check")]
    [InlineData("Makes_a_check_in_its_own_process")]
    [InlineData("Checks_through_a_CountsAsCheck_helper")]
    [InlineData("Checks_through_a_CsCheck_property")]
    public void A_test_that_ran_a_check_or_allows_none_is_not_marked(string name)
    {
        var result = Run.Value.Results[name];

        Assert.Equal("Passed", result.Outcome);
        Assert.DoesNotContain("Ran no check.", result.Output);
    }

    [Fact]
    public void A_failed_test_is_not_marked()
    {
        var result = Run.Value.Results["Fails_with_no_check"];

        Assert.Equal("Failed", result.Outcome);
        Assert.DoesNotContain("Ran no check.", result.Output);
    }

    [Fact]
    public void The_mark_of_a_test_with_attempts_follows_the_line_on_its_attempts()
    {
        var result = Run.Value.Results["Passes_its_second_attempt_with_no_check"];

        Assert.Equal("Passed", result.Outcome);
        Assert.StartsWith("Passed on attempt 2 of 2.\nRan no check.\n\nAttempt 1 failed:\n", result.Output);
    }

    [Fact]
    public void The_run_ends_with_a_warning_that_names_each_marked_test()
    {
        var output = Run.Value.Result.Output.Replace("\r\n", "\n");

        Assert.Contains(
            "4 tests passed and ran no check: NoCheckSetupTests.Checks_only_in_its_setup, NoCheckTests.Makes_no_check, " +
            "NoCheckTests.Makes_no_check_in_its_own_process, NoCheckTests.Passes_its_second_attempt_with_no_check.",
            output);
    }

    [Fact]
    public void The_summary_for_a_coding_agent_counts_the_tests_that_ran_no_check()
    {
        var result = Fixture.Run(new Dictionary<string, string> { ["VERIFICATIONGLUE_AGENT"] = "1" }, "--filter", Filter);
        var output = result.Output.Replace("\r\n", "\n");

        Assert.Contains("SUMMARY 14 tests: 1 failed, 1 flaky, 12 passed, 0 skipped, 4 ran no check\n", output);
        Assert.DoesNotContain("passed and ran no check:", output);
    }
}
