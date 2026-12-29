using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ShopApi;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;

namespace TestsWebApplicationFactory;

public partial class OrderTests
{
    #region waf-on-verificationglue-tests
    [VerifyTest]
    public async Task Post_saves_the_order()
    {
        await using var factory = new WebApplicationFactory<OrderStore>();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        response.IsSuccessStatusCode.Should().BeTrue();
        order!.Quantity.Should().Be(2);
    }
    #endregion

    [VerifyTest]
    public async Task The_content_root_is_the_app_s_project_directory()
    {
        await using var factory = new WebApplicationFactory<OrderStore>();

        var root = factory.Services.GetRequiredService<IHostEnvironment>().ContentRootPath;

        File.Exists(Path.Combine(root, "ShopApi.csproj")).Should().BeTrue();
    }
}
