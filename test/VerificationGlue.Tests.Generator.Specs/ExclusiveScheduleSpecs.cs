namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>[ScheduleGroup(Exclusive = true)]</c> under <see cref="DefaultTestScheduler"/>. Each spec compiles
/// tests in five groups with a probe that runs the selected tests through the scheduler. The probe logs
/// each start with the groups that were running at that moment and how many tests were running, and each
/// end. The specs with a cap run the scheduler as <c>--vg-max-parallel</c> does.
/// </summary>
public class ExclusiveScheduleSpecs
{
    private const string Groups = """
        using VerificationGlue.Tests;

        public partial class DefaultTests
        {
            [VerifyTest] public void A() { }
            [VerifyTest] public void B() { }
            [VerifyTest] public void C() { }
            [VerifyTest] public void D() { }
        }

        [ScheduleGroup("database", MaxParallel = 2)]
        public partial class DatabaseTests
        {
            [VerifyTest] public void A() { }
            [VerifyTest] public void B() { }
            [VerifyTest] public void C() { }
        }

        [ScheduleGroup("reports")]
        [RunAfter("database")]
        public partial class ReportTests
        {
            [VerifyTest] public void A() { }
            [VerifyTest] public void B() { }
        }

        [ScheduleGroup("settings", MaxParallel = 2, Exclusive = true)]
        public partial class SettingsTests
        {
            [VerifyTest] public void A() { }
            [VerifyTest] public void B() { }
            [VerifyTest] public void C() { }
        }

        [ScheduleGroup("clock", Exclusive = true)]
        public partial class ClockTests
        {
            [VerifyTest] public void A() { }
            [VerifyTest] public void B() { }
        }

        [ScheduleGroup("clock")]
        public partial class MoreClockTests
        {
            [VerifyTest] public void A() { }
        }
        """;

    private const string Probe = """

        public static class Probe
        {
            public static async Task<string[]> RunAsync(string[] groups, int maxParallel)
            {
                var selected = TestRegistry.Tests
                    .Where(test => groups.Length == 0 || groups.Contains(test.ScheduleGroup))
                    .OrderBy(test => test.Uid, StringComparer.Ordinal)
                    .ToArray();
                var gate = new object();
                var running = new Dictionary<string, int>(StringComparer.Ordinal);
                var log = new List<string>();
                var scheduler = new DefaultTestScheduler { MaxRunning = maxParallel > 0 ? maxParallel : int.MaxValue };
                try
                {
                    await scheduler.RunAsync(ScheduledTest.From(selected, maxParallel), async test =>
                    {
                        lock (gate)
                        {
                            running[test.Group] = running.TryGetValue(test.Group, out var count) ? count + 1 : 1;
                            var others = running.Where(pair => pair.Key != test.Group && pair.Value > 0).Select(pair => pair.Key).OrderBy(name => name, StringComparer.Ordinal);
                            log.Add("start " + test.Group + " " + running[test.Group] + " " + (test.Exclusive ? "exclusive" : "shared") + " [" + string.Join(",", others) + "] " + running.Values.Sum());
                        }

                        await Task.Delay(100);
                        lock (gate)
                        {
                            running[test.Group]--;
                            log.Add("end " + test.Group);
                        }
                    }, CancellationToken.None);
                }
                catch (InvalidOperationException failure)
                {
                    return [failure.Message];
                }

                return log.ToArray();
            }
        }
        """;

    private static readonly string[] Exclusive = ["settings", "clock"];

    [VerifyTest]
    public async Task An_exclusive_group_runs_with_no_test_of_another_group_in_flight()
    {
        var starts = Starts(await RunAsync(Groups));

        Assert.Equal(15, starts.Length);
        Assert.All(starts.Where(start => Exclusive.Contains(start.Group)), start => Assert.Empty(start.Others));
        Assert.All(starts, start => Assert.Empty(start.Others.Intersect(Exclusive)));
    }

    [VerifyTest]
    public async Task Exclusive_groups_start_after_every_other_group_has_finished()
    {
        var log = await RunAsync(Groups);

        var lastShared = Array.FindLastIndex(log, line => line.StartsWith("end ", StringComparison.Ordinal) && !Exclusive.Contains(line["end ".Length..]));
        var firstExclusive = Array.FindIndex(log, line => Exclusive.Any(group => line.StartsWith($"start {group} ", StringComparison.Ordinal)));

        Assert.True(lastShared >= 0 && firstExclusive > lastShared, string.Join('\n', log));
    }

    [VerifyTest]
    public async Task MaxParallel_still_limits_the_tests_of_an_exclusive_group()
    {
        var starts = Starts(await RunAsync(Groups));

        Assert.Equal(2, starts.Where(start => start.Group == "settings").Max(start => start.Running));
    }

    [VerifyTest]
    public async Task A_group_declared_both_with_and_without_Exclusive_is_exclusive()
    {
        var starts = Starts(await RunAsync(Groups));

        Assert.Equal(3, starts.Count(start => start.Group == "clock"));
        Assert.All(starts.Where(start => start.Group == "clock"), start => Assert.True(start.Exclusive));
    }

    [VerifyTest]
    [Row("settings", 3)]
    [Row("default,database,reports", 9)]
    [Row("clock,database", 6)]
    public async Task A_filtered_run_with_all_or_none_of_an_exclusive_group_runs_each_selected_test(string groups, int count)
    {
        var starts = Starts(await RunAsync(Groups, groups.Split(',')));

        Assert.Equal(count, starts.Length);
        Assert.All(starts.Where(start => start.Exclusive), start => Assert.Empty(start.Others));
    }

    [VerifyTest]
    public async Task A_group_that_runs_after_an_exclusive_group_fails_the_run_with_VGT0003()
    {
        var log = await RunAsync(Groups.Replace("[RunAfter(\"database\")]", "[RunAfter(\"settings\")]"));

        Assert.Equal(
            ["VGT0003: The schedule groups clock, reports, settings wait on each other through [RunAfter], so they cannot start. " +
             "The exclusive group 'settings' starts only after every group that is not exclusive has finished."],
            log);
    }

    [VerifyTest]
    public async Task A_group_that_runs_after_an_exclusive_group_runs_when_the_exclusive_group_is_not_selected()
    {
        var log = await RunAsync(Groups.Replace("[RunAfter(\"database\")]", "[RunAfter(\"settings\")]"), "reports", "database");

        Assert.Equal(5, Starts(log).Length);
    }

    [VerifyTest]
    public async Task A_cap_of_1_runs_every_test_alone_and_keeps_the_order_of_groups()
    {
        var log = await RunWithCapAsync(Groups, 1);
        var starts = Starts(log);

        Assert.Equal(15, starts.Length);
        Assert.All(starts, start => Assert.Equal(1, start.Total));
        Assert.True(Array.FindLastIndex(log, line => line == "end database") < Array.FindIndex(log, line => line.StartsWith("start reports ", StringComparison.Ordinal)), string.Join('\n', log));
        var lastShared = Array.FindLastIndex(log, line => line.StartsWith("end ", StringComparison.Ordinal) && !Exclusive.Contains(line["end ".Length..]));
        var firstExclusive = Array.FindIndex(log, line => Exclusive.Any(group => line.StartsWith($"start {group} ", StringComparison.Ordinal)));
        Assert.True(lastShared >= 0 && firstExclusive > lastShared, string.Join('\n', log));
    }

    [VerifyTest]
    public async Task A_cap_above_a_groups_MaxParallel_leaves_the_groups_limit()
    {
        var starts = Starts(await RunWithCapAsync(Groups, 3));

        Assert.Equal(15, starts.Length);
        Assert.Equal(2, starts.Where(start => start.Group == "database").Max(start => start.Running));
        Assert.Equal(2, starts.Where(start => start.Group == "settings").Max(start => start.Running));
        Assert.True(starts.Max(start => start.Total) <= 3);
    }

    [VerifyTest]
    public async Task A_cap_below_a_groups_MaxParallel_lowers_the_groups_limit()
    {
        var starts = Starts(await RunWithCapAsync(Groups, 1));

        Assert.Equal(1, starts.Where(start => start.Group == "database").Max(start => start.Running));
        Assert.Equal(1, starts.Where(start => start.Group == "settings").Max(start => start.Running));
    }

    /// <summary>Compiles <paramref name="source"/> with the probe and runs the tests of <paramref name="groups"/>, or every test.</summary>
    private static Task<string[]> RunAsync(string source, params string[] groups) => RunWithCapAsync(source, 0, groups);

    /// <summary>Runs as <see cref="RunAsync"/> does, with <c>--vg-max-parallel</c> set to <paramref name="maxParallel"/> when it is above 0.</summary>
    private static async Task<string[]> RunWithCapAsync(string source, int maxParallel, params string[] groups)
    {
        var probe = Registrations.Assembly(source + Probe).GetType("Probe", throwOnError: true)!;
        return await (Task<string[]>)probe.GetMethod("RunAsync")!.Invoke(null, [groups, maxParallel])!;
    }

    private static (string Group, int Running, bool Exclusive, string[] Others, int Total)[] Starts(string[] log) =>
        log.Where(line => line.StartsWith("start ", StringComparison.Ordinal))
            .Select(line => line.Split(' '))
            .Select(parts => (parts[1], int.Parse(parts[2]), parts[3] == "exclusive", parts[4].Trim('[', ']').Split(',', StringSplitOptions.RemoveEmptyEntries), int.Parse(parts[5])))
            .ToArray();
}
