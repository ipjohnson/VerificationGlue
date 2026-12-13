namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>--filter</c> on the fixture: each operator, a value alone, traits, rows, precedence and escapes, an
/// expression that selects nothing, expressions that do not parse, <c>--filter</c> with <c>--vg-filter</c>,
/// and a retry of a filtered run.
/// </summary>
public class VsTestFilterSpecs
{
    private static readonly string[] Checkout = ["Checkout_adds_tax", "Checkout_charges_the_card"];

    [Theory]
    [InlineData("FullyQualifiedName~Retry", new[] { "Passes_on_the_second_attempt" })]
    [InlineData("FullyQualifiedName~Fixture.CheckoutTests.", new[] { "Checkout_adds_tax", "Checkout_charges_the_card" })]
    [InlineData("FullyQualifiedName=Fixture.CheckoutTests.Checkout_adds_tax", new[] { "Checkout_adds_tax" })]
    [InlineData("FullyQualifiedName!=Fixture.CheckoutTests.Checkout_adds_tax&Category=Checkout", new[] { "Checkout_charges_the_card" })]
    [InlineData("FullyQualifiedName!~Checkout&Speed=Slow", new[] { "Refund_reverses_the_charge" })]
    [InlineData("Name~Checkout_", new[] { "Checkout_adds_tax", "Checkout_charges_the_card" })]
    [InlineData("Name=Checkout_adds_tax", new[] { "Checkout_adds_tax" })]
    [InlineData("Name=Checkout", new string[0])]
    public void Each_operator_compares_the_full_name_or_the_method_name(string filter, string[] expected) =>
        Assert.Equal(expected, Listed("--filter", filter));

    [Theory]
    [InlineData("fullyqualifiedname~retrytests", new[] { "Passes_on_the_second_attempt" })]
    [InlineData("NAME=checkout_ADDS_tax", new[] { "Checkout_adds_tax" })]
    [InlineData("speed=SLOW", new[] { "Checkout_charges_the_card", "Refund_reverses_the_charge" })]
    public void Properties_and_values_are_compared_without_case(string filter, string[] expected) =>
        Assert.Equal(expected, Listed("--filter", filter));

    [Theory]
    [InlineData("RefundFilter", new[] { "Refund_reverses_the_charge" })]
    [InlineData("Fixture.RetryTests", new[] { "Passes_on_the_second_attempt" })]
    public void A_value_alone_matches_when_the_full_name_contains_it(string filter, string[] expected) =>
        Assert.Equal(expected, Listed("--filter", filter));

    [Theory]
    [InlineData("Category=Checkout", new[] { "Checkout_adds_tax", "Checkout_charges_the_card" })]
    [InlineData("Category~fund", new[] { "Refund_reverses_the_charge" })]
    [InlineData("Category=Refunds", new[] { "Refund_reverses_the_charge" })]
    [InlineData("Category=Cards", new[] { "Refund_reverses_the_charge" })]
    [InlineData("Category!=Checkout&Speed=Slow", new[] { "Refund_reverses_the_charge" })]
    [InlineData("Category=Checkout&Speed!~low", new[] { "Checkout_adds_tax" })]
    [InlineData("Owner!=Nobody&Name~Checkout", new[] { "Checkout_adds_tax", "Checkout_charges_the_card" })]
    [InlineData("Owner!~Nobody&Name~Checkout", new[] { "Checkout_adds_tax", "Checkout_charges_the_card" })]
    public void Any_other_property_is_the_name_of_a_trait(string filter, string[] expected) =>
        Assert.Equal(expected, Listed("--filter", filter));

    [Theory]
    [InlineData("Name=Totals", new[] { "Totals(qty: 2, price: 10)", "Totals(qty: 3, price: 5)" })]
    [InlineData("FullyQualifiedName=Fixture.RowTests.Totals", new[] { "Totals(qty: 2, price: 10)", "Totals(qty: 3, price: 5)" })]
    [InlineData("DisplayName=Totals\\(qty: 2, price: 10\\)", new[] { "Totals(qty: 2, price: 10)" })]
    [InlineData("DisplayName~qty: 3, price", new[] { "Totals(qty: 3, price: 5)" })]
    [InlineData("DisplayName~WRAPS", new[] { "WRAPS gift" })]
    [InlineData("Name=Wraps", new[] { "WRAPS gift" })]
    public void Each_row_has_the_names_of_its_method_and_its_own_display_name(string filter, string[] expected) =>
        Assert.Equal(expected, Listed("--filter", filter));

    [Theory]
    [InlineData("Name=Checkout_adds_tax|Name~Checkout&Speed=Slow", new[] { "Checkout_adds_tax", "Checkout_charges_the_card" })]
    [InlineData("(Name=Checkout_adds_tax|Name~Checkout)&Speed=Slow", new[] { "Checkout_charges_the_card" })]
    [InlineData("Name=Refund_reverses_the_charge | ( Category = Checkout & Speed = Slow )", new[] { "Checkout_charges_the_card", "Refund_reverses_the_charge" })]
    [InlineData("Name=Refund_reverses_the_charge|FullyQualifiedName~Retry", new[] { "Passes_on_the_second_attempt", "Refund_reverses_the_charge" })]
    public void And_applies_before_or_and_parentheses_group(string filter, string[] expected) =>
        Assert.Equal(expected, Listed("--filter", filter));

    [Fact]
    public void A_name_filter_runs_the_tests_whose_full_name_contains_the_value_and_no_others()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter", "FullyQualifiedName~Retry");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("total: 1", result.Output);
        Assert.Equal(
            ["container built: Fixture.RetryTests.Passes_on_the_second_attempt(Fixture.Database)"],
            log.Where(line => line.StartsWith("container built: ", StringComparison.Ordinal)));
        Assert.Single(log, line => line.StartsWith("retry attempt 1: ", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("FullyQualifiedName=Fixture.CheckoutTests")]
    [InlineData("Owner=Nobody")]
    public void A_filter_that_selects_nothing_runs_no_test_and_exits_8(string filter)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter", filter);

        Assert.True(result.ExitCode == 8, result.Output);
        Assert.Contains("Zero tests ran", result.Output);
        Assert.Empty(log);
    }

    [Theory]
    [InlineData("", "it has no condition. Write a condition such as FullyQualifiedName~Checkout or Category=Slow.")]
    [InlineData("(Name=Checkout_adds_tax", "a '(' has no matching ')'.")]
    [InlineData("Name=Checkout_adds_tax)", "a ')' has no matching '('.")]
    [InlineData("Name=Checkout_adds_tax&", "a condition is missing at the end.")]
    [InlineData("Name~Checkout||Name~Refund", "a condition is missing before '|'.")]
    [InlineData("Name~Checkout(Speed=Slow)", "'(' follows a condition with no & or | between them.")]
    [InlineData("Name=a=b", "the condition 'Name=a=b' has more than one operator. Write \\ before an =, ~ or ! that is part of the value.")]
    [InlineData("=Checkout", "the condition '=Checkout' has no property before '='.")]
    [InlineData("Name!=", "the condition 'Name!=' has no value after '!='.")]
    [InlineData("Name~Check\\out", "the condition 'Name~Check\\out' has the escape sequence '\\o'. A backslash escapes only one of \\ ( ) & | = ! ~.")]
    [InlineData("Name~Checkout\\", "it ends with '\\'. Write \\\\ for a backslash.")]
    [InlineData("Name~Checkout!", "the condition 'Name~Checkout!' has a '!' that is not part of != or !~. Write \\! for the character.")]
    public void An_invalid_filter_fails_the_run_with_a_message_and_runs_no_test(string filter, string message)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter", filter);

        Assert.True(result.ExitCode == 5, result.Output);
        Assert.Contains($"Option '--filter' has invalid arguments: The --filter value '{filter}' is not valid: {message}", result.Output);
        Assert.Empty(log);
    }

    [Theory]
    [InlineData("Name~Checkout", "trait:Speed=Slow", new[] { "Checkout_charges_the_card" })]
    [InlineData("Category=Checkout", "name:Refund*", new string[0])]
    public void With_vg_filter_a_test_runs_only_when_it_matches_both(string filter, string vgFilter, string[] expected) =>
        Assert.Equal(expected, Listed("--filter", filter, "--vg-filter", vgFilter));

    [Fact]
    public void An_invalid_vg_filter_fails_the_run_when_filter_is_valid()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--filter", "Category=Checkout", "--vg-filter", "colour:red");

        Assert.True(result.ExitCode == 5, result.Output);
        Assert.Contains("The --vg-filter value 'colour:red' is not valid", result.Output);
        Assert.Empty(log);
    }

    [Fact]
    public void A_retry_of_a_filtered_run_runs_only_the_failed_test_of_the_selection()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_FILTER_FAIL_FIRST"] = "1" },
            "--filter", "Category=Checkout", "--retry-failed-tests", "2");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("Passed! after 2/3 attempts", result.Output);
        Assert.Equal(
            ["filter ran Checkout_adds_tax in attempt 1", "filter ran Checkout_charges_the_card in attempt 1", "filter ran Checkout_charges_the_card in attempt 2"],
            log.Where(line => line.StartsWith("filter ran ", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_retry_with_both_options_stays_inside_both()
    {
        var (result, log) = Fixture.RunLogged(
            new Dictionary<string, string> { ["VG_FIXTURE_FILTER_FAIL_FIRST"] = "1" },
            "--filter", "Category=Checkout", "--vg-filter", "trait:Speed=Slow", "--retry-failed-tests", "2");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("Passed! after 2/3 attempts", result.Output);
        Assert.Equal(
            ["filter ran Checkout_charges_the_card in attempt 1", "filter ran Checkout_charges_the_card in attempt 2"],
            log.Where(line => line.StartsWith("filter ran ", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_fixture_checkout_tests_are_the_ones_these_specs_expect() =>
        Assert.Equal(Checkout, Listed("--vg-filter", "trait:Category=Checkout"));

    /// <summary>The display names that <c>--list-tests</c> prints with <paramref name="arguments"/>, in order.</summary>
    private static string[] Listed(params string[] arguments)
    {
        var result = Fixture.Run(["--list-tests", .. arguments]);
        Assert.True(result.ExitCode == 0 || (result.ExitCode == 8 && result.Output.Contains("found 0 test(s)", StringComparison.Ordinal)), result.Output);
        return result.Output.Split('\n')
            .TakeWhile(line => !line.StartsWith("Test discovery summary", StringComparison.Ordinal))
            .Where(line => line.StartsWith("  ", StringComparison.Ordinal))
            .Select(line => line.Trim())
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}
