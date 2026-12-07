using System.Text.RegularExpressions;

namespace ColdBuild.Specs;

public class SuiteSpecs
{
    private static readonly string Suites = Path.Combine(AppContext.BaseDirectory, "Suites");

    [VerifyTest]
    public void The_default_size_is_10000_tests_in_three_assemblies_of_1002_classes()
    {
        var size = SuiteSize.Default;

        Assert.Equal([3_334, 3_333, 3_333], Enumerable.Range(0, size.Assemblies).Select(size.TestsIn));
        Assert.Equal([334, 334, 334], Enumerable.Range(0, size.Assemblies).Select(size.ClassesIn));
        Assert.Equal(1_002, size.Classes);
    }

    [VerifyTest]
    public void Every_suite_is_written_as_the_same_projects_of_the_same_tests()
    {
        var work = Directory.CreateTempSubdirectory("suites-").FullName;
        try
        {
            var writer = new SuiteWriter(SharedTexts.Load(Suites), "1.2.3");
            var size = new SuiteSize(25, 3);

            foreach (var name in SuiteTemplate.Names)
            {
                var projects = writer.Write(SuiteTemplate.Load(Suites, name), size, work);

                Assert.Equal(
                    [
                        ("Checks0", 9), ("Checks1", 8), ("Checks2", 8),
                        ("Empty0", 9), ("Empty1", 8), ("Empty2", 8),
                        ("Failing", 1), ("Breaks", 10),
                    ],
                    projects.Select(project => (project.Name, project.Tests)));
                foreach (var project in projects)
                {
                    Assert.Equal(Path.Combine(work, name, project.Name, project.Name + ".csproj"), project.ProjectFile);
                    Assert.True(File.Exists(project.ProjectFile));
                    var sources = Directory.GetFiles(project.Directory, "*.cs").Select(File.ReadAllText).ToArray();
                    Assert.Equal(project.Tests, sources.Sum(source => Regex.Count(source, @"public (async Task|void) \w+\(\)")));
                    Assert.DoesNotContain(sources, source => Regex.IsMatch(source, @"\$[A-Za-z]+\$"));
                }

                Assert.Equal(["Checks0.csproj", "Order.cs", "OrderTests0.cs"],FileNames(work, name, "Checks0").Where(file => file is not ("xunit.runner.json" or "MSTestSettings.cs")));
                Assert.Equal(["Empty0.csproj", "OrderTests0.cs"], FileNames(work, name, "Empty0").Where(file => file is not ("xunit.runner.json" or "MSTestSettings.cs")));
                Assert.Equal(["Failing.cs", "Failing.csproj", "Order.cs"], FileNames(work, name, "Failing").Where(file => file is not ("xunit.runner.json" or "MSTestSettings.cs")));
            }
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }

    [VerifyTest]
    [Row("Plain", "if (order.Id != 4) throw new InvalidOperationException();", "    public void Test3()")]
    [Row("XunitV3", "Assert.Equal(4, order.Id);", "    [Fact]\n    public void Test3()")]
    [Row("NUnit", "Assert.That(order.Id, Is.EqualTo(4));", "    [Test]\n    public void Test3()")]
    [Row("MSTest", "Assert.AreEqual(4, order.Id);", "    [TestMethod]\n    public void Test3()")]
    [Row("TUnit", "await Assert.That(order.Id).IsEqualTo(4);", "    [Test]\n    public async Task Test3()")]
    [Row("VerificationGlue", "order.Id.Should().Be(4);", "    [VerifyTest]\n    public void Test3()")]
    public void A_checks_test_has_the_shared_setup_and_ten_checks_in_the_framework_style(string suite, string idCheck, string signature)
    {
        var files = FilesOf(suite, SuiteProjectKind.Checks, "Checks0", 12);

        Assert.Equal(["Checks0.csproj", "Order.cs", "OrderTests0.cs", "OrderTests1.cs"], files.Keys.Where(file => file is not ("xunit.runner.json" or "MSTestSettings.cs")));
        var test = Method(files["OrderTests0.cs"], signature);
        Assert.StartsWith(
            $"{signature}\n    {{\n        var order = new Order(4, \"order3\", new[] {{ 1, 2, 3 }});\n        var count = order.Lines.Count;\n",
            test,
            StringComparison.Ordinal);
        Assert.Contains($"        {idCheck}\n", test, StringComparison.Ordinal);
        Assert.Equal(12, test.Split('\n').Count(line => line.StartsWith("        ", StringComparison.Ordinal)));
        Assert.Contains("namespace Checks0;", files["OrderTests0.cs"], StringComparison.Ordinal);
        Assert.Contains("class OrderTests0", files["OrderTests0.cs"], StringComparison.Ordinal);
        Assert.Contains("public void Test11()", files["OrderTests1.cs"].Replace("async Task", "void", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("total", string.Concat(files.Values), StringComparison.Ordinal);
    }

    [VerifyTest]
    [Row("Plain", "    public void Test11()\n    {\n    }")]
    [Row("XunitV3", "    [Fact]\n    public void Test11()\n    {\n    }")]
    [Row("NUnit", "    [Test]\n    public void Test11()\n    {\n    }")]
    [Row("MSTest", "    [TestMethod]\n    public void Test11()\n    {\n    }")]
    [Row("TUnit", "    [Test]\n    public void Test11()\n    {\n    }")]
    [Row("VerificationGlue", "    [VerifyTest]\n    public void Test11()\n    {\n    }")]
    public void An_empty_test_holds_only_the_method_and_its_attribute(string suite, string expected)
    {
        var files = FilesOf(suite, SuiteProjectKind.Empty, "Empty0", 12);

        Assert.Equal(["Empty0.csproj", "OrderTests0.cs", "OrderTests1.cs"], files.Keys.Where(file => file is not ("xunit.runner.json" or "MSTestSettings.cs")));
        Assert.Contains(expected, files["OrderTests1.cs"], StringComparison.Ordinal);
        Assert.Equal(suite == "MSTest", files["OrderTests1.cs"].Contains("[TestClass]", StringComparison.Ordinal));
    }

    [VerifyTest]
    [Row("Plain", "if (total != 30) throw new InvalidOperationException();")]
    [Row("XunitV3", "Assert.Equal(30, total);")]
    [Row("NUnit", "Assert.That(total, Is.EqualTo(30));")]
    [Row("MSTest", "Assert.AreEqual(30, total);")]
    [Row("TUnit", "await Assert.That(total).IsEqualTo(30);")]
    [Row("VerificationGlue", "total.Should().Be(30);")]
    public void The_failing_test_is_kept_apart_with_the_shared_setup_and_one_check(string suite, string check)
    {
        var work = Directory.CreateTempSubdirectory("suites-").FullName;
        try
        {
            var projects = new SuiteWriter(SharedTexts.Load(Suites), "1.2.3").Write(SuiteTemplate.Load(Suites, suite), new SuiteSize(3, 1), work);

            var failing = Assert.Single(projects, project => project.Kind == SuiteProjectKind.Failing);
            Assert.Equal(1, failing.Tests);
            var lines = File.ReadAllLines(Path.Combine(failing.Directory, SuiteWriter.FailingFile));
            Assert.Equal(new FailingCheck(Array.IndexOf(lines, "        " + check) + 1, check), failing.Check);
            Assert.Equal("        var order = new Order(1, \"order0\", new[] { 10, 30 });", lines[failing.Check!.Line - 3]);
            Assert.Equal("        var total = order.Lines[0] + order.Lines[1];", lines[failing.Check.Line - 2]);
            Assert.Contains("class FailingTests", string.Join('\n', lines), StringComparison.Ordinal);
            Assert.All(projects.Where(project => project.Kind != SuiteProjectKind.Failing), project => Assert.Null(project.Check));
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }

    [VerifyTest]
    [Row("Plain")]
    [Row("XunitV3")]
    [Row("NUnit")]
    [Row("MSTest")]
    [Row("TUnit")]
    [Row("VerificationGlue")]
    public void Each_break_test_has_the_setup_that_breaks_one_check_and_only_that_check(string suite)
    {
        var template = SuiteTemplate.Load(Suites, suite);
        var shared = SharedTexts.Load(Suites);
        var files = FilesOf(suite, SuiteProjectKind.Breaks, "Breaks", 10);

        var source = files["BreakTests.cs"];
        Assert.Contains("class BreakTests", source, StringComparison.Ordinal);
        Assert.Equal(10, shared.Breaks.Count);
        Assert.Equal(10, template.Checks.Count);
        for (var check = 0; check < 10; check++)
        {
            var method = Method(source, $" Break{check + 1}()");
            var body = method.Split('\n').Where(line => line.StartsWith("        ", StringComparison.Ordinal)).Select(line => line.Trim()).ToArray();
            var id = (check + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(
                [
                    shared.Breaks[check].Replace("$Id$", id, StringComparison.Ordinal).Replace("$Name$", $"order{check}", StringComparison.Ordinal),
                    template.Checks[check].Replace("$Id$", id, StringComparison.Ordinal).Replace("$Name$", $"order{check}", StringComparison.Ordinal),
                ],
                body);
        }
    }

    [VerifyTest]
    public void The_suites_check_the_same_ten_conditions_in_the_same_order()
    {
        var checks = SuiteTemplate.Names.ToDictionary(name => name, name => SuiteTemplate.Load(Suites, name).Checks);

        Assert.All(checks.Values, list => Assert.Equal(10, list.Count));
        string[] marks = ["order", "$Id$", "\"x\"", "count", "count <= 3 && order.Id >= 1", "\"$Name$\"", "\"order\"", "order.Name", "order.Lines[0] == 1 || order.Lines[1] == 2", "6"];
        for (var index = 0; index < marks.Length; index++)
        {
            Assert.All(checks, suite => Assert.Contains(marks[index], suite.Value[index], StringComparison.Ordinal));
        }
    }

    [VerifyTest]
    public void The_VerificationGlue_project_references_the_package_at_the_version_of_the_feed()
    {
        var files = FilesOf("VerificationGlue", SuiteProjectKind.Checks, "Checks0", 1);

        Assert.Contains("<PackageReference Include=\"VerificationGlue.Tests\" Version=\"1.2.3\" />", files["Checks0.csproj"], StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_feed_version_is_read_from_the_VerificationGlue_Tests_package()
    {
        var feed = Directory.CreateTempSubdirectory("feed-").FullName;
        try
        {
            foreach (var file in new[] { "VerificationGlue.0.9.0-dev.nupkg", "VerificationGlue.Tests.0.9.0-dev.nupkg", "VerificationGlue.Tests.0.9.0-dev.snupkg", "VerificationGlue.Tests.AspNetCore.0.9.0-dev.nupkg" })
            {
                File.WriteAllText(Path.Combine(feed, file), "");
            }

            Assert.Equal("0.9.0-dev", SuiteWriter.FeedVersion(feed));
            File.WriteAllText(Path.Combine(feed, "VerificationGlue.Tests.1.0.0.nupkg"), "");
            Assert.Throws<InvalidOperationException>(() => SuiteWriter.FeedVersion(feed));
        }
        finally
        {
            Directory.Delete(feed, recursive: true);
        }
    }

    [VerifyTest]
    public void The_work_NuGet_config_adds_the_feed_for_VerificationGlue_packages_and_a_package_folder()
    {
        var config = SuiteWriter.NuGetConfig(
            """
            <configuration>
              <packageSources>
                <clear />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
              <packageSourceMapping>
                <packageSource key="nuget.org">
                  <package pattern="*" />
                </packageSource>
              </packageSourceMapping>
            </configuration>
            """,
            "/feed",
            "/packages");

        Assert.Equal(
            """
            <configuration>
              <config>
                <add key="globalPackagesFolder" value="/packages" />
              </config>
              <packageSources>
                <clear />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                <add key="verificationglue" value="/feed" />
              </packageSources>
              <packageSourceMapping>
                <packageSource key="nuget.org">
                  <package pattern="*" />
                </packageSource>
                <packageSource key="verificationglue">
                  <package pattern="VerificationGlue" />
                  <package pattern="VerificationGlue.*" />
                </packageSource>
              </packageSourceMapping>
            </configuration>

            """,
            config.Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    [VerifyTest]
    public void Fill_indents_each_line_of_a_value_after_the_first_as_the_line_it_replaces()
    {
        var text = SuiteWriter.Fill("{\n    $Setup$\n    done($Id$);\n}", ("Setup", "var a = $Id$;\nvar b = 2;\n"), ("Id", "7"));

        Assert.Equal("{\n    var a = 7;\n    var b = 2;\n    done(7);\n}", text);
    }

    [VerifyTest]
    public void A_suite_folder_without_a_placeholder_fails_to_load()
    {
        var suites = Directory.CreateTempSubdirectory("suites-").FullName;
        try
        {
            var folder = Path.Combine(suites, "Broken");
            Directory.CreateDirectory(folder);
            foreach (var file in Directory.GetFiles(Path.Combine(Suites, "XunitV3")))
            {
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            }

            File.WriteAllText(Path.Combine(folder, "Test.cs"), "    [Fact]\n    public void $Test$()\n    {\n        $Checks$\n    }\n");

            var thrown = Assert.Throws<InvalidDataException>(() => SuiteTemplate.Load(suites, "Broken"));
            Assert.Equal("Suites/Broken/Test.cs has no $Setup$.", thrown.Message);
        }
        finally
        {
            Directory.Delete(suites, recursive: true);
        }
    }

    [VerifyTest]
    public void A_suite_with_a_check_more_or_less_than_the_breaks_fails_to_write()
    {
        var template = SuiteTemplate.Load(Suites, "XunitV3") with { Checks = ["Assert.NotNull(order);"] };

        var thrown = Assert.Throws<InvalidDataException>(() => new SuiteWriter(SharedTexts.Load(Suites), "1.2.3").Write(template, new SuiteSize(1, 1), Path.GetTempPath()));

        Assert.Equal("Suites/XunitV3/Checks.txt has 1 checks, and Suites/Shared/Breaks.txt breaks 10.", thrown.Message);
    }

    [VerifyTest]
    public void The_check_reads_the_counts_of_the_xunit_summary_and_of_the_testing_platform_summary()
    {
        var xunit = "\e[37m=== TEST EXECUTION SUMMARY ===\n\e[0m\e[37m   Failing  Total: 1, Errors: 0, Failed: 1, Skipped: 0, Not Run: 0, Time: 1.899s\n\e[0m\e[0m";
        var platform = """
            SUMMARY 10 tests: 10 failed, 0 flaky, 0 passed, 0 skipped

            Test run summary: Failed! - /work/VerificationGlue/Breaks/bin/Release/net10.0/Breaks.dll (net10.0|arm64)
              total: 10
              failed: 10
              succeeded: 0
              skipped: 0
              duration: 902ms
            """;

        Assert.Equal(new RunCounts(1, 1), ComparisonSuites.ParseCounts(xunit));
        Assert.Equal(new RunCounts(10, 10), ComparisonSuites.ParseCounts(platform));
        Assert.Null(ComparisonSuites.ParseCounts("Unhandled exception."));
    }

    [VerifyTest]
    public void The_check_expects_every_test_of_the_failing_and_break_projects_to_fail_and_no_other()
    {
        Assert.Equal(
            [new RunCounts(9, 0), new RunCounts(9, 0), new RunCounts(1, 1), new RunCounts(10, 10)],
            new[] { SuiteProjectKind.Checks, SuiteProjectKind.Empty, SuiteProjectKind.Failing, SuiteProjectKind.Breaks }
                .Select(kind => ComparisonSuites.Expected(new SuiteProject("XunitV3", kind, kind.ToString(), "/work/p.csproj", kind switch { SuiteProjectKind.Failing => 1, SuiteProjectKind.Breaks => 10, _ => 9 }, null))));
    }

    private static Dictionary<string, string> FilesOf(string suite, SuiteProjectKind kind, string name, int tests) =>
        new SuiteWriter(SharedTexts.Load(Suites), "1.2.3").Files(SuiteTemplate.Load(Suites, suite), kind, name, tests)
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToDictionary(file => file.Path, file => file.Text);

    private static string[] FileNames(string work, string suite, string project) =>
        Directory.GetFiles(Path.Combine(work, suite, project)).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray()!;

    /// <summary>The text of the method that starts with <paramref name="start"/>, up to its closing brace.</summary>
    private static string Method(string file, string start)
    {
        var from = file.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, $"No method starts with {start}.");
        var end = file.IndexOf("\n    }", from, StringComparison.Ordinal);
        return file[from..end] + "\n";
    }
}
