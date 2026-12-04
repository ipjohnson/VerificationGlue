using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// A fixture that a test holds alone while it runs, such as one database on a shared server.
/// <see cref="PoolAttribute{T}"/> starts up to <see cref="PoolAttribute.Size"/> instances, and each test
/// that leases one gets it reset after the test that held it before.
/// </summary>
/// <typeparam name="TSelf">The pooled type.</typeparam>
public interface IPooledFixture<TSelf> : ITestFixture<TSelf>
    where TSelf : IPooledFixture<TSelf>
{
    /// <summary>
    /// Returns the instance to a clean state after a test held it. Call <see cref="PoolResetContext.Replace"/>
    /// when the instance cannot be trusted, and the pool disposes it and starts a new one when it needs one.
    /// A reset that throws fails the test that held the instance, and the pool replaces the instance.
    /// </summary>
    /// <param name="context">Whether the test failed, its output and the run's token.</param>
    ValueTask ResetAsync(PoolResetContext context);
}

/// <summary>What <see cref="IPooledFixture{TSelf}.ResetAsync"/> receives.</summary>
public sealed class PoolResetContext
{
    internal PoolResetContext(bool testFailed, ITestOutput output, CancellationToken cancellationToken)
    {
        TestFailed = testFailed;
        Output = output;
        CancellationToken = cancellationToken;
    }

    /// <summary>True when the test that held the instance failed.</summary>
    public bool TestFailed { get; }

    /// <summary>The output of the test that held the instance.</summary>
    public ITestOutput Output { get; }

    /// <summary>Cancelled when the run is cancelled.</summary>
    public CancellationToken CancellationToken { get; }

    internal bool IsReplaced { get; private set; }

    /// <summary>
    /// Disposes the instance after the reset returns and empties its slot. The next test that needs the slot
    /// starts a new instance.
    /// </summary>
    public void Replace() => IsReplaced = true;
}

/// <summary>The base of <see cref="PoolAttribute{T}"/>.</summary>
public abstract class PoolAttribute : Attribute
{
    private protected PoolAttribute()
    {
    }

    /// <summary>How many instances the pool starts at most in this test process. At least 1. The default is 1.</summary>
    public int Size { get; set; } = 1;

    /// <summary>The pooled type.</summary>
    internal abstract Type Type { get; }

    internal abstract TestPool Create(TestScope owner);
}

/// <summary>
/// Declares a pool of up to <see cref="PoolAttribute.Size"/> instances of <typeparamref name="T"/> for the
/// test assembly. A test leases instances with <see cref="LeaseAttribute{T}"/>, or with a parameter of type
/// <typeparamref name="T"/>, and holds them alone while it runs. The pool starts an instance only when a
/// lease finds no free one, resets each instance after each lease, and disposes each instance once, after
/// the last test.
/// </summary>
/// <remarks>
/// C# checks <see cref="AttributeUsageAttribute.AllowMultiple"/> against the generic attribute, not its type
/// argument, so it allows more than one for pools of different types. Two pools of one type are VGT0018.
/// </remarks>
/// <typeparam name="T">The pooled type.</typeparam>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class PoolAttribute<T> : PoolAttribute, ITestParameterProvider
    where T : notnull, IPooledFixture<T>
{
    internal override Type Type => typeof(T);

    internal override TestPool Create(TestScope owner) => new TestPool<T>(owner, Size);

    /// <summary>Supplies the instance that the test leased, or the instances as <c>IReadOnlyList&lt;T&gt;</c> when it leased more than one.</summary>
    public bool TryProvide(TestContext context, TestParameter parameter, out object? value)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parameter);
        if (parameter.Type == typeof(T) && context.Scope.TryGetValue<T>(out var instance))
        {
            value = instance;
            return true;
        }

        if (parameter.Type == typeof(IReadOnlyList<T>) && context.Scope.TryGetValue<IReadOnlyList<T>>(out var instances))
        {
            value = instances;
            return true;
        }

        value = null;
        return false;
    }
}

/// <summary>
/// Each test of the class or method holds <see cref="Count"/> instances of the
/// <see cref="PoolAttribute{T}"/> of <typeparamref name="T"/> while it runs. The scheduler starts the test
/// only when the instances are free, together with its other leases and its <see cref="ResourceAttribute"/>
/// keys. A method's lease of <typeparamref name="T"/> replaces its class's.
/// </summary>
/// <remarks>
/// With <see cref="Count"/> 1, the instance's <see cref="ITestFixture{TSelf}.Configure"/> runs on the test
/// scope, and the test takes the instance as a parameter of type <typeparamref name="T"/>. With more, the test
/// takes them as <c>IReadOnlyList&lt;T&gt;</c>, and no <c>Configure</c> runs. More than one lease is allowed for
/// leases of different types. Two leases of one type on one method or class are VGT0018.
/// </remarks>
/// <typeparam name="T">The pooled type.</typeparam>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class LeaseAttribute<T> : Attribute
    where T : notnull, IPooledFixture<T>
{
    /// <summary>How many instances each test holds. At least 1, and no more than the pool's size.</summary>
    public int Count { get; set; } = 1;
}

/// <summary>
/// One pool that a test leases from. Generated code creates it with <see cref="TestDescriptor"/>.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestLease
{
    /// <summary>Creates a lease. Generated code calls this.</summary>
    /// <param name="type">The type that <c>[Pool&lt;T&gt;]</c> names.</param>
    /// <param name="count">How many instances the test holds.</param>
    public TestLease(Type type, int count)
    {
        ArgumentNullException.ThrowIfNull(type);
        Type = type;
        Count = count;
    }

    /// <summary>The type that <c>[Pool&lt;T&gt;]</c> names.</summary>
    public Type Type { get; }

    /// <summary>How many instances the test holds.</summary>
    public int Count { get; }
}

/// <summary>The instances that a test holds from one pool while it runs, as a scheduler sees them.</summary>
public sealed class ScheduledLease
{
    internal ScheduledLease(string key, int count, int size)
    {
        Key = key;
        Count = count;
        Size = size;
    }

    /// <summary>The full name of the pooled type.</summary>
    public string Key { get; }

    /// <summary>How many instances the test holds.</summary>
    public int Count { get; }

    /// <summary>How many instances the pool has. 0 when the assembly declares no pool for the type.</summary>
    public int Size { get; }
}

/// <summary>
/// The checks of each test's leases against the assembly's <see cref="PoolAttribute"/>s, which the build
/// reports as VGT0017 and VGT0018. A test that fails one could never start, so it is failed before it
/// reaches the scheduler.
/// </summary>
internal static class TestLeases
{
    /// <summary>The size of each pool, by its pooled type. A type that two pools name is left out.</summary>
    public static Dictionary<Type, int> Sizes(IReadOnlyList<Attribute> assemblyAttributes)
    {
        var sizes = new Dictionary<Type, int>();
        var twice = new HashSet<Type>();
        foreach (var attribute in assemblyAttributes)
        {
            if (attribute is PoolAttribute pool && !sizes.TryAdd(pool.Type, pool.Size))
            {
                twice.Add(pool.Type);
            }
        }

        foreach (var type in twice)
        {
            sizes.Remove(type);
        }

        return sizes;
    }

    /// <summary>
    /// <paramref name="tests"/>, with each test whose leases no pool can grant replaced by one that fails
    /// with the reason and leases nothing. When the assembly's attributes cannot be created, every test
    /// keeps its failure for the assembly scope to report, and leases nothing.
    /// </summary>
    public static TestDescriptor[] Check(TestDescriptor[] tests, Func<IReadOnlyList<Attribute>> createAssemblyAttributes)
    {
        if (Array.TrueForAll(tests, test => test.Leases.Count == 0))
        {
            return tests;
        }

        IReadOnlyList<Attribute> attributes;
        try
        {
            attributes = createAssemblyAttributes();
        }
        catch (Exception)
        {
            return Array.ConvertAll(tests, test => test.Leases.Count == 0 ? test : test.WithoutLeases());
        }

        var pools = new Dictionary<Type, List<PoolAttribute>>();
        foreach (var attribute in attributes)
        {
            if (attribute is PoolAttribute pool)
            {
                if (!pools.TryGetValue(pool.Type, out var list))
                {
                    pools.Add(pool.Type, list = []);
                }

                list.Add(pool);
            }
        }

        return Array.ConvertAll(tests, test => Why(test, pools) is { } why ? test.WithSourceFailure(new InvalidOperationException(why)) : test);
    }

    /// <summary>The VGT0017 message for a lease of <paramref name="type"/> when the assembly has no pool of it.</summary>
    public static string NoPool(Type type) =>
        $"VGT0017: The test leases {type.Name}, but the assembly declares no [assembly: Pool<{type.Name}>], so no instance can be leased. " +
        $"Add [assembly: Pool<{type.Name}>(Size = n)].";

    private static string? Why(TestDescriptor test, Dictionary<Type, List<PoolAttribute>> pools)
    {
        foreach (var lease in test.Leases)
        {
            var name = lease.Type.Name;
            if (!pools.TryGetValue(lease.Type, out var declared))
            {
                return NoPool(lease.Type);
            }

            if (declared.Count > 1)
            {
                return $"VGT0018: The test leases {name}, but the assembly declares [Pool<{name}>] {declared.Count} times. Declare one pool for each type.";
            }

            var size = declared[0].Size;
            if (size < 1)
            {
                return $"VGT0018: The test leases {name}, but its [Pool<{name}>] has Size = {size}. A pool holds at least 1 instance.";
            }

            if (lease.Count < 1)
            {
                return $"VGT0018: The test leases {lease.Count} instances of {name}. A lease takes at least 1 instance.";
            }

            if (lease.Count > size)
            {
                return $"VGT0018: The test leases {lease.Count} instances of {name}, but its [Pool<{name}>] holds {size}, so the test could never start. " +
                    $"Lower the lease's Count or raise the pool's Size.";
            }
        }

        return null;
    }
}

/// <summary>
/// The started instances of one <see cref="PoolAttribute{T}"/>. It lives on the assembly scope, which
/// disposes it after the last test.
/// </summary>
internal abstract class TestPool : IAsyncDisposable
{
    /// <summary>
    /// Takes <paramref name="count"/> instances, the started free ones first, and starts one in an empty slot
    /// for each that is missing. Throws when the pool has too few free instances and empty slots, which only
    /// a scheduler that ignores leases causes, and with the kept failure of an instance that did not start.
    /// </summary>
    public abstract ValueTask<TestPoolLease> TakeAsync(int count);

    public abstract ValueTask DisposeAsync();
}

/// <summary>The instances that one test took from one pool.</summary>
internal abstract class TestPoolLease
{
    /// <summary>
    /// Holds the instance on <paramref name="scope"/> and runs its <see cref="ITestFixture{TSelf}.Configure"/>,
    /// or holds the instances as <c>IReadOnlyList&lt;T&gt;</c> when there are more than one.
    /// </summary>
    public abstract void Configure(TestScope scope);

    /// <summary>
    /// Gives each instance back to the pool. It resets each one first unless the run was cancelled. When the
    /// test's code is still running, the pool keeps the instances out of use and disposes them at the end.
    /// Each failure is added to <paramref name="failures"/>.
    /// </summary>
    public abstract ValueTask ReturnAsync(
        bool testFailed,
        bool cancelled,
        bool stillRunning,
        ITestOutput output,
        CancellationToken cancellationToken,
        List<Exception> failures,
        Func<string, Func<ValueTask>, ValueTask> timed);
}

internal sealed class TestPool<T>(TestScope owner, int size) : TestPool
    where T : notnull, IPooledFixture<T>
{
    private readonly object _gate = new();
    private readonly T?[] _instances = new T?[size];
    private readonly bool[] _leased = new bool[size];

    // Every started instance that is not disposed yet, in the order it started.
    private readonly List<T> _started = [];
    private Exception? _failure;

    public override async ValueTask<TestPoolLease> TakeAsync(int count)
    {
        var slots = new int[count];
        var empty = new List<int>();
        lock (_gate)
        {
            if (_failure is not null)
            {
                throw Failed(_failure);
            }

            var taken = 0;
            for (var slot = 0; slot < _instances.Length && taken < count; slot++)
            {
                if (!_leased[slot] && _instances[slot] is not null)
                {
                    slots[taken++] = slot;
                }
            }

            for (var slot = 0; slot < _instances.Length && taken < count; slot++)
            {
                if (!_leased[slot] && _instances[slot] is null)
                {
                    slots[taken++] = slot;
                    empty.Add(slot);
                }
            }

            if (taken < count)
            {
                throw new InvalidOperationException(
                    $"The test scheduler started the test while {Array.FindAll(_leased, leased => leased).Length} of the {_instances.Length} instances " +
                    $"of the [Pool<{typeof(T).Name}>] were leased, so the test could not take {count}. " +
                    "A custom ITestScheduler must start a test only when the instances of its ScheduledTest.Leases are free.");
            }

            foreach (var slot in slots)
            {
                _leased[slot] = true;
            }
        }

        try
        {
            foreach (var slot in empty)
            {
                var instance = await StartAsync(slot);
                lock (_gate)
                {
                    _instances[slot] = instance;
                    _started.Add(instance);
                }
            }
        }
        catch (Exception failure)
        {
            lock (_gate)
            {
                _failure ??= failure;
                foreach (var slot in slots)
                {
                    _leased[slot] = false;
                }
            }

            throw Failed(failure);
        }

        lock (_gate)
        {
            return new Lease(this, slots, Array.ConvertAll(slots, slot => _instances[slot]!));
        }
    }

    public override async ValueTask DisposeAsync()
    {
        T[] started;
        lock (_gate)
        {
            started = [.. _started];
            _started.Clear();
            Array.Clear(_instances);
        }

        var failures = new List<Exception>();
        for (var i = started.Length - 1; i >= 0; i--)
        {
            try
            {
                await started[i].DisposeAsync();
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }

        if (failures.Count > 0)
        {
            throw failures.Count == 1 ? failures[0] : new AggregateException(failures);
        }
    }

    /// <summary>Starts an instance on a flow without the test that needed it, as a fixture starts.</summary>
    private async Task<T> StartAsync(int slot)
    {
        TestContext.Leave();
        return await T.StartAsync(new TestFixtureContext(owner, slot));
    }

    private static Exception Failed(Exception failure) =>
        failure is SkipException skip
            ? new SkipException(skip.Reason, skip)
            : new TestScopeException($"The [Pool<{typeof(T).Name}>] could not start an instance: {failure.Message}", failure);

    private void Free(int slot)
    {
        lock (_gate)
        {
            _leased[slot] = false;
        }
    }

    /// <summary>Empties the slot. When <paramref name="keep"/> is true the pool still disposes the instance at the end.</summary>
    private void Empty(int slot, T instance, bool keep)
    {
        lock (_gate)
        {
            _instances[slot] = default;
            _leased[slot] = false;
            if (!keep)
            {
                _started.Remove(instance);
            }
        }
    }

    private sealed class Lease(TestPool<T> pool, int[] slots, T[] instances) : TestPoolLease
    {
        public override void Configure(TestScope scope)
        {
            if (instances.Length == 1)
            {
                scope.SetValue(instances[0]);
                instances[0].Configure(scope);
            }
            else
            {
                scope.SetValue<IReadOnlyList<T>>(instances);
            }
        }

        public override async ValueTask ReturnAsync(
            bool testFailed,
            bool cancelled,
            bool stillRunning,
            ITestOutput output,
            CancellationToken cancellationToken,
            List<Exception> failures,
            Func<string, Func<ValueTask>, ValueTask> timed)
        {
            var name = typeof(T).Name;
            for (var i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                var instance = instances[i];
                if (stillRunning)
                {
                    pool.Empty(slot, instance, keep: true);
                    continue;
                }

                if (cancelled)
                {
                    pool.Free(slot);
                    continue;
                }

                var context = new PoolResetContext(testFailed, output, cancellationToken);
                var replace = false;
                try
                {
                    await timed($"Resetting the {name} in slot {slot} of its pool", () => instance.ResetAsync(context));
                }
                catch (TestCleanupTimeoutException failure)
                {
                    failures.Add(failure);
                    pool.Empty(slot, instance, keep: true);
                    continue;
                }
                catch (Exception failure)
                {
                    failures.Add(failure);
                    replace = true;
                }

                if (!replace && !context.IsReplaced)
                {
                    pool.Free(slot);
                    continue;
                }

                try
                {
                    await timed($"Disposing the {name} in slot {slot} of its pool", instance.DisposeAsync);
                }
                catch (Exception failure)
                {
                    failures.Add(failure);
                }

                pool.Empty(slot, instance, keep: false);
            }
        }
    }
}
