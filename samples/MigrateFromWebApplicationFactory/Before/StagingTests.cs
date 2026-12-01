using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ShopApi;
using Xunit;

namespace MigrateFromWebApplicationFactory.Before;

#region migrate-from-waf-custom-factory-before
public sealed class StagingShopFactory : WebApplicationFactory<OrderStore>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Staging");
        builder.UseSetting("Orders:MaxQuantity", "3");
    }
}

public class StagingTests(StagingShopFactory factory) : IClassFixture<StagingShopFactory>
{
    [Fact]
    public void The_app_runs_as_staging()
    {
        var environment = factory.Services.GetRequiredService<IHostEnvironment>();

        Assert.True(environment.IsStaging());
    }

    [Fact]
    public async Task Post_rejects_more_than_the_staging_maximum()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(4), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
#endregion
