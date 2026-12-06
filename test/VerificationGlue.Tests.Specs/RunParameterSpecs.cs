using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>--test-parameter key=value</c>, run on the fixture's RunParameterTests.cs. A test reads the values from
/// <c>TestContext.RunParameters</c> and code outside a test from <c>TestRun.Parameters</c>, <c>[RunParameter]</c>
/// supplies a string parameter, <c>RunParameterCondition</c> skips a test, a test in its own process sees the
/// same values, and an argument without <c>=</c> fails the run before any test runs.
/// </summary>
public class RunParameterSpecs
{
    /// <summary>The fixture's tests that read run parameters. All are explicit.</summary>
    internal static readonly string[] Explicit =
    [
        "Reads_the_run_parameters",
        "Takes_the_region",
        "Takes_the_region_or_its_default",
        "Takes_a_number",
        "Skips_when_the_region_is_set",
        "Skips_unless_the_region_is_set",
        "Skips_when_the_region_is_eu",
        "Reads_the_run_parameters_in_its_own_process",
    ];

    private static readonly string[] Selected = ["--vg-filter", "trait:Feature=RunParameters"];

    /// <summary>Every test of <see cref="Explicit"/> with <c>region=eu</c> and <c>db=local</c>.</summary>
    private static readonly Lazy<TrxRun> Eu = new(() => TrxReport.RunLogged([.. Selected, "--test-parameter", "region=eu", "--test-parameter", "db=local"]));

    /// <summary>
    /// Every test of <see cref="Explicit"/> without <c>--test-parameter</c>, and with environment variables of the
    /// same names, which no run parameter reads.
    /// </summary>
    private static readonly Lazy<TrxRun> Unset = new(() => TrxReport.RunLogged(new Dictionary<string, string> { ["region"] = "eu", ["db"] = "local" }, Selected));

    [Fact]
    public void A_test_reads_the_values_from_its_context_and_code_outside_a_test_from_TestRun()
    {
        var run = Eu.Value;

        Assert.Equal("Passed", run.Results["Reads_the_run_parameters"].Outcome);
        Assert.Contains("test reads region='eu' db='local' count=2 accessor region='eu'", run.Log);
        Assert.Contains(run.Log, line => Regex.IsMatch(line, @"^class scope in process \d+ reads region='eu' with no test$"));
    }

    [Fact]
    public void Without_the_option_the_values_are_empty_and_an_environment_variable_of_the_same_name_is_not_read()
    {
        var run = Unset.Value;

        Assert.Equal("Passed", run.Results["Reads_the_run_parameters"].Outcome);
        Assert.Contains("test reads region=unset db=unset count=0 accessor region=unset", run.Log);
        Assert.Contains(run.Log, line => Regex.IsMatch(line, @"^class scope in process \d+ reads region=unset with no test$"));
    }

    [Fact]
    public void A_run_parameter_attribute_supplies_the_value_to_a_string_parameter()
    {
        var run = Eu.Value;

        Assert.Equal("Passed", run.Results["Takes_the_region"].Outcome);
        Assert.Contains("Takes_the_region got eu", run.Log);
        Assert.Contains("Takes_the_region_or_its_default got eu", run.Log);
    }

    [Fact]
    public void A_run_parameter_attribute_whose_name_the_run_does_not_set_falls_through_to_the_default_or_fails_with_the_parameter_s_name()
    {
        var run = Unset.Value;

        Assert.Contains("Takes_the_region_or_its_default got us", run.Log);
        var result = run.Results["Takes_the_region"];
        Assert.Equal("Failed", result.Outcome);
        Assert.StartsWith(
            "Test parameter 'region' of type System.String has no value. The providers tried were: " +
            "[RunParameter(\"region\")] on the parameter (the run has no --test-parameter region=<value>), ",
            result.Thrown);
        Assert.EndsWith("It has no default value.", result.Thrown);
        Assert.DoesNotContain(run.Log, line => line.StartsWith("Takes_the_region got", StringComparison.Ordinal));
    }

    [Fact]
    public void A_run_parameter_attribute_on_a_parameter_that_is_not_a_string_fails_the_test()
    {
        var result = Eu.Value.Results["Takes_a_number"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal(
            "Test parameter 'region' of type System.Int32 has no value, because [RunParameter(\"region\")] on the parameter threw InvalidOperationException: " +
            "[RunParameter(\"region\")] supplies only a string parameter, and 'region' is of type System.Int32.",
            result.Thrown);
    }

    [Fact]
    public void A_run_parameter_condition_skips_when_the_run_sets_the_parameter()
    {
        var run = Eu.Value;

        Assert.Equal("Skipped because the run parameter region is set.", run.Results["Skips_when_the_region_is_set"].Message);
        Assert.Equal("Skipped because the run parameter region is 'eu'.", run.Results["Skips_when_the_region_is_eu"].Message);
        Assert.Equal("Passed", run.Results["Skips_unless_the_region_is_set"].Outcome);
        Assert.Contains("Skips_unless_the_region_is_set ran", run.Log);
        Assert.DoesNotContain("Skips_when_the_region_is_set ran", run.Log);
        Assert.DoesNotContain("Skips_when_the_region_is_eu ran", run.Log);
    }

    [Fact]
    public void A_run_parameter_condition_runs_the_test_when_the_run_does_not_set_the_parameter()
    {
        var run = Unset.Value;

        Assert.Equal("Passed", run.Results["Skips_when_the_region_is_set"].Outcome);
        Assert.Equal("Passed", run.Results["Skips_when_the_region_is_eu"].Outcome);
        Assert.Equal("Skipped because RegionIsSet is false.", run.Results["Skips_unless_the_region_is_set"].Message);
        Assert.Contains("Skips_when_the_region_is_set ran", run.Log);
        Assert.Contains("Skips_when_the_region_is_eu ran", run.Log);
    }

    [Theory]
    [InlineData("region=us", true)]
    [InlineData("region=EU", true)]
    [InlineData("region=", false)]
    public void A_run_parameter_condition_with_a_value_compares_it_with_ordinal_case_and_an_empty_value_is_not_set(string argument, bool set)
    {
        var run = TrxReport.RunLogged("--vg-filter", "name:Skips_when_the_region_is_set|name:Skips_when_the_region_is_eu", "--test-parameter", argument);

        Assert.True(run.Result.ExitCode == 0, run.Result.Output);
        Assert.Equal("Passed", run.Results["Skips_when_the_region_is_eu"].Outcome);
        Assert.Equal(set ? "NotExecuted" : "Passed", run.Results["Skips_when_the_region_is_set"].Outcome);
    }

    [Fact]
    public void A_test_in_its_own_process_sees_the_same_values()
    {
        var run = Eu.Value;

        var line = Assert.Single(run.Log, line => line.StartsWith("own process ", StringComparison.Ordinal));
        var child = Regex.Match(line, @"^own process (\d+) reads region='eu' db='local' count=2 attribute=eu$");
        Assert.True(child.Success, line);
        var scopes = run.Log.Where(entry => entry.StartsWith("class scope in process ", StringComparison.Ordinal)).ToArray();
        Assert.Contains($"class scope in process {child.Groups[1].Value} reads region='eu' with no test", scopes);
        Assert.Contains(scopes, entry => !entry.Contains($" {child.Groups[1].Value} ", StringComparison.Ordinal));
        Assert.Equal("Skipped because the run parameter region is 'eu'.", run.Results["Reads_the_run_parameters_in_its_own_process"].Message);
        Assert.DoesNotContain("own process did not skip", run.Log);
    }

    [Fact]
    public void A_test_in_its_own_process_sees_no_values_when_the_run_sets_none()
    {
        var run = Unset.Value;

        Assert.Contains(run.Log, line => Regex.IsMatch(line, @"^own process \d+ reads region=unset db=unset count=0 attribute=none$"));
        Assert.Contains("own process did not skip", run.Log);
        Assert.Equal("Passed", run.Results["Reads_the_run_parameters_in_its_own_process"].Outcome);
    }

    [Theory]
    [InlineData("--test-parameter", "region=us", "--test-parameter", "region=eu")]
    [InlineData("--test-parameter", "region=us", "region=eu")]
    public void A_key_given_twice_takes_the_last_value(params string[] arguments)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), ["--vg-filter", "name:Reads_the_run_parameters", .. arguments]);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal(["class scope in process " + ProcessOf(log) + " reads region='eu' with no test", "test reads region='eu' db=unset count=1 accessor region='eu'"], log);
    }

    [Fact]
    public void A_value_may_be_empty_or_hold_an_equals_sign_and_keys_compare_with_ordinal_case()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string>(),
            "--vg-filter", "name:Reads_the_run_parameters", "--test-parameter", "Region=eu", "region=", "db=Server=db;Port=1");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("test reads region='' db='Server=db;Port=1' count=3 accessor region=''", log);
    }

    [Theory]
    [InlineData("novalue")]
    [InlineData("=eu")]
    public void An_argument_without_a_key_and_an_equals_sign_fails_the_run_before_any_test_runs(string argument)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), [.. Selected, "--test-parameter", "region=eu", "--test-parameter", argument]);

        Assert.True(result.ExitCode == 5, result.Output);
        Assert.Contains($"The --test-parameter value '{argument}' is not valid: it must be <key>=<value> with a key that is not empty, such as region=eu.", result.Output);
        Assert.Empty(log);
    }

    private static string ProcessOf(string[] log) =>
        Regex.Match(Assert.Single(log, line => line.StartsWith("class scope in process ", StringComparison.Ordinal)), @"process (\d+)").Groups[1].Value;
}
