namespace ColdBuild.Specs;

public class ComparisonPageSpecs
{
    private const CompareMode Jit = CompareMode.Jit;

    private const CompareMode Aot = CompareMode.Aot;

    private static readonly string Root = FindRoot();

    private static readonly ComparisonSettings Settings = new("10.0.403", "ubuntu-24.04", null);

    [VerifyTest]
    public void The_committed_page_is_the_page_with_no_stored_run()
    {
        var expected = ComparisonPage.Write([], ComparisonSettings.Load(Path.Combine(Root, "test", "ColdBuild", ComparisonSettings.FileName)));

        var committed = File.ReadAllText(Path.Combine(Root, "docs", "comparison.md")).Replace("\r\n", "\n", StringComparison.Ordinal);

        Assert.Equal(expected, committed);
    }

    [VerifyTest]
    public void A_result_file_reads_back_to_the_same_result()
    {
        foreach (var report in new[] { ComparisonSpecs.Report(), PageReport("0123456789", new DateOnly(2026, 12, 7), 30, "10.0.403") })
        {
            var json = report.ToJson();

            Assert.Equal(json, ComparisonReport.FromJson(json).ToJson());
        }
    }

    [VerifyTest]
    public void The_halves_of_the_two_jobs_join_into_the_result_of_one_run()
    {
        var whole = PageReport("0123456789", new DateOnly(2026, 12, 7), 30, "10.0.403");

        var joined = ComparisonReport.Join([Half(whole, Aot), Half(whole, Jit)]);

        Assert.Equal(whole.ToJson(), joined.ToJson());
        Assert.Equal("2026-12-07-0123456.json", joined.FileName);
    }

    [VerifyTest]
    public void Halves_of_different_commits_or_with_the_same_mode_do_not_join()
    {
        var first = PageReport("0123456789", new DateOnly(2026, 12, 7), 30, "10.0.403");
        var second = PageReport("9876543210", new DateOnly(2026, 12, 7), 30, "10.0.403");

        Assert.Throws<InvalidDataException>(() => ComparisonReport.Join([Half(first, Jit), Half(second, Aot)]));
        Assert.Throws<InvalidDataException>(() => ComparisonReport.Join([Half(first, Jit), Half(first, Jit)]));
    }

    [VerifyTest]
    public void The_stored_output_has_no_work_folder_duration_seed_hash_or_colour()
    {
        var output = "Running /repo/artifacts/comparison/work/VerificationGlue/Failing/bin/Failing\r\n"
            + "  at Total() in /repo/artifacts/comparison/work/VerificationGlue/Failing/Failing.cs:line 9   \r\n"
            + "    at        artifacts/comparison/work/VerificationGlue/Failing/Failing.cs:13\n"
            + "\u001b[37m  Finished:    Failing (ID = '3ba4d73e456bd6b2c8154911bf333fc3272eaa12a6df160ee822ded941db0fa1')\n\u001b[0m"
            + "Test run summary: Failed! - /repo/artifacts/comparison/work/aot/Failing (net10.0|x64)\n  duration: 1s 013ms\nTime: 0.042s, seed = 12345\n  failed Total (12ms)\nElapsed 00:00:01.25\n\n";

        Assert.Equal(
            "Running <work>/VerificationGlue/Failing/bin/Failing\n"
            + "  at Total() in <work>/VerificationGlue/Failing/Failing.cs:line 9\n"
            + "    at        <work>/VerificationGlue/Failing/Failing.cs:13\n"
            + "  Finished:    Failing (ID = '<hash>')\n"
            + "Test run summary: Failed! - <work>/aot/Failing (net10.0|x64)\n  duration: <time>\nTime: <time>, seed = <seed>\n  failed Total (<time>)\nElapsed <time>\n",
            ComparisonRun.Normalize(output, "/repo/artifacts/comparison/work/"));
    }

    [VerifyTest]
    public void The_failure_table_reads_the_source_text_the_values_and_the_file_and_line_from_the_output()
    {
        FailureOutput Output(string check, string output) => new("TUnit", Jit, 9, check, output);

        Assert.True(ComparisonPage.ShowsSource(Output("await Assert.That(total).IsEqualTo(30);", "Expected Assert.That(total).IsEqualTo(30) to pass")));
        Assert.False(ComparisonPage.ShowsSource(Output("Assert.Equal(30, total);", "Assert.Equal() Failure: Values differ")));
        Assert.True(ComparisonPage.ShowsValues(Output("", "Expected: 30\nActual:   40\n")));
        Assert.False(ComparisonPage.ShowsValues(Output("", "Expected: 300\nActual:   40.5\n")));
        Assert.True(ComparisonPage.ShowsFileAndLine(Output("", "at Total() in <work>/TUnit/Failing/Failing.cs:line 9")));
        Assert.True(ComparisonPage.ShowsFileAndLine(Output("", "<work>/TUnit/Failing/Failing.cs:9:13")));
        Assert.True(ComparisonPage.ShowsFileAndLine(Output("", "Failing.cs(9,13)")));
        Assert.False(ComparisonPage.ShowsFileAndLine(Output("", "Failing.cs:line 90")));
        Assert.False(ComparisonPage.ShowsFileAndLine(Output("", "at Total()")));
    }

    [VerifyTest]
    public void With_no_stored_run_the_page_says_so_and_how_to_correct_a_suite()
    {
        var page = ComparisonPage.Write([], Settings);

        Assert.StartsWith("# Test framework comparison\n\n", page, StringComparison.Ordinal);
        Assert.Contains("No run is stored yet.", page, StringComparison.Ordinal);
        Assert.Contains("## Correct a suite\n\n", page, StringComparison.Ordinal);
        Assert.DoesNotContain("## Fresh clone to first result", page, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_headline_gives_fresh_clone_to_first_result_and_the_ratio_to_the_fastest_framework()
    {
        var page = Page(PageReport("0123456789", new DateOnly(2026, 12, 7), 30, "10.0.403"));

        var headline = Section(page, "## Fresh clone to first result");
        Assert.Contains("| Framework | Under the JIT (s) | Ratio to the fastest | Under Native AOT (s) | Ratio to the fastest |\n", headline, StringComparison.Ordinal);
        Assert.Contains("| xunit v3 | 23.00 | 1.00 | 87.20 | 1.00 |\n", headline, StringComparison.Ordinal);
        Assert.Contains("| NUnit | not run |  | not supported |  |\n", headline, StringComparison.Ordinal);
        Assert.Contains("| VerificationGlue | 35.00 | 1.52 | 88.10 | 1.01 |\n", headline, StringComparison.Ordinal);
        Assert.DoesNotContain("Plain library", headline, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_measures_where_verificationglue_is_slower_come_before_those_where_it_is_faster()
    {
        var page = Page(PageReport("0123456789", new DateOnly(2026, 12, 7), 30, "10.0.403"));

        var standing = Section(page, "## Where VerificationGlue is slower, and where it is faster");
        var slower = standing[..standing.IndexOf("### Measures where VerificationGlue is the fastest", StringComparison.Ordinal)];
        var faster = standing[standing.IndexOf("### Measures where VerificationGlue is the fastest", StringComparison.Ordinal)..];
        Assert.Contains("### Measures where another framework is faster or smaller\n\n| Mode | Measure | VerificationGlue | Best other framework | Its figure | Ratio |\n|---|---|---:|---|---:|---:|\n| the JIT | Run of the whole suite | 2.00 s | xunit v3 | 1.00 s | 2.00 |\n", slower, StringComparison.Ordinal);
        Assert.Contains("| the JIT | Fresh clone to first result | 35.00 s | xunit v3 | 23.00 s | 1.52 |\n", slower, StringComparison.Ordinal);
        Assert.Contains("| Native AOT | Cold build | 35.00 s | xunit v3 | 25.00 s | 1.40 |\n", slower, StringComparison.Ordinal);
        Assert.Contains("| the JIT | Size of the output (MB) | 2.00 MB | xunit v3 | 3.00 MB | 0.67 |\n", faster, StringComparison.Ordinal);
        Assert.Contains("| Native AOT | Publish | 50.00 s | xunit v3 | 60.00 s | 0.83 |\n", faster, StringComparison.Ordinal);
        Assert.Contains("| Native AOT | Build after an edit to one test | 2.00 s | xunit v3 | 2.00 s | 1.00 |\n", faster, StringComparison.Ordinal);
        Assert.Contains("Under the JIT the cold build of VerificationGlue took 3.00 times as long as the cold build of the plain library.", standing, StringComparison.Ordinal);
        Assert.Contains("The build measures compare the same work only under Native AOT. Under the JIT, xunit v3, NUnit and MSTest generate no code for their tests", slower[..slower.IndexOf("### ", StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_cold_build_with_empty_bodies_sits_beside_the_cold_build_with_checks()
    {
        var page = Page(PageReport("0123456789", new DateOnly(2026, 12, 7), 30, "10.0.403"));

        var empty = Section(page, "## The cold build with empty bodies");
        Assert.Contains("| Plain library | 8.00 | 10.00 | 1.00 | 1.00 |\n", empty, StringComparison.Ordinal);
        Assert.Contains("| VerificationGlue | 10.00 | 30.00 | 1.25 | 3.00 |\n", empty, StringComparison.Ordinal);
        Assert.DoesNotContain("Cold build with empty bodies", Section(page, "## The measures"), StringComparison.Ordinal);
    }

    [VerifyTest]
    public void What_a_failure_shows_has_a_row_and_the_output_of_each_framework_in_each_mode()
    {
        var page = Page(PageReport("0123456789", new DateOnly(2026, 12, 7), 30, "10.0.403"));

        var failures = Section(page, "## What a failure shows");
        Assert.Contains("| xunit v3 | `Assert.Equal(30, total);` | No | Yes | Yes | No |\n", failures, StringComparison.Ordinal);
        Assert.Contains("| NUnit |  | no output | no output | not run | not supported |\n", failures, StringComparison.Ordinal);
        Assert.Contains("| VerificationGlue | `total.Should().Be(30);` | Yes | Yes | Yes | No |\n", failures, StringComparison.Ordinal);
        Assert.Contains("### VerificationGlue\n\nUnder the JIT, line 9 of `Failing.cs` is `total.Should().Be(30);`, and the test executable prints:\n\n```text\nfailed Total\n  total.Should().Be(30)\n", failures, StringComparison.Ordinal);
        Assert.Contains("### NUnit\n\nUnder the JIT there is no output, because this run did not run that mode.\n\nUnder Native AOT there is no output, because the framework cannot publish with Native AOT.\n", failures, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_history_marks_the_first_run_the_baseline_and_a_new_series_and_gives_the_gap()
    {
        StoredRun[] runs =
        [
            new("2026-12-07-aaaaaaa", PageReport("aaaaaaa111", new DateOnly(2026, 12, 7), 30, "10.0.403")),
            new("2026-12-14-bbbbbbb", PageReport("bbbbbbb222", new DateOnly(2026, 12, 14), 25, "10.0.403")),
            new("2026-12-21-ccccccc", PageReport("ccccccc333", new DateOnly(2026, 12, 21), 15, "10.0.404")),
        ];

        var page = ComparisonPage.Write(runs, Settings with { Baseline = "2026-12-14-bbbbbbb" });

        var history = Section(page, "## History");
        Assert.Contains("| 2026-12-07-aaaaaaa | schedule | AMD EPYC | 35.00 | 1.52 | 88.10 | 1.01 | 3.00 | First run |\n", history, StringComparison.Ordinal);
        Assert.Contains("| 2026-12-14-bbbbbbb | schedule | AMD EPYC | 30.00 | 1.30 | 88.10 | 1.01 | 2.50 | Baseline |\n", history, StringComparison.Ordinal);
        Assert.Contains("| 2026-12-21-ccccccc | schedule | AMD EPYC | 20.00 | 1.00 | 88.10 | 1.01 | 1.50 | New series: SDK 10.0.404, runner ubuntu-24.04 |\n", history, StringComparison.Ordinal);
        Assert.Contains("At the baseline run, 2026-12-14-bbbbbbb, the cold build of VerificationGlue under the JIT took 2.50 times as long as that of the plain library. At the latest run, 2026-12-21-ccccccc, it took 1.50 times as long.", history, StringComparison.Ordinal);
        Assert.Contains("of commit `ccccccc333` on 2026-12-21.", Section(page, "## The run"), StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_run_gives_the_runner_the_pinned_sdk_and_the_machine_of_each_mode()
    {
        var page = Page(PageReport("0123456789", new DateOnly(2026, 12, 7), 30, "10.0.403"));

        var run = Section(page, "## The run");
        Assert.Contains("It ran on the GitHub-hosted runner `ubuntu-24.04`. The work folder pinned the .NET SDK 10.0.403 with roll forward off.", run, StringComparison.Ordinal);
        Assert.Contains("| the JIT | Ubuntu 24.04, X64 | ubuntu24 20261201.1 | AMD EPYC | 4 | 16.0 | 10.0.403 |\n", run, StringComparison.Ordinal);
        Assert.Contains("| Native AOT | Ubuntu 24.04, X64 | ubuntu24 20261201.1 | AMD EPYC | 4 | 16.0 | 10.0.403 |\n", run, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_options_take_a_reason_a_page_to_write_and_halves_to_join()
    {
        Assert.Equal("manual", Program.Options.Parse(["--compare"]).Reason);
        Assert.Equal("schedule", Program.Options.Parse(["--compare", "--reason", "schedule"]).Reason);
        Assert.Throws<ArgumentException>(() => Program.Options.Parse(["--compare", "--reason", "nightly"]));
        var page = Program.Options.Parse(["--page", "results", "--write", "comparison.md"]);
        Assert.Equal(("results", "comparison.md"), (page.Page, page.Write));
        Assert.Throws<ArgumentException>(() => Program.Options.Parse(["--page", "results"]));
        var join = Program.Options.Parse(["--join", "jit.json", "--join", "aot.json", "--store", "results"]);
        Assert.Equal(["jit.json", "aot.json"], join.Join);
        Assert.Equal("results", join.Store);
        Assert.Throws<ArgumentException>(() => Program.Options.Parse(["--join", "jit.json"]));
    }

    private static string Page(ComparisonReport report) => ComparisonPage.Write([new StoredRun("run", report)], Settings);

    /// <summary>The text of the part of the page under <paramref name="heading"/>, up to the next heading of the same level.</summary>
    private static string Section(string page, string heading)
    {
        var start = page.IndexOf(heading + "\n", StringComparison.Ordinal);
        Assert.True(start >= 0, $"The page has no {heading}.");
        var end = page.IndexOf("\n## ", start + heading.Length, StringComparison.Ordinal);
        return end < 0 ? page[start..] : page[start..(end + 1)];
    }

    private static ComparisonReport Half(ComparisonReport report, CompareMode mode) =>
        new(
            report.Size,
            report.Runs,
            report.Measured.Where(run => run.Mode == mode).ToArray(),
            report.Suites.Where(suite => suite.Mode == mode).ToArray(),
            report.Sizes.Where(size => size.Mode == mode).ToArray(),
            report.StoppedSteps.Where(step => step.Mode == mode).ToArray(),
            mode == Aot ? report.RuntimeIdentifier : null,
            report.Machines.Where(machine => machine.Key == mode).ToDictionary(),
            report.Commit,
            report.Date)
        {
            Failures = report.Failures.Where(failure => failure.Mode == mode).ToArray(),
            Reason = report.Reason,
            Runner = report.Runner,
            PinnedSdk = report.PinnedSdk,
        };

    /// <summary>
    /// A run of the plain library, xunit v3 and VerificationGlue in both modes, and NUnit under Native AOT only, where
    /// it is not supported. The cold build of VerificationGlue under the JIT takes <paramref name="coldBuild"/> seconds.
    /// </summary>
    private static ComparisonReport PageReport(string commit, DateOnly date, double coldBuild, string sdk)
    {
        var runs = Enum.GetValues<Measure>().ToDictionary(measure => measure, _ => 1);
        MeasureRun Run(string suite, CompareMode mode, Measure measure, double seconds) => new(suite, mode, measure, 1, [seconds]);
        MeasureRun[] measured =
        [
            Run("Plain", Jit, Measure.Restore, 1), Run("Plain", Jit, Measure.ColdBuild, 10), Run("Plain", Jit, Measure.EditBuild, 1), Run("Plain", Jit, Measure.EmptyColdBuild, 8),
            Run("XunitV3", Jit, Measure.Restore, 2), Run("XunitV3", Jit, Measure.ColdBuild, 20), Run("XunitV3", Jit, Measure.EditBuild, 2),
            Run("XunitV3", Jit, Measure.Discovery, 0.5), Run("XunitV3", Jit, Measure.Run, 1), Run("XunitV3", Jit, Measure.OneTest, 0.3), Run("XunitV3", Jit, Measure.EmptyColdBuild, 12),
            Run("VerificationGlue", Jit, Measure.Restore, 3), Run("VerificationGlue", Jit, Measure.ColdBuild, coldBuild), Run("VerificationGlue", Jit, Measure.EditBuild, 1.5),
            Run("VerificationGlue", Jit, Measure.Discovery, 0.4), Run("VerificationGlue", Jit, Measure.Run, 2), Run("VerificationGlue", Jit, Measure.OneTest, 0.2), Run("VerificationGlue", Jit, Measure.EmptyColdBuild, 10),
            Run("Plain", Aot, Measure.Restore, 1), Run("Plain", Aot, Measure.ColdBuild, 12), Run("Plain", Aot, Measure.EditBuild, 1),
            Run("XunitV3", Aot, Measure.Restore, 2), Run("XunitV3", Aot, Measure.ColdBuild, 25), Run("XunitV3", Aot, Measure.EditBuild, 2), Run("XunitV3", Aot, Measure.Publish, 60),
            Run("XunitV3", Aot, Measure.Discovery, 0.1), Run("XunitV3", Aot, Measure.Run, 0.2), Run("XunitV3", Aot, Measure.OneTest, 0.05),
            Run("VerificationGlue", Aot, Measure.Restore, 3), Run("VerificationGlue", Aot, Measure.ColdBuild, 35), Run("VerificationGlue", Aot, Measure.EditBuild, 2), Run("VerificationGlue", Aot, Measure.Publish, 50),
            Run("VerificationGlue", Aot, Measure.Discovery, 0.05), Run("VerificationGlue", Aot, Measure.Run, 0.1), Run("VerificationGlue", Aot, Measure.OneTest, 0.02),
        ];
        var none = new Dictionary<string, string>();
        SuiteRecord[] suites =
        [
            new("Plain", Jit, none, "abcdef1234", [], []),
            new("XunitV3", Jit, new Dictionary<string, string> { ["xunit.v3.mtp-v2"] = "4.0.4" }, "abcdef1234", ["-list", "tests"], ["-method", "Checks0.OrderTests1.Test16"]),
            new("VerificationGlue", Jit, new Dictionary<string, string> { ["VerificationGlue.Tests"] = "1.0.0" }, "abcdef1234", ["--list-tests"], ["--filter-uid", "Checks0.OrderTests1.Test16()"]),
            new("Plain", Aot, none, "abcdef1234", [], []),
            new("XunitV3", Aot, new Dictionary<string, string> { ["xunit.v3.aot.mtp-v2"] = "4.0.4" }, "abcdef1234", ["-list", "tests"], ["-method", "Checks0.OrderTests1.Test16"]),
            new("NUnit", Aot, none, "abcdef1234", ["--list-tests"], ["--filter-uid", "Checks0.OrderTests1.Test16"]) { NoNativeAot = "NUnit has no Native AOT mode." },
            new("VerificationGlue", Aot, new Dictionary<string, string> { ["VerificationGlue.Tests"] = "1.0.0" }, "abcdef1234", ["--list-tests"], ["--filter-uid", "Checks0.OrderTests1.Test16()"]),
        ];
        OutputSize[] sizes =
        [
            new("Plain", Jit, [100_000]),
            new("XunitV3", Jit, [3_000_000]),
            new("VerificationGlue", Jit, [2_000_000]),
            new("XunitV3", Aot, [12_000_000]),
            new("VerificationGlue", Aot, [10_000_000]),
        ];
        FailureOutput[] failures =
        [
            new("XunitV3", Jit, 9, "Assert.Equal(30, total);", "Assert.Equal() Failure: Values differ\nExpected: 30\nActual:   40\n   at Failing.FailingTests.Total() in <work>/XunitV3/Failing/Failing.cs:line 9\n"),
            new("XunitV3", Aot, 9, "Assert.Equal(30, total);", "Assert.Equal() Failure: Values differ\nExpected: 30\nActual:   40\n   at Failing.FailingTests.Total()\n"),
            new("VerificationGlue", Jit, 9, "total.Should().Be(30);", "failed Total\n  total.Should().Be(30)\n  Expected: 30\n  Actual: 40\n  at <work>/VerificationGlue/Failing/Failing.cs:line 9\n"),
            new("VerificationGlue", Aot, 9, "total.Should().Be(30);", "failed Total\n  total.Should().Be(30)\n  Expected: 30\n  Actual: 40\n"),
        ];
        var machine = new ComparisonMachine("Ubuntu 24.04", "X64", "AMD EPYC", 4, 16L * 1024 * 1024 * 1024, sdk) { Image = "ubuntu24 20261201.1" };
        return new ComparisonReport(new SuiteSize(1_000, 3), runs, measured, suites, sizes, [], "linux-x64", new Dictionary<CompareMode, ComparisonMachine> { [Jit] = machine, [Aot] = machine }, commit, date)
        {
            Failures = failures,
            Reason = "schedule",
            Runner = "ubuntu-24.04",
            PinnedSdk = sdk,
        };
    }

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VerificationGlue.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"No VerificationGlue.slnx above {AppContext.BaseDirectory}.");
    }
}
