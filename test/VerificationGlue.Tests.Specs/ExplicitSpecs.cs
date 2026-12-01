namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>[Explicit]</c> on a method and on a class in the fixture: a run with no filter leaves the tests out,
/// a UID or a filter term that names a test runs it, and a wildcard or a contains condition does not.
/// </summary>
public class ExplicitSpecs
{
    private const string MethodUid = "Fixture.ExplicitTests.Seeds_the_database()";
    private const string ClassUid = "Fixture.ExplicitClassTests.Rebuilds_the_index()";

    [Fact]
    public void A_run_with_no_filter_leaves_explicit_tests_out()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>());

        Assert.DoesNotContain(log, line => line.StartsWith("explicit ran ", StringComparison.Ordinal));
        Assert.DoesNotContain("Seeds_the_database", result.Output);
        Assert.DoesNotContain("Rebuilds_the_index", result.Output);
    }

    [Theory]
    [InlineData(MethodUid, "Seeds_the_database")]
    [InlineData(ClassUid, "Rebuilds_the_index")]
    public void A_uid_filter_runs_the_explicit_test_it_names(string uid, string test) =>
        AssertRuns([test], "--filter-uid", uid);

    [Theory]
    [InlineData("name:Seeds_the_database", "Seeds_the_database")]
    [InlineData("name:Fixture.ExplicitClassTests.Rebuilds_the_index", "Rebuilds_the_index")]
    [InlineData("trait:Category=Manual", "Seeds_the_database")]
    [InlineData("name:Seeds_the_database & !trait:Category=Slow", "Seeds_the_database")]
    public void A_vg_filter_term_without_a_wildcard_runs_the_explicit_test_it_names(string filter, string test) =>
        AssertRuns([test], "--vg-filter", filter);

    [Theory]
    [InlineData("Name=Seeds_the_database", "Seeds_the_database")]
    [InlineData("FullyQualifiedName=Fixture.ExplicitClassTests.Rebuilds_the_index", "Rebuilds_the_index")]
    [InlineData("Category=Manual", "Seeds_the_database")]
    [InlineData("Name=Seeds_the_database&FullyQualifiedName~Explicit", "Seeds_the_database")]
    public void A_filter_condition_with_equals_runs_the_explicit_test_it_names(string filter, string test) =>
        AssertRuns([test], "--filter", filter);

    [Fact]
    public void A_filter_that_names_one_test_and_matches_others_runs_only_the_named_explicit_test() =>
        AssertRuns(["Seeds_the_database"], "--vg-filter", "name:Seeds_the_database | name:Fixture.ExplicitClassTests.*");

    [Fact]
    public void An_explicit_test_named_by_one_filter_and_matched_by_the_other_runs() =>
        AssertRuns(["Rebuilds_the_index"], "--vg-filter", "name:Rebuilds_the_index", "--filter", "FullyQualifiedName~Explicit");

    [Fact]
    public void A_uid_filter_inside_a_filter_that_does_not_name_the_test_runs_it() =>
        AssertRuns(["Seeds_the_database"], "--vg-filter", "name:Fixture.Explicit*", "--filter-uid", MethodUid);

    [Theory]
    [InlineData("--vg-filter", "name:Fixture.Explicit*")]
    [InlineData("--vg-filter", "name:*_the_database")]
    [InlineData("--vg-filter", "trait:Category & name:*_the_database")]
    [InlineData("--vg-filter", "trait:Category=Man*")]
    [InlineData("--vg-filter", "!name:Passes & name:Seeds*")]
    [InlineData("--filter", "FullyQualifiedName~Fixture.Explicit")]
    [InlineData("--filter", "Explicit")]
    [InlineData("--filter", "Category~Manual")]
    [InlineData("--filter", "Name!=Passes&FullyQualifiedName~Explicit")]
    public void A_wildcard_contains_or_negated_filter_does_not_run_an_explicit_test(string option, string filter)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), option, filter);

        Assert.True(result.ExitCode == 8, result.Output);
        Assert.Contains("Zero tests ran", result.Output);
        Assert.Empty(log);
    }

    [Theory]
    [InlineData("--vg-filter", "name:Seeds_the_database", new[] { "Seeds_the_database" })]
    [InlineData("--vg-filter", "name:Fixture.Explicit*", new string[0])]
    [InlineData("--filter", "FullyQualifiedName=Fixture.ExplicitClassTests.Rebuilds_the_index", new[] { "Rebuilds_the_index" })]
    [InlineData("--filter", "FullyQualifiedName~Explicit", new string[0])]
    public void Discovery_with_a_filter_lists_the_explicit_tests_a_run_would_run(string option, string filter, string[] expected)
    {
        var result = Fixture.Run("--list-tests", option, filter);

        Assert.True(result.ExitCode == 0 || (result.ExitCode == 8 && expected.Length == 0), result.Output);
        Assert.Equal(expected, Listed(result.Output));
    }

    private static void AssertRuns(string[] tests, params string[] arguments)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), arguments);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains($"total: {tests.Length}", result.Output);
        Assert.Equal(tests.Select(test => "explicit ran " + test).Order(StringComparer.Ordinal), log.Order(StringComparer.Ordinal));
    }

    private static string[] Listed(string output) =>
        output.Split('\n')
            .TakeWhile(line => !line.StartsWith("Test discovery summary", StringComparison.Ordinal))
            .Where(line => line.StartsWith("  ", StringComparison.Ordinal))
            .Select(line => line.Trim())
            .Order(StringComparer.Ordinal)
            .ToArray();
}
