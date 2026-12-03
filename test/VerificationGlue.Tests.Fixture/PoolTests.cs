using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

[assembly: Pool<Fixture.LeasedDatabase>(Size = 2)]

namespace Fixture;

/// <summary>A database that one test at a time holds. It starts only when a test leases it.</summary>
public sealed class LeasedDatabase : IPooledFixture<LeasedDatabase>
{
    private int _rows;

    private LeasedDatabase(string name) => Name = name;

    public string Name { get; }

    public static ValueTask<LeasedDatabase> StartAsync(TestFixtureContext context)
    {
        var database = new LeasedDatabase($"pool_{context.Slot}_{context.InstanceName}");
        Log.Write($"leased database started: {database.Name}");
        return new(database);
    }

    public int Insert() => Interlocked.Increment(ref _rows);

    public ValueTask ResetAsync(PoolResetContext context)
    {
        _rows = 0;
        Log.Write($"leased database reset: {Name}");
        return default;
    }

    public ValueTask DisposeAsync()
    {
        Log.Write($"leased database disposed: {Name}");
        return default;
    }
}

public partial class LeaseTests
{
    [VerifyTest]
    public void First_leases_a_clean_database(LeasedDatabase database) => Uses(nameof(First_leases_a_clean_database), database);

    [VerifyTest]
    public void Second_leases_a_clean_database(LeasedDatabase database) => Uses(nameof(Second_leases_a_clean_database), database);

    [VerifyTest]
    public void Third_leases_a_clean_database(LeasedDatabase database) => Uses(nameof(Third_leases_a_clean_database), database);

    [VerifyTest]
    public void Fourth_leases_a_clean_database(LeasedDatabase database) => Uses(nameof(Fourth_leases_a_clean_database), database);

    private static void Uses(string test, LeasedDatabase database)
    {
        Log.Write($"{test} used {database.Name}");
        Verify(database.Insert() == 1);
    }
}
