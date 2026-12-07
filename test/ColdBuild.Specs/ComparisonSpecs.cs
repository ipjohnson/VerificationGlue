using System.Text.Json;

namespace ColdBuild.Specs;

public class ComparisonSpecs
{
    private static readonly string Suites = Path.Combine(AppContext.BaseDirectory, "Suites");

    [VerifyTest]
    public void Each_measure_has_the_runs_of_the_design()
    {
        Assert.Equal(
            [(Measure.Restore, 3), (Measure.ColdBuild, 3), (Measure.EditBuild, 5), (Measure.Discovery, 10), (Measure.Run, 10), (Measure.OneTest, 10)],
            Enum.GetValues<Measure>().Select(measure => (measure, ComparisonRun.DefaultRuns[measure])));
    }

    [VerifyTest]
    public void Each_run_turns_the_order_of_the_suites_one_place_further()
    {
        string[] suites = ["A", "B", "C"];

        Assert.Equal(["A", "B", "C"], ComparisonRun.Rotate(suites, 0));
        Assert.Equal(["B", "C", "A"], ComparisonRun.Rotate(suites, 1));
        Assert.Equal(["A", "B", "C"], ComparisonRun.Rotate(suites, 3));
    }

    [VerifyTest]
    [Row("Plain")]
    [Row("XunitV3")]
    [Row("NUnit")]
    [Row("MSTest")]
    [Row("TUnit")]
    [Row("VerificationGlue")]
    public void The_edit_changes_the_x_of_check_3_in_one_test_only(string suite)
    {
        var template = SuiteTemplate.Load(Suites, suite);
        var source = new SuiteWriter(SharedTexts.Load(Suites), "1.2.3").Files(template, SuiteProjectKind.Checks, "Checks0", 10)
            .Single(file => file.Path == "OrderTests0.cs").Text;

        var edited = ComparisonRun.EditCheck(source, "Test3", "\"edit3\"");

        Assert.Equal(10, source.Split("\"x\"").Length - 1);
        Assert.Equal(9, edited.Split("\"x\"").Length - 1);
        Assert.Equal(source.Length + "edit3".Length - 1, edited.Length);
        var check = template.Checks[2].Replace("\"x\"", "\"edit3\"", StringComparison.Ordinal);
        var test3 = edited[edited.IndexOf(" Test3()", StringComparison.Ordinal)..edited.IndexOf(" Test4()", StringComparison.Ordinal)];
        Assert.Contains("        " + check + "\n", test3, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void An_edit_of_a_test_with_no_x_fails()
    {
        var source = "    public void Test1()\n    {\n        Check(\"edit1\");\n    }\n\n    public void Test2()\n    {\n        Check(\"x\");\n    }\n";

        var thrown = Assert.Throws<InvalidDataException>(() => ComparisonRun.EditCheck(source, "Test1", "\"edit9\""));

        Assert.Equal("Test1 has no \"x\" to edit.", thrown.Message);
        Assert.Throws<InvalidDataException>(() => ComparisonRun.EditCheck(source, "Test7", "\"edit9\""));
    }

    [VerifyTest]
    [Row("Plain", "", "")]
    [Row("XunitV3", "-list|tests", "-method|Checks0.OrderTests166.Test1667")]
    [Row("NUnit", "--list-tests", "--filter-uid|Checks0.OrderTests166.Test1667")]
    [Row("MSTest", "--list-tests", "--filter-uid|Checks0.OrderTests166.Test1667")]
    [Row("TUnit", "--list-tests", "--filter-uid|Checks0.OrderTests166.1.1.Test1667.1.1.0")]
    [Row("VerificationGlue", "--list-tests", "--filter-uid|Checks0.OrderTests166.Test1667()")]
    public void Each_suite_with_an_executable_names_the_arguments_that_list_its_tests_and_run_one(string suite, string listTests, string oneTest)
    {
        var template = SuiteTemplate.Load(Suites, suite);

        Assert.Equal(listTests, string.Join('|', template.ListTests));
        Assert.Equal(oneTest, string.Join('|', template.OneTestArguments("Checks0", SuiteSize.Default.TestsIn(0) / 2)));
    }

    [VerifyTest]
    public void The_listed_tests_are_counted_from_the_testing_platform_summary_or_from_the_names_xunit_lists()
    {
        var platform = "  Test8\n  Test9\n\nTest discovery summary: found 3334 test(s) - /work/Checks0.dll (net10.0|x64)\n  duration: 1s 013ms\n";
        var xunit = "Checks0.OrderTests0.Test0\nChecks0.OrderTests0.Test1\r\nChecks0.OrderTests1.Test10\nChecks1.OrderTests0.Test0\n";

        Assert.Equal(3334, ComparisonRun.ListedTests(platform, "Checks0"));
        Assert.Equal(3, ComparisonRun.ListedTests(xunit, "Checks0"));
        Assert.Equal(0, ComparisonRun.ListedTests("error: unknown option: --list-tests", "Checks0"));
    }

    [VerifyTest]
    public void The_resolved_packages_are_the_project_references_and_the_testing_platform()
    {
        var assets = """
            {
              "libraries": {
                "Microsoft.Testing.Platform/2.0.2": { "type": "package" },
                "Microsoft.Testing.Extensions.TrxReport/2.0.2": { "type": "package" },
                "TUnit/1.90.6": { "type": "package" },
                "TUnit.Core/1.90.6": { "type": "package" },
                "Order/1.0.0": { "type": "project" }
              },
              "project": {
                "frameworks": {
                  "net10.0": {
                    "dependencies": {
                      "TUnit": { "target": "Package", "version": "[1.90.6, )" }
                    }
                  }
                }
              }
            }
            """;

        Assert.Equal(
            [new("Microsoft.Testing.Platform", "2.0.2"), new KeyValuePair<string, string>("TUnit", "1.90.6")],
            ComparisonRun.ResolvedPackages(assets));
    }

    [VerifyTest]
    public void The_report_gives_the_median_of_each_measure_and_no_runner_for_the_plain_library()
    {
        var report = Report();

        Assert.Equal(11, report.Median("Plain", Measure.ColdBuild));
        Assert.Equal(25, report.Median("XunitV3", Measure.ColdBuild));
        Assert.Equal(1.5, report.Median("XunitV3", Measure.EditBuild));
        Assert.Null(report.Median("Plain", Measure.Discovery));
        Assert.Equal(2.27, report.ColdBuildRatioToPlain("XunitV3"));
        var markdown = report.ToMarkdown();
        Assert.Contains("| Suite | Restore | Cold build | Build after an edit to one test | Discovery | Run of the whole suite | Run of one test by ID | Cold build, ratio to plain |\n|---|---:|---:|---:|---:|---:|---:|---:|\n", markdown, StringComparison.Ordinal);
        Assert.Contains("| Plain library | 2.00 | 11.00 | 1.00 | no runner | no runner | no runner | 1.00 |\n", markdown, StringComparison.Ordinal);
        Assert.Contains("| xunit v3 | 3.00 | 25.00 | 1.50 | 0.40 | 0.90 | 0.30 | 2.27 |\n", markdown, StringComparison.Ordinal);
        Assert.Contains("| Build after an edit to one test | 2 |", markdown, StringComparison.Ordinal);
        Assert.Contains("| xunit v3 | Microsoft.Testing.Platform 2.0.2, xunit.v3.mtp-v2 4.0.4 | `-list tests` | `-method Checks0.OrderTests16.Test166` | `abcdef1` |\n", markdown, StringComparison.Ordinal);
        Assert.Contains("| Plain library |  |  |  | `abcdef1` |\n", markdown, StringComparison.Ordinal);
        Assert.Contains("1,000 tests with 10 checks each, in 102 classes and 3 assemblies", markdown, StringComparison.Ordinal);
        Assert.Contains("Commit: `0123456`. Date: 2026-12-07.", markdown, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_results_file_holds_the_settings_the_machine_and_each_run_of_each_measure()
    {
        using var document = JsonDocument.Parse(Report().ToJson());
        var root = document.RootElement;

        Assert.Equal(1, root.GetProperty("SchemaVersion").GetInt32());
        Assert.Equal("2026-12-07", root.GetProperty("Date").GetString());
        Assert.Equal("jit", root.GetProperty("Mode").GetString());
        Assert.Equal(1_000, root.GetProperty("Settings").GetProperty("Tests").GetInt32());
        Assert.Equal(2, root.GetProperty("Settings").GetProperty("Runs").GetProperty("EditBuild").GetInt32());
        Assert.Equal("10.0.403", root.GetProperty("Machine").GetProperty("Sdk").GetString());
        var plain = root.GetProperty("Suites")[0];
        Assert.Equal("Plain library", plain.GetProperty("Name").GetString());
        Assert.Equal(["Restore", "ColdBuild", "EditBuild"], plain.GetProperty("Measures").EnumerateArray().Select(measure => measure.GetProperty("Measure").GetString()));
        var xunit = root.GetProperty("Suites")[1];
        Assert.Equal(2.27, xunit.GetProperty("ColdBuildRatioToPlain").GetDouble());
        var coldBuild = xunit.GetProperty("Measures")[1];
        Assert.Equal(25, coldBuild.GetProperty("MedianSeconds").GetDouble());
        Assert.Equal([12.0, 13.0], coldBuild.GetProperty("Runs")[1].GetProperty("Seconds").EnumerateArray().Select(value => value.GetDouble()));
        Assert.Equal(25, coldBuild.GetProperty("Runs")[1].GetProperty("TotalSeconds").GetDouble());
    }

    private static ComparisonReport Report()
    {
        var runs = new Dictionary<Measure, int>
        {
            [Measure.Restore] = 1,
            [Measure.ColdBuild] = 3,
            [Measure.EditBuild] = 2,
            [Measure.Discovery] = 1,
            [Measure.Run] = 1,
            [Measure.OneTest] = 1,
        };
        MeasureRun[] measured =
        [
            new("Plain", Measure.Restore, 1, [1, 1]),
            new("Plain", Measure.ColdBuild, 1, [5, 5]),
            new("Plain", Measure.ColdBuild, 2, [6, 5]),
            new("Plain", Measure.ColdBuild, 3, [6, 6]),
            new("Plain", Measure.EditBuild, 1, [1]),
            new("Plain", Measure.EditBuild, 2, [1]),
            new("XunitV3", Measure.Restore, 1, [1, 2]),
            new("XunitV3", Measure.ColdBuild, 1, [30, 30]),
            new("XunitV3", Measure.ColdBuild, 2, [12, 13]),
            new("XunitV3", Measure.ColdBuild, 3, [10, 10]),
            new("XunitV3", Measure.EditBuild, 1, [1]),
            new("XunitV3", Measure.EditBuild, 2, [2]),
            new("XunitV3", Measure.Discovery, 1, [0.2, 0.2]),
            new("XunitV3", Measure.Run, 1, [0.5, 0.4]),
            new("XunitV3", Measure.OneTest, 1, [0.3]),
        ];
        SuiteRecord[] suites =
        [
            new("Plain", new Dictionary<string, string>(), "abcdef1234", [], []),
            new("XunitV3", new SortedDictionary<string, string>(StringComparer.Ordinal) { ["xunit.v3.mtp-v2"] = "4.0.4", ["Microsoft.Testing.Platform"] = "2.0.2" }, "abcdef1234", ["-list", "tests"], ["-method", "Checks0.OrderTests16.Test166"]),
        ];
        var machine = new ComparisonMachine("Ubuntu 24.04", "X64", "AMD EPYC", 4, 16L * 1024 * 1024 * 1024, "10.0.403");
        return new ComparisonReport(new SuiteSize(1_000, 3), runs, measured, suites, machine, "0123456", new DateOnly(2026, 12, 7));
    }
}
