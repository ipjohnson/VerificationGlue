using Microsoft.Data.Sqlite;

namespace OrdersApi;

public sealed record CreateOrder(int Quantity);

public sealed record Order(long Id, int Quantity);

/// <summary>Creates the tables of the orders database when they do not exist.</summary>
public static class OrderSchema
{
    public static async Task CreateAsync(SqliteConnection connection, CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE IF NOT EXISTS orders (id INTEGER PRIMARY KEY, quantity INTEGER NOT NULL)";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

/// <summary>The orders in the database that <c>ConnectionStrings:Orders</c> names.</summary>
public sealed class OrderStore(IConfiguration configuration)
{
    private readonly string _connectionString = configuration.GetConnectionString("Orders")
        ?? throw new InvalidOperationException("ConnectionStrings:Orders is not set.");

    public async Task CreateSchemaAsync()
    {
        await using var connection = await OpenAsync();
        await OrderSchema.CreateAsync(connection);
    }

    public async Task<Order> AddAsync(int quantity)
    {
        await using var connection = await OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO orders (quantity) VALUES ($quantity) RETURNING id";
        command.Parameters.AddWithValue("$quantity", quantity);
        var id = (long)(await command.ExecuteScalarAsync())!;
        return new Order(id, quantity);
    }

    public async Task<IReadOnlyList<Order>> ListAsync()
    {
        await using var connection = await OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, quantity FROM orders ORDER BY id";
        await using var reader = await command.ExecuteReaderAsync();
        var orders = new List<Order>();
        while (await reader.ReadAsync())
        {
            orders.Add(new Order(reader.GetInt64(0), reader.GetInt32(1)));
        }

        return orders;
    }

    private async Task<SqliteConnection> OpenAsync()
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }
}
