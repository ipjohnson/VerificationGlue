using VerificationGlue.Fluent;
using VerificationGlue.Tests;

#region tests-default-group
[assembly: ScheduleGroup("default", MaxParallel = 0)]
#endregion

#region tests-scheduler-attribute
[assembly: Scheduler<TestsScheduling.ShardScheduler>]
#endregion

namespace TestsScheduling;

/// <summary>A database that counts the queries running at once.</summary>
public static class OrderDatabase
{
    private static int s_open;

    public static int Open => Volatile.Read(ref s_open);

    /// <summary>Runs a query and returns how many queries were running with it, itself included.</summary>
    public static async Task<int> QueryAsync()
    {
        var open = Interlocked.Increment(ref s_open);
        try
        {
            await Task.Delay(100);
            return open;
        }
        finally
        {
            Interlocked.Decrement(ref s_open);
        }
    }
}

/// <summary>A payment sandbox that one test at a time may use.</summary>
public static class PaymentsSandbox
{
    private static int s_users;

    public static int Users => Volatile.Read(ref s_users);

    /// <summary>Uses the sandbox and returns true when no other test used it at the same time.</summary>
    public static async Task<bool> UseAloneAsync()
    {
        var alone = Interlocked.Increment(ref s_users) == 1;
        try
        {
            await Task.Delay(100);
            return alone;
        }
        finally
        {
            Interlocked.Decrement(ref s_users);
        }
    }
}

#region tests-schedule-group
[ScheduleGroup("database", MaxParallel = 2)]
public partial class OrderRepositoryTests
{
    [VerifyTest]
    public async Task Saves_an_order() => (await OrderDatabase.QueryAsync()).Should().BeLessThanOrEqualTo(2);

    [VerifyTest]
    public async Task Loads_an_order() => (await OrderDatabase.QueryAsync()).Should().BeLessThanOrEqualTo(2);

    [VerifyTest]
    public async Task Deletes_an_order() => (await OrderDatabase.QueryAsync()).Should().BeLessThanOrEqualTo(2);
}
#endregion

#region tests-resource
public partial class PaymentTests
{
    [VerifyTest]
    [Resource("payments-sandbox")]
    public async Task Charges_a_card() => (await PaymentsSandbox.UseAloneAsync()).Should().BeTrue();

    [VerifyTest]
    [Resource("payments-sandbox")]
    public async Task Refunds_a_card() => (await PaymentsSandbox.UseAloneAsync()).Should().BeTrue();
}
#endregion

#region tests-run-after
[ScheduleGroup("reports")]
[RunAfter("database")]
public partial class DailyReportTests
{
    [VerifyTest]
    public void Starts_after_the_database_tests() => OrderDatabase.Open.Should().Be(0);
}
#endregion

#region tests-not-in-parallel
public partial class CurrencySettingTests
{
    [VerifyTest]
    [NotInParallel]
    public async Task Reads_the_currency_from_the_environment()
    {
        Environment.SetEnvironmentVariable("ORDERS_CURRENCY", "EUR");
        try
        {
            await Task.Delay(100);
            Environment.GetEnvironmentVariable("ORDERS_CURRENCY").Should().Be("EUR");
            OrderDatabase.Open.Should().Be(0);
            PaymentsSandbox.Users.Should().Be(0);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ORDERS_CURRENCY", null);
        }
    }
}
#endregion

#region tests-exclusive-group
[ScheduleGroup("process-settings", MaxParallel = 1, Exclusive = true)]
public partial class RegionSettingTests
{
    [VerifyTest]
    public async Task Reads_the_region_from_the_environment()
    {
        Environment.SetEnvironmentVariable("ORDERS_REGION", "eu");
        try
        {
            await Task.Delay(100);
            Environment.GetEnvironmentVariable("ORDERS_REGION").Should().Be("eu");
            OrderDatabase.Open.Should().Be(0);
            PaymentsSandbox.Users.Should().Be(0);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ORDERS_REGION", null);
        }
    }

    [VerifyTest]
    public void Runs_with_no_test_of_another_group()
    {
        OrderDatabase.Open.Should().Be(0);
        PaymentsSandbox.Users.Should().Be(0);
    }
}
#endregion

#region tests-attribute-group
/// <summary>Sets <c>ORDERS_REGION</c> around each test it marks, so its tests run in the exclusive group below.</summary>
[ScheduleGroup("process-settings", MaxParallel = 1, Exclusive = true)]
[AttributeUsage(AttributeTargets.Method)]
public sealed class RegionAttribute(string region) : Attribute, ITestMiddleware
{
    public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        Environment.SetEnvironmentVariable("ORDERS_REGION", region);
        try
        {
            await next();
        }
        finally
        {
            Environment.SetEnvironmentVariable("ORDERS_REGION", null);
        }
    }
}

public partial class RegionAttributeTests
{
    [VerifyTest]
    [Region("us")]
    public void Reads_the_region_that_its_attribute_sets()
    {
        Environment.GetEnvironmentVariable("ORDERS_REGION").Should().Be("us");
        OrderDatabase.Open.Should().Be(0);
        PaymentsSandbox.Users.Should().Be(0);
    }
}
#endregion

#region tests-custom-test-attribute
/// <summary>Marks a smoke test. A method with only <c>[SmokeTest]</c> is a test, and its tests run in the group <c>smoke</c>.</summary>
[ScheduleGroup("smoke", MaxParallel = 1)]
[AttributeUsage(AttributeTargets.Method)]
public sealed class SmokeTestAttribute : Attribute, ITestAttribute;

public partial class StartupTests
{
    [SmokeTest]
    public void Has_a_processor_to_run_on() => Environment.ProcessorCount.Should().BeGreaterThan(0);
}
#endregion

#region tests-shard-scheduler
/// <summary>
/// Runs every n-th test when <c>VG_SHARD</c> is set to "index/count", such as "0/2" on one machine and
/// "1/2" on another, and leaves the rest to the default scheduler's rules.
/// </summary>
public sealed class ShardScheduler : ITestScheduler
{
    private readonly DefaultTestScheduler _default = new();

    public ValueTask RunAsync(IReadOnlyList<ScheduledTest> tests, Func<ScheduledTest, ValueTask> run, CancellationToken cancellationToken)
    {
        if (Environment.GetEnvironmentVariable("VG_SHARD")?.Split('/') is not [var index, var count])
        {
            return _default.RunAsync(tests, run, cancellationToken);
        }

        var shard = tests.Where((test, position) => position % int.Parse(count) == int.Parse(index)).ToArray();
        return _default.RunAsync(shard, run, cancellationToken);
    }
}
#endregion
