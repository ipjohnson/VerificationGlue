using Generator.Benchmarks;
using VerificationGlue.Fluent;
using VerificationGlue.Tests.Benchmarks;

namespace Generator.Budgets;

/// <summary>
/// Fails when the median time of a <see cref="MockGeneratorBenchmarks"/> method over 500 interfaces is above its
/// budget. docs/design/mocks.md, Performance, has the figures the budgets come from. The three tests share one run.
/// </summary>
public class MockGeneratorBudgetTests
{
    private const double NanosecondsPerMillisecond = 1_000_000;

    [BenchmarkTest<MockGeneratorBenchmarks>]
    public void A_cold_run_takes_at_most_2500_ms(BenchmarkResult coldRun)
    {
        coldRun.Median.Should().BeLessThanOrEqualTo(2_500 * NanosecondsPerMillisecond);
    }

    [BenchmarkTest<MockGeneratorBenchmarks>]
    public void A_run_after_an_unrelated_edit_takes_at_most_1000_ms(BenchmarkResult runAfterUnrelatedEdit)
    {
        runAfterUnrelatedEdit.Median.Should().BeLessThanOrEqualTo(1_000 * NanosecondsPerMillisecond);
    }

    [BenchmarkTest<MockGeneratorBenchmarks>]
    public void The_compile_of_the_generated_code_takes_at_most_4500_ms(BenchmarkResult compileGeneratedCode)
    {
        compileGeneratedCode.Median.Should().BeLessThanOrEqualTo(4_500 * NanosecondsPerMillisecond);
    }
}
