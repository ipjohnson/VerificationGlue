using VerificationGlue.Fluent;
using VerificationGlue.Tests.Benchmarks;

namespace Fixture;

public class ParserTests
{
    // begin-snippet: benchmark-test
    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), nameof(ParserBenchmarks.ParseLegacy))]
    public void Parse_allocates_nothing_and_the_old_parser_does(BenchmarkResult parse, BenchmarkResult parseLegacy)
    {
        parse.Allocated.Should().Be(0);
        parse.Gen0.Should().Be(0);
        parseLegacy.Allocated.Should().BeGreaterThan(0);
    }
    // end-snippet

    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.ParseLegacy), nameof(ParserBenchmarks.Parse))]
    public void Takes_the_whole_run_by_type(BenchmarkRun anyName)
    {
        anyName.Results.Select(result => result.Method).Should().Equal(["Parse", "ParseLegacy"]);
        anyName.Baseline!.Method.Should().Be("ParseLegacy");
        ReferenceEquals(anyName["parse"], anyName.Results[0]).Should().BeTrue();
        anyName.Summary.BenchmarksCases.Single(benchmarkCase => benchmarkCase.Descriptor.WorkloadMethod.Name == "Parse")
            .Job.Run.IterationCount.Should().Be(15);
        File.Exists(anyName.ReportPath).Should().BeTrue();
    }

    [BenchmarkTest<ParserBenchmarks>]
    public void Runs_every_method_with_an_empty_filter(BenchmarkResult parse, BenchmarkRun run)
    {
        run.Results.Should().HaveCount(2);
        ReferenceEquals(parse, run["Parse"]).Should().BeTrue();
        parse.Cases.Should().HaveCount(1);
        parse.Report.Should().BeSameAs(parse.Cases[0].Report);
        parse.Mean.Should().BeGreaterThan(0);
        parse.Median.Should().BeGreaterThan(0);
        parse.Iterations.Should().BeGreaterThan(0);
        (parse.StdDev >= 0 && parse.Error >= 0 && parse.Gen1 >= 0 && parse.Gen2 >= 0).Should().BeTrue();
    }

    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse))]
    public void Runs_only_the_methods_of_its_filter(BenchmarkRun run)
    {
        run.Results.Select(result => result.Method).Should().Equal(["Parse"]);
        (run.Baseline is null).Should().BeTrue();
    }

    // VGT0025 reports these three tests at build time. They fail on purpose to show the run-time check.
#pragma warning disable VGT0025
    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse))]
    public void Fails_for_a_method_that_its_filter_leaves_out(BenchmarkResult parseLegacy)
    {
    }

    [BenchmarkTest<ParserBenchmarks>]
    public void Fails_for_a_parameter_that_names_no_method(BenchmarkResult format)
    {
    }

    [BenchmarkTest<ParserBenchmarks>("Format")]
    public void Fails_for_a_filter_name_that_is_no_method()
    {
    }
#pragma warning restore VGT0025

    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), RunNonOptimized = true)]
    public void Runs_in_a_non_optimized_build_when_asked(BenchmarkResult parse)
    {
        parse.Allocated.Should().Be(0);
    }
}

public class CaseTests
{
    // begin-snippet: benchmark-cases
    [BenchmarkTest<CaseBenchmarks>]
    public void Has_a_case_for_each_value_of_Params_and_Arguments(BenchmarkResult allocate, BenchmarkResult repeat)
    {
        allocate.Cases.Should().HaveCount(2);
        foreach (var size in allocate.Cases)
        {
            size.Allocated.Should().Be(24 + (4 * (int)size.Parameters["Size"]!));
        }

        repeat.Cases.Select(item => $"{item.Parameters["Size"]}/{item.Parameters["count"]}").Order()
            .Should().Equal(["16/10", "16/20", "32/10", "32/20"]);
    }
    // end-snippet

    [BenchmarkTest<CaseBenchmarks>]
    public void Reads_a_single_value_of_a_method_with_several_cases(BenchmarkResult allocate)
    {
        allocate.Mean.Should().BeGreaterThan(0);
    }
}

public class FailedRunTests
{
    [BenchmarkTest<TwoBaselineBenchmarks>]
    public void Fails_with_the_validation_errors_of_the_run()
    {
    }

    [BenchmarkTest<TwoBaselineBenchmarks>]
    public void Fails_again_with_the_errors_of_the_kept_run()
    {
    }

    [BenchmarkTest<ThrowingBenchmarks>]
    public void Fails_when_a_case_does_not_succeed()
    {
    }
}
