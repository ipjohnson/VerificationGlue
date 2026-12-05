using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Hosting;
using ShopApi;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace MigrateFromWebApplicationFactory.After;

#region migrate-from-waf-custom-factory-after
[WebApp<ShopApiEntry>]
[AppEnvironment("Staging")]
[AppSetting("Orders:MaxQuantity", "3")]
public partial class StagingTests
{
    [VerifyTest]
    public void The_app_runs_as_staging(IHostEnvironment environment)
    {
        environment.IsStaging().Should().BeTrue();
    }

    [VerifyTest]
    public async Task Post_rejects_more_than_the_staging_maximum(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(4));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
#endregion
