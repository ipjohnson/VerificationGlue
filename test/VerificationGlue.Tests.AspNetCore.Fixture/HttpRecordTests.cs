using System.Net;
using System.Net.Http.Json;
using FixtureShop;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace Fixture;

/// <summary>
/// Tests whose failure records have an <c>http</c> section. HttpRecordSpecs reads each record. All but
/// <see cref="A_passing_test_reads_no_body"/> fail on purpose.
/// </summary>
[WebApp<FixtureShopEntry>]
public partial class HttpRecordTests
{
    private static readonly DateTime Seventeenth = new(2026, 11, 17);

    [VerifyTest]
    public async Task Lists_each_request_and_its_response(HttpClient client, [Mock] IClock clock)
    {
        clock.Now.Returns(Seventeenth);

        await client.PostAsJsonAsync("/orders?source=record", new CreateOrder(7));
        await client.GetAsync("/orders");
        var accepted = await client.PostAsync("/quotes/99/accept", null);

        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [VerifyTest]
    public async Task Lists_the_latest_three_requests(HttpClient client, [Mock] IClock clock)
    {
        clock.Now.Returns(Seventeenth);
        for (var quantity = 1; quantity <= 4; quantity++)
        {
            await client.PostAsJsonAsync("/orders", new CreateOrder(quantity));
        }

        var orders = await client.GetAsync("/orders");

        orders.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // Outside Development the app has no developer exception page, so TestServer throws the app's exception in the client.
    [VerifyTest]
    [AppEnvironment("Production")]
    public async Task Lists_a_disposed_body_and_a_request_that_threw(HttpClient client)
    {
        var orders = await client.GetFromJsonAsync<Order[]>("/orders");
        var threw = false;
        try
        {
            await client.GetAsync("/fail");
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }

        orders.Should().HaveCount(1);
        threw.Should().BeFalse();
    }

    [VerifyTest]
    [Kestrel]
    public async Task Lists_the_requests_sent_to_Kestrel(HttpClient client)
    {
        var accepted = await client.PostAsync("/quotes/5/accept?via=kestrel", null);

        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [VerifyTest]
    [CountBodyReads]
    public async Task A_passing_test_reads_no_body(HttpClient client, TestContext context)
    {
        var response = await client.PostAsync("/quotes", context.Scope.GetValue<CountingContent>());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [VerifyTest]
    [CountBodyReads]
    public async Task A_failing_test_reads_the_body(HttpClient client, TestContext context)
    {
        var response = await client.PostAsync("/quotes", context.Scope.GetValue<CountingContent>());

        response.StatusCode.Should().Be(HttpStatusCode.Gone);
    }
}

/// <summary>Two tests of one shared app. Each has its own client, so the record of the failing one lists only its own request.</summary>
[WebApp<FixtureShopEntry>(Scope = ContainerScope.Class)]
public partial class SharedHttpRecordTests
{
    [VerifyTest]
    public async Task Sends_a_request_to_the_shared_app(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(5));

        response.IsSuccessStatusCode.Should().BeTrue();
    }

    [VerifyTest]
    public async Task Lists_only_its_own_request_in_a_shared_app(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(6));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}

/// <summary>A request body that counts how often it was written.</summary>
public sealed class CountingContent : HttpContent
{
    private int _reads;

    public int Reads => _reads;

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        Interlocked.Increment(ref _reads);
        return stream.WriteAsync("counted"u8.ToArray()).AsTask();
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 7;
        return true;
    }
}

/// <summary>
/// Gives the test a <see cref="CountingContent"/> and writes how often it was read to the test's output when
/// the scope ends. The runner builds the failure record before it tells the listeners that the scope ends.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CountBodyReadsAttribute : Attribute, ITestScopeListener
{
    public ValueTask OnCreatedAsync(TestScope scope)
    {
        if (scope.Kind == TestScopeKind.Test)
        {
            scope.SetValue(new CountingContent());
        }

        return default;
    }

    public ValueTask OnDisposingAsync(TestScope scope)
    {
        if (scope.Kind == TestScopeKind.Test)
        {
            scope.Output.WriteLine($"Body reads when the scope ended: {scope.GetValue<CountingContent>().Reads}");
        }

        return default;
    }
}
