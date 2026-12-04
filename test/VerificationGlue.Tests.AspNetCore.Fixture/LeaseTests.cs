using System.Net.Http.Json;
using FixtureShop;
using Microsoft.Extensions.Configuration;
using VerificationGlue.Tests;
using VerificationGlue.Tests.AspNetCore;
using static VerificationGlue.VerifySyntax;

[assembly: Pool<Fixture.LeasedShop>(Size = 2)]
[assembly: Pool<Fixture.LeasedConnection>(Size = 1)]

namespace Fixture;

/// <summary>
/// An order store that one test at a time holds. Its Configure points the app of the test that leased it at
/// it, with a connection string setting and an <see cref="IOrderStore"/> override.
/// </summary>
public sealed class LeasedShop : IPooledFixture<LeasedShop>, IOrderStore
{
    private readonly List<Order> _orders = [];

    private LeasedShop(string name) => Name = name;

    public string Name { get; }

    public IReadOnlyList<Order> Orders
    {
        get
        {
            lock (_orders)
            {
                return [.. _orders];
            }
        }
    }

    public static ValueTask<LeasedShop> StartAsync(TestFixtureContext context) => new(new LeasedShop($"shop_{context.Slot}_{context.InstanceName}"));

    public void Configure(TestScope scope)
    {
        scope.AddSetting("ConnectionStrings:Shop", Name);
        scope.AddOverride<IOrderStore>(this);
    }

    public Order Add(int quantity, DateTime created)
    {
        lock (_orders)
        {
            var order = new Order(_orders.Count + 1, quantity, created);
            _orders.Add(order);
            return order;
        }
    }

    public ValueTask ResetAsync(PoolResetContext context)
    {
        lock (_orders)
        {
            _orders.Clear();
        }

        return default;
    }

    public ValueTask DisposeAsync() => default;
}

/// <summary>A pooled connection string. Its Configure adds a setting and no override.</summary>
public sealed class LeasedConnection : IPooledFixture<LeasedConnection>
{
    private LeasedConnection(string name) => Name = name;

    public string Name { get; }

    public static ValueTask<LeasedConnection> StartAsync(TestFixtureContext context) => new(new LeasedConnection($"connection_{context.InstanceName}"));

    public void Configure(TestScope scope) => scope.AddSetting("ConnectionStrings:Leased", Name);

    public ValueTask ResetAsync(PoolResetContext context) => default;

    public ValueTask DisposeAsync() => default;
}

/// <summary>
/// Six tests share a pool of two shops, and their group runs four at a time. Each test waits until another
/// test of the class runs beside it, so the log shows two leases at once whatever the processor count.
/// </summary>
[WebApp<FixtureShopEntry>]
[Lease<LeasedShop>]
[ScheduleGroup("leased-apps", MaxParallel = 4)]
public partial class LeasedAppTests
{
    private static int s_running;

    [VerifyTest]
    public Task First_app_reads_its_leased_shop(HttpClient client, IConfiguration configuration, IOrderStore store, LeasedShop shop) =>
        UsesAsync(nameof(First_app_reads_its_leased_shop), client, configuration, store, shop);

    [VerifyTest]
    public Task Second_app_reads_its_leased_shop(HttpClient client, IConfiguration configuration, IOrderStore store, LeasedShop shop) =>
        UsesAsync(nameof(Second_app_reads_its_leased_shop), client, configuration, store, shop);

    [VerifyTest]
    public Task Third_app_reads_its_leased_shop(HttpClient client, IConfiguration configuration, IOrderStore store, LeasedShop shop) =>
        UsesAsync(nameof(Third_app_reads_its_leased_shop), client, configuration, store, shop);

    [VerifyTest]
    public Task Fourth_app_reads_its_leased_shop(HttpClient client, IConfiguration configuration, IOrderStore store, LeasedShop shop) =>
        UsesAsync(nameof(Fourth_app_reads_its_leased_shop), client, configuration, store, shop);

    [VerifyTest]
    public Task Fifth_app_reads_its_leased_shop(HttpClient client, IConfiguration configuration, IOrderStore store, LeasedShop shop) =>
        UsesAsync(nameof(Fifth_app_reads_its_leased_shop), client, configuration, store, shop);

    [VerifyTest]
    public Task Sixth_app_reads_its_leased_shop(HttpClient client, IConfiguration configuration, IOrderStore store, LeasedShop shop) =>
        UsesAsync(nameof(Sixth_app_reads_its_leased_shop), client, configuration, store, shop);

    private static async Task UsesAsync(string test, HttpClient client, IConfiguration configuration, IOrderStore store, LeasedShop shop)
    {
        AppLog.Write($"lease {test} began with {shop.Name}");
        Interlocked.Increment(ref s_running);
        try
        {
            var waited = TimeSpan.Zero;
            while (Volatile.Read(ref s_running) < 2 && waited < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(20);
                waited += TimeSpan.FromMilliseconds(20);
            }

            var response = await client.PostAsJsonAsync("/orders", new CreateOrder(1));

            Verify(response.IsSuccessStatusCode);
            Verify(configuration.GetConnectionString("Shop") == shop.Name);
            Verify(ReferenceEquals(store, shop));
            Verify(shop.Orders.Count == 1);
        }
        finally
        {
            AppLog.Write($"lease {test} ended with {shop.Name}");
            Interlocked.Decrement(ref s_running);
        }
    }
}

[WebApp<FixtureShopEntry>(Scope = ContainerScope.Class)]
[Lease<LeasedShop>]
public partial class SharedAppLeasedOverrideTests
{
    [VerifyTest]
    public void A_leased_override_fails_its_test_under_a_shared_app(HttpClient client) => Verify(client is not null);
}

[WebApp<FixtureShopEntry>(Scope = ContainerScope.Class)]
[Lease<LeasedConnection>]
public partial class SharedAppLeasedSettingTests
{
    [VerifyTest]
    public void A_leased_setting_fails_its_test_under_a_shared_app(HttpClient client) => Verify(client is not null);
}
