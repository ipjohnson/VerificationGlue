using System.Net.Http.Json;
using FixtureShop;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VerificationGlue.Fluent;
using VerificationGlue.Mocks;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace Fixture;

[WebApp<FixtureShopEntry>]
public partial class KestrelTests
{
    [VerifyTest]
    [Kestrel]
    public void Listens_on_a_free_loopback_port_that_the_client_names(HttpClient client, IHost host)
    {
        var server = host.Services.GetRequiredService<IServer>();
        var address = new Uri(server.Features.Get<IServerAddressesFeature>()!.Addresses.Single());

        (server is TestServer).Should().BeFalse();
        address.Host.Should().Be("127.0.0.1");
        address.Port.Should().BePositive();
        client.BaseAddress.Should().Be(address);
    }

    [VerifyTest]
    [Kestrel]
    public async Task A_client_the_test_makes_reaches_the_app(HttpClient client)
    {
        using var other = new HttpClient { BaseAddress = client.BaseAddress };

        var orders = await other.GetFromJsonAsync<Order[]>("/orders");

        orders.Should().BeEmpty();
    }

    [VerifyTest]
    [Kestrel]
    public async Task The_mock_reaches_the_app_on_Kestrel(HttpClient client, [Mock] IClock clock)
    {
        clock.Now.Returns(new DateTime(2026, 11, 18));

        var response = await client.PostAsJsonAsync("/orders", new CreateOrder(2));
        var order = await response.Content.ReadFromJsonAsync<Order>();

        order!.Created.Should().Be(new DateTime(2026, 11, 18));
    }

    [VerifyTest]
    public void A_test_without_Kestrel_stays_on_TestServer(HttpClient client, IHost host)
    {
        host.Services.GetRequiredService<IServer>().Should().BeAssignableTo<TestServer>();
        client.BaseAddress.Should().Be(new Uri("http://localhost/"));
    }

    /// <summary>
    /// An assembly attribute would move every test in this fixture to Kestrel, so this test passes the
    /// attributes of each scope to the bootstrap itself, widest first, as the runner does.
    /// </summary>
    [VerifyTest]
    public async Task Kestrel_on_the_assembly_applies_to_the_tests_under_it()
    {
        var assembly = await IsOnKestrelAsync([new KestrelAttribute()]);
        var assemblyAndClass = await IsOnKestrelAsync([new KestrelAttribute(), new AppEnvironmentAttribute("Class")]);
        var assemblyClassAndMethod = await IsOnKestrelAsync([new KestrelAttribute(), new AppEnvironmentAttribute("Class"), new AppEnvironmentAttribute("Method")]);
        var classOnly = await IsOnKestrelAsync([new AppEnvironmentAttribute("Class")]);

        assembly.Should().BeTrue();
        assemblyAndClass.Should().BeTrue();
        assemblyClassAndMethod.Should().BeTrue();
        classOnly.Should().BeFalse();
    }

    private static async Task<bool> IsOnKestrelAsync(Attribute[] attributes)
    {
        await using var app = await WebAppBootstrap<FixtureShopEntry>.StartAsync("kestrel", attributes, [], new NoOutput(), CancellationToken.None);
        if (app.Client.BaseAddress is not { Host: "127.0.0.1", Port: > 0 })
        {
            return false;
        }

        var orders = await app.Client.GetFromJsonAsync<Order[]>("/orders");
        return orders is { Length: 0 };
    }

    private sealed class NoOutput : ITestOutput
    {
        public void WriteLine(string message)
        {
        }
    }
}

[WebApp<FixtureShopEntry>]
[Kestrel]
public partial class ClassKestrelTests
{
    [VerifyTest]
    public async Task Kestrel_on_the_class_applies_to_each_test(HttpClient client, IHost host)
    {
        var orders = await client.GetFromJsonAsync<Order[]>("/orders");

        (host.Services.GetRequiredService<IServer>() is TestServer).Should().BeFalse();
        client.BaseAddress!.Host.Should().Be("127.0.0.1");
        client.BaseAddress.Port.Should().BePositive();
        orders.Should().BeEmpty();
    }

    [VerifyTest]
    public void Kestrel_on_the_class_applies_to_another_test(HttpClient client)
    {
        client.BaseAddress!.Host.Should().Be("127.0.0.1");
        client.BaseAddress.Port.Should().BePositive();
    }
}

[WebApp<NoArgsAppEntry>]
public partial class NoArgsKestrelTests
{
    [VerifyTest]
    [Kestrel]
    public async Task An_app_that_does_not_pass_args_listens_on_the_loopback_port(HttpClient client)
    {
        var environment = await client.GetStringAsync("/environment");

        client.BaseAddress!.Host.Should().Be("127.0.0.1");
        client.BaseAddress.Port.Should().BePositive();
        environment.Should().Be("Production");
    }
}
