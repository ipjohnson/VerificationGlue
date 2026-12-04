namespace FluentAssertionsComparison.Specs;

/// <summary>
/// The comparison with FluentAssertions. Each case must give the same observations under both
/// libraries, or carry a <see cref="DifferenceAttribute"/> that says why it does not.
/// </summary>
public class ComparisonSpecs
{
    public static IEnumerable<string> CaseIds => Comparison.Cases(Comparison.GlueCases).Select(@case => @case.Id);

    [VerifyTest, RowSource(nameof(CaseIds))]
    public async Task Each_case_matches_FluentAssertions_or_records_why_it_differs(string id)
    {
        var result = await Comparison.Run(id);

        if (result.Differs && result.Case.Difference is null)
        {
            Assert.Fail($"The case differs from FluentAssertions. Fix VerificationGlue.Fluent, or add [Difference] with the reason.\n{Comparison.Describe(result)}");
        }

        if (!result.Differs && result.Case.Difference is not null)
        {
            Assert.Fail($"The case records a difference, but both libraries now agree. Remove its [Difference].\n{Comparison.Describe(result)}");
        }
    }

    [VerifyTest]
    public void Both_case_assemblies_hold_the_same_cases()
    {
        Assert.Equal(
            Comparison.Cases(Comparison.FluentAssertionsCases).Select(@case => @case.Id),
            Comparison.Cases(Comparison.GlueCases).Select(@case => @case.Id));
    }

    [VerifyTest]
    public void Each_subject_family_of_the_first_set_has_cases()
    {
        Assert.Equal(
            ["Any value", "Booleans", "Numbers", "Nullable numbers", "Approximate numbers", "Strings", "Collections", "Dictionaries", "Exceptions", "Async exceptions", "Reasons and chains", "The checks a static type gets"],
            Comparison.Cases(Comparison.GlueCases).Select(@case => @case.AreaTitle).Distinct());
    }

    [VerifyTest]
    public async Task A_failed_check_of_each_library_is_recorded_as_fails()
    {
        var result = await Comparison.Run("Numbers.Be_and_NotBe");

        Assert.Equal("fails", result.Glue.Single(observation => observation.Label == "total.Should().Be(31)").Value);
        Assert.Equal("fails", result.FluentAssertions.Single(observation => observation.Label == "total.Should().Be(31)").Value);
    }
}
