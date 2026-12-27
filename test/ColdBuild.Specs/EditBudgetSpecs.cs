namespace ColdBuild.Specs;

public class EditBudgetSpecs
{
    private const string Log = """
                 Total analyzer execution time: 2.713 seconds.

                 Time (s)    %   Analyzer
                    0.199    7   VerificationGlue.Tests.Generator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=145a87ea3c1e5867
                    0.199    7      VerificationGlue.Tests.Generator.NoCheckAnalyzer (VGT0021)

                 Total generator execution time: 2.510 seconds.

                 Time (s)    %   Generator
                    2.024   80   VerificationGlue.Tests.Generator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=145a87ea3c1e5867
                    2.024   80      VerificationGlue.Tests.Generator.TestGenerator
                    0.196    7   Microsoft.Interop.ComInterfaceGenerator, Version=10.0.15.2326, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a
                    0.148    5      Microsoft.Interop.ComInterfaceGenerator
                    0.136    5   VerificationGlue.Generator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=145a87ea3c1e5867
                    0.136    5      VerificationGlue.Generator.VerificationGlueGenerator
                    0.050    2   VerificationGlue.Mocks.Generator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=145a87ea3c1e5867
                    0.050    2      VerificationGlue.Mocks.Generator.MockGenerator
                    0.010   <1   VerificationGlue.Data.Generator, Version=1.0.0.0, Culture=neutral, PublicKeyToken=145a87ea3c1e5867
                    0.010   <1      VerificationGlue.Data.Generator.PlanGenerator
        """;

    [VerifyTest]
    public void The_measure_is_the_sum_of_the_four_VerificationGlue_generators()
    {
        Assert.Equal(2.22, EditBudget.GeneratorSeconds(Log), 3);
    }

    [VerifyTest]
    public void A_generator_missing_from_the_report_fails_the_measure()
    {
        var thrown = Assert.Throws<InvalidDataException>(() => EditBudget.GeneratorSeconds(Log.Replace("PlanGenerator", "Planner", StringComparison.Ordinal)));

        Assert.Equal("The generator execution times leave out VerificationGlue.Data.Generator.PlanGenerator.", thrown.Message);
    }

    [VerifyTest]
    public void A_build_without_the_report_fails_the_measure()
    {
        Assert.Throws<InvalidDataException>(() => EditBudget.GeneratorSeconds("Build succeeded."));
    }

    [VerifyTest]
    [Row(3.0, "| Generator seconds | 4.00 | 3.00 | Passed |")]
    [Row(4.5, "| Generator seconds | 4.00 | 4.50 | Over budget |")]
    public void The_summary_says_whether_the_median_is_over_the_line(double median, string row)
    {
        Assert.Contains(row, EditBudget.ToMarkdown([median], median, 4), StringComparison.Ordinal);
    }
}
