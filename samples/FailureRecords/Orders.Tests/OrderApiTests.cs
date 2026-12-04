using System.Net;
using System.Net.Http.Json;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;
using static VerificationGlue.VerifySyntax;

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

        Verify(read.StatusCode == HttpStatusCode.OK);
    }
}
#endregion
