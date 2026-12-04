namespace VerificationGlue.Tests.AspNetCore.Specs;

/// <summary>
/// The <c>http</c> section of the failure record, read from the tests in
/// test/VerificationGlue.Tests.AspNetCore.Fixture/HttpRecordTests.cs.
/// </summary>
public class HttpRecordSpecs
{
    /// <summary>The tests of SharedHttpRecordTests, whose shared app starts in one of them.</summary>
    internal static readonly string[] SharedTests = ["Sends_a_request_to_the_shared_app", "Lists_only_its_own_request_in_a_shared_app"];

    [VerifyTest]
    public void A_failed_app_test_lists_each_request_and_its_response()
    {
        Assert.Equal(
            [
                "  http      1  POST /orders?source=record  200 OK",
                "              request   application/json; charset=utf-8  {\"quantity\":7}",
                "              response  application/json; charset=utf-8  {\"id\":1,\"quantity\":7,\"created\":\"2026-11-17T00:00:00\"}",
                "            2  GET /orders  200 OK",
                "              response  application/json; charset=utf-8  [{\"id\":1,\"quantity\":7,\"created\":\"2026-11-17T00:00:00\"}]",
                "            3  POST /quotes/99/accept  404 Not Found",
            ],
            Http("Lists_each_request_and_its_response"));
    }

    [VerifyTest]
    public void The_section_comes_after_the_mocks_and_before_rerun()
    {
        var labels = Labels(Fixture.Results["Lists_each_request_and_its_response"].Message);

        // The class's static field gives a class section, so the record has no hint.
        Assert.Equal(["check", "at", "actual", "expected", "class", "params", "mocks", "http", "rerun"], labels);
    }

    [VerifyTest]
    public void The_console_keeps_the_latest_three_requests_and_200_characters_of_a_body()
    {
        var result = Fixture.Results["Lists_the_latest_three_requests"];

        Assert.Equal(
            [
                "  http      ... 2 earlier requests",
                "            3  POST /orders  200 OK",
                "              request   application/json; charset=utf-8  {\"quantity\":3}",
                "              response  application/json; charset=utf-8  {\"id\":3,\"quantity\":3,\"created\":\"2026-11-17T00:00:00\"}",
                "            4  POST /orders  200 OK",
                "              request   application/json; charset=utf-8  {\"quantity\":4}",
                "              response  application/json; charset=utf-8  {\"id\":4,\"quantity\":4,\"created\":\"2026-11-17T00:00:00\"}",
                "            5  GET /orders  200 OK",
                "              response  application/json; charset=utf-8  [{\"id\":1,\"quantity\":1,\"created\":\"2026-11-17T00:00:00\"},{\"id\":2,\"quantity\":2,\"created\":\"2026-11-17T00:00:00\"},{\"id\":3,\"quantity\":3,\"created\":\"2026-11-17T00:00:00\"},{\"id\":4,\"quantity\":4,\"created\":\"2026-... 17 more characters",
            ],
            Http("Lists_the_latest_three_requests"));
        Assert.Contains("\n  hint      print the full record: ", result.Message);
    }

    [VerifyTest]
    public void A_disposed_body_and_a_request_that_threw_say_so()
    {
        Assert.Equal(
            [
                "  http      1  GET /orders  200 OK",
                "              response  application/json; charset=utf-8  (not read: the content was disposed)",
                "            2  GET /fail  threw System.InvalidOperationException: The app failed the request.",
            ],
            Http("Lists_a_disposed_body_and_a_request_that_threw"));
    }

    [VerifyTest]
    public void A_Kestrel_app_test_lists_its_requests()
    {
        Assert.Equal(["  http      1  POST /quotes/5/accept?via=kestrel  404 Not Found"], Http("Lists_the_requests_sent_to_Kestrel"));
    }

    [VerifyTest]
    public void A_test_of_a_shared_app_lists_only_the_requests_of_its_own_client()
    {
        var http = Http("Lists_only_its_own_request_in_a_shared_app");

        Assert.Equal(3, http.Count);
        Assert.Equal("  http      1  POST /orders  200 OK", http[0]);
        Assert.Equal("              request   application/json; charset=utf-8  {\"quantity\":6}", http[1]);
    }

    [VerifyTest]
    public void A_passing_test_reads_no_body_and_a_failing_test_reads_it_for_the_record()
    {
        var passed = Fixture.Results["A_passing_test_reads_no_body"];
        var failed = Fixture.Results["A_failing_test_reads_the_body"];

        Assert.Equal("Passed", passed.Outcome);
        Assert.Contains("Body reads when the scope ended: 1\n", passed.Output);
        Assert.Contains("Body reads when the scope ended: 2\n", failed.Output);
        Assert.Contains("              request   counted", Http("A_failing_test_reads_the_body"));
    }

    [VerifyTest]
    public void An_app_test_that_sends_no_request_has_no_section()
    {
        Assert.Empty(Http("Fails_with_the_exception_of_the_app"));
    }

    /// <summary>The lines of the record's <c>http</c> section, from its label to the next label.</summary>
    private static List<string> Http(string test)
    {
        var lines = Fixture.Results[test].Message.Replace("\r\n", "\n").Split('\n');
        var start = Array.FindIndex(lines, line => line.StartsWith("  http      ", StringComparison.Ordinal));
        if (start < 0)
        {
            return [];
        }

        var end = start + 1;
        while (end < lines.Length && lines[end].StartsWith("            ", StringComparison.Ordinal))
        {
            end++;
        }

        return lines[start..end].ToList();
    }

    private static List<string> Labels(string message) =>
        message.Replace("\r\n", "\n").Split('\n')
            .Skip(1)
            .Where(line => line.Length > 2 && line[2] != ' ')
            .Select(line => line.Substring(2).Split(' ')[0])
            .ToList();
}
