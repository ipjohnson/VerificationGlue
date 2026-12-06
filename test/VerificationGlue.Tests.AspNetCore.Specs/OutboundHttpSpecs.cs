namespace VerificationGlue.Tests.AspNetCore.Specs;

/// <summary>
/// <c>OutboundHttp</c>, checked through the TRX results of the tests in
/// test/VerificationGlue.Tests.AspNetCore.Fixture/OutboundTests.cs. Their app, OutboundApp, calls other
/// services through each kind of client of IHttpClientFactory.
/// </summary>
public class OutboundHttpSpecs
{
    private static readonly string[] s_sharedTests =
    [
        "A_test_of_a_shared_app_gets_its_own_calls",
        "Another_test_of_the_shared_app_gets_its_own_calls",
        "A_test_of_the_shared_app_without_OutboundHttp_reaches_the_app_s_own_handler",
        "A_call_from_a_BackgroundService_of_the_shared_app_reaches_the_app_s_own_handler",
    ];

    /// <summary>The fixture tests whose app is shared, so their outputs do not each hold a start line.</summary>
    internal static IEnumerable<string> SharedTests => s_sharedTests;

    [VerifyTest]
    public void A_named_a_typed_a_default_and_a_keyed_client_and_clients_with_their_own_primary_or_delegating_handler_reach_the_test()
    {
        AssertPassed("Each_client_of_the_factory_reaches_the_test");
    }

    [VerifyTest]
    public void A_client_the_app_creates_itself_goes_to_its_own_handler()
    {
        AssertPassed("A_client_the_app_creates_itself_does_not_reach_the_test");
    }

    [VerifyTest]
    public void A_test_without_the_parameter_reaches_the_app_s_own_primary_handler()
    {
        AssertPassed("Without_OutboundHttp_a_call_reaches_the_app_s_own_handler");
    }

    [VerifyTest]
    [Row("Returns_json_and_records_the_request_with_its_body")]
    [Row("A_url_matches_by_host_path_segment_and_query")]
    [Row("Responses_come_in_order_and_the_last_one_repeats")]
    [Row("The_last_setup_that_matches_wins")]
    [Row("The_client_a_header_the_body_and_a_predicate_narrow_a_setup")]
    [Row("A_setup_that_throws_fails_the_call_as_the_network_would")]
    public void Setups_match_and_answer_as_the_design_says(string test)
    {
        AssertPassed(test);
    }

    [VerifyTest]
    public void A_call_with_no_setup_fails_the_test_with_its_method_its_url_its_client_and_the_setups()
    {
        var result = Fixture.Results["Fails_for_a_call_with_no_setup"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal(
            """
            OutboundApp sent 1 request that no setup of OutboundHttp matches:
              GET https://named.test/items/1 from the client named
            The setups are:
              GET https://other.test/items/1
              POST /orders from the client named
            """.Replace("\r\n", "\n"),
            result.Thrown);
        Assert.Contains("No setup of OutboundHttp matches GET https://named.test/items/1 from the client named.", result.Output, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_call_with_no_setup_that_the_app_catches_still_fails_the_test()
    {
        var result = Fixture.Results["Fails_for_a_call_with_no_setup_that_the_app_catches"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal(
            """
            OutboundApp sent 1 request that no setup of OutboundHttp matches:
              GET https://named.test/missing from the client named
            The test made no setup.
            """.Replace("\r\n", "\n"),
            result.Thrown);
        Assert.Contains("\n  state     not read: the test body passed and a later step failed\n", result.Message.Replace("\r\n", "\n"), StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_test_whose_body_failed_also_lists_its_calls_with_no_setup()
    {
        var message = Fixture.Results["Fails_for_its_check_and_for_a_call_with_no_setup"].Message.Replace("\r\n", "\n");

        Assert.Contains("\n  check     response.StatusCode.Should().Be(OK)\n", message, StringComparison.Ordinal);
        Assert.Contains(
            "\n  error     System.InvalidOperationException: OutboundApp sent 1 request that no setup of OutboundHttp matches:\n              GET https://named.test/items/1 from the client named\n",
            message,
            StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_call_the_app_sends_while_it_starts_is_marked_so()
    {
        var result = Fixture.Results["Fails_for_a_call_sent_while_the_app_started"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal(
            """
            OutboundApp sent 1 request that no setup of OutboundHttp matches:
              GET https://named.test/start from the client named while the app started
            The test made no setup.
            """.Replace("\r\n", "\n"),
            result.Thrown);
    }

    [VerifyTest]
    public void A_test_that_takes_OutboundHttp_for_an_app_without_IHttpClientFactory_fails()
    {
        var result = Fixture.Results["Fails_because_the_app_registers_no_IHttpClientFactory"];

        Assert.Equal("Failed", result.Outcome);
        Assert.Equal("The test takes OutboundHttp, but VoidApp registers no IHttpClientFactory.", result.Thrown);
    }

    [VerifyTest]
    public void Tests_of_a_shared_app_each_get_only_their_own_calls()
    {
        foreach (var test in s_sharedTests)
        {
            AssertPassed(test);
        }

        Assert.Single(s_sharedTests, test => Fixture.Results[test].Output.Contains("OutboundApp started in ", StringComparison.Ordinal));
    }

    [VerifyTest]
    public void A_test_of_a_shared_app_on_Kestrel_gets_its_own_calls()
    {
        AssertPassed("A_test_of_a_shared_app_on_Kestrel_gets_its_own_calls");
    }

    private static void AssertPassed(string test)
    {
        var result = Fixture.Results[test];
        Assert.True(result.Outcome == "Passed", $"{test}: {result.Outcome}\n{result.Message}\n{result.Output}");
    }
}
