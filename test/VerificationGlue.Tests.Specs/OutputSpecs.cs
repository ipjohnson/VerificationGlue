using System.Xml.Linq;

namespace VerificationGlue.Tests.Specs;

/// <summary>
/// Console output and files on a test's result, checked against <c>ConsoleOutputTests</c> and
/// <c>FileTests</c> in test/VerificationGlue.Tests.Fixture/OutputTests.cs.
/// </summary>
public class OutputSpecs
{
    private static readonly XNamespace Trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";

    [Fact]
    public void Each_test_that_writes_to_the_console_has_its_own_lines_in_its_own_result()
    {
        using var run = Run("name:Fixture.ConsoleOutputTests.*", exitCode: 0);

        foreach (var name in new[] { "first", "second" })
        {
            var result = run.Result("Writes_to_the_console_" + name);
            Assert.Equal(
                $"{name} started\n{name} saw its partner\n{name} wrote through ITestOutput\n{name} wrote from a pool thread\n",
                Text(result, "StdOut"));
            Assert.Equal($"{name} wrote to standard error\n", Text(result, "StdErr"));
        }

        Assert.Equal("written by the test\n", Text(run.Result("Writes_from_a_flow_without_the_test"), "StdOut"));
        Assert.Contains("written outside any test", run.Process.Output);
        Assert.DoesNotContain("first started", run.Process.Output);
        Assert.DoesNotContain("wrote to standard error", run.Process.Output);
    }

    [Fact]
    public void An_added_file_is_copied_under_the_results_directory_and_listed_in_the_trx_report()
    {
        using var run = Run("name:Fixture.FileTests.Attaches_a_file", exitCode: 0);

        var folder = Path.Combine(run.Directory, "files", "Fixture.FileTests.Attaches_a_file_VerificationGlue.Tests.TestContext_");
        Assert.Equal("Total: 20", File.ReadAllText(Path.Combine(folder, "receipt.txt")));
        Assert.Equal("Total: 30", File.ReadAllText(Path.Combine(folder, "receipt_1.txt")));

        var result = run.Result("Attaches_a_file");
        var root = run.Document.Descendants(Trx + "Deployment").Single().Attribute("runDeploymentRoot")!.Value;
        var listed = result.Descendants(Trx + "ResultFile")
            .Select(file => Path.Combine(run.Directory, root, "In", result.Attribute("relativeResultsDirectory")!.Value, file.Attribute("path")!.Value))
            .ToDictionary(path => Path.GetFileName(path), File.ReadAllText);
        Assert.Equal(
            new Dictionary<string, string> { ["receipt.txt"] = "Total: 20", ["receipt_1.txt"] = "Total: 30" },
            listed);
    }

    [Fact]
    public void A_test_cannot_add_a_file_or_write_to_its_result_after_it_ended()
    {
        var log = Path.Combine(Path.GetTempPath(), "vg-fixture-" + Guid.NewGuid().ToString("N") + ".log");
        try
        {
            using var run = Run("name:Fixture.FileTests.Adds_a_file_*", exitCode: 2, new Dictionary<string, string> { ["VG_FIXTURE_LOG"] = log });

            Assert.Equal("Passed", run.Result("Adds_a_file_after_it_ended").Attribute("outcome")!.Value);
            Assert.Equal("", Text(run.Result("Adds_a_file_after_it_ended"), "StdOut"));
            Assert.Contains("written after the test ended", run.Process.Output);
            var line = Assert.Single(File.ReadAllLines(log));
            Assert.StartsWith("AddFile after the end: InvalidOperationException: AddFile cannot attach ", line);
            Assert.EndsWith(" to Adds_a_file_after_it_ended, because the test has ended.", line);

            var missing = run.Result("Adds_a_file_that_does_not_exist");
            Assert.Equal("Failed", missing.Attribute("outcome")!.Value);
            Assert.EndsWith("missing.txt to the test's result, because the file does not exist.", Record.Thrown(Text(missing, "Message")));
        }
        finally
        {
            File.Delete(log);
        }
    }

    private static string Text(XElement result, string element) =>
        result.Descendants(Trx + element).FirstOrDefault()?.Value.Replace("\r\n", "\n") ?? "";

    private static OutputRun Run(string filter, int exitCode, IReadOnlyDictionary<string, string>? environment = null)
    {
        var directory = Directory.CreateTempSubdirectory("vg-output-");
        var process = Fixture.Run(
            environment ?? new Dictionary<string, string>(),
            "--vg-filter", filter, "--report-trx", "--report-trx-filename", "output.trx", "--results-directory", directory.FullName);
        Assert.True(process.ExitCode == exitCode, process.Output);
        return new OutputRun(directory.FullName, process, XDocument.Load(Path.Combine(directory.FullName, "output.trx")));
    }

    private sealed record OutputRun(string Directory, ProcessResult Process, XDocument Document) : IDisposable
    {
        public XElement Result(string name) =>
            Document.Descendants(Trx + "UnitTestResult").Single(result => result.Attribute("testName")!.Value == name);

        public void Dispose() => System.IO.Directory.Delete(Directory, recursive: true);
    }
}
