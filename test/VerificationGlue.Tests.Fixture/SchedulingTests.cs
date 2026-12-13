using System.Reflection;
using VerificationGlue.Fluent;
using VerificationGlue.Tests;
using VerificationGlue.Tests.Benchmarks;

[assembly: Use<Fixture.InFlightMiddleware>]

namespace Fixture;

/// <summary>
/// Counts the tests of groups that are not exclusive while they run, and how many of them have started,
/// so a test of an exclusive group can log whether any other test was in flight beside it.
/// </summary>
public sealed class InFlightMiddleware : ITestMiddleware
{
    private static int s_running;
    private static int s_started;

    public static int Running => Volatile.Read(ref s_running);

    public static int Started => Volatile.Read(ref s_started);

    /// <summary>
    /// The <c>[ScheduleGroup]</c> that the generator reads for the test: the method's, an attribute class's, then the
    /// class's. <see cref="TestContext.Method"/> is null unless the generator needs it, so an attribute class's group is
    /// read from the attributes of the test.
    /// </summary>
    private static ScheduleGroupAttribute? Group(TestContext context) =>
        context.Method?.GetCustomAttribute<ScheduleGroupAttribute>()
        ?? context.Attributes.Select(attribute => attribute.GetType().GetCustomAttribute<ScheduleGroupAttribute>()).LastOrDefault(group => group is not null)
        ?? context.TestClass.GetCustomAttribute<ScheduleGroupAttribute>();

    /// <summary>
    /// True when the narrowest group declaration in <see cref="TestContext.Attributes"/>, which ends with the method's,
    /// is a <c>[NotInParallel]</c> without keys.
    /// </summary>
    private static bool NotInParallel(TestContext context) =>
        context.Attributes.LastOrDefault(attribute => attribute is ScheduleGroupAttribute or NotInParallelAttribute { Keys.Count: 0 })
            is NotInParallelAttribute;

    public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        if (Group(context)?.Exclusive == true || NotInParallel(context))
        {
            await next();
            return;
        }

        Interlocked.Increment(ref s_started);
        Interlocked.Increment(ref s_running);
        try
        {
            await next();
        }
        finally
        {
            Interlocked.Decrement(ref s_running);
        }
    }
}

/// <summary>
/// Logs "start {group} {test}" and "end {group} {test}" around a short wait, so the specs can tell
/// from the log which tests ran at the same time.
/// </summary>
public static class Timed
{
    public static async Task RunAsync(string group, string test)
    {
        Log.Write($"start {group} {test}");
        await Task.Delay(300);
        Log.Write($"end {group} {test}");
    }
}

[ScheduleGroup("database", MaxParallel = 2)]
public partial class DatabaseGroupTests
{
    [VerifyTest]
    public Task Database_first() => Timed.RunAsync("database", nameof(Database_first));

    [VerifyTest]
    public Task Database_second() => Timed.RunAsync("database", nameof(Database_second));

    [VerifyTest]
    public Task Database_third() => Timed.RunAsync("database", nameof(Database_third));

    [VerifyTest]
    public Task Database_fourth() => Timed.RunAsync("database", nameof(Database_fourth));
}

[ScheduleGroup("reports")]
[RunAfter("database")]
public partial class ReportGroupTests
{
    [VerifyTest]
    public Task Report_first() => Timed.RunAsync("reports", nameof(Report_first));

    [VerifyTest]
    public Task Report_second() => Timed.RunAsync("reports", nameof(Report_second));
}

/// <summary>
/// Logs "start" and "end" lines as <see cref="Timed"/> does, each with how many tests of other groups
/// were running and how many had started.
/// </summary>
public static class Alone
{
    public static async Task RunAsync(string group, string test)
    {
        Log.Write($"start {group} {test} running={InFlightMiddleware.Running} started={InFlightMiddleware.Started}");
        await Task.Delay(300);
        Log.Write($"end {group} {test} running={InFlightMiddleware.Running} started={InFlightMiddleware.Started}");
    }
}

[ScheduleGroup("maintenance", MaxParallel = 2, Exclusive = true)]
public partial class MaintenanceTests
{
    [VerifyTest]
    public Task Maintenance_first() => Alone.RunAsync("maintenance", nameof(Maintenance_first));

    [VerifyTest]
    public Task Maintenance_second() => Alone.RunAsync("maintenance", nameof(Maintenance_second));

    [VerifyTest]
    public Task Maintenance_third() => Alone.RunAsync("maintenance", nameof(Maintenance_third));
}

[ScheduleGroup("lockdown", Exclusive = true)]
public partial class LockdownTests
{
    [VerifyTest]
    public Task Lockdown_first() => Alone.RunAsync("lockdown", nameof(Lockdown_first));

    [VerifyTest]
    public Task Lockdown_second() => Alone.RunAsync("lockdown", nameof(Lockdown_second));
}

public sealed class ParserBenchmarks;

/// <summary>A test whose attribute's class declares the exclusive group "benchmarks", and whose class names no group.</summary>
public partial class BenchmarkGroupTests
{
    [BenchmarkTest<ParserBenchmarks>]
    public Task Benchmark_runs_alone() => Alone.RunAsync("benchmarks", nameof(Benchmark_runs_alone));
}

/// <summary>
/// Logs the lines of <see cref="Alone"/> before the test's body runs. Middleware runs outside the body, so a test
/// with an empty body can still log when it ran.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class LogsAloneAttribute(string group, string test) : Attribute, ITestMiddleware
{
    public async ValueTask InvokeAsync(TestContext context, Func<ValueTask> next)
    {
        await Alone.RunAsync(group, test);
        await next();
    }
}

/// <summary>
/// Two <c>[AllocationTest]</c> tests, whose attribute's class declares the exclusive group "allocations", and a
/// test of the default group in the same class. The allocation tests have empty bodies, so they allocate 0 bytes.
/// </summary>
public partial class AllocationGroupTests
{
    [AllocationTest(0)]
    [LogsAlone("allocations", nameof(Allocation_first))]
    public void Allocation_first() { }

    [AllocationTest(0)]
    [LogsAlone("allocations", nameof(Allocation_second))]
    public Task Allocation_second() => Task.CompletedTask;

    [VerifyTest]
    public Task Runs_in_the_default_group() => Timed.RunAsync("default", nameof(Runs_in_the_default_group));
}

/// <summary>Two tests with <c>[NotInParallel]</c>, which run one at a time with no test of another group beside them.</summary>
public partial class NotInParallelTests
{
    [VerifyTest]
    [NotInParallel]
    public Task Not_in_parallel_first() => Alone.RunAsync("not-in-parallel", nameof(Not_in_parallel_first));

    [VerifyTest]
    [NotInParallel]
    public Task Not_in_parallel_second() => Alone.RunAsync("not-in-parallel", nameof(Not_in_parallel_second));
}

/// <summary>
/// Three tests with <c>[NotInParallel("db")]</c>, which never overlap, and a test without the key that passes only when
/// it runs at the same time as one of them.
/// </summary>
public partial class SharedDatabaseTests
{
    private static readonly TaskCompletionSource s_keyed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static readonly TaskCompletionSource s_unkeyed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [VerifyTest]
    [NotInParallel("db")]
    public Task Uses_the_database_first() => Timed.RunAsync("db", nameof(Uses_the_database_first));

    [VerifyTest]
    [NotInParallel("db")]
    public Task Uses_the_database_second() => Timed.RunAsync("db", nameof(Uses_the_database_second));

    [VerifyTest]
    [NotInParallel("db")]
    public Task Meets_a_test_without_the_key() => PartnerTests.MeetAsync(s_keyed, s_unkeyed);

    [VerifyTest]
    public Task Meets_a_test_with_the_key() => PartnerTests.MeetAsync(s_unkeyed, s_keyed);
}

[Resource("payments")]
public partial class RefundTests
{
    [VerifyTest]
    public Task Refunds_through_the_sandbox() => Timed.RunAsync("payments", nameof(Refunds_through_the_sandbox));
}

public partial class ChargeTests
{
    [VerifyTest]
    [Resource("payments")]
    public Task Charges_through_the_sandbox() => Timed.RunAsync("payments", nameof(Charges_through_the_sandbox));
}

/// <summary>
/// Two tests of the default group that each wait for the other to start. They pass only when they run
/// at the same time, which needs more than one processor.
/// </summary>
public partial class PartnerTests
{
    private static readonly TaskCompletionSource s_first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static readonly TaskCompletionSource s_second = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [VerifyTest]
    public Task Meets_its_partner_first() => MeetAsync(s_first, s_second);

    [VerifyTest]
    public Task Meets_its_partner_second() => MeetAsync(s_second, s_first);

    internal static async Task MeetAsync(TaskCompletionSource mine, TaskCompletionSource partner)
    {
        mine.SetResult();
        if (Environment.ProcessorCount == 1)
        {
            return;
        }

        var met = await Task.WhenAny(partner.Task, Task.Delay(TimeSpan.FromSeconds(30))) == partner.Task;
        met.Should().BeTrue();
    }
}
