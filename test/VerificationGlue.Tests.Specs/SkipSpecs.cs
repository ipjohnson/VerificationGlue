namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>Skip.When</c>, <c>Skip.Unless</c> and <c>Skip.Test</c> in the fixture's SkipTests.cs: how a skip is
/// reported in the console and the TRX file, where a skip can come from, and how a failure beats it.
/// </summary>
public class SkipSpecs
{
    private const string SkipsTheTest = "Fixture.SkipTests.Skips_the_test()";

    private static readonly Lazy<Dictionary<string, TrxResult>> Results = new(TrxReport.Run);

    [Theory]
    [InlineData("Skips_when_the_condition_is_true", "Skip.When: the sandbox is offline.")]
    [InlineData("Skips_unless_the_condition_is_true", "Skip.Unless: the test needs Linux.")]
    [InlineData("Skips_the_test", "Skip.Test: the feature is turned off.")]
    public void Each_call_stops_the_test_and_reports_it_as_skipped_with_the_reason(string name, string reason)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", $"Fixture.SkipTests.{name}()");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains($"skipped {name} (", result.Output);
        Assert.Contains("  " + reason + "\n", result.Output.Replace("\r\n", "\n"));
        Assert.Contains("skipped: 1", result.Output);
        Assert.DoesNotContain($"{name} ran on", log);
        Assert.Equal("NotExecuted", Results.Value[name].Outcome);
        Assert.Equal(reason, Results.Value[name].Message);
    }

    [Theory]
    [InlineData("Runs_when_the_condition_is_false")]
    [InlineData("Runs_unless_the_condition_is_false")]
    public void A_condition_that_does_not_skip_lets_the_test_run_on(string name)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", $"Fixture.SkipTests.{name}()");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("succeeded: 1", result.Output);
        Assert.Contains($"{name} ran on", log);
    }

    [Fact]
    public void A_skipped_test_keeps_its_output_and_timing()
    {
        var result = Results.Value["Keeps_its_output_and_timing_when_skipped"];

        Assert.Equal("NotExecuted", result.Outcome);
        Assert.Equal("Skipped after writing output.", result.Message);
        Assert.Equal("written before the skip\n", result.Output);
        Assert.True(result.Duration >= TimeSpan.FromMilliseconds(90), result.Duration.ToString());
    }

    [Theory]
    [InlineData("Check_failed_before_the_skip", "  check     total.Should().Be(3)", "Skipped after a failed check.")]
    [InlineData("Middleware_throws_after_the_skip", "The middleware failed on leaving.", "Skipped before the middleware threw.")]
    [InlineData("Middleware_replaces_the_skip", "The middleware wrapped the exception.", "Skipped before the middleware wrapped it.")]
    [InlineData("Instance_fails_to_dispose_after_the_skip", "The skipped test's instance failed to dispose.", "Skipped before the instance failed to dispose.")]
    [InlineData("Container_fails_to_dispose_after_the_skip", "The container failed to dispose.", "Skipped before the container failed to dispose.")]
    [InlineData("Scope_fails_to_dispose_after_the_skip", "The test scope failed to dispose.", "Skipped before the scope failed to dispose.")]
    public void A_failure_beats_a_skip(string name, string failure, string reason)
    {
        var result = Results.Value[name];

        Assert.Equal("Failed", result.Outcome);
        Assert.Contains(failure, result.Message);
        Assert.DoesNotContain(reason, result.Thrown);
    }

    [Theory]
    [InlineData("SkippingConstructorTests", "Skips_from_the_constructor", "The constructor skipped the test.")]
    [InlineData("SkippingSetupTests", "Skips_from_its_async_setup", "The async setup skipped the test.")]
    [InlineData("SkipBeforeTheTestTests", "Skips_from_middleware", "The middleware skipped the test.")]
    [InlineData("SkipBeforeTheTestTests", "Skips_from_a_parameter_provider", "The parameter provider skipped the test.")]
    [InlineData("SkipBeforeTheTestTests", "Skips_while_its_container_is_built", "No Docker daemon is running.")]
    public void A_skip_before_the_test_method_runs_skips_the_test(string type, string name, string reason)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", $"name:Fixture.{type}.{name}");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("skipped: 1", result.Output);
        Assert.DoesNotContain($"{name} ran", log);
        Assert.Equal("NotExecuted", Results.Value[name].Outcome);
        Assert.Equal(reason, Results.Value[name].Message);
    }

    [Theory]
    [InlineData("Skips_one_literal_row(qty: 2)", "Row 2 is skipped.", "Skips_one_literal_row(qty: 1)", "Skips_one_literal_row(qty: 3)")]
    [InlineData("Skips_one_source_row(region: \"eu\")", "The eu region is skipped.", "Skips_one_source_row(region: \"us\")", "Skips_one_source_row(region: \"ap\")")]
    public void A_skip_in_one_row_leaves_the_other_rows_to_run(string skipped, string reason, string first, string third)
    {
        var results = Results.Value;

        Assert.Equal("NotExecuted", results[skipped].Outcome);
        Assert.Equal(reason, results[skipped].Message);
        Assert.Equal("Passed", results[first].Outcome);
        Assert.Equal("Passed", results[third].Outcome);
    }

    [Fact]
    public void A_class_container_that_skips_while_it_is_built_skips_every_test_of_the_class()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", "name:Fixture.SkippedClassContainerTests.*");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 2", result.Output);
        Assert.Contains("skipped: 2", result.Output);
        Assert.Equal(["Class container skips"], log);
        Assert.All(["Class_container_skips_first", "Class_container_skips_second"], name =>
        {
            Assert.Equal("NotExecuted", Results.Value[name].Outcome);
            Assert.Equal("No Docker daemon is running.", Results.Value[name].Message);
        });
        Assert.DoesNotContain(Results.Value.Keys, key => key.Contains("SkippedClassContainerTests", StringComparison.Ordinal));
    }

    [Fact]
    public void An_assembly_scope_that_skips_skips_every_test_that_reaches_it()
    {
        // A condition that takes nothing and a row's Skip are asked before any scope, so their tests keep
        // their own outcome, and the condition that throws still fails its test.
        var results = TrxReport.Run(new Dictionary<string, string> { ["VG_FIXTURE_SKIP_ASSEMBLY"] = "1" }, 2);
        string[] beforeAnyScope = [.. SkipWhenSpecs.SkippedBeforeAnyScope, .. RowMetadataSpecs.SkippedRows];

        Assert.Equal(RunnerSpecs.Passing.Concat(RunnerSpecs.Failing).Concat(RunnerSpecs.Skipped).Order(), results.Keys.Order());
        Assert.Equal("Failed", results["Fails_when_the_condition_throws"].Outcome);
        Assert.All(beforeAnyScope, name =>
        {
            Assert.Equal("NotExecuted", results[name].Outcome);
            Assert.NotEqual("The assembly scope skipped every test.", results[name].Message);
        });
        Assert.All(results.Where(result => result.Key != "Fails_when_the_condition_throws" && !beforeAnyScope.Contains(result.Key)), result =>
        {
            Assert.Equal("NotExecuted", result.Value.Outcome);
            Assert.Equal("The assembly scope skipped every test.", result.Value.Message);
        });
    }

    [Fact]
    public void A_run_whose_tests_all_skip_exits_0_and_fails_a_minimum_expected_tests_check()
    {
        var skipped = Fixture.Run("--filter-uid", SkipsTheTest);
        var counted = Fixture.Run("--filter-uid", SkipsTheTest, "--minimum-expected-tests", "1");

        Assert.True(skipped.ExitCode == 0, skipped.Output);
        Assert.Contains("skipped: 1", skipped.Output);
        Assert.True(counted.ExitCode == 9, counted.Output);
        Assert.Contains("tests ran 0, minimum expected 1", counted.Output);
    }

    [Fact]
    public void Retry_does_not_run_a_skipped_test_again()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter-uid", SkipsTheTest, "--retry-failed-tests", "2");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("on the first attempt", result.Output);
        Assert.Equal(["Skips_the_test started"], log);
    }
}
