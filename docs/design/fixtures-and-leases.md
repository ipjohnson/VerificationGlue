# Fixtures, pools and leases

Status: the scope values, settings and fixtures are built, as [Share a fixture across tests](../guide/share-a-fixture-across-tests.md) shows. Pools, leases and the scheduler's single grant are built, with VGT0017 and VGT0018. [Lease a database for each app test](../guide/lease-a-database-for-each-app-test.md) shows `samples/TestsPools`, which runs more tests than its pool holds, each with its own app. Parent: `docs/design/tests.md`. Issues: ipjohnson/VerificationGlue#44 and ipjohnson/VerificationGlue#244. The gap is recorded under "Fixtures that outlive a test" in `docs/research/aspnet-report.md` and under "Not in the first cut" in `docs/design/aspnet.md`.

A scope holds values on its `TestScope` object, and narrower scopes read them through `TestScope.Parent`. A fixture starts once for its scope and adds settings and overrides that every container under the scope reads. A pool starts up to `Size` instances once and leases one to each test that asks. The scheduler grants a test's leases, its `[Resource]` keys and its group slot in one step, and no scope holds a lease, so no set of tests can wait on each other.

## What the user gets

```csharp
[assembly: Fixture<SqlServer>]
[assembly: Pool<ShopDatabase>(Size = 4)]

[WebApp<ShopApiEntry>]
[Lease<ShopDatabase>]
public partial class OrderTests
{
    [VerifyTest]
    public async Task Post_saves_the_order(HttpClient client, ShopDatabase database)
    {
        await client.PostAsJsonAsync("/orders", new CreateOrder(2));

        (await database.CountAsync("orders")).Should().Be(1);
    }
}
```

- `SqlServer` starts once, when the first selected test starts, and is disposed after the last test.
- `ShopDatabase` instances are databases on that server. Up to four exist, and each test of `OrderTests` holds one while it runs.
- The app of each test reads the connection string of the database that the test leased, as the configuration key that `ShopDatabase.Configure` sets.
- Eight tests run four at a time, and no test sees another test's rows.
- No static field holds the server or the databases.

```csharp
public sealed class SqlServer : ITestFixture<SqlServer>
{
    public static async ValueTask<SqlServer> StartAsync(TestFixtureContext context) { ... }

    public string ConnectionString { get; }

    public ValueTask DisposeAsync() { ... }
}

public sealed class ShopDatabase : IPooledFixture<ShopDatabase>
{
    public static async ValueTask<ShopDatabase> StartAsync(TestFixtureContext context)
    {
        var server = context.Scope.GetValue<SqlServer>();
        return await CreateAsync(server, $"shop_{context.InstanceName}", context.CancellationToken);
    }

    public void Configure(TestScope scope) =>
        scope.AddSetting("ConnectionStrings:Shop", ConnectionString);

    public ValueTask ResetAsync(PoolResetContext context) => TruncateAsync(context.CancellationToken);

    public ValueTask DisposeAsync() => DropAsync();
}
```

The names are the proposal. The database code stays outside the packages.

## Decisions

1. A value lives on the `TestScope` that owns it. A narrower scope reads it through `Parent`. The runner already holds one `TestScope` for the assembly and one for each class, so the attributes that it creates again for each scope do not need to hold anything.
2. A scope adds configuration settings as well as overrides. A container reads the settings and overrides of its own scope and every wider scope. This is how a fixture or a leased instance becomes an app setting or a service.
3. A fixture is a type that implements `ITestFixture<TSelf>`. `[Fixture<T>]` starts it once for its scope and calls `Configure` on that scope.
4. A pooled type implements `IPooledFixture<TSelf>`, which adds `ResetAsync`. `[Pool<T>(Size = n)]` on the assembly declares the pool. `[Lease<T>]` on a method or class makes each of those tests lease one instance.
5. Only a test holds a lease. No class or assembly scope holds one. A shared value that every test may use at once is a fixture, not a pool.
6. Every lease of a test is in its descriptor. Nothing in a test body, a listener or a fixture's start can take a lease, so the scheduler knows every need before the test starts.
7. The scheduler starts a test only when its group has a free slot, each of its `[Resource]` keys is free, and each of its pools has enough free instances. It takes all of them together and releases all of them when the test's run ends.
8. A pool is per process. Processes do not share instances or coordinate their counts.

## Values that a scope holds

`TestScope` gets a value store:

```csharp
public sealed class TestScope
{
    // Holds value on this scope. The caller keeps ownership of it.
    public void SetValue<T>(T value, object? key = null) where T : notnull;

    // Looks on this scope, then on Parent, then on its Parent. The narrowest value wins.
    public bool TryGetValue<T>(out T value, object? key = null);
    public T GetValue<T>(object? key = null);

    // Starts the value once on this scope. Callers that come while it starts wait for it.
    // The scope owns the value and disposes it.
    public ValueTask<T> GetOrStartAsync<T>(object? key, Func<TestScope, ValueTask<T>> start) where T : notnull;

    public void AddSetting(string key, string? value);
    public IReadOnlyList<KeyValuePair<string, string?>> Settings { get; }
}
```

The values are keyed by `typeof(T)` and the optional key. `SetValue` throws when the scope already holds a value for that type and key.

`GetOrStartAsync` follows the rules of `SharedContainer`, the class or assembly container that the first test that asks for it builds:

- The first caller runs `start`. The others await the same task.
- `start` runs with `TestContext.Current` cleared, as `TestRunner.BuildSharedAsync` does, so work it starts does not see the test that started it. Its output goes to that test through the scope's `Output`.
- A failure is kept. Each later caller gets a `TestScopeException` with the failure as its inner exception, and the runner does not try again. A `SkipException` skips each caller with the same reason.

### How a test, a container and a bootstrap read a value

- A test scope reads `scope.GetValue<SqlServer>()`. The lookup reaches the class scope and then the assembly scope through `Parent`.
- An `ITestScopeListener` on a test scope reads values in `OnCreatedAsync`, before the test's container is built.
- A bootstrap reads `context.Scope.GetValue<T>()` from its `TestContainerContext`. For a class or assembly container, `context.Scope` is that scope, so it reads only the values of that scope and wider ones.
- A test parameter of type `T` is supplied by `[Fixture<T>]` or by the `[Pool<T>]` of a lease. Both attributes implement `ITestParameterProvider` and read the test scope's value, so they answer at step 3 of the resolution order in `docs/design/tests.md`.

### Ownership and disposal

A value that `GetOrStartAsync` started is owned by its scope. A value passed to `SetValue` keeps its owner, as an override passed to `AddOverride` does. This keeps the rule of `docs/design/tests.md` that every instance has exactly one disposal owner.

A scope disposes in this order: the listeners' `OnDisposingAsync`, newest first; its containers, newest first; then the values it started, newest first. A container can use a value while it stops, so the values go last. A failure goes to the scope's node, as a container's disposal failure does today. A class or assembly scope is disposed after its last selected test, so a fixture is disposed once, after the last test that can use it.

### Why no static field is needed

`TestRunner` holds the assembly scope in `_assembly` and each class scope in `_classes`. Each test scope gets its class scope as `Parent`. The store is a field of the `TestScope` instance, so a listener on the assembly scope writes to the object that each test scope reaches through `Parent.Parent`. Two runs in one process, such as two requests from an IDE, have two runners and two assembly scopes, so they share no value.

## Settings and overrides that a scope adds

`AddOverride` and `AddSetting` work on every scope kind. A class or assembly scope takes them in its listeners' `OnCreatedAsync`. A test scope takes them until the runner calls `CloseOverrides`, as today. A call after that point throws with the message that `AddOverride` has today.

`TestContainerContext` gets `Settings`. When the runner builds a container, the context holds the settings and the overrides of the container's scope and every wider scope, widest first:

| Container | Settings and overrides in its context |
|---|---|
| Test scope | The assembly's, then the class's, then the test's. |
| Class scope | The assembly's, then the class's. |
| Assembly scope | The assembly's. |
| Child of a class or assembly container | The test's only. The parent already has the wider ones. |

A bootstrap applies them in that order, so a narrower value wins. MS.DI keeps the last registration for a service type, so an override for the same type and key from a narrower scope wins. The runner adds `[Mock]` overrides after the listeners, so a mock wins over a fixture's override.

`WebAppBootstrap<TEntry>` merges `Settings` into `AppConfiguration.Settings` after the `[AppSetting]` attributes, so a scope's setting replaces an attribute's setting for the same key. A leased connection string names the instance the test holds. A constant in an attribute would point every test at the same database.

A bootstrap that reads `Settings` says so by implementing `IReadsTestSettings`, as `ISupportsChildOverrides` declares the other capability. `WebAppBootstrap<TEntry>` implements it. `ServiceCollectionBootstrap` and the DependencyModules bootstraps register no `IConfiguration`, so they do not. The runner fails a test whose context has settings when its bootstrap does not implement `IReadsTestSettings`. The message names the keys and the bootstrap. A pooled type that must reach a plain DI container adds an override, such as an options instance, instead of a setting.

## Fixtures

```csharp
public interface ITestFixture<TSelf> : IAsyncDisposable
    where TSelf : ITestFixture<TSelf>
{
    static abstract ValueTask<TSelf> StartAsync(TestFixtureContext context);

    void Configure(TestScope scope) { }
}

[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class, AllowMultiple = true)]
public sealed class FixtureAttribute<T> : Attribute, ITestScopeListener, ITestParameterProvider
    where T : ITestFixture<T>
{
    public TestScopeKind Scope { get; set; }
}
```

`StartAsync` is static abstract, so the attribute calls `T.StartAsync` with no reflection and the project still publishes with Native AOT. `TestFixtureContext` holds the owning `Scope`, `InstanceName`, `Output` and `CancellationToken`. For a fixture, `InstanceName` is unique to the process, as under [Across processes](#across-processes).

`Scope` defaults to the level the attribute is placed on. The attribute is an `ITestScopeListener`, and in `OnCreatedAsync` it acts on these scopes:

| Placed on | `Scope` | Where the value lives | Where `Configure` runs |
|---|---|---|---|
| Assembly | `Assembly` | The assembly scope | The assembly scope, once |
| Assembly or class | `Class` | Each class scope | Each class scope, once |
| Class | `Assembly` | The assembly scope, started by the first class that names it | Each class scope that names it, once |
| Assembly, class | `Test` | Each test scope | Each test scope |

`Configure` runs in the `OnCreatedAsync` of the scope in the last column, so nothing under that scope has built a container yet. `[Fixture<T>(Scope = Assembly)]` on a class gives a lazy start. A filtered run that selects no test of a class that names it never starts it. The same attribute on the assembly starts when the first selected test starts, whichever class it is in.

Listeners run in the order of the scope's attributes: the assembly's, then the class's, each in declaration order. A fixture's `StartAsync` reads a fixture declared before it with `context.Scope.GetValue<T>()`. It never waits for one declared after it, which is not started yet, so fixtures cannot wait on each other.

A fixture is shared by every test under its scope at the same time. It is not counted by the scheduler. A resource that only one test may use at a time is `[Pool<T>(Size = 1)]`, or a `[Resource]` key when it has no instance.

## Pools and leases

```csharp
public interface IPooledFixture<TSelf> : ITestFixture<TSelf>
    where TSelf : IPooledFixture<TSelf>
{
    ValueTask ResetAsync(PoolResetContext context);
}

public abstract class PoolAttribute : Attribute
{
    public int Size { get; set; } = 1;
}

[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class PoolAttribute<T> : PoolAttribute, ITestParameterProvider
    where T : IPooledFixture<T>
{
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class LeaseAttribute<T> : Attribute
    where T : IPooledFixture<T>
{
    public int Count { get; set; } = 1;
}
```

A pooled type provides:

- `StartAsync`, which starts one instance. `TestFixtureContext.Slot` is the instance's slot, from 0 to `Size - 1`, and `InstanceName` is unique across processes, as under [Across processes](#across-processes).
- `Configure`, which adds the test's settings and overrides to the test scope of the test that leased the instance.
- `ResetAsync`, which returns the instance to a clean state after a lease.
- `DisposeAsync`, which stops the instance.

A test leases `Count` instances of `T` when the method or its class carries `[Lease<T>]`. A test method or constructor parameter of type `T` adds a lease with `Count = 1` when the assembly has `[Pool<T>]` and the test has no `[Lease<T>]`. The generator writes each lease into the test's descriptor as the pool's key, the full name of `T`, and the count, next to the `[Resource]` keys it writes today. `ScheduledTest` gets `Leases`, each with `Key`, `Count` and the pool's `Size`, so a custom `ITestScheduler` sees them.

The pool lives on the assembly scope as a value that the runner starts with `GetOrStartAsync`. Creating it starts no instance. A test's leases are taken after its class scope exists and before its test scope's listeners run:

1. The scheduler grants the test's leases with the rest of its needs, under [Scheduling](#scheduling).
2. The runner creates the test scope and takes `Count` free instances from each pool. When no started instance is free and the pool has an empty slot, it starts one in that slot. The scheduler's count guarantees a free instance or an empty slot.
3. With `Count = 1`, the runner calls `Configure(testScope)` and `testScope.SetValue(instance)`. A parameter of type `T` reads that value. With `Count` above 1, the test takes `IReadOnlyList<T>`, and the runner calls no `Configure`, because the instances would set the same keys. The test's own listener chooses what its container reads.
4. The test's listeners, mocks, container, middleware and body run as today.
5. After the test's container is disposed, the runner returns each instance. It calls `ResetAsync` and puts the instance back. This is a cleanup step of the test, so a reset failure fails the test that held the instance, after its other failures.
6. The run of the test ends, and the scheduler releases the test's slots.

The reset finishes before the slot is released, so the next test that the scheduler starts finds a clean instance. The pool disposes its started instances once, with the assembly scope, newest first. It does not reset an instance before it disposes it.

When a test is skipped before step 2, it takes no instance. When it fails or skips after step 2, step 5 still runs.

A custom `ITestScheduler` can start a test while its pool has no free instance. The runner then fails the test at step 2 with a message that says the scheduler started it while all `Size` instances of the pool were leased. It does not wait, so a scheduler that ignores leases cannot cause a hang.

## Scheduling

### The rule

The default scheduler treats each `[Resource]` key as a pool of `Size` 1 with no instance, so keys and pools use one count. For each key `k`, `held[k]` is the number of slots held by running tests. A test `t` that needs `need[t][k]` slots of key `k` starts only when, in one step under the scheduler's lock:

- its group may start: the groups in its `RunAfter` have finished, and no other exclusive group runs alone,
- its group has fewer running tests than its `MaxParallel`,
- and for every key `k` it needs, `held[k] + reserved[k] + need[t][k] <= size[k]`.

When all hold, the scheduler adds the test's needs to `held` and its group's running count, and starts it. When the test's run ends, after the reset of step 5, it subtracts them. A test never holds part of what it needs. `reserved` is under [Order](#order).

### Why no set of tests can wait on each other

A deadlock needs a cycle of tests in which each holds something that the next one waits for. No such cycle can form:

1. A waiting test holds nothing. The scheduler grants all of a test's slots in one step, or none.
2. A running test waits for no slot. Its leases are all in its descriptor, and no API takes a lease from a test body, a listener, a fixture's `StartAsync` or a pool instance's `StartAsync`.
3. No scope holds a slot. A class or assembly scope holds fixtures, which are not counted, and the pool, which counts only test leases.

So every wait for a slot points from a waiting test to a running test, and a running test points at nothing. Each wait ends when the running tests finish.

The other waits do not close a cycle either:

- A test that waits on its class scope or on a fixture's `GetOrStartAsync` waits on a running test. That test runs listeners and `StartAsync`, which wait on fixtures declared before them and on no slot.
- A group that waits through `RunAfter` or `Exclusive` waits on whole groups. A waiting group's tests hold nothing. A cycle among groups is VGT0003 today, at build time and in `DefaultTestScheduler.ThrowOnCycle`.

A class-held lease would break rule 3. Suppose class A holds the only instance of pool X while its next test waits for the only instance of pool Y, and class B holds Y while its next test waits for X. Neither class finishes, so neither releases. That is why decision 5 offers no class or assembly lease. A class whose tests must share one instance uses `[Fixture<T>(Scope = Class)]`, which nobody else waits for.

### Order

The current loop scans each group's pending tests and starts any that fits. A test with two leases can then wait forever while tests with one lease each keep taking its pools in turn. The scheduler prevents this with one reservation:

- On each pass, the head is the first pending test in the order of the `tests` list whose group may start now and that did not fit only because of its keys. The head may wait for a full group, because the running tests of its group finish.
- `reserved[k]` is the head's need for key `k`, and 0 for every other key.
- Other tests still start while their needs fit next to the reservation.

Only running tests hold the head's keys, and they finish. No new test takes the slots that the head needs, so the head starts. Then the next waiting test becomes the head. The head is chosen only from groups that may start now. A reservation therefore cannot hold back a group that the head's own group waits on through `RunAfter` or `Exclusive`.

### A test that needs more than a pool holds

Such a test could never start, so it never reaches the scheduler:

- The generator reports VGT0018 when a lease's `Count` is above its pool's `Size` or below 1, when `Size` is below 1, when two `[Pool<T>]` attributes name the same `T`, or when one method or class has two `[Lease<T>]` of the same `T`. C# checks `AllowMultiple` against the generic attribute and not its type argument, so both attributes allow more than one and the generator reports the repeats.
- It reports VGT0017 when `[Lease<T>]` names a `T` with no `[Pool<T>]` in the assembly.
- At discovery, the framework checks each test again, because a suppressed diagnostic or a hand-written descriptor can bypass the generator. It fails each such test with the VGT0017 or VGT0018 message and drops its leases, so the scheduler does not wait for it.
- `DefaultTestScheduler` never starts a test whose need is above a pool's size, and never makes it the head, so such a test from a custom path is reported as not run instead of holding up the run.

## Cases the design decides

### A shared app

A class or assembly app is built once from the settings and overrides of its scope. A fixture on that scope or a wider one reaches it, because `Configure` runs in the scope's `OnCreatedAsync`, before the app is built. A lease reaches a shared app only as a test parameter. The app keeps the configuration it was built with.

When a leased instance's `Configure` adds an override to a test whose app is shared, the runner fails the test with VGT0008, as it does for a `[Mock]` today. When it adds a setting, the runner fails the test with a message in the same form, because a child container takes no settings. The fix is `Scope = Test` on the app, or a fixture with the scope of the app in place of the pool.

### After a failed test

`ResetAsync` runs after every lease, passed or failed, unless the run was cancelled. `PoolResetContext` holds `TestFailed`, `Output` and `CancellationToken`, and a `Replace()` method:

- When `ResetAsync` returns, the instance goes back to the pool.
- When it calls `Replace()`, the pool disposes the instance and empties its slot. The next lease that needs the slot starts a new instance. A type that cannot trust its state after a failure calls `Replace()` when `TestFailed` is true.
- When it throws, the test that held the instance fails with the exception, and the pool replaces the instance as with `Replace()`.

When an instance or its replacement fails to start, the pool keeps the failure. The test that started it and each later test that leases from the pool fail with it, as for a scope whose container fails to build. The pool disposes the instances that did start at the end. One bad start then costs one start, not one for each test.

### Cancellation

When the run is cancelled, no further test starts, so the runner returns instances without `ResetAsync`. Every started instance and every fixture is still disposed with its scope, as under "Scopes" in `docs/design/tests.md`.

### Lazy start

A pool starts an instance only when a lease finds no free one, so a run that selects two tests starts at most two instances. A fixture starts when the first scope that carries it is created. `[Fixture<T>(Scope = Assembly)]` on the classes that need it starts it only for a run that selects one of them.

### Across processes

A pool is per process, and its `Size` is per process. Processes share no instance and no count.

- With `--partition` or `--shard-count` from ipjohnson/VerificationGlue#243, each process has its own pool. Four shards on one machine with `Size = 4` start up to sixteen instances.
- A test that runs in its own process under ipjohnson/VerificationGlue#242 takes no lease in the parent. The child has its own assembly scope, fixtures and pool, and it starts only the instances that its one test leases.
- Each process makes a random token when it starts. `TestFixtureContext.InstanceName` is that token followed by a count of the fixtures and instances the process has started, so instances of two processes on one shared server get different names, and so do two pools and a replaced instance in one process.

The design does not cap the total across processes. A cross-process lock, such as a file or a named mutex, stays held when a process crashes, and Microsoft.Testing.Platform gives the children no coordinator to hold a count. A team that must cap the total sets `Size` to the total divided by the number of shards.

### Retries

The Retry extension starts the test executable again. The new process has new fixtures and a new pool, so a retried test gets a started instance like any test.

## What changes

Later steps build this design. It changes no file under `src` itself.

| Area | Change |
|---|---|
| `TestScope` | The value store, `GetOrStartAsync`, `AddSetting` and `Settings`. `AddOverride` on every scope kind. Disposal of started values after the containers. |
| `TestContainerContext` | `Settings`, and the settings and overrides of wider scopes, widest first. |
| `IReadsTestSettings` | New marker for bootstraps. The runner checks it before it builds a container. |
| `ITestFixture<TSelf>`, `IPooledFixture<TSelf>`, `FixtureAttribute<T>`, `PoolAttribute<T>`, `LeaseAttribute<T>`, `TestFixtureContext`, `PoolResetContext` | New public types in `VerificationGlue.Tests`. |
| `TestRunner` | Takes and returns leases, calls `Configure`, checks counts before scheduling. |
| `TestDescriptor`, `ScheduledTest` | `Leases`, with key, count and size. |
| `DefaultTestScheduler` | Counted keys, one grant per test, the head reservation. |
| Generator | Reads `[Pool<T>]`, `[Lease<T>]` and pooled parameters. Writes leases. Reports VGT0017 and VGT0018. |
| `WebAppBootstrap<TEntry>` | Implements `IReadsTestSettings` and merges `Settings` after `[AppSetting]`. |

Specs cover, as ipjohnson/VerificationGlue#244 asks: tests with two pools, and with a pool and a `[Resource]` key, that never deadlock; a test that asks for more than a pool holds; reset between leases and a single disposal; a failed reset; a failed start; cancellation during a lease; and a custom scheduler that ignores leases. A sample runs more tests than its pool has instances, each with its own app that points at its leased instance.

## Not decided here

- Whether `Size` can come from the command line or configuration. It is a constant in the attribute today, so the generator can check it.
- A pooled type that ships in a package, such as one for SQL Server or PostgreSQL. The packages stay free of databases.
