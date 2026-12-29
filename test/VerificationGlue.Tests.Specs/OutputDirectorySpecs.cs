namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Tests and data sources run in the test project's output directory, and each path of the command line resolves
/// from the directory the run was started from. The specs start the fixture and samples/TestsWebApplicationFactory
/// from another directory.
/// </summary>
public class OutputDirectorySpecs
{
    /// <summary>The display names of the explicit tests in OutputDirectoryTests.cs, which RunnerSpecs counts.</summary>
    internal static readonly string[] Explicit =
    [
        "Finds_a_file_by_a_relative_path",
        "Gets_a_row_from_a_file(row: \"first\")",
        "Gets_a_row_from_a_file(row: \"second\")",
        "Finds_a_file_by_a_relative_path_in_its_own_process",
        "Runs_in_the_directory_of_its_middleware(row: \"first\")",
        "Runs_in_the_directory_of_its_middleware(row: \"second\")",
        "Attaches_a_file_and_fails",
    ];

    private const string FailsTest = "Fixture.OutputDirectoryTests.Attaches_a_file_and_fails(VerificationGlue.Tests.TestContext)";
    private const string RetriedTest = "Fixture.RetryTests.Passes_on_the_second_attempt(Fixture.Database)";

    private static readonly Dictionary<string, string> NoVariables = [];

    /// <summary>samples/TestsWebApplicationFactory, built once. The build changes nothing when the solution's build made it.</summary>
    private static readonly Lazy<string> WebApplicationFactorySample = new(
        () =>
        {
            var build = Fixture.Dotnet(Fixture.RepositoryRoot, "build", Path.Combine("samples", "TestsWebApplicationFactory"), "-c", Fixture.Configuration);
            Assert.True(build.ExitCode == 0, build.Output);
            return Path.Combine(
                Fixture.RepositoryRoot, "samples", "TestsWebApplicationFactory", "bin", Fixture.Configuration, Fixture.TargetFramework, "TestsWebApplicationFactory.dll");
        },
        LazyThreadSafetyMode.ExecutionAndPublication);

    [Theory]
    [InlineData("Finds_a_file_by_a_relative_path", 1)]
    [InlineData("Gets_a_row_from_a_file", 2)]
    [InlineData("Finds_a_file_by_a_relative_path_in_its_own_process", 1)]
    [InlineData("Runs_in_the_directory_of_its_middleware", 2)]
    public void A_test_and_its_data_source_run_in_the_output_directory(string test, int count)
    {
        using var caller = new CallerDirectory();

        var result = Fixture.RunFrom(caller.Path, NoVariables, "--vg-filter", "name:" + test);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains($"succeeded: {count}\n", result.Output.Replace("\r\n", "\n"));
    }

    [Theory]
    [InlineData("executable")]
    [InlineData("dotnet run")]
    [InlineData("dotnet test")]
    public void A_relative_path_of_the_command_line_resolves_from_the_directory_of_the_caller(string start)
    {
        using var caller = new CallerDirectory();
        File.WriteAllText(Path.Combine(caller.Path, "quarantine.txt"), "Fixture.OutputDirectoryTests.Attaches_a_file_and_fails\n");
        string[] arguments =
        [
            "--filter-uid", FailsTest, "--vg-quarantine", "quarantine.txt", "--vg-history=" + caller.History,
            "--report-trx", "--report-trx-filename", "fixture.trx", "--results-directory", caller.Results,
        ];

        var result = start switch
        {
            "dotnet run" => Fixture.Dotnet(caller.Path, ["run", "--project", Fixture.ProjectPath, "-c", Fixture.Configuration, "--no-build", "--", .. arguments]),
            "dotnet test" => Fixture.Dotnet(caller.Path, ["test", "--project", Fixture.ProjectPath, "-c", Fixture.Configuration, "--no-build", .. arguments]),
            _ => Fixture.RunFrom(caller.Path, NoVariables, arguments),
        };

        Assert.True(result.ExitCode == 0, result.Output);
        var results = Path.Combine(caller.Path, caller.Results);
        Assert.True(File.Exists(Path.Combine(results, "fixture.trx")), result.Output);
        Assert.Single(Directory.GetFiles(Path.Combine(results, "failures"), "*.json"));
        Assert.Single(Directory.GetFiles(Path.Combine(results, "files"), "output-directory-rows.txt", SearchOption.AllDirectories));
        Assert.Single(Directory.GetFiles(Path.Combine(caller.Path, caller.History), "*.json"));
        AssertNothingIn(Fixture.OutputDirectory, caller);
    }

    [Fact]
    public void Show_failure_reads_a_relative_results_directory_from_the_directory_of_the_caller()
    {
        using var caller = new CallerDirectory();
        var run = Fixture.RunFrom(caller.Path, NoVariables, "--filter-uid", FailsTest, "--results-directory", caller.Results);
        Assert.True(run.ExitCode == 2, run.Output);

        var shown = Fixture.RunFrom(caller.Path, NoVariables, "--show-failure", FailsTest, "--results-directory", caller.Results);

        Assert.True(shown.ExitCode == 0, shown.Output);
        Assert.StartsWith("FAILED  Attaches_a_file_and_fails", shown.Output);
    }

    [Fact]
    public void A_retry_in_a_new_process_writes_to_the_same_relative_results_directory()
    {
        using var caller = new CallerDirectory();
        var log = Path.Combine(caller.Path, "fixture.log");

        var result = Fixture.RunFrom(
            caller.Path,
            new Dictionary<string, string> { ["VG_FIXTURE_RETRY"] = "1", ["VG_FIXTURE_LOG"] = log },
            "--filter-uid", RetriedTest, "--retry-failed-tests", "2", "--vg-history", caller.History,
            "--report-trx", "--report-trx-filename", "fixture.trx", "--results-directory", caller.Results);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal(2, File.ReadAllLines(log).Count(line => line.StartsWith("retry attempt ", StringComparison.Ordinal)));
        Assert.Contains("outcome=\"Passed\"", File.ReadAllText(Path.Combine(caller.Path, caller.Results, "fixture.trx")));
        Assert.Contains("\"processes\": 2", File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(caller.Path, caller.History), "*.json"))));
        AssertNothingIn(Fixture.OutputDirectory, caller);
    }

    /// <summary>The app is in samples/ShopApi, so the factory's fallback, <c>&lt;solution root&gt;/ShopApi</c>, does not exist.</summary>
    [Theory]
    [InlineData("dotnet test")]
    [InlineData("executable")]
    public void A_WebApplicationFactory_test_finds_its_app_from_the_repository_root(string start)
    {
        using var caller = new CallerDirectory();
        var sample = WebApplicationFactorySample.Value;

        var result = start == "dotnet test"
            ? Fixture.Dotnet(
                Fixture.RepositoryRoot,
                "test", "--project", Path.Combine("samples", "TestsWebApplicationFactory"), "-c", Fixture.Configuration, "--no-build", "--results-directory", caller.Path)
            : Fixture.Dotnet(Fixture.RepositoryRoot, sample, "--results-directory", caller.Path);

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("succeeded: 2\n", result.Output.Replace("\r\n", "\n"));
    }

    private static void AssertNothingIn(string output, CallerDirectory caller)
    {
        Assert.False(Directory.Exists(Path.Combine(output, caller.Results)), "The run wrote its results under the output directory.");
        Assert.False(Directory.Exists(Path.Combine(output, caller.History)), "The run wrote its history under the output directory.");
    }

    /// <summary>
    /// A new directory to start a run from, with names for its results and history that no other run uses. It is in the
    /// repository, because <c>dotnet test</c> reads the runner from the global.json above the current directory.
    /// </summary>
    private sealed class CallerDirectory : IDisposable
    {
        private readonly string _id = Guid.NewGuid().ToString("N");

        public CallerDirectory()
        {
            Path = System.IO.Path.Combine(Fixture.RepositoryRoot, "artifacts", "output-directory-" + _id);
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string Results => "results-" + _id;

        public string History => "history-" + _id;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
