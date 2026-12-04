using System.Runtime.CompilerServices;
using FixtureShop;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;

namespace Fixture;

[WebApp<FixtureShopEntry>(Scope = ContainerScope.Class)]
[AppSetting("Fixture:Level", "class")]
[AppEnvironment("Shared")]
public partial class SharedClassTests
{
    [VerifyTest]
    public async Task First_test_of_the_shared_class(HttpClient client, IHost host, Basket basket)
    {
        AppLog.Reached(nameof(First_test_of_the_shared_class), host, client);
        await AppTests.PostAsync(client, 41);

        basket.IsDisposed.Should().BeFalse();
    }

    [VerifyTest]
    public async Task Second_test_of_the_shared_class(HttpClient client, IHost host, Basket basket)
    {
        AppLog.Reached(nameof(Second_test_of_the_shared_class), host, client);
        await AppTests.PostAsync(client, 42);

        basket.IsDisposed.Should().BeFalse();
    }

    [VerifyTest]
    public void The_shared_app_reads_the_class_and_assembly_attributes(IHost host, IConfiguration configuration, IHostEnvironment environment)
    {
        AppLog.Reached(nameof(The_shared_app_reads_the_class_and_assembly_attributes), host, null);

        configuration["Fixture:Level"].Should().Be("class");
        configuration["Fixture:Assembly"].Should().Be("assembly");
        environment.EnvironmentName.Should().Be("Shared");
        host.Services.GetRequiredService<IServer>().Should().BeAssignableTo<TestServer>();
    }
}

[WebApp<FixtureShopEntry>(Scope = ContainerScope.Class)]
[Kestrel]
public partial class SharedKestrelTests
{
    [VerifyTest]
    public void First_test_of_the_shared_Kestrel_app(HttpClient client, IHost host)
    {
        AppLog.Reached(nameof(First_test_of_the_shared_Kestrel_app), host, client);

        (host.Services.GetRequiredService<IServer>() is TestServer).Should().BeFalse();
        client.BaseAddress!.Host.Should().Be("127.0.0.1");
        client.BaseAddress.Port.Should().BePositive();
    }

    [VerifyTest]
    public async Task Second_test_of_the_shared_Kestrel_app(HttpClient client, IHost host)
    {
        AppLog.Reached(nameof(Second_test_of_the_shared_Kestrel_app), host, client);

        var order = await AppTests.PostAsync(client, 1);

        client.BaseAddress!.Host.Should().Be("127.0.0.1");
        client.BaseAddress.Port.Should().BePositive();
        order.Id.Should().BePositive();
    }
}

[WebApp<FixtureShopEntry>(Scope = ContainerScope.Assembly)]
public partial class SharedAssemblyTests
{
    [VerifyTest]
    public void A_class_reaches_the_assembly_app(HttpClient client, IHost host, IConfiguration configuration)
    {
        AppLog.Reached(nameof(A_class_reaches_the_assembly_app), host, client);

        configuration["Fixture:Assembly"].Should().Be("assembly");
    }
}

[WebApp<FixtureShopEntry>(Scope = ContainerScope.Assembly)]
[AppSetting("Fixture:Class", "class")]
public partial class OtherSharedAssemblyTests
{
    [VerifyTest]
    public void Another_class_reaches_the_same_assembly_app(HttpClient client, IHost host, IConfiguration configuration)
    {
        AppLog.Reached(nameof(Another_class_reaches_the_same_assembly_app), host, client);

        configuration["Fixture:Assembly"].Should().Be("assembly");
        configuration["Fixture:Class"].Should().BeNull();
    }
}

/// <summary>
/// Writes which app and which client each test reached, and when each app stopped, to the file that
/// VG_ASPNET_FIXTURE_LOG names. Apps and clients get a number the first time a test sees them. The tests in
/// LeaseTests.cs write when they begin and end with a leased instance.
/// </summary>
public static class AppLog
{
    private static readonly string? s_path = Environment.GetEnvironmentVariable("VG_ASPNET_FIXTURE_LOG");
    private static readonly object s_lock = new();
    private static readonly ConditionalWeakTable<object, StrongBox<int>> s_ids = new();
    private static int s_next;

    public static void Reached(string test, IHost host, HttpClient? client)
    {
        var app = Id(host, out var first);
        if (first)
        {
            host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopped.Register(() => Write($"app {app} stopped"));
        }

        Write(client is null ? $"{test} reached app {app}" : $"{test} reached app {app} with client {Id(client, out _)}");
    }

    private static int Id(object value, out bool first)
    {
        lock (s_lock)
        {
            first = !s_ids.TryGetValue(value, out var id);
            if (first)
            {
                id = new StrongBox<int>(++s_next);
                s_ids.Add(value, id);
            }

            return id!.Value;
        }
    }

    public static void Write(string line)
    {
        if (s_path is not null)
        {
            lock (s_lock)
            {
                File.AppendAllText(s_path, line + "\n");
            }
        }
    }
}
