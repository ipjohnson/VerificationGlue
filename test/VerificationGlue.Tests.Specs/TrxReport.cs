using System.Xml.Linq;

namespace VerificationGlue.Tests.Specs;

/// <summary>Runs every fixture test with <c>--report-trx</c> and reads the results by test name.</summary>
internal static class TrxReport
{
    private static readonly XNamespace Trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";

    public static Dictionary<string, TrxResult> Run() => Run(new Dictionary<string, string>(), 2);

    /// <summary>Runs every fixture test with <paramref name="environment"/> and checks the exit code.</summary>
    public static Dictionary<string, TrxResult> Run(IReadOnlyDictionary<string, string> environment, int exitCode)
    {
        var directory = Directory.CreateTempSubdirectory("vg-trx-");
        try
        {
            var result = Fixture.Run(environment, "--report-trx", "--report-trx-filename", "fixture.trx", "--results-directory", directory.FullName);
            Assert.True(result.ExitCode == exitCode, result.Output);
            return Results(XDocument.Load(Path.Combine(directory.FullName, "fixture.trx")));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Runs the fixture with <paramref name="arguments"/>, <c>--report-trx</c> and <c>VG_FIXTURE_LOG</c>, and
    /// returns the process result, the lines the fixture logged, the results by test name and the TRX counters.
    /// </summary>
    public static TrxRun RunLogged(params string[] arguments) => RunLogged(new Dictionary<string, string>(), arguments);

    /// <summary>Runs the fixture as <see cref="RunLogged(string[])"/> does, with <paramref name="environment"/>.</summary>
    public static TrxRun RunLogged(IReadOnlyDictionary<string, string> environment, params string[] arguments)
    {
        var directory = Directory.CreateTempSubdirectory("vg-trx-");
        try
        {
            var (result, log) = Fixture.RunLogged(
                environment,
                [.. arguments, "--report-trx", "--report-trx-filename", "fixture.trx", "--results-directory", directory.FullName]);
            var document = XDocument.Load(Path.Combine(directory.FullName, "fixture.trx"));
            var counters = document.Descendants(Trx + "Counters").Single().Attributes()
                .ToDictionary(attribute => attribute.Name.LocalName, attribute => int.Parse(attribute.Value, System.Globalization.CultureInfo.InvariantCulture));
            return new TrxRun(result, log, Results(document), counters);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// The results by test name. Two results with one name, such as a test that two derived classes inherit,
    /// are keyed by <see cref="Key"/>.
    /// </summary>
    private static Dictionary<string, TrxResult> Results(XDocument document)
    {
        var classes = document.Descendants(Trx + "UnitTest").ToDictionary(
            test => test.Attribute("id")!.Value,
            test => test.Element(Trx + "TestMethod")!.Attribute("className")!.Value);

        var results = document.Descendants(Trx + "UnitTestResult").ToList();
        var shared = results.GroupBy(test => test.Attribute("testName")!.Value).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        return results.ToDictionary(
            test => test.Attribute("testName")!.Value is var name && shared.Contains(name) ? Key(name, classes[test.Attribute("testId")!.Value]) : name,
            test => new TrxResult(
                test.Attribute("outcome")!.Value,
                classes[test.Attribute("testId")!.Value],
                test.Descendants(Trx + "Message").FirstOrDefault()?.Value ?? "",
                test.Descendants(Trx + "StackTrace").FirstOrDefault()?.Value ?? "",
                test.Descendants(Trx + "StdOut").FirstOrDefault()?.Value.Replace("\r\n", "\n") ?? "",
                TimeSpan.Parse(test.Attribute("duration")!.Value, System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>The key of a result whose name another result shares: the name, then its class in parentheses.</summary>
    public static string Key(string name, string className) => name + " (" + className + ")";

    /// <summary>The test name in <paramref name="key"/>, which <c>--list-tests</c> prints.</summary>
    public static string Name(string key) => key.EndsWith(')') && key.LastIndexOf(" (Fixture.", StringComparison.Ordinal) is > 0 and var start ? key.Substring(0, start) : key;
}

internal sealed record TrxResult(string Outcome, string ClassName, string Message, string StackTrace, string Output, TimeSpan Duration)
{
    /// <summary>
    /// The message of the first exception in the failure record's <c>error</c> or <c>message</c>
    /// section, without its type, or <see cref="Message"/> when the result has no record.
    /// </summary>
    public string Thrown => Record.Thrown(Message);
}

internal sealed record TrxRun(ProcessResult Result, string[] Log, Dictionary<string, TrxResult> Results, Dictionary<string, int> Counters);
