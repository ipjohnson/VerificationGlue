namespace VerificationGlue.Tests.Playwright.Specs;

/// <summary>
/// <c>[Browser]</c>, checked through the TRX results of the tests in
/// test/VerificationGlue.Tests.Playwright.Fixture/PageTests.cs.
/// </summary>
public class BrowserSpecs
{
    private static readonly string[] s_pageTests =
    [
        "Opens_the_app_at_the_base_address_of_its_client",
        "A_mock_reaches_the_app_that_the_page_opens",
        "Takes_the_context_of_its_page_and_the_browser_of_the_process",
        "Fails_a_check_after_it_opens_the_page",
        "Throws_after_it_opens_the_page",
        "Opens_the_app_from_another_class",
        "Opens_the_app_again_from_another_class",
    ];

    private static readonly string[] s_passingTests =
    [
        "Opens_the_app_at_the_base_address_of_its_client",
        "A_mock_reaches_the_app_that_the_page_opens",
        "Takes_the_context_of_its_page_and_the_browser_of_the_process",
        "Opens_the_app_from_another_class",
        "Opens_the_app_again_from_another_class",
        "Takes_no_browser_parameter",
    ];

    [VerifyTest]
    public void A_page_opens_the_app_on_Kestrel_at_the_address_of_the_test_s_client()
    {
        AssertPassed("Opens_the_app_at_the_base_address_of_its_client");
        AssertPassed("Opens_the_app_from_another_class");
        AssertPassed("Opens_the_app_again_from_another_class");
    }

    [VerifyTest]
    public void A_mock_reaches_the_app_that_the_page_opens()
    {
        AssertPassed("A_mock_reaches_the_app_that_the_page_opens");
    }

    [VerifyTest]
    public void A_test_takes_the_context_of_its_page_and_the_browser()
    {
        AssertPassed("Takes_the_context_of_its_page_and_the_browser_of_the_process");
    }

    [VerifyTest]
    public void A_test_that_takes_no_browser_parameter_runs_as_before()
    {
        AssertPassed("Takes_no_browser_parameter");
    }

    [VerifyTest]
    public void The_browser_starts_once_for_the_run()
    {
        var started = s_pageTests
            .SelectMany(test => Fixture.Results[test].Output.Split('\n'))
            .Where(line => line.StartsWith("Started chromium ", StringComparison.Ordinal) && line.EndsWith(" for the test process.", StringComparison.Ordinal));

        Assert.Single(started);
    }

    [VerifyTest]
    public void A_passing_test_keeps_no_file()
    {
        foreach (var test in s_passingTests)
        {
            var result = Fixture.Results[test];
            Assert.True(result.Outcome == "Passed", $"{test}: {result}");
            Assert.True(result.Files.Count == 0, $"{test} keeps {string.Join(", ", result.Files.Keys)}");
        }
    }

    [VerifyTest]
    [Row("Fails_a_check_after_it_opens_the_page")]
    [Row("Throws_after_it_opens_the_page")]
    public void A_failed_test_keeps_the_trace_and_a_screenshot(string test)
    {
        var result = Fixture.Results[test];

        Assert.True(result.Outcome == "Failed", $"{test}: {result}");
        Assert.Equal(["screenshot.png", "trace.zip"], BrowserFiles(result));
        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A }, result.Files["screenshot.png"].Start);
        Assert.Contains("trace.trace", result.Files["trace.zip"].Entries);
    }

    [VerifyTest]
    public void A_page_of_an_app_on_TestServer_fails_with_a_message_that_names_Kestrel()
    {
        var result = Fixture.Results["Fails_because_its_app_runs_on_TestServer"];

        Assert.True(result.Outcome == "Failed", result.ToString());
        Assert.Contains("its app runs on TestServer, which a browser cannot reach. Put [Kestrel] on the test, its class or its assembly.", result.Thrown);
        Assert.Empty(BrowserFiles(result));
    }

    /// <summary>The files on the result except the failure record, which every failed test has.</summary>
    private static string[] BrowserFiles(TrxResult result) =>
        result.Files.Keys.Where(name => !name.EndsWith(".json", StringComparison.Ordinal)).Order().ToArray();

    private static void AssertPassed(string test)
    {
        var result = Fixture.Results[test];
        Assert.True(result.Outcome == "Passed", $"{test}: {result}");
    }
}
