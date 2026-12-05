# Lease a database for each app test

At the end of this page your app tests run in parallel, and the app of each test writes to a database that no other running test uses. The databases come from a pool that holds fewer databases than there are tests. No static field holds them, and each one is disposed once, after the last test.

The examples test the OrdersApi app in [`samples/OrdersApi`](../../samples/OrdersApi). It stores orders in the SQLite database that `ConnectionStrings:Orders` names:

<!-- snippet: orders-api-program -->
<a id='snippet-orders-api-program'></a>
```cs
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<OrderStore>();

var app = builder.Build();
await app.Services.GetRequiredService<OrderStore>().CreateSchemaAsync();

app.MapPost("/orders", (CreateOrder request, OrderStore store) => store.AddAsync(request.Quantity));
app.MapGet("/orders", (OrderStore store) => store.ListAsync());

app.Run();
```
<sup><a href='/samples/OrdersApi/Program.cs#L3-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-orders-api-program' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`OrderStore` reads the connection string from `IConfiguration` and opens a connection for each request.

## Write the pooled database

A type that one test at a time holds implements `IPooledFixture<TSelf>`. It is an `ITestFixture<TSelf>` with one more method, `ResetAsync`. This one is an in-memory SQLite database, which lives while a connection to it is open:

<!-- snippet: orders-database -->
<a id='snippet-orders-database'></a>
```cs
public sealed class OrdersDatabase : IPooledFixture<OrdersDatabase>
{
    // An in-memory SQLite database lives while a connection to it is open, so each instance holds one.
    private readonly SqliteConnection _connection;

    private OrdersDatabase(SqliteConnection connection, string connectionString)
    {
        _connection = connection;
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    public static async ValueTask<OrdersDatabase> StartAsync(TestFixtureContext context)
    {
        var connectionString = $"Data Source=orders_{context.InstanceName};Mode=Memory;Cache=Shared";
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(context.CancellationToken);
        await OrderSchema.CreateAsync(connection, context.CancellationToken);

        context.Output.WriteLine($"Started the orders database in slot {context.Slot}");
        return new OrdersDatabase(connection, connectionString);
    }

    public void Configure(TestScope scope) => scope.AddSetting("ConnectionStrings:Orders", ConnectionString);

    public async ValueTask ResetAsync(PoolResetContext context)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = "DELETE FROM orders";
        await command.ExecuteNonQueryAsync(context.CancellationToken);
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    public async Task<long> CountOrdersAsync()
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM orders";
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
```
<sup><a href='/samples/TestsPools/OrdersDatabase.cs#L12-L57' title='Snippet source file'>snippet source</a> | <a href='#snippet-orders-database' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `StartAsync` starts one database. `TestFixtureContext.InstanceName` is unique to the instance and the test process, so two databases never get the same name. `TestFixtureContext.Slot` is the instance's place in the pool, from 0 to `Size - 1`.
- `Configure` runs on the scope of the test that leased the database, before the runner builds that test's app. `AddSetting` puts the connection string in the configuration of that app only. It replaces an `[AppSetting]` and a value from `appsettings.json` with the same key.
- `ResetAsync` runs after each test that held the database, whether the test passed or failed. Here it deletes the rows, so the next test finds an empty table.
- `DisposeAsync` runs once for each database, after the last test. Closing the connection drops the in-memory database.

A database on a server follows the same shape. `StartAsync` creates a database named after `InstanceName`, `ResetAsync` deletes its rows, and `DisposeAsync` drops it. The server itself is a `[Fixture<T>]`, as [Share a fixture across tests](share-a-fixture-across-tests.md) shows, and `StartAsync` reads it with `context.Scope.GetValue<T>()`.

## Declare the pool

One attribute on the assembly declares the pool and its size:

<!-- snippet: orders-database-pool -->
<a id='snippet-orders-database-pool'></a>
```cs
[assembly: Pool<OrdersDatabase>(Size = 2)]
```
<sup><a href='/samples/TestsPools/OrdersDatabase.cs#L6-L8' title='Snippet source file'>snippet source</a> | <a href='#snippet-orders-database-pool' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The pool starts a database only when a test needs one and none is free. A run that selects one test starts one database.

## Lease a database in each test

`[Lease<OrdersDatabase>]` on the class makes each of its tests lease one database. A test that takes an `OrdersDatabase` parameter gets the database that its app uses. Without the attribute, a test leases one database when it takes an `OrdersDatabase` parameter.

<!-- snippet: order-tests-lease -->
<a id='snippet-order-tests-lease'></a>
```cs
[WebApp<OrdersApiEntry>]
[Lease<OrdersDatabase>]
public partial class OrderTests
{
    [VerifyTest]
    public async Task Post_saves_the_order_in_the_leased_database(HttpClient client, OrdersDatabase database)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(2));

        (await database.CountOrdersAsync()).Should().Be(1);
    }

    [VerifyTest]
    public void The_app_reads_the_connection_string_of_the_leased_database(IConfiguration configuration, OrdersDatabase database)
    {
        configuration.GetConnectionString("Orders").Should().Be(database.ConnectionString);
    }

    [VerifyTest]
    public async Task Get_lists_only_the_orders_of_this_test(HttpClient client)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(1));
        await client.PostAsJsonAsync("/orders", new CreateOrder(5));

        var orders = await client.GetFromJsonAsync<Order[]>("/orders");

        orders!.Select(order => order.Quantity).Should().Equal([1, 5]);
    }
}
```
<sup><a href='/samples/TestsPools/OrderTests.cs#L10-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-order-tests-lease' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`OrderTests` in the sample has six tests and the pool has two databases. The scheduler starts a test only when a database is free, so at most two tests run at a time and the others wait. A waiting test holds nothing, so it cannot keep a running test from finishing. `Get_lists_only_the_orders_of_this_test` sees its two orders and no order of the test that runs beside it.

The scheduler counts a pool together with the test's `[ScheduleGroup]` and `[Resource]` keys, as [Scheduling groups and resources](scheduling-groups-and-resources.md) describes. A lease of more databases than the pool holds is build error [VGT0018](../diagnostics/VGT0018.md).

## Add a service instead of a setting

An app reads settings. A container from `[Container<T>]` reads them only when its bootstrap implements `IReadsTestSettings`. For any other container, `Configure` adds the instance, or a service built on it, with `TestScope.AddOverride<TService>(instance)`. The override replaces the container's or the app's registration of that service for the test that holds the instance.

`LeasedShop` in [`test/VerificationGlue.Tests.AspNetCore.Fixture/LeaseTests.cs`](../../test/VerificationGlue.Tests.AspNetCore.Fixture/LeaseTests.cs) is an `IOrderStore`. Its `Configure` adds a connection string setting and `scope.AddOverride<IOrderStore>(this)`. Six app tests share a pool of two, and each checks that its app reads the setting and returns the instance its test holds.

## A shared app cannot read a lease

An app with `Scope = ContainerScope.Class` or `ContainerScope.Assembly` is built once for many tests, so it cannot point at the database that one test holds. A test under a shared app whose leased instance adds a setting fails with a message that names the setting. One whose instance adds an override fails with VGT0008. Give the app `Scope = ContainerScope.Test`, which is the default, or give the class one database with `[Fixture<T>(Scope = TestScopeKind.Class)]`. [Share an app across a class](share-an-app-across-a-class.md) describes shared apps.

## Next

- [Share a fixture across tests](share-a-fixture-across-tests.md), for a value that every test uses at the same time, and for `PoolResetContext.Replace()` and what happens when an instance fails to start
- [Configure the app for a test](configure-the-app-for-a-test.md)
- [Scheduling groups and resources](scheduling-groups-and-resources.md)
- [The design of fixtures, pools and leases](../design/fixtures-and-leases.md)
