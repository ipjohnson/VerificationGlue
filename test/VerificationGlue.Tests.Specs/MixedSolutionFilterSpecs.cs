using System.Text.RegularExpressions;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// <c>dotnet test --filter</c> over a solution of samples/MigrateFromXunit/Before, which runs on xunit.v3,
/// and samples/MigrateFromXunit/After, which runs on VerificationGlue.Tests. Both have the same classes,
/// methods and traits, so the same filter selects the same tests in both.
/// </summary>
public sealed class MixedSolutionFilterSpecs : IDisposable
{
    private static readonly Lazy<bool> Built = new(Build, LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly string Samples = Path.Combine(Fixture.RepositoryRoot, "samples", "MigrateFromXunit");

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("vg-mixed-");

    private string Solution => Path.Combine(_directory.FullName, "Mixed.slnx");

    public MixedSolutionFilterSpecs()
    {
        _ = Built.Value;
        File.WriteAllText(Solution, $"""
            <Solution>
              <Project Path="{Path.Combine(Samples, "Before", "MigrateFromXunit.Before.csproj")}" />
              <Project Path="{Path.Combine(Samples, "After", "MigrateFromXunit.After.csproj")}" />
            </Solution>
            """);
    }

    public void Dispose() => _directory.Delete(recursive: true);

    [Theory]
    [InlineData("FullyQualifiedName~Totals")]
    [InlineData("FullyQualifiedName=MigrateFromXunit.PricingTests.Totals")]
    [InlineData("fullyqualifiedname~pricingtests&SPEED!=fast")]
    [InlineData("speed=FAST|Taking")]
    [InlineData("(FullyQualifiedName~Receipt|FullyQualifiedName~Restock)&Speed!~Fast")]
    [InlineData("DisplayName~qty: 3")]
    public void The_same_filter_selects_the_same_tests_on_both_runners(string filter)
    {
        var run = Test("--list-tests", "--filter", filter);

        Assert.True(run.ExitCode == 0, run.Output);
        var (xunit, verificationGlue) = Listed(run.Output);
        Assert.NotEmpty(xunit);
        Assert.Equal(xunit, verificationGlue);
    }

    [Fact]
    public void A_filter_that_leaves_every_project_empty_exits_8_on_both_runners()
    {
        const string filter = "FullyQualifiedName~No_such_test";
        var solution = Test("--filter", filter);
        var xunit = TestProject("Before", "--filter", filter);
        var verificationGlue = TestProject("After", "--filter", filter);

        Assert.True(solution.ExitCode == 8, solution.Output);
        Assert.True(xunit.ExitCode == 8 && xunit.Output.Contains("Zero tests ran", StringComparison.Ordinal), xunit.Output);
        Assert.True(verificationGlue.ExitCode == 8 && verificationGlue.Output.Contains("Zero tests ran", StringComparison.Ordinal), verificationGlue.Output);
    }

    /// <summary>xunit.v3 has no <c>Name</c> property and reads it as a trait, so only VerificationGlue.Tests selects tests.</summary>
    [Fact]
    public void A_filter_that_leaves_one_project_empty_fails_the_solution_run_unless_exit_code_8_is_ignored()
    {
        var failed = Test("--filter", "Name=Totals");
        var ignored = Test("--filter", "Name=Totals", "--ignore-exit-code", "8");
        var xunit = TestProject("Before", "--filter", "Name=Totals");
        var verificationGlue = TestProject("After", "--filter", "Name=Totals");

        Assert.True(failed.ExitCode == 8, failed.Output);
        Assert.True(ignored.ExitCode == 0, ignored.Output);
        Assert.True(xunit.ExitCode == 8 && xunit.Output.Contains("Zero tests ran", StringComparison.Ordinal), xunit.Output);
        Assert.True(verificationGlue.ExitCode == 0 && verificationGlue.Output.Contains("total: 2", StringComparison.Ordinal), verificationGlue.Output);
    }

    private ProcessResult Test(params string[] arguments) =>
        Fixture.Dotnet(Fixture.RepositoryRoot, ["test", "--solution", Solution, "-c", Fixture.Configuration, "--no-build", .. arguments]);

    private static ProcessResult TestProject(string project, params string[] arguments) =>
        Fixture.Dotnet(Fixture.RepositoryRoot, ["test", "--project", Path.Combine(Samples, project), "-c", Fixture.Configuration, "--no-build", .. arguments]);

    /// <summary>
    /// The tests each project lists, as method name and arguments. xunit.v3 starts a display name with
    /// the namespace and the class, and VerificationGlue.Tests does not.
    /// </summary>
    private static (string[] Xunit, string[] VerificationGlue) Listed(string output)
    {
        var lists = new Dictionary<string, List<string>>();
        List<string>? current = null;
        foreach (var line in output.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.StartsWith("Discovered ", StringComparison.Ordinal))
            {
                current = line.Contains("MigrateFromXunit.Before.dll", StringComparison.Ordinal) ? lists["xunit"] = []
                    : line.Contains("MigrateFromXunit.After.dll", StringComparison.Ordinal) ? lists["glue"] = []
                    : null;
            }
            else if (current is not null && line.StartsWith("  ", StringComparison.Ordinal))
            {
                current.Add(Regex.Replace(line.Trim(), @"^MigrateFromXunit\.\w+\.", ""));
            }
        }

        string[] Sorted(string key) => lists.TryGetValue(key, out var list) ? [.. list.Order(StringComparer.Ordinal)] : [];
        return (Sorted("xunit"), Sorted("glue"));
    }

    private static bool Build()
    {
        foreach (var project in new[] { "Before", "After" })
        {
            var build = Fixture.Dotnet(Fixture.RepositoryRoot, "build", Path.Combine(Samples, project, $"MigrateFromXunit.{project}.csproj"), "-c", Fixture.Configuration);
            Assert.True(build.ExitCode == 0, build.Output);
        }

        return true;
    }
}
