using Microsoft.Data.Sqlite;
using OrdersApi;
using TestsPools;
using VerificationGlue.Tests;

#region orders-database-pool
[assembly: Pool<OrdersDatabase>(Size = 2)]
#endregion

namespace TestsPools;

#region orders-database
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
#endregion
