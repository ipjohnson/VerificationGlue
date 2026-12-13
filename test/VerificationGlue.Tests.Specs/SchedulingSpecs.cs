namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Schedule groups, exclusive groups, resources and <c>[RunAfter]</c> under the default scheduler, read
/// from the "start" and "end" lines that the fixture's timed tests log.
/// </summary>
public class SchedulingSpecs
{
    private static readonly Lazy<string[]> FullLog = new(() =>
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>());
        Assert.True(result.ExitCode == 2, result.Output);
        return log;
    });

    /// <summary>The fixture's tests that log "start" and "end" lines: four database, two reports, three maintenance, two lockdown, one benchmarks, two allocations, one default, two not-in-parallel and two payments.</summary>
    private const string TimedFilter = "group:database | group:reports | group:maintenance | group:lockdown | group:benchmarks | name:Fixture.AllocationGroupTests.* | group:not-in-parallel | name:Fixture.RefundTests.* | name:Fixture.ChargeTests.*";

    private const int TimedTests = 19;

    private static readonly Lazy<string[]> OneAtATimeLog = new(() =>
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", TimedFilter, "--vg-max-parallel", "1");
        Assert.True(result.ExitCode == 0, result.Output);
        return log;
    });

    [Fact]
    public void A_group_never_runs_more_tests_at_once_than_its_limit()
    {
        Assert.Equal(4, FullLog.Value.Count(line => line.StartsWith("end database ", StringComparison.Ordinal)));
        Assert.Equal(2, MostAtOnce(FullLog.Value, "database"));
    }

    [Fact]
    public void Tests_that_share_a_resource_never_overlap()
    {
        Assert.Equal(2, FullLog.Value.Count(line => line.StartsWith("end payments ", StringComparison.Ordinal)));
        Assert.Equal(1, MostAtOnce(FullLog.Value, "payments"));
    }

    [Fact]
    public void RunAfter_holds_a_group_until_the_named_group_finishes()
    {
        var log = FullLog.Value;
        var lastDatabaseEnd = Array.FindLastIndex(log, line => line.StartsWith("end database ", StringComparison.Ordinal));
        var firstReportStart = Array.FindIndex(log, line => line.StartsWith("start reports ", StringComparison.Ordinal));

        Assert.True(lastDatabaseEnd >= 0 && firstReportStart > lastDatabaseEnd, string.Join('\n', log));
        Assert.Equal(2, log.Count(line => line.StartsWith("end reports ", StringComparison.Ordinal)));
    }

    [Fact]
    public void An_exclusive_group_runs_with_no_test_of_another_group_in_flight()
    {
        var lines = Exclusive(FullLog.Value);

        Assert.Equal(20, lines.Length);
        Assert.All(lines, line => Assert.Contains(" running=0 ", line, StringComparison.Ordinal));
        Assert.Single(lines.Select(line => line[line.IndexOf(" started=", StringComparison.Ordinal)..]).Distinct());
    }

    [Fact]
    public void Exclusive_groups_start_after_the_other_groups_finish_and_one_at_a_time()
    {
        var log = FullLog.Value;
        var lastShared = Array.FindLastIndex(log, line => line.StartsWith("end ", StringComparison.Ordinal) && Exclusive([line]).Length == 0);
        var firstExclusive = Array.IndexOf(log, Exclusive(log)[0]);

        Assert.True(lastShared >= 0 && firstExclusive > lastShared, string.Join('\n', log));
        Assert.True(Apart(log, "maintenance", "lockdown"), string.Join('\n', log));
        Assert.Equal(2, MostAtOnce(log, "maintenance"));
    }

    [Fact]
    public void A_test_whose_attribute_class_declares_an_exclusive_group_runs_alone()
    {
        var log = FullLog.Value;
        var lines = log.Where(line => line.StartsWith("start benchmarks ", StringComparison.Ordinal) || line.StartsWith("end benchmarks ", StringComparison.Ordinal)).ToArray();
        var lastShared = Array.FindLastIndex(log, line => line.StartsWith("end ", StringComparison.Ordinal) && Exclusive([line]).Length == 0);

        Assert.Equal(["start benchmarks Benchmark_runs_alone", "end benchmarks Benchmark_runs_alone"], lines.Select(line => line[..line.IndexOf(" running=", StringComparison.Ordinal)]));
        Assert.All(lines, line => Assert.Contains(" running=0 ", line, StringComparison.Ordinal));
        Assert.True(Span(log, "benchmarks").Start > lastShared, string.Join('\n', log));
        Assert.True(Apart(log, "benchmarks", "maintenance") && Apart(log, "benchmarks", "lockdown"), string.Join('\n', log));
    }

    [Fact]
    public void AllocationTest_tests_run_one_at_a_time_with_no_other_test_beside_them()
    {
        var log = FullLog.Value;
        var lines = log.Where(line => line.StartsWith("start allocations ", StringComparison.Ordinal) || line.StartsWith("end allocations ", StringComparison.Ordinal)).ToArray();

        Assert.Equal(4, lines.Length);
        Assert.All(lines, line => Assert.Contains(" running=0 ", line, StringComparison.Ordinal));
        Assert.Equal(1, MostAtOnce(log, "allocations"));
        Assert.Equal(1, log.Count(line => line.StartsWith("end default Runs_in_the_default_group", StringComparison.Ordinal)));
        Assert.True(Apart(log, "allocations", "default"), string.Join('\n', log));
        Assert.True(Apart(log, "allocations", "maintenance") && Apart(log, "allocations", "lockdown") && Apart(log, "allocations", "benchmarks"), string.Join('\n', log));
    }

    [Fact]
    public void NotInParallel_tests_run_one_at_a_time_with_no_other_test_beside_them()
    {
        var log = FullLog.Value;
        var lines = log.Where(line => line.StartsWith("start not-in-parallel ", StringComparison.Ordinal) || line.StartsWith("end not-in-parallel ", StringComparison.Ordinal)).ToArray();
        var lastShared = Array.FindLastIndex(log, line => line.StartsWith("end ", StringComparison.Ordinal) && Exclusive([line]).Length == 0);

        Assert.Equal(4, lines.Length);
        Assert.All(lines, line => Assert.Contains(" running=0 ", line, StringComparison.Ordinal));
        Assert.Equal(1, MostAtOnce(log, "not-in-parallel"));
        Assert.True(Span(log, "not-in-parallel").Start > lastShared, string.Join('\n', log));
        Assert.True(
            new[] { "maintenance", "lockdown", "benchmarks", "allocations" }.All(group => Apart(log, "not-in-parallel", group)),
            string.Join('\n', log));
    }

    [Fact]
    public void Tests_with_the_same_NotInParallel_key_never_overlap_and_run_beside_other_tests()
    {
        var log = FullLog.Value;
        var results = TrxReport.Run();

        Assert.Equal(2, log.Count(line => line.StartsWith("end db ", StringComparison.Ordinal)));
        Assert.Equal(1, MostAtOnce(log, "db"));
        Assert.True(Span(log, "db").End < Array.IndexOf(log, Exclusive(log)[0]), string.Join('\n', log));
        Assert.Equal("Passed", results["Meets_a_test_without_the_key"].Outcome);
        Assert.Equal("Passed", results["Meets_a_test_with_the_key"].Outcome);
    }

    [Theory]
    [InlineData("group:maintenance", 3, 0)]
    [InlineData("group:database", 0, 4)]
    public void A_filtered_run_with_all_or_none_of_an_exclusive_group_passes(string filter, int maintenance, int database)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", filter);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal(maintenance, log.Count(line => line.StartsWith("end maintenance ", StringComparison.Ordinal)));
        Assert.Equal(database, log.Count(line => line.StartsWith("end database ", StringComparison.Ordinal)));
    }

    [Fact]
    public void Max_parallel_1_runs_every_test_one_at_a_time()
    {
        var log = OneAtATimeLog.Value;

        Assert.Equal(TimedTests, log.Count(line => line.StartsWith("end ", StringComparison.Ordinal)));
        Assert.Equal(1, MostAtOnce(log, ""));
    }

    [Fact]
    public void Max_parallel_1_keeps_RunAfter_and_exclusive_groups()
    {
        var log = OneAtATimeLog.Value;
        var lastDatabaseEnd = Array.FindLastIndex(log, line => line.StartsWith("end database ", StringComparison.Ordinal));
        var firstReportStart = Array.FindIndex(log, line => line.StartsWith("start reports ", StringComparison.Ordinal));
        var lastShared = Array.FindLastIndex(log, line => line.StartsWith("end ", StringComparison.Ordinal) && Exclusive([line]).Length == 0);
        var firstExclusive = Array.IndexOf(log, Exclusive(log)[0]);

        Assert.True(lastDatabaseEnd >= 0 && firstReportStart > lastDatabaseEnd, string.Join('\n', log));
        Assert.True(lastShared >= 0 && firstExclusive > lastShared, string.Join('\n', log));
        Assert.All(Exclusive(log), line => Assert.Contains(" running=0 ", line, StringComparison.Ordinal));
        Assert.Equal(1, MostAtOnce(log, "payments"));
    }

    [Fact]
    public void Max_parallel_above_a_groups_limit_leaves_the_limit()
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-filter", TimedFilter, "--vg-max-parallel", "3");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal(2, MostAtOnce(log, "database"));
        Assert.Equal(2, MostAtOnce(log, "maintenance"));
        Assert.Equal(1, MostAtOnce(log, "payments"));
        Assert.InRange(MostAtOnce(log, ""), 1, 3);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("two")]
    public void Max_parallel_that_is_not_a_whole_number_of_1_or_more_fails_the_run(string value)
    {
        var (result, log) = Fixture.RunLogged(new Dictionary<string, string>(), "--vg-max-parallel", value);

        Assert.True(result.ExitCode == 5, result.Output);
        Assert.Contains($"The --vg-max-parallel value '{value}' is not a whole number of 1 or more.", result.Output);
        Assert.Empty(log);
    }

    [Fact]
    public void Tests_of_the_default_group_run_at_the_same_time()
    {
        var results = TrxReport.Run();

        Assert.Equal("Passed", results["Meets_its_partner_first"].Outcome);
        Assert.Equal("Passed", results["Meets_its_partner_second"].Outcome);
    }

    /// <summary>The start and end lines of the fixture's exclusive groups, maintenance, lockdown, benchmarks, allocations and not-in-parallel.</summary>
    private static string[] Exclusive(string[] log) =>
        log.Where(line => new[] { "start maintenance ", "end maintenance ", "start lockdown ", "end lockdown ", "start benchmarks ", "end benchmarks ", "start allocations ", "end allocations ", "start not-in-parallel ", "end not-in-parallel " }.Any(prefix => line.StartsWith(prefix, StringComparison.Ordinal))).ToArray();

    /// <summary>True when the tests of <paramref name="first"/> and of <paramref name="second"/> did not overlap.</summary>
    private static bool Apart(string[] log, string first, string second) =>
        Span(log, first).End < Span(log, second).Start || Span(log, second).End < Span(log, first).Start;

    /// <summary>The index of the first start line and of the last end line of <paramref name="group"/>.</summary>
    private static (int Start, int End) Span(string[] log, string group) =>
        (Array.FindIndex(log, line => line.StartsWith($"start {group} ", StringComparison.Ordinal)),
         Array.FindLastIndex(log, line => line.StartsWith($"end {group} ", StringComparison.Ordinal)));

    /// <summary>
    /// The most tests of <paramref name="group"/> that were between their start and end lines at once.
    /// An empty <paramref name="group"/> counts the tests of every group.
    /// </summary>
    private static int MostAtOnce(string[] log, string group)
    {
        var start = group.Length == 0 ? "start " : $"start {group} ";
        var end = group.Length == 0 ? "end " : $"end {group} ";
        int running = 0, most = 0;
        foreach (var line in log)
        {
            if (line.StartsWith(start, StringComparison.Ordinal))
            {
                most = Math.Max(most, ++running);
            }
            else if (line.StartsWith(end, StringComparison.Ordinal))
            {
                running--;
            }
        }

        return most;
    }
}
