namespace VerificationGlue.Tests.Benchmarks.Specs;

/// <summary>
/// <c>[BenchmarkTest&lt;T&gt;]</c>, checked through the TRX results of the tests in
/// test/VerificationGlue.Tests.Benchmarks.Fixture/BenchmarkTests.cs, built in Release and in Debug.
/// </summary>
public class BenchmarkTestSpecs
{
    private const string NonOptimized =
        "is in a non-optimized build of VerificationGlue.Tests.Benchmarks.Fixture (Debug). Build with -c Release, or set RunNonOptimized = true on [BenchmarkTest].";

    /// <summary>The tests whose filter selects Parse and ParseLegacy of ParserBenchmarks, in any order or by an empty filter.</summary>
    private static readonly string[] s_parserTests =
    [
        "Parse_allocates_nothing_and_the_old_parser_does",
        "Takes_the_whole_run_by_type",
        "Runs_every_method_with_an_empty_filter",
    ];

    private static readonly string[] s_passingTests =
    [
        .. s_parserTests,
        "Runs_only_the_methods_of_its_filter",
        "Runs_in_a_non_optimized_build_when_asked",
        "Has_a_case_for_each_value_of_Params_and_Arguments",
        "Fast_passes_every_check_against_slow",
        "Converts_a_value_to_its_number",
        "Compares_one_case_with_another",
    ];

    /// <summary>The tests with RunNonOptimized, which run in the Debug build too.</summary>
    private static readonly string[] s_nonOptimizedTests = ["Runs_in_a_non_optimized_build_when_asked", "Fails_with_the_build_in_the_detail_line"];

    [VerifyTest]
    public void A_test_marked_only_BenchmarkTest_takes_a_result_for_each_method_by_name()
    {
        AssertPassed("Parse_allocates_nothing_and_the_old_parser_does");
        AssertPassed("Runs_every_method_with_an_empty_filter");
    }

    [VerifyTest]
    public void A_BenchmarkRun_parameter_takes_the_whole_run_whatever_its_name()
    {
        AssertPassed("Takes_the_whole_run_by_type");
    }

    [VerifyTest]
    public void Tests_with_the_same_class_and_methods_share_one_run()
    {
        var ran = s_parserTests.SelectMany(test => Fixture.Release[test].RanLines).ToArray();
        var log = s_parserTests.Select(test => Fixture.Release[test].Files.Single(file => file.EndsWith(".log", StringComparison.Ordinal))).Distinct().ToArray();

        Assert.Single(ran);
        Assert.StartsWith("Ran BenchmarkDotNet on ParserBenchmarks (Parse, ParseLegacy) with the Test job in ", ran[0]);
        Assert.Single(log);
    }

    [VerifyTest]
    public void A_filter_runs_only_the_methods_it_names()
    {
        var result = Fixture.Release["Runs_only_the_methods_of_its_filter"];

        Assert.True(result.Outcome == "Passed", result.ToString());
        Assert.StartsWith("Ran BenchmarkDotNet on ParserBenchmarks (Parse) with the Test job in ", Assert.Single(result.RanLines));
    }

    [VerifyTest]
    public void Each_test_of_a_run_writes_the_report_and_attaches_the_report_and_the_log()
    {
        foreach (var test in s_passingTests)
        {
            var result = Fixture.Release[test];
            Assert.True(result.Outcome == "Passed", $"{test}: {result}");
            Assert.Contains("| Method", result.Output);
            Assert.Equal(2, result.Files.Length);
            Assert.Contains(result.Files, file => file.EndsWith("-report-github.md", StringComparison.Ordinal));
            Assert.Contains(result.Files, file => file.EndsWith(".log", StringComparison.Ordinal));
        }
    }

    [VerifyTest]
    public void A_parameter_that_names_no_method_fails_with_the_methods_of_the_run()
    {
        AssertFailedBeforeTheRun(
            "Fails_for_a_parameter_that_names_no_method",
            "The parameter format names no [Benchmark] method of ParserBenchmarks. A BenchmarkResult parameter binds to the method of its name, " +
            "ignoring case. The run holds Parse, ParseLegacy.");
    }

    [VerifyTest]
    public void A_parameter_for_a_method_that_the_filter_leaves_out_fails_and_says_so()
    {
        AssertFailedBeforeTheRun(
            "Fails_for_a_method_that_its_filter_leaves_out",
            "The parameter parseLegacy names ParserBenchmarks.ParseLegacy, but the filter of [BenchmarkTest<ParserBenchmarks>] leaves it out. " +
            "The run holds Parse. Add ParseLegacy to the filter or remove the parameter.");
    }

    [VerifyTest]
    public void A_filter_name_that_is_no_method_fails_with_the_methods_of_the_class()
    {
        AssertFailedBeforeTheRun(
            "Fails_for_a_filter_name_that_is_no_method",
            "[BenchmarkTest<ParserBenchmarks>] names Format, which is not a [Benchmark] method of ParserBenchmarks. Its [Benchmark] methods are Parse, ParseLegacy.");
    }

    [VerifyTest]
    public void A_method_has_a_case_for_each_value_of_Params_and_Arguments()
    {
        AssertPassed("Has_a_case_for_each_value_of_Params_and_Arguments");
    }

    [VerifyTest]
    public void A_single_value_of_a_method_with_several_cases_throws_and_names_the_cases()
    {
        var result = Fixture.Release["Reads_a_single_value_of_a_method_with_several_cases"];

        Assert.True(result.Outcome == "Failed", result.ToString());
        Assert.Equal("CaseBenchmarks.Allocate has 2 cases, so Mean has no single value. Read Mean on each of Cases: [Size=16], [Size=32].", result.Thrown);
    }

    [VerifyTest]
    public void A_run_with_validation_errors_fails_each_test_that_shares_it_and_runs_once()
    {
        string[] tests = ["Fails_with_the_validation_errors_of_the_run", "Fails_again_with_the_errors_of_the_kept_run"];
        foreach (var test in tests)
        {
            var result = Fixture.Release[test];
            Assert.True(result.Outcome == "Failed", $"{test}: {result}");
            Assert.StartsWith(
                "BenchmarkDotNet did not run TwoBaselineBenchmarks, because its validators reported errors:\n" +
                "- Only 1 benchmark method in a group can have \"Baseline = true\" applied to it",
                result.Thrown);
        }

        Assert.Single(tests.SelectMany(test => Fixture.Release[test].RanLines));
    }

    [VerifyTest]
    public void A_case_that_does_not_succeed_fails_the_test_with_its_exception()
    {
        var result = Fixture.Release["Fails_when_a_case_does_not_succeed"];

        Assert.True(result.Outcome == "Failed", result.ToString());
        Assert.StartsWith("BenchmarkDotNet ran ThrowingBenchmarks, but these cases did not succeed: ThrowingBenchmarks.Throw: Test(", result.Thrown);
        Assert.Contains("---> System.InvalidOperationException: The benchmark failed on purpose.", result.Thrown);
    }

    [VerifyTest]
    public void In_a_Debug_build_each_benchmark_test_skips_before_it_runs_and_says_why()
    {
        var skipped = Fixture.Debug.Where(entry => !s_nonOptimizedTests.Contains(entry.Key)).ToArray();

        Assert.Equal(Fixture.Release.Count - s_nonOptimizedTests.Length, skipped.Length);
        foreach (var (test, result) in skipped)
        {
            Assert.True(result.Outcome == "NotExecuted", $"{test}: {result}");
            Assert.Matches(@"^Skipped because \w+Benchmarks " + System.Text.RegularExpressions.Regex.Escape(NonOptimized) + "$", result.Message);
            Assert.Empty(result.RanLines);
        }
    }

    [VerifyTest]
    public void RunNonOptimized_runs_the_test_in_a_Debug_build()
    {
        var result = Fixture.Debug["Runs_in_a_non_optimized_build_when_asked"];

        Assert.True(result.Outcome == "Passed", result.ToString());
        Assert.Single(result.RanLines);
    }

    private static void AssertPassed(string test)
    {
        var result = Fixture.Release[test];
        Assert.True(result.Outcome == "Passed", $"{test}: {result}");
    }

    private static void AssertFailedBeforeTheRun(string test, string message)
    {
        var result = Fixture.Release[test];
        Assert.True(result.Outcome == "Failed", $"{test}: {result}");
        Assert.Equal(message, result.Thrown);
        Assert.Empty(result.RanLines);
        Assert.DoesNotContain(result.Files, file => file.EndsWith(".log", StringComparison.Ordinal));
    }
}
