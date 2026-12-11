using System.Net;
using System.Net.Http.Json;
using RequestRulesApi;
using VerificationGlue.Data;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace TestsRequestRules;

[WebApp<RequestRulesApiEntry>]
public partial class CreateOrderTests
{
    #region each-invalid
    public static IEnumerable<InvalidCase<CreateOrder>> Rejected() => Generate.EachInvalid<CreateOrder>();

    [VerifyTest]
    [RowSource(nameof(Rejected))]
    public async Task Rejects_each_broken_rule(InvalidCase<CreateOrder> invalid, HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", invalid.Value);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    #endregion

    #region invalid-data
    [VerifyTest, InvalidData(MaxRows = 20)]
    public async Task Rejects_each_broken_rule_of_the_request(CreateOrder order, HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", order);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    #endregion

    [VerifyTest]
    public async Task Accepts_a_valid_order([Generate] CreateOrder order, HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", order);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
