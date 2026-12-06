using System.Net;
using System.Net.Http.Json;
using ShopApi;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace TestsAspNetCore;

#region outbound-http-test
[WebApp<ShopApiEntry>]
public partial class RateTests
{
    [VerifyTest]
    public async Task A_price_in_euros_uses_the_rate_that_the_rates_service_returns(HttpClient client, OutboundHttp outbound)
    {
        outbound.Get("/rates/EUR").ReturnsJson(0.5m);

        var price = await client.GetFromJsonAsync<Price>("/prices/EUR");

        price!.Amount.Should().Be(20m);
        var request = outbound.Requests.Single();
        request.Method.Should().Be(HttpMethod.Get);
        request.Uri.AbsolutePath.Should().Be("/rates/EUR");
        request.ClientName.Should().Be("RatesClient");
    }
}
#endregion

#region outbound-http-sequence
[WebApp<ShopApiEntry>]
public partial class RatesOutageTests
{
    [VerifyTest]
    public async Task A_price_fails_while_the_rates_service_is_down(HttpClient client, OutboundHttp outbound)
    {
        outbound.Get("/rates/*")
            .ForClient<RatesClient>()
            .Returns(HttpStatusCode.ServiceUnavailable)
            .ReturnsJson(1m);

        var first = await client.GetAsync("/prices/USD");
        var second = await client.GetAsync("/prices/USD");

        first.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        outbound.Requests.Count.Should().Be(2);
    }
}
#endregion
