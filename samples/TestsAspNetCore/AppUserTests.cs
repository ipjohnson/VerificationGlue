using System.Net;
using System.Net.Http.Json;
using ShopApi;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;
using static VerificationGlue.VerifySyntax;

namespace TestsAspNetCore;

#region app-user-test
[WebApp<ShopApiEntry>]
public partial class RefundTests
{
    [VerifyTest]
    [AppUser("alice", Roles = ["admin"])]
    public async Task An_admin_can_refund(HttpClient client)
    {
        var response = await client.PostAsync("/orders/7/refund", null);
        var refund = await response.Content.ReadFromJsonAsync<Refund>();

        Verify(response.StatusCode == HttpStatusCode.OK);
        Verify(refund == new Refund(7, "alice"));
    }

    [VerifyTest]
    public async Task An_anonymous_caller_cannot_refund(HttpClient client)
    {
        var response = await client.PostAsync("/orders/7/refund", null);

        Verify(response.StatusCode == HttpStatusCode.Unauthorized);
    }

    [VerifyTest]
    [AppUser("bob", Roles = ["clerk"])]
    public async Task A_clerk_cannot_refund(HttpClient client)
    {
        var response = await client.PostAsync("/orders/7/refund", null);

        Verify(response.StatusCode == HttpStatusCode.Forbidden);
    }
}
#endregion

#region app-user-shared
[WebApp<ShopApiEntry>(Scope = ContainerScope.Class)]
[AppUser("alice", Roles = ["admin"])]
public partial class SharedRefundTests
{
    [VerifyTest]
    public async Task Alice_refunds_through_the_shared_app(HttpClient client)
    {
        var refund = await (await client.PostAsync("/orders/1/refund", null)).Content.ReadFromJsonAsync<Refund>();

        Verify(refund!.RefundedBy == "alice");
    }

    [VerifyTest]
    [AppUser("carol", Roles = ["admin"])]
    public async Task Carol_refunds_through_the_same_app(HttpClient client)
    {
        var refund = await (await client.PostAsync("/orders/2/refund", null)).Content.ReadFromJsonAsync<Refund>();

        Verify(refund!.RefundedBy == "carol");
    }
}
#endregion
