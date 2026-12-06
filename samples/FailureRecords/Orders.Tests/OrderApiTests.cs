using System.Net;
using System.Net.Http.Json;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace Orders.Tests;

[WebAppEntry]
public sealed partial class OrdersApiEntry;

#region record-http
[WebApp<OrdersApiEntry>]
public partial class OrderApiTests
{
    [VerifyTest]
    public async Task A_new_order_can_be_read_at_its_location(HttpClient client)
    {
        var created = await client.PostAsJsonAsync("/orders", new { Prices = new[] { 10, 20 } });
        var read = await client.GetAsync(created.Headers.Location);

        read.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
#endregion
