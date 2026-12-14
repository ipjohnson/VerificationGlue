# Scheduling groups and resources

At the end of this page you can run a test with nothing else beside it, choose how many tests run at once, keep tests that share something from overlapping, make one set of tests wait for another, run a named group of tests alone, and give an attribute's tests a group. You can also run fewer tests at once for one run from the command line.

## Run a test with nothing beside it

`[NotInParallel]` on a test runs it with no other test beside it. Use it for a test that changes process-wide state, such as an environment variable:

<!-- snippet: tests-not-in-parallel -->
<a id='snippet-tests-not-in-parallel'></a>
```cs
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
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L98-L119' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-not-in-parallel' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`OrderDatabase.Open` and `PaymentsSandbox.Users` count the tests of [the sections below](#limit-a-group) while they run, so the test fails if one of them ran beside it.

`[NotInParallel]` on a class applies to each test of the class, and `[assembly: NotInParallel]` applies to each test of the assembly. It puts the tests in the schedule group `not-in-parallel` with `MaxParallel = 1` and `Exclusive = true`, so they run one at a time after the other tests have finished. It is the short form of this attribute:

```cs
[ScheduleGroup("not-in-parallel", Exclusive = true, MaxParallel = 1)]
```

A `[ScheduleGroup]` on a narrower level wins over `[NotInParallel]`, as does a `[ScheduleGroup]` on the same method, class or assembly. So with `[NotInParallel]` on a class and `[ScheduleGroup("x")]` on one of its methods, that method runs in `x`. [Run a group alone](#run-a-group-alone) shows the long form for a group with a name of its own.

`[NotInParallel("key")]` with keys changes no group. [Keep tests apart with a resource](#keep-tests-apart-with-a-resource) shows what its keys do.

## Tests run in parallel by group

Each test belongs to one schedule group. Tests of the same group run up to the group's limit at once, and different groups run side by side. A test that names no group is in the group `default`, whose limit is the processor count.

`[ScheduleGroup]` sets the group on a method, a class or the assembly. The generator reads the method's first, then the class's, then the assembly's, and the narrowest one wins. [Declare a group on an attribute class](#declare-a-group-on-an-attribute-class) adds a source between the method and the class. Its `MaxParallel` sets the limit, and 0, the default, means the processor count.

This line on the assembly states the default and can change it:

<!-- snippet: tests-default-group -->
<a id='snippet-tests-default-group'></a>
```cs
[assembly: ScheduleGroup("default", MaxParallel = 0)]
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L4-L6' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-default-group' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[assembly: ScheduleGroup("default", MaxParallel = 1)]` runs the tests without a group one at a time.

## Limit a group

These tests share a database that takes two connections at a time, so their group runs at most two of them at once:

<!-- snippet: tests-schedule-group -->
<a id='snippet-tests-schedule-group'></a>
```cs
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
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L60-L73' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-schedule-group' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`OrderDatabase.QueryAsync` returns how many queries were running with it, so each test fails if a third one ran beside it.

When one group name is declared with different limits, the smallest one applies.

## Keep tests apart with a resource

`[Resource(key)]` on a method or a class gives each of its tests that key. Two tests that hold the same key never run at the same time, whichever groups they are in. A test can hold several keys, and the keys of its class and its method add up:

<!-- snippet: tests-resource -->
<a id='snippet-tests-resource'></a>
```cs
public partial class PaymentTests
{
    [VerifyTest]
    [Resource("payments-sandbox")]
    public async Task Charges_a_card() => (await PaymentsSandbox.UseAloneAsync()).Should().BeTrue();

    [VerifyTest]
    [Resource("payments-sandbox")]
    public async Task Refunds_a_card() => (await PaymentsSandbox.UseAloneAsync()).Should().BeTrue();
}
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L75-L86' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-resource' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The scheduler holds a test back while another running test holds one of its keys, and starts other tests of the group in the meantime.

`[NotInParallel("payments-sandbox")]` gives a test the same key as `[Resource("payments-sandbox")]`. It takes several keys, such as `[NotInParallel("db", "cache")]`, and it also goes on the assembly. Its keys on the assembly, the class and the method add up with the `[Resource]` keys. A `[NotInParallel]` with keys does not change the test's group, so the test still runs beside tests that do not hold its keys.

Use a resource when the tests that conflict are in different groups, or when only a few tests of a group conflict. Use a group with `MaxParallel = 1` when the tests of a class must run one at a time.

## Run the tests of a class one at a time

This line on the assembly runs the tests of each class one at a time and different classes in parallel, as xunit does by default:

<!-- snippet: migrate-from-xunit-class-schedule-after -->
<a id='snippet-migrate-from-xunit-class-schedule-after'></a>
```cs
[assembly: RunClassTestsOneAtATime]
```
<sup><a href='/samples/MigrateFromXunit/After/ClassScheduleTests.cs#L5-L7' title='Snippet source file'>snippet source</a> | <a href='#snippet-migrate-from-xunit-class-schedule-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The generator gives each test the resource key `class:` followed by the full name of its class, such as `class:Shop.OrderTests`. A custom scheduler sees that key in `ScheduledTest.Resources`. The tests stay in their group, so the group's limit still applies across classes.

A test whose method, method attribute class or class has its own `[ScheduleGroup]`, or a `[NotInParallel]` without keys, gets no class key, so that group's `MaxParallel` decides how many of its tests run at once. A `[ScheduleGroup]` or `[NotInParallel]` on the assembly does not count, because it is the group of every test. `[Resource]` and `[NotInParallel]` keys on the class or the method still apply beside the class key.

## Wait for another group

`[RunAfter(group)]` on a class makes the group of its tests start only after every test of the named group has finished:

<!-- snippet: tests-run-after -->
<a id='snippet-tests-run-after'></a>
```cs
[ScheduleGroup("reports")]
[RunAfter("database")]
public partial class DailyReportTests
{
    [VerifyTest]
    public void Starts_after_the_database_tests() => OrderDatabase.Open.Should().Be(0);
}
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L88-L96' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-run-after' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`[RunAfter]` applies to the whole group, so another class in `reports` waits too. A class can carry more than one `[RunAfter]`. A group that is named but has no selected tests, such as one that `--filter-uid` left out, does not hold anything back.

When the groups that `[RunAfter]` names lead back to the group that waits, the build fails with [VGT0003](../diagnostics/VGT0003.md).

## Run a group alone

`Exclusive = true` on `[ScheduleGroup]` runs the group with no test of another group beside it. Use it for tests that change process-wide state, such as an environment variable, when you want a group with a name and a limit of its own. Otherwise [`[NotInParallel]`](#run-a-test-with-nothing-beside-it) is shorter. It replaces xunit's collection with `DisableParallelization = true`:

<!-- snippet: tests-exclusive-group -->
<a id='snippet-tests-exclusive-group'></a>
```cs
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
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L121-L149' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-exclusive-group' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`OrderDatabase.Open` counts the running database queries and `PaymentsSandbox.Users` counts the running payment tests, so each test fails if a test of `database` or `default` ran beside it.

The scheduler starts an exclusive group after every selected group that is not exclusive has finished, as xunit runs its non-parallel collections last. It starts no test of another group while the exclusive group runs. When the assembly has several exclusive groups, they run one at a time, and `[RunAfter]` between them sets their order. This holds whatever groups the assembly declares, so a group added later needs no change to the exclusive group.

`Exclusive` and `MaxParallel` are separate. `MaxParallel` still limits how many of the exclusive group's own tests run at once, so `MaxParallel = 1` also runs them one at a time. When one group name is declared both with and without `Exclusive`, the group is exclusive, as the smallest `MaxParallel` applies.

A group that is not exclusive cannot run after an exclusive group, because the exclusive group waits for it. The build fails with [VGT0003](../diagnostics/VGT0003.md). A run that selects only the exclusive group, or none of it, runs as usual.

## Declare a group on an attribute class

`[ScheduleGroup]` on the class of an attribute puts each test whose method has that attribute in the group. Use it for an attribute that needs its tests in one group, such as an attribute that changes process-wide state around the test. This attribute sets an environment variable, so its tests run in the exclusive group `process-settings`:

<!-- snippet: tests-attribute-group -->
<a id='snippet-tests-attribute-group'></a>
```cs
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
```
<sup><a href='/samples/TestsScheduling/SchedulingTests.cs#L151-L182' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-attribute-group' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test names no group, and it runs in `process-settings` with `MaxParallel = 1` and `Exclusive = true`. A `[NotInParallel]` without keys on an attribute class puts the attribute's tests in `not-in-parallel` in the same way. `[BenchmarkTest<T>]` of VerificationGlue.Tests.Benchmarks declares the exclusive group `benchmarks` in the same way, and [`[AllocationTest]`](allocation-tests.md) declares the exclusive group `allocations`.

The generator reads the method's own `[ScheduleGroup]` first. When the method has none, it reads the group on the class of each of the method's attributes, and the last attribute with one wins. Then it reads the class's `[ScheduleGroup]`, then the assembly's. So a method's own `[ScheduleGroup]` replaces the attribute's group, and the attribute's group replaces the class's. For a generic attribute, the generator reads the group on its generic class. It does not read a group on a base class of the attribute class.

A test that takes its group from an attribute class gets no class key under `[assembly: RunClassTestsOneAtATime]`, as a test with its own `[ScheduleGroup]` does. `[RunAfter]` and [VGT0003](../diagnostics/VGT0003.md) treat the group as any other.

## Run fewer tests at once for one run

`--vg-max-parallel <n>` caps how many tests run at once for one run, without a change to any attribute. Use it to chase a test that fails only when other tests run beside it:

```sh
dotnet test --project tests/Shop.Tests --vg-max-parallel 1
```

`--vg-max-parallel 1` runs every test one at a time. A larger number runs at most that many tests at once, across every group.

The option lowers each group's limit to `n`, and a group whose `MaxParallel` is already lower keeps its own limit. With `--vg-max-parallel 3`, a group with `MaxParallel = 2` still runs two tests at once, and the `default` group runs three.

Resources, `[RunAfter]` and exclusive groups apply as they do without the option. A test still waits for a resource key that another test holds, a group still waits for the groups it runs after, and an exclusive group still runs alone after the other groups.

A value that is not a whole number of 1 or more, such as `0`, fails the run with exit code 5 before any test runs.

## Partitions keep linked classes together

`--partition 2/4` runs the second of four parts of the tests, as [Split the tests across jobs](ci-setup-with-trx-and-retries.md#split-the-tests-across-jobs) shows. Each part runs in its own process, and the rules on this page hold only inside one process. So the runner puts classes that these rules link in the same partition:

| Link | Why |
| --- | --- |
| A test of each holds the same `[Resource]` key. | Tests that hold the key must never overlap. |
| A test of each is in the same group, the group is not `default`, and a test of the group sets `MaxParallel` above 0. | The limit usually guards something outside the process, such as a database that takes two connections. |
| A test of one is in a group that a test of the other names in `[RunAfter]`. | The order holds only inside one process. Every class of both groups joins. |

The links add up, so a class linked to a second class, which is linked to a third, is in the partition of both. These do not link classes:

- The `default` group. Its limit is a limit for each process, and linking it would put every test in one partition.
- An `Exclusive` group without a limit. It keeps the other tests of its own process from running beside it. The group of `[NotInParallel]` has `MaxParallel = 1`, so its classes do link.
- A lease from a pool. Each partition has its own pools.

A `[RunAfter]` that names `default`, or a group that most classes use, puts most tests in one partition. The line that each partition writes before its first test gives the size of its largest set of linked classes.

## Scopes under parallel runs

A class scope is created when the first test of the class starts, in whichever group that test runs. Tests of the same class that start at the same time share it, and it is disposed after the last of them ends. A container with `Scope = ContainerScope.Class` or `Scope = ContainerScope.Assembly` is built once and shared by those tests in the same way, so it must be safe to use from several tests at once. [Test lifecycle](test-lifecycle.md) shows the order of the steps.

Output that a class or assembly scope writes goes to the test whose code is running when it writes, such as the test that created the scope.

## Replace the rules

`[assembly: Scheduler<T>]` replaces these rules with an `ITestScheduler` of your own. [Extending VerificationGlue.Tests](extending.md#schedulers) shows one. A custom scheduler receives only the tests of the partition that `--partition` selects.

`samples/TestsScheduling` holds the code on this page, and `test/VerificationGlue.Tests.Specs/SchedulingSpecs.cs` checks the limit, the resources, `[RunAfter]`, exclusive groups, `[NotInParallel]` and `--vg-max-parallel` against `test/VerificationGlue.Tests.Fixture`. `test/VerificationGlue.Tests.Specs/PartitionSpecs.cs` checks the links between classes.

## Next

- [Test lifecycle](test-lifecycle.md)
- [Extending VerificationGlue.Tests](extending.md)
- [VGT0003](../diagnostics/VGT0003.md)
