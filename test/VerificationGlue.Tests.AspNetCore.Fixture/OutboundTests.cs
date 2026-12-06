using System.Net;
using OutboundApp;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace Fixture;

[WebAppEntry("OutboundApp")]
public sealed partial class OutboundAppEntry;

public sealed record Line(int Quantity);

/// <summary>
/// <see cref="OutboundHttp"/> with an app per test. OutboundApp answers each endpoint with the status and
/// the body that its client received, such as <c>200 text</c>.
/// </summary>
[WebApp<OutboundAppEntry>]
public partial class OutboundTests
{
    [VerifyTest]
    public async Task Each_client_of_the_factory_reaches_the_test(HttpClient client, OutboundHttp outbound)
    {
        outbound.AnyRequest().Returns(request => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"[{request.ClientName}]") });

        (await client.GetStringAsync("/named")).Should().Be("200 [named]");
        (await client.GetStringAsync("/typed")).Should().Be("200 [TypedClient]");
        (await client.GetStringAsync("/default")).Should().Be("200 []");
        (await client.GetStringAsync("/own-primary")).Should().Be("200 [own-primary]");
        (await client.GetStringAsync("/delegating")).Should().Be("200 [delegating]");
#if NET9_0_OR_GREATER
        (await client.GetStringAsync("/keyed")).Should().Be("200 [keyed]");
#endif

        var requests = outbound.Requests;
        string.Join(" ", requests.Select(request => request.Uri.ToString())).Should().Be(string.Join(" ", new[]
        {
            "https://named.test/items/1",
            "https://typed.test/items/2",
            "https://default.test/items/3",
            "https://own.test/items/4",
            "https://delegating.test/items/5",
#if NET9_0_OR_GREATER
            "https://keyed.test/items/6",
#endif
        }));
        requests.All(request => request.Headers["X-Defaults"].Single() == "on" && request.Matched && request.StatusCode == HttpStatusCode.OK).Should().BeTrue();
        requests.Single(request => request.ClientName == "delegating").Headers["X-App"].Single().Should().Be("delegating");
    }

    [VerifyTest]
    public async Task A_client_the_app_creates_itself_does_not_reach_the_test(HttpClient client, OutboundHttp outbound)
    {
        (await client.GetStringAsync("/new-client")).Should().Be("200 new HttpClient");
        outbound.Requests.Count.Should().Be(0);
    }

    [VerifyTest]
    public async Task Without_OutboundHttp_a_call_reaches_the_app_s_own_handler(HttpClient client)
    {
        (await client.GetStringAsync("/own-primary")).Should().Be("200 own primary handler");
    }

    [VerifyTest]
    public async Task Returns_json_and_records_the_request_with_its_body(HttpClient client, OutboundHttp outbound)
    {
        outbound.Post("/orders").WithJson<Line>(line => line.Quantity == 2).ReturnsJson(new Line(20), HttpStatusCode.Created);

        var response = await client.PostAsync("/forward", new StringContent("{\"quantity\":2}"));

        (await response.Content.ReadAsStringAsync()).Should().Be("201 {\"quantity\":20}");
        var request = outbound.Requests.Single();
        request.Method.Should().Be(HttpMethod.Post);
        request.Uri.Should().Be(new Uri("https://named.test/orders?source=app&kind=forward"));
        request.ClientName.Should().Be("named");
        request.Text.Should().Be("{\"quantity\":2}");
        request.Json<Line>().Should().Be(new Line(2));
        request.Headers["Content-Type"].Single().Should().Be("application/json; charset=utf-8");
        request.StatusCode.Should().Be(HttpStatusCode.Created);
        request.Matched.Should().BeTrue();
    }

    [VerifyTest]
    public async Task A_url_matches_by_host_path_segment_and_query(HttpClient client, OutboundHttp outbound)
    {
        outbound.AnyRequest().Returns(HttpStatusCode.OK, "fallback");
        outbound.Get("/items/*").Returns(HttpStatusCode.OK, "any host");
        outbound.Get("https://named.test/items/*").Returns(HttpStatusCode.OK, "named host");
        outbound.Get("https://named.test/items/1?a=1&b=2").Returns(HttpStatusCode.OK, "query");

        (await Send(client, "https://named.test/items/1?b=2&c=3&a=1")).Should().Be("200 query");
        (await Send(client, "https://named.test/items/1?a=1")).Should().Be("200 named host");
        (await Send(client, "https://NAMED.test/items/9")).Should().Be("200 named host");
        (await Send(client, "https://other.test/items/2")).Should().Be("200 any host");
        (await Send(client, "http://named.test/items/2")).Should().Be("200 any host");
        (await Send(client, "https://named.test/items/2/lines")).Should().Be("200 fallback");
        (await Send(client, "https://named.test/Items/2")).Should().Be("200 fallback");
    }

    [VerifyTest]
    public async Task Responses_come_in_order_and_the_last_one_repeats(HttpClient client, OutboundHttp outbound)
    {
        outbound.Get("/items/1").Returns(HttpStatusCode.ServiceUnavailable).Returns(HttpStatusCode.OK, "second");

        (await client.GetStringAsync("/named")).Should().Be("503 ");
        (await client.GetStringAsync("/named")).Should().Be("200 second");
        (await client.GetStringAsync("/named")).Should().Be("200 second");
    }

    [VerifyTest]
    public async Task The_last_setup_that_matches_wins(HttpClient client, OutboundHttp outbound)
    {
        outbound.Get("/items/*").Returns(HttpStatusCode.OK, "wide");
        outbound.Get("/items/1").Returns(HttpStatusCode.OK, "narrow");

        (await Send(client, "https://named.test/items/1")).Should().Be("200 narrow");
        (await Send(client, "https://named.test/items/2")).Should().Be("200 wide");
    }

    [VerifyTest]
    public async Task The_client_a_header_the_body_and_a_predicate_narrow_a_setup(HttpClient client, OutboundHttp outbound)
    {
        outbound.AnyRequest().Returns(HttpStatusCode.OK, "any");
        outbound.AnyRequest().ForClient<TypedClient>().Returns(HttpStatusCode.OK, "typed");
        outbound.AnyRequest().WithHeader("X-App", "delegating").Returns(HttpStatusCode.OK, "header");
        outbound.Post("/orders").WithBody("{\"quantity\":3}").Returns(HttpStatusCode.OK, "body");
        outbound.Post("/orders").When(request => request.Text.Contains("\"quantity\":4", StringComparison.Ordinal)).Returns(HttpStatusCode.OK, "predicate");

        (await client.GetStringAsync("/typed")).Should().Be("200 typed");
        (await client.GetStringAsync("/delegating")).Should().Be("200 header");
        (await client.GetStringAsync("/named")).Should().Be("200 any");
        (await (await client.PostAsync("/forward", new StringContent("{\"quantity\":3}"))).Content.ReadAsStringAsync()).Should().Be("200 body");
        (await (await client.PostAsync("/forward", new StringContent("{\"quantity\":4}"))).Content.ReadAsStringAsync()).Should().Be("200 predicate");
        (await (await client.PostAsync("/forward", new StringContent("{\"quantity\":5}"))).Content.ReadAsStringAsync()).Should().Be("200 any");
    }

    [VerifyTest]
    public async Task A_setup_that_throws_fails_the_call_as_the_network_would(HttpClient client, OutboundHttp outbound)
    {
        outbound.Get("/items/1").Throws(new HttpRequestException("The rates service is down."));

        var response = await client.GetAsync("/named");

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        var request = outbound.Requests.Single();
        request.Matched.Should().BeTrue();
        request.StatusCode.Should().BeNull();
    }

    [VerifyTest]
    public async Task Fails_for_a_call_with_no_setup(HttpClient client, OutboundHttp outbound)
    {
        outbound.Get("https://other.test/items/1").Returns(HttpStatusCode.OK);
        outbound.Post("/orders").ForClient("named");

        var response = await client.GetAsync("/named");

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
    }

    [VerifyTest]
    public async Task Fails_for_a_call_with_no_setup_that_the_app_catches(HttpClient client, OutboundHttp outbound)
    {
        var response = await client.GetStringAsync("/caught");

        response.Should().Be("fallback");
        outbound.Requests.Single().Matched.Should().BeFalse();
    }

    [VerifyTest]
    public async Task Fails_for_its_check_and_for_a_call_with_no_setup(HttpClient client, OutboundHttp outbound)
    {
        var response = await client.GetAsync("/named");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static Task<string> Send(HttpClient client, string url) => client.GetStringAsync("/send?url=" + Uri.EscapeDataString(url));
}

/// <summary>A call the app sends before <c>app.Run</c>, which no test can set up.</summary>
[WebApp<OutboundAppEntry>]
[AppSetting("Outbound:CallOnStart", "true")]
public partial class OutboundStartTests
{
    [VerifyTest]
    public void Fails_for_a_call_sent_while_the_app_started(OutboundHttp outbound)
    {
        outbound.Requests.Single().ToString().Should().Be("GET https://named.test/start");
    }
}

[WebApp<VoidAppEntry>]
public partial class NoFactoryOutboundTests
{
    [VerifyTest]
    public void Fails_because_the_app_registers_no_IHttpClientFactory(OutboundHttp outbound)
    {
    }
}

/// <summary>Tests that share one app and run at once. Each gets only the calls of its own requests.</summary>
[WebApp<OutboundAppEntry>(Scope = ContainerScope.Class)]
public partial class SharedOutboundTests
{
    [VerifyTest]
    public Task A_test_of_a_shared_app_gets_its_own_calls(HttpClient client, OutboundHttp outbound) => OwnCallsAsync(client, outbound, "first");

    [VerifyTest]
    public Task Another_test_of_the_shared_app_gets_its_own_calls(HttpClient client, OutboundHttp outbound) => OwnCallsAsync(client, outbound, "second");

    [VerifyTest]
    public async Task A_test_of_the_shared_app_without_OutboundHttp_reaches_the_app_s_own_handler(HttpClient client)
    {
        (await client.GetStringAsync("/own-primary")).Should().Be("200 own primary handler");
    }

    [VerifyTest]
    public async Task A_call_from_a_BackgroundService_of_the_shared_app_reaches_the_app_s_own_handler(HttpClient client, OutboundHttp outbound)
    {
        outbound.AnyRequest().Returns(HttpStatusCode.OK, "test");

        (await (await client.PostAsync("/queue", null)).Content.ReadAsStringAsync()).Should().Be("queued");

        var queued = "";
        for (var wait = 0; wait < 500 && queued.Length == 0; wait++)
        {
            await Task.Delay(20);
            queued = await client.GetStringAsync("/queued");
        }

        queued.Should().Be("200 own primary handler");
        outbound.Requests.Count.Should().Be(0);
    }

    internal static async Task OwnCallsAsync(HttpClient client, OutboundHttp outbound, string text)
    {
        outbound.Get("/items/1").Returns(HttpStatusCode.OK, text);

        for (var i = 0; i < 20; i++)
        {
            (await client.GetStringAsync("/named")).Should().Be("200 " + text);
        }

        outbound.Requests.Count.Should().Be(20);
    }
}

[WebApp<OutboundAppEntry>(Scope = ContainerScope.Class)]
[Kestrel]
public partial class SharedKestrelOutboundTests
{
    [VerifyTest]
    public Task A_test_of_a_shared_app_on_Kestrel_gets_its_own_calls(HttpClient client, OutboundHttp outbound) =>
        SharedOutboundTests.OwnCallsAsync(client, outbound, "kestrel");
}
