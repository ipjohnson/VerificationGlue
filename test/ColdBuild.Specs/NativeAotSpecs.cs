namespace ColdBuild.Specs;

public class NativeAotSpecs
{
    private static readonly string Suites = Path.Combine(AppContext.BaseDirectory, "Suites");

    [VerifyTest]
    [Row("Plain", "<IsAotCompatible>true</IsAotCompatible>", "")]
    [Row("XunitV3", "<PublishAot>true</PublishAot>", "<PackageReference Include=\"xunit.v3.aot.mtp-v2\" Version=\"4.0.4\" />")]
    [Row("MSTest", "<PublishAot>true</PublishAot>", "<PackageReference Include=\"MSTest.SourceGeneration\" Version=\"4.5.3\" PrivateAssets=\"all\" />")]
    [Row("TUnit", "<PublishAot>true</PublishAot>", "<PackageReference Include=\"TUnit\" Version=\"1.90.6\" />")]
    [Row("VerificationGlue", "<PublishAot>true</PublishAot>", "<PackageReference Include=\"VerificationGlue.Tests\" Version=\"$VerificationGlueVersion$\" />")]
    public void Each_suite_that_supports_native_aot_has_a_project_file_for_it(string suite, string property, string package)
    {
        var template = SuiteTemplate.Load(Suites, suite);

        Assert.Null(template.NoNativeAot);
        Assert.Contains("    " + property + "\n  </PropertyGroup>", template.AotProject, StringComparison.Ordinal);
        Assert.Contains(package, template.AotProject, StringComparison.Ordinal);
        Assert.Equal(suite == "Plain" ? 0 : 1, template.AotProject!.Split("<PublishAot>").Length - 1);
    }

    [VerifyTest]
    public void NUnit_has_no_native_aot_project_and_gives_its_reason()
    {
        var template = SuiteTemplate.Load(Suites, "NUnit");

        Assert.Null(template.AotProject);
        Assert.StartsWith("NUnit 5.0.0 has no Native AOT mode.", template.NoNativeAot, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", template.NoNativeAot, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void PublishAot_goes_last_in_the_first_property_group_with_its_indent()
    {
        var project = "<Project Sdk=\"Microsoft.NET.Sdk\">\n\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n\n  <PropertyGroup>\n  </PropertyGroup>\n</Project>\n";

        Assert.Equal(
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n    <PublishAot>true</PublishAot>\n  </PropertyGroup>\n\n  <PropertyGroup>\n  </PropertyGroup>\n</Project>\n",
            SuiteTemplate.WithPublishAot("TUnit", project));
        var thrown = Assert.Throws<InvalidDataException>(() => SuiteTemplate.WithPublishAot("Broken", "<Project />\n"));
        Assert.Equal("Suites/Broken/Project.csproj has no property group to set PublishAot in.", thrown.Message);
    }

    [VerifyTest]
    public void A_suite_under_native_aot_is_written_with_its_aot_project_and_runs_its_published_binary()
    {
        var work = Directory.CreateTempSubdirectory("suites-").FullName;
        try
        {
            var writer = new SuiteWriter(SharedTexts.Load(Suites), "1.2.3");

            var checks = writer.Write(SuiteTemplate.Load(Suites, "VerificationGlue"), new SuiteSize(20, 2), work, "linux-x64")[0];

            var directory = Path.Combine(work, "VerificationGlue", "Checks0");
            var output = Path.Combine(directory, "bin", "Release", "net10.0", "linux-x64");
            var suffix = OperatingSystem.IsWindows() ? ".exe" : "";
            Assert.Contains("<PublishAot>true</PublishAot>", File.ReadAllText(checks.ProjectFile), StringComparison.Ordinal);
            Assert.Contains("Version=\"1.2.3\"", File.ReadAllText(checks.ProjectFile), StringComparison.Ordinal);
            Assert.Equal("linux-x64", checks.RuntimeIdentifier);
            Assert.Equal(["-r", "linux-x64"], checks.RuntimeArguments);
            Assert.Equal(Path.Combine(output, "Checks0.dll"), checks.Assembly);
            Assert.Equal(Path.Combine(output, "publish"), checks.PublishFolder);
            Assert.Equal(Path.Combine(output, "publish", "Checks0" + suffix), checks.Executable);
            Assert.Equal(Path.Combine(directory, "obj", "Release", "net10.0", "linux-x64", "native"), checks.NativeFolder);
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }

    [VerifyTest]
    public void A_suite_under_the_jit_runs_its_app_host()
    {
        var project = new SuiteProject("TUnit", SuiteProjectKind.Checks, "Checks0", Path.Combine("work", "TUnit", "Checks0", "Checks0.csproj"), 10, null);
        var output = Path.Combine("work", "TUnit", "Checks0", "bin", "Release", "net10.0");

        Assert.Equal(project.Host, project.Executable);
        Assert.Equal(Path.Combine(output, "Checks0" + (OperatingSystem.IsWindows() ? ".exe" : "")), project.Host);
        Assert.Empty(project.RuntimeArguments);
    }

    [VerifyTest]
    public void NUnit_cannot_be_written_under_native_aot()
    {
        var writer = new SuiteWriter(SharedTexts.Load(Suites), "1.2.3");

        var thrown = Assert.Throws<InvalidOperationException>(() => writer.Write(SuiteTemplate.Load(Suites, "NUnit"), new SuiteSize(10, 1), Path.GetTempPath(), "linux-x64"));

        Assert.StartsWith("Suites/NUnit has no Native AOT support: NUnit 5.0.0", thrown.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_size_of_the_output_leaves_out_symbol_files()
    {
        var folder = Directory.CreateTempSubdirectory("publish-").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "Checks0"), new byte[1000]);
            File.WriteAllBytes(Path.Combine(folder, "Checks0.pdb"), new byte[50]);
            File.WriteAllBytes(Path.Combine(folder, "Checks0.dbg"), new byte[60]);
            File.WriteAllBytes(Path.Combine(folder, "xunit.runner.json"), new byte[7]);
            Directory.CreateDirectory(Path.Combine(folder, "Checks0.dSYM", "Contents"));
            File.WriteAllBytes(Path.Combine(folder, "Checks0.dSYM", "Contents", "Info.plist"), new byte[300]);
            Directory.CreateDirectory(Path.Combine(folder, "fr"));
            File.WriteAllBytes(Path.Combine(folder, "fr", "Resources.dll"), new byte[20]);

            Assert.Equal(1027, ComparisonRun.FolderBytes(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [VerifyTest]
    public void A_step_over_its_limit_stops_and_gives_false()
    {
        var (sleep, sleepArgs) = OperatingSystem.IsWindows() ? ("ping", new[] { "-n", "60", "127.0.0.1" }) : ("sleep", new[] { "60" });
        Assert.False(Program.RunWithin(TimeSpan.FromSeconds(1), sleep, sleepArgs));
        Assert.True(Program.RunWithin(TimeSpan.FromMinutes(2), "dotnet", "--version"));
        Assert.Throws<InvalidOperationException>(() => Program.RunWithin(TimeSpan.FromMinutes(2), "dotnet", "no-such-command-of-the-cli"));
    }

    [VerifyTest]
    public void Compare_runs_both_modes_unless_jit_or_aot_names_one()
    {
        Assert.Equal([CompareMode.Jit, CompareMode.Aot], Program.Options.Parse(["--compare"]).CompareModes);
        Assert.Equal([CompareMode.Aot], Program.Options.Parse(["--compare", "--aot", "--tests", "30"]).CompareModes);
        Assert.Equal([CompareMode.Jit], Program.Options.Parse(["--jit", "--compare"]).CompareModes);
        Assert.Equal([CompareMode.Jit, CompareMode.Aot], Program.Options.Parse(["--compare", "--aot", "--jit"]).CompareModes);
        Assert.Equal(30, Program.Options.Parse(["--compare", "--aot", "--tests", "30"]).Tests);
        Assert.Equal(1, Program.Options.Parse(["--compare", "--repeat", "1"]).CompareRuns[Measure.Publish]);
        var thrown = Assert.Throws<ArgumentException>(() => Program.Options.Parse(["--aot"]));
        Assert.Equal("--jit and --aot choose the halves of --compare.", thrown.Message);
    }
}
