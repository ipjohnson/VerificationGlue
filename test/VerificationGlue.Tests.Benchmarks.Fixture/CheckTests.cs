using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.Benchmarks;

namespace Fixture;

public class SpeedCheckTests
{
    [BenchmarkTest<SpeedBenchmarks>]
    public void Fast_passes_every_check_against_slow(BenchmarkResult fast, BenchmarkResult slow)
    {
        fast.Should().BeFasterThan(slow);
        slow.Should().BeSlowerThan(fast);
        fast.Should().NotBeSlowerThan(slow).And.NotAllocateMoreThan(slow);
        fast.Ratio.Should().BeLessThan(0.5);
        slow.Ratio.Should().BeGreaterThan(0.5);
    }

    [BenchmarkTest<SpeedBenchmarks>]
    public void Fails_BeFasterThan_when_the_subject_is_slower(BenchmarkResult fast, BenchmarkResult slow)
    {
        slow.Should().BeFasterThan(fast);
    }

    [BenchmarkTest<SpeedBenchmarks>]
    public void Fails_BeSlowerThan_when_the_subject_is_faster(BenchmarkResult fast, BenchmarkResult slow)
    {
        fast.Should().BeSlowerThan(slow, "the check is the wrong way round");
    }

    [BenchmarkTest<SpeedBenchmarks>]
    public void Fails_NotBeSlowerThan_when_the_subject_is_slower(BenchmarkResult fast, BenchmarkResult slow)
    {
        slow.Should().NotBeSlowerThan(fast, threshold: "50%");
    }

    [BenchmarkTest<SpeedBenchmarks>]
    public void Fails_when_the_test_cannot_tell_the_two_apart(BenchmarkResult fast, BenchmarkRun run)
    {
        fast.Should().BeFasterThan(run["Fast"]);
    }

    [BenchmarkTest<SpeedBenchmarks>(Job = BenchmarkJob.Short)]
    public void Fails_with_too_few_iterations_to_decide(BenchmarkResult fast, BenchmarkResult slow)
    {
        fast.Should().BeFasterThan(slow);
    }

    [BenchmarkTest<SpeedBenchmarks>]
    [SoftChecks]
    public void Records_each_failed_check_with_soft_checks(BenchmarkResult fast, BenchmarkResult slow)
    {
        slow.Gen0.Should().Be(1);
        slow.Should().BeFasterThan(fast);
    }
}

public class ValueCheckTests
{
    [BenchmarkTest<ParserBenchmarks>]
    public void Fails_a_value_check_with_the_measured_numbers(BenchmarkResult parse, BenchmarkResult parseLegacy)
    {
        parseLegacy.Allocated.Should().Be(0);
    }

    [BenchmarkTest<ParserBenchmarks>]
    public void Fails_NotAllocateMoreThan_when_the_subject_allocates_more(BenchmarkResult parse, BenchmarkResult parseLegacy)
    {
        parseLegacy.Should().NotAllocateMoreThan(parse);
    }

    [BenchmarkTest<ParserBenchmarks>]
    public void Fails_a_ratio_check_with_the_measured_numbers(BenchmarkResult parse, BenchmarkResult parseLegacy)
    {
        parse.Ratio.Should().BeGreaterThan(100);
    }

    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse))]
    public void Fails_to_read_the_ratio_when_the_baseline_did_not_run(BenchmarkResult parse)
    {
        parse.Ratio.Should().BeLessThan(1);
    }

    [BenchmarkTest<SpeedBenchmarks>]
    public void Converts_a_value_to_its_number(BenchmarkResult fast, BenchmarkResult slow)
    {
        double mean = fast.Mean;
        long allocated = fast.Allocated;
        (mean < slow.Mean).Should().BeTrue();
        allocated.Should().Be(0);
        fast.Iterations.Should().BeGreaterThanOrEqualTo(10);
        ReferenceEquals(fast.Mean.Case, fast.Cases[0]).Should().BeTrue();
    }

    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), RunNonOptimized = true)]
    public void Fails_with_the_build_in_the_detail_line(BenchmarkResult parse)
    {
        parse.Gen0.Should().Be(1);
    }
}

public class CaseCheckTests
{
    [BenchmarkTest<CaseBenchmarks>]
    public void Compares_one_case_with_another(BenchmarkResult allocate)
    {
        allocate.Cases[0].Should().NotAllocateMoreThan(allocate.Cases[1]);
        allocate.Cases[1].Allocated.Should().BeGreaterThan(allocate.Cases[0].Allocated);
    }

    [BenchmarkTest<CaseBenchmarks>]
    public void Fails_a_case_value_with_its_parameters_in_the_detail_line(BenchmarkResult allocate)
    {
        allocate.Cases[0].Allocated.Should().Be(0);
    }

    [BenchmarkTest<CaseBenchmarks>]
    public void Fails_to_check_a_method_with_several_cases(BenchmarkResult allocate)
    {
        allocate.Should().NotAllocateMoreThan(allocate.Cases[0]);
    }

    [BenchmarkTest<CaseBenchmarks>]
    public void Fails_to_compare_with_a_method_with_several_cases(BenchmarkResult allocate)
    {
        allocate.Cases[0].Should().NotAllocateMoreThan(allocate);
    }
}
