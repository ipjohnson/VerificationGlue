using System.Text.Json;

namespace ColdBuild.Specs;

public class ComparisonSpecs
{
    private static readonly string Suites = Path.Combine(AppContext.BaseDirectory, "Suites");

    [VerifyTest]
    public void Each_measure_has_the_runs_of_the_design()
    {
        Assert.Equal(
            [(Measure.Restore, 3), (Measure.ColdBuild, 3), (Measure.EditBuild, 5), (Measure.Publish, 3), (Measure.Discovery, 10), (Measure.Run, 10), (Measure.OneTest, 10), (Measure.EmptyColdBuild, 3)],
            Enum.GetValues<Measure>().Select(measure => (measure, ComparisonRun.DefaultRuns[measure])));
        Assert.Equal(TimeSpan.FromMinutes(30), ComparisonRun.PublishLimit);
    }

    [VerifyTest]
    public void Publish_is_a_measure_under_native_aot_only()
    {
        Assert.Equal([Measure.Restore, Measure.ColdBuild, Measure.EditBuild, Measure.Discovery, Measure.Run, Measure.OneTest], ComparisonReport.MeasuresOf(CompareMode.Jit));
        Assert.Equal([Measure.Restore, Measure.ColdBuild, Measure.EditBuild, Measure.Publish, Measure.Discovery, Measure.Run, Measure.OneTest], ComparisonReport.MeasuresOf(CompareMode.Aot));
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

        Assert.Equal(11, report.Median("Plain", CompareMode.Jit, Measure.ColdBuild));
        Assert.Equal(25, report.Median("XunitV3", CompareMode.Jit, Measure.ColdBuild));
        Assert.Equal(1.5, report.Median("XunitV3", CompareMode.Jit, Measure.EditBuild));
        Assert.Null(report.Median("Plain", CompareMode.Jit, Measure.Discovery));
        Assert.Equal(2.27, report.ColdBuildRatioToPlain("XunitV3", CompareMode.Jit));
        Assert.Equal(3_000_000, report.OutputBytes("XunitV3", CompareMode.Jit));
        var markdown = Page(report);
        var jit = markdown[markdown.IndexOf("### Under the JIT\n\n", StringComparison.Ordinal)..markdown.IndexOf("### Under Native AOT", StringComparison.Ordinal)];
        Assert.Contains("| Suite | Restore | Cold build | Build after an edit to one test | Size of the output (MB) | Discovery | Run of the whole suite | Run of one test by ID | Cold build, ratio to plain |\n|---|---:|---:|---:|---:|---:|---:|---:|---:|\n", jit, StringComparison.Ordinal);
        Assert.Contains("| Plain library | 2.00 | 11.00 | 1.00 | 0.10 | no runner | no runner | no runner | 1.00 |\n", jit, StringComparison.Ordinal);
        Assert.Contains("| xunit v3 | 3.00 | 25.00 | 1.50 | 3.00 | 0.40 | 0.90 | 0.30 | 2.27 |\n", jit, StringComparison.Ordinal);
        Assert.Contains("| Build after an edit to one test | 2 |", jit, StringComparison.Ordinal);
        Assert.Contains("| Size of the output (MB) | 1 | `bin/Release/net10.0` of each assembly", jit, StringComparison.Ordinal);
        Assert.DoesNotContain("| Publish |", jit, StringComparison.Ordinal);
        Assert.Contains("| xunit v3 | Microsoft.Testing.Platform 2.0.2, xunit.v3.mtp-v2 4.0.4 | `-list tests` | `-method Checks0.OrderTests16.Test166` | `abcdef1` |\n", jit, StringComparison.Ordinal);
        Assert.Contains("| Plain library |  |  |  | `abcdef1` |\n", jit, StringComparison.Ordinal);
        Assert.Contains("1,000 tests with 10 checks each, in 102 classes and 3 assemblies", jit, StringComparison.Ordinal);
        Assert.Contains("of commit `0123456` on 2026-12-07.", markdown, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_native_aot_table_has_the_publish_the_published_size_and_the_reason_a_framework_is_not_supported()
    {
        var markdown = Page(Report());

        var aot = markdown[markdown.IndexOf("### Under Native AOT", StringComparison.Ordinal)..markdown.IndexOf("## The cold build with empty bodies", StringComparison.Ordinal)];
        Assert.Contains("Each suite builds and publishes for `linux-x64`, and discovery and the runs call the published binary.", aot, StringComparison.Ordinal);
        Assert.Contains("| Suite | Restore | Cold build | Build after an edit to one test | Publish | Size of the output (MB) | Discovery | Run of the whole suite | Run of one test by ID | Cold build, ratio to plain |\n", aot, StringComparison.Ordinal);
        Assert.Contains("| Plain library | 3.00 | 20.00 | 2.00 | no runner | no runner | no runner | no runner | no runner | 1.00 |\n", aot, StringComparison.Ordinal);
        Assert.Contains("| xunit v3 | 4.00 | 40.00 | 3.00 | 61.00 | 12.50 | 0.10 | 0.20 | 0.05 | 2.00 |\n", aot, StringComparison.Ordinal);
        Assert.Contains("| NUnit | not supported | not supported | not supported | not supported | not supported | not supported | not supported | not supported |  |\n", aot, StringComparison.Ordinal);
        Assert.Contains("| MSTest | 4.00 | 30.00 | 3.00 | over 30 min | no binary | no binary | no binary | no binary | 1.50 |\n", aot, StringComparison.Ordinal);
        Assert.Contains("\nNUnit is not supported under Native AOT. NUnit has no Native AOT mode.\n", aot, StringComparison.Ordinal);
        Assert.Contains("| Publish | 3 | `dotnet publish -c Release -r <runtime> --no-build --disable-build-servers` of each assembly after the cold build, with its native code and publish folder deleted, summed. A publish over 30 minutes stops and is not repeated |\n", aot, StringComparison.Ordinal);
        Assert.Contains("| Discovery | 1 | The published binary with the arguments of the suite's `ListTests.txt`", aot, StringComparison.Ordinal);
        Assert.Contains("| xunit v3 | Microsoft.Testing.Platform 2.0.2, xunit.v3.aot.mtp-v2 4.0.4 |", aot, StringComparison.Ordinal);
        Assert.Contains("| NUnit |  | `--list-tests` |", aot, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_results_file_holds_the_settings_the_machine_and_each_run_of_each_measure_in_each_mode()
    {
        using var document = JsonDocument.Parse(Report().ToJson());
        var root = document.RootElement;

        Assert.Equal(1, root.GetProperty("SchemaVersion").GetInt32());
        Assert.Equal("2026-12-07", root.GetProperty("Date").GetString());
        Assert.Equal(["jit", "aot"], root.GetProperty("Modes").EnumerateArray().Select(mode => mode.GetString()));
        Assert.Equal("linux-x64", root.GetProperty("RuntimeIdentifier").GetString());
        Assert.Equal(1_000, root.GetProperty("Settings").GetProperty("Tests").GetInt32());
        Assert.Equal(2, root.GetProperty("Settings").GetProperty("Runs").GetProperty("EditBuild").GetInt32());
        Assert.Equal(3, root.GetProperty("Settings").GetProperty("Runs").GetProperty("Publish").GetInt32());
        Assert.Equal(30, root.GetProperty("Settings").GetProperty("PublishLimitMinutes").GetDouble());
        Assert.Equal("10.0.403", root.GetProperty("Machines").GetProperty("jit").GetProperty("Sdk").GetString());
        Assert.Equal("Ubuntu 24.04", root.GetProperty("Machines").GetProperty("aot").GetProperty("Os").GetString());
        Assert.Equal("schedule", root.GetProperty("Reason").GetString());
        Assert.Equal("ubuntu-24.04", root.GetProperty("Runner").GetString());
        Assert.Equal("10.0.403", root.GetProperty("PinnedSdk").GetString());
        Assert.Equal(["Plain", "XunitV3", "NUnit", "MSTest"], root.GetProperty("Suites").EnumerateArray().Select(suite => suite.GetProperty("Suite").GetString()));
        var plain = root.GetProperty("Suites")[0];
        Assert.Equal("Plain library", plain.GetProperty("Name").GetString());
        Assert.Equal(["Restore", "ColdBuild", "EditBuild"], plain.GetProperty("Modes")[0].GetProperty("Measures").EnumerateArray().Select(measure => measure.GetProperty("Measure").GetString()));
        var xunit = root.GetProperty("Suites")[1];
        var xunitJit = xunit.GetProperty("Modes")[0];
        Assert.Equal("jit", xunitJit.GetProperty("Mode").GetString());
        Assert.Equal(2.27, xunitJit.GetProperty("ColdBuildRatioToPlain").GetDouble());
        var coldBuild = xunitJit.GetProperty("Measures")[1];
        Assert.Equal(25, coldBuild.GetProperty("MedianSeconds").GetDouble());
        Assert.Equal([12.0, 13.0], coldBuild.GetProperty("Runs")[1].GetProperty("Seconds").EnumerateArray().Select(value => value.GetDouble()));
        Assert.Equal(25, coldBuild.GetProperty("Runs")[1].GetProperty("TotalSeconds").GetDouble());
        var xunitAot = xunit.GetProperty("Modes")[1];
        Assert.Equal("aot", xunitAot.GetProperty("Mode").GetString());
        Assert.Equal(12_500_000, xunitAot.GetProperty("OutputBytes").GetProperty("TotalBytes").GetInt64());
        Assert.Equal("4.0.4", xunitAot.GetProperty("Packages").GetProperty("xunit.v3.aot.mtp-v2").GetString());
        Assert.Equal(
            ["Restore", "ColdBuild", "EditBuild", "Publish", "Discovery", "Run", "OneTest"],
            xunitAot.GetProperty("Measures").EnumerateArray().Select(measure => measure.GetProperty("Measure").GetString()));
        var nunitAot = root.GetProperty("Suites")[2].GetProperty("Modes")[0];
        Assert.Equal("aot", nunitAot.GetProperty("Mode").GetString());
        Assert.Equal("NUnit has no Native AOT mode.", nunitAot.GetProperty("NoNativeAot").GetString());
        Assert.Equal(0, nunitAot.GetProperty("Measures").GetArrayLength());
        var mstestAot = root.GetProperty("Suites")[3].GetProperty("Modes")[0];
        var mstestPublish = mstestAot.GetProperty("Measures")[3];
        Assert.Equal("Publish", mstestPublish.GetProperty("Measure").GetString());
        Assert.True(mstestPublish.GetProperty("Stopped").GetBoolean());
        Assert.Equal(JsonValueKind.Null, mstestPublish.GetProperty("MedianSeconds").ValueKind);
        Assert.Equal(JsonValueKind.Null, mstestAot.GetProperty("OutputBytes").ValueKind);
    }

    internal static string Page(ComparisonReport report) =>
        ComparisonPage.Write([new StoredRun(null, report)], new ComparisonSettings("10.0.403", "ubuntu-24.04", null));

    internal static ComparisonReport Report()
    {
        var runs = new Dictionary<Measure, int>
        {
            [Measure.Restore] = 1,
            [Measure.ColdBuild] = 3,
            [Measure.EditBuild] = 2,
            [Measure.Publish] = 3,
            [Measure.Discovery] = 1,
            [Measure.Run] = 1,
            [Measure.OneTest] = 1,
            [Measure.EmptyColdBuild] = 1,
        };
        const CompareMode Jit = CompareMode.Jit;
        const CompareMode Aot = CompareMode.Aot;
        MeasureRun[] measured =
        [
            new("Plain", Jit, Measure.Restore, 1, [1, 1]),
            new("Plain", Jit, Measure.ColdBuild, 1, [5, 5]),
            new("Plain", Jit, Measure.ColdBuild, 2, [6, 5]),
            new("Plain", Jit, Measure.ColdBuild, 3, [6, 6]),
            new("Plain", Jit, Measure.EditBuild, 1, [1]),
            new("Plain", Jit, Measure.EditBuild, 2, [1]),
            new("XunitV3", Jit, Measure.Restore, 1, [1, 2]),
            new("XunitV3", Jit, Measure.ColdBuild, 1, [30, 30]),
            new("XunitV3", Jit, Measure.ColdBuild, 2, [12, 13]),
            new("XunitV3", Jit, Measure.ColdBuild, 3, [10, 10]),
            new("XunitV3", Jit, Measure.EditBuild, 1, [1]),
            new("XunitV3", Jit, Measure.EditBuild, 2, [2]),
            new("XunitV3", Jit, Measure.Discovery, 1, [0.2, 0.2]),
            new("XunitV3", Jit, Measure.Run, 1, [0.5, 0.4]),
            new("XunitV3", Jit, Measure.OneTest, 1, [0.3]),
            new("Plain", Aot, Measure.Restore, 1, [1, 2]),
            new("Plain", Aot, Measure.ColdBuild, 1, [10, 10]),
            new("Plain", Aot, Measure.EditBuild, 1, [2]),
            new("XunitV3", Aot, Measure.Restore, 1, [2, 2]),
            new("XunitV3", Aot, Measure.ColdBuild, 1, [20, 20]),
            new("XunitV3", Aot, Measure.EditBuild, 1, [3]),
            new("XunitV3", Aot, Measure.Publish, 1, [30, 31]),
            new("XunitV3", Aot, Measure.Discovery, 1, [0.05, 0.05]),
            new("XunitV3", Aot, Measure.Run, 1, [0.1, 0.1]),
            new("XunitV3", Aot, Measure.OneTest, 1, [0.05]),
            new("MSTest", Aot, Measure.Restore, 1, [2, 2]),
            new("MSTest", Aot, Measure.ColdBuild, 1, [15, 15]),
            new("MSTest", Aot, Measure.EditBuild, 1, [3]),
        ];
        var xunitPackages = new SortedDictionary<string, string>(StringComparer.Ordinal) { ["xunit.v3.mtp-v2"] = "4.0.4", ["Microsoft.Testing.Platform"] = "2.0.2" };
        var xunitAotPackages = new SortedDictionary<string, string>(StringComparer.Ordinal) { ["xunit.v3.aot.mtp-v2"] = "4.0.4", ["Microsoft.Testing.Platform"] = "2.0.2" };
        SuiteRecord[] suites =
        [
            new("Plain", Jit, new Dictionary<string, string>(), "abcdef1234", [], []),
            new("XunitV3", Jit, xunitPackages, "abcdef1234", ["-list", "tests"], ["-method", "Checks0.OrderTests16.Test166"]),
            new("Plain", Aot, new Dictionary<string, string>(), "abcdef1234", [], []),
            new("XunitV3", Aot, xunitAotPackages, "abcdef1234", ["-list", "tests"], ["-method", "Checks0.OrderTests16.Test166"]),
            new("NUnit", Aot, new Dictionary<string, string>(), "abcdef1234", ["--list-tests"], ["--filter-uid", "Checks0.OrderTests16.Test166"]) { NoNativeAot = "NUnit has no Native AOT mode." },
            new("MSTest", Aot, new Dictionary<string, string>(), "abcdef1234", ["--list-tests"], ["--filter-uid", "Checks0.OrderTests16.Test166"]),
        ];
        OutputSize[] sizes =
        [
            new("Plain", Jit, [50_000, 50_000]),
            new("XunitV3", Jit, [1_500_000, 1_500_000]),
            new("XunitV3", Aot, [6_000_000, 6_500_000]),
        ];
        var machine = new ComparisonMachine("Ubuntu 24.04", "X64", "AMD EPYC", 4, 16L * 1024 * 1024 * 1024, "10.0.403") { Image = "ubuntu24 20261201.1" };
        var machines = new Dictionary<CompareMode, ComparisonMachine> { [Jit] = machine, [Aot] = machine };
        return new ComparisonReport(new SuiteSize(1_000, 3), runs, measured, suites, sizes, [new("MSTest", Aot, Measure.Publish)], "linux-x64", machines, "0123456", new DateOnly(2026, 12, 7))
        {
            Reason = "schedule",
            Runner = "ubuntu-24.04",
            PinnedSdk = "10.0.403",
        };
    }
}
