using VerificationGlue.Fluent;
using VerificationGlue.Tests.Benchmarks;

namespace TestsBenchmarks;

public class ParserTests
{
    #region benchmarks-first-test
    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), nameof(ParserBenchmarks.ParseLegacy))]
    public void Parse_allocates_nothing_and_beats_the_old_parser(BenchmarkResult parse, BenchmarkResult parseLegacy)
    {
        parse.Allocated.Should().Be(0);
        parse.Should().BeFasterThan(parseLegacy);
    }
    #endregion

    #region benchmarks-shared-run
    [BenchmarkTest<ParserBenchmarks>]
    public void Parse_takes_less_than_half_the_time_of_the_baseline(BenchmarkResult parse, BenchmarkResult parseLegacy)
    {
        parse.Ratio.Should().BeLessThan(0.5);
        parse.Gen0.Should().Be(0);
        parse.Should().NotAllocateMoreThan(parseLegacy);
    }
    #endregion

    #region benchmarks-full-report
    [BenchmarkTest<ParserBenchmarks>]
    public void Reads_what_the_checks_do_not_wrap(BenchmarkResult parse, BenchmarkRun run)
    {
        run.Summary.HostEnvironmentInfo.Configuration.Should().Be("RELEASE");
        parse.Report.GcStats.Gen0Collections.Should().Be(0);
        File.ReadAllText(run.ReportPath!).Should().Contain("ParseLegacy");
    }
    #endregion

    #region benchmarks-run-non-optimized
    [BenchmarkTest<ParserBenchmarks>(nameof(ParserBenchmarks.Parse), RunNonOptimized = true)]
    public void Parse_allocates_nothing_in_any_build(BenchmarkResult parse)
    {
        parse.Allocated.Should().Be(0);
    }
    #endregion
}

public class LineTests
{
    #region benchmarks-cases
    [BenchmarkTest<LineBenchmarks>]
    public void Parse_allocates_nothing_and_wins_at_every_line_length(BenchmarkResult parse, BenchmarkResult parseLegacy)
    {
        for (var i = 0; i < parse.Cases.Count; i++)
        {
            var line = parse.Cases[i];
            line.Allocated.Should().Be(0);
            line.Ratio.Should().BeLessThan(0.5);
            line.Should().BeFasterThan(parseLegacy.Cases[i]);
        }
    }
    #endregion

    #region benchmarks-case-parameters
    [BenchmarkTest<LineBenchmarks>]
    public void The_old_parser_allocates_more_for_a_longer_line(BenchmarkResult parseLegacy)
    {
        var shortLine = parseLegacy.Cases.Single(line => (int)line.Parameters["Count"]! == 4);
        var longLine = parseLegacy.Cases.Single(line => (int)line.Parameters["Count"]! == 64);

        longLine.Allocated.Should().BeGreaterThan(shortLine.Allocated);
    }
    #endregion
}
