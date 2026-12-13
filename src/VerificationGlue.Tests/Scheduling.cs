using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Puts tests in a schedule group. The generator reads the method's attribute, then the one on the class
/// of an attribute on the method, then the class's, then the assembly's. A test with none is in the group
/// <see cref="DefaultName"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ScheduleGroupAttribute(string name) : Attribute
{
    /// <summary>The name of the group of tests that name no group.</summary>
    public const string DefaultName = "default";

    /// <summary>The group's name.</summary>
    public string Name { get; } = name;

    /// <summary>
    /// How many of the group's tests run at once. 0, the default, means the processor count. When one
    /// group is declared with different limits, the smallest applies.
    /// </summary>
    public int MaxParallel { get; set; }

    /// <summary>
    /// True when the group runs alone. Its tests start after every test of the groups that are not
    /// exclusive has finished, and no test of another group runs beside them. Exclusive groups run one at
    /// a time. <see cref="MaxParallel"/> still limits the group's own tests. When one group is declared
    /// both with and without it, the group is exclusive.
    /// </summary>
    public bool Exclusive { get; set; }
}

/// <summary>Tests that hold the same key never run at the same time, in any group.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ResourceAttribute(string key) : Attribute
{
    /// <summary>The resource's key.</summary>
    public string Key { get; } = key;
}

/// <summary>
/// Keeps tests from running beside other tests. Without keys, it puts the tests in the exclusive group
/// <see cref="GroupName"/> with <see cref="ScheduleGroupAttribute.MaxParallel"/> 1, as
/// <c>[ScheduleGroup(NotInParallelAttribute.GroupName, Exclusive = true, MaxParallel = 1)]</c> does where it is
/// written, so each runs with no other test beside it. A <see cref="ScheduleGroupAttribute"/> at the same level
/// wins over it. With keys, it changes no group, and each key is a <see cref="ResourceAttribute"/> key, so tests
/// that hold one of the same keys never run at the same time. The keys of the assembly, the class and the method
/// add up.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class NotInParallelAttribute(params string[] keys) : Attribute
{
    /// <summary>The name of the group of a <c>[NotInParallel]</c> without keys.</summary>
    public const string GroupName = "not-in-parallel";

    /// <summary>The resource keys. Empty when the tests run alone in <see cref="GroupName"/>.</summary>
    public IReadOnlyList<string> Keys { get; } = keys ?? [];
}

/// <summary>
/// Runs the tests of one class one at a time, and the tests of different classes in parallel, as xunit does
/// by default. The generator gives each test the resource key <c>class:</c> followed by the full name of
/// its class. A test whose method, method attribute class or class names a <see cref="ScheduleGroupAttribute"/>, or has a
/// <see cref="NotInParallelAttribute"/> without keys, gets no key, so that group's <see cref="ScheduleGroupAttribute.MaxParallel"/>
/// applies. <see cref="ResourceAttribute"/> and <see cref="NotInParallelAttribute"/> keys still apply beside the class key.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class RunClassTestsOneAtATimeAttribute : Attribute
{
    /// <summary>The start of the resource key that the attribute gives each test.</summary>
    public const string KeyPrefix = "class:";
}

/// <summary>
/// The schedule group of this class's tests starts after every test of <see cref="Group"/> has finished.
/// A cycle of these is build error VGT0003. A group that is not exclusive cannot run after an exclusive
/// group, because the exclusive group waits for it, so that is VGT0003 too.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class RunAfterAttribute(string group) : Attribute
{
    /// <summary>The group to wait for.</summary>
    public string Group { get; } = group;
}

/// <summary>The base of <see cref="SchedulerAttribute{T}"/>.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public abstract class SchedulerAttribute : Attribute
{
    private protected SchedulerAttribute()
    {
    }

    internal abstract ITestScheduler Create();
}

/// <summary>Runs the assembly's tests with <typeparamref name="T"/> instead of <see cref="DefaultTestScheduler"/>.</summary>
/// <typeparam name="T">The scheduler.</typeparam>
public sealed class SchedulerAttribute<T> : SchedulerAttribute
    where T : ITestScheduler, new()
{
    internal override ITestScheduler Create() => new T();
}

/// <summary>Decides when each selected test runs.</summary>
public interface ITestScheduler
{
    /// <summary>
    /// Runs <paramref name="tests"/> by calling <paramref name="run"/> at most once for each. A test the
    /// scheduler does not run is reported as skipped. Return after every call has finished.
    /// </summary>
    /// <param name="tests">The selected tests, ordered by UID.</param>
    /// <param name="run">Runs one test through its scopes and reports its result. It does not throw for a failed test.</param>
    /// <param name="cancellationToken">Cancelled when the run is cancelled. Start no more tests after it is.</param>
    ValueTask RunAsync(IReadOnlyList<ScheduledTest> tests, Func<ScheduledTest, ValueTask> run, CancellationToken cancellationToken);
}

/// <summary>A selected test, with what a scheduler needs to know about it.</summary>
public sealed class ScheduledTest
{
    internal ScheduledTest(TestDescriptor test, int maxParallel, bool exclusive, IReadOnlyList<string> runAfter, IReadOnlyList<ScheduledLease> leases)
    {
        Test = test;
        MaxParallel = maxParallel;
        Exclusive = exclusive;
        RunAfter = runAfter;
        Leases = leases;
    }

    /// <summary>The test's UID.</summary>
    public string Uid => Test.Uid;

    /// <summary>The name a test explorer shows.</summary>
    public string DisplayName => Test.DisplayName;

    /// <summary>The type that declares the test method.</summary>
    public Type TestClass => Test.TestClass;

    /// <summary>The name of the test's schedule group.</summary>
    public string Group => Test.ScheduleGroup;

    /// <summary>How many tests of <see cref="Group"/> run at once. At least 1, and the same for every test of the group.</summary>
    public int MaxParallel { get; }

    /// <summary>
    /// True when <see cref="Group"/> runs alone: after every group that is not exclusive has finished,
    /// with no test of another group beside it. The same for every test of the group.
    /// </summary>
    public bool Exclusive { get; }

    /// <summary>The groups that must finish before <see cref="Group"/> starts. The same for every test of the group.</summary>
    public IReadOnlyList<string> RunAfter { get; }

    /// <summary>The <c>[Resource]</c> keys the test holds while it runs.</summary>
    public IReadOnlyList<string> Resources => Test.Resources;

    /// <summary>
    /// The pool instances the test holds while it runs. Start the test only when each pool has
    /// <see cref="ScheduledLease.Count"/> instances that no running test holds, or the test fails. Empty
    /// for a test with <see cref="OwnProcess"/>, whose child process has its own pools.
    /// </summary>
    public IReadOnlyList<ScheduledLease> Leases { get; }

    /// <summary>
    /// True when the test runs in a child process, from <c>[OwnProcess]</c>. The runner holds the test's
    /// group slot and resource keys while the child runs.
    /// </summary>
    public bool OwnProcess => Test.OwnProcess;

    internal TestDescriptor Test { get; }

    /// <summary>
    /// The tests as a scheduler sees them. Each group takes the smallest limit its tests declare, with 0
    /// meaning the processor count, the union of the groups its classes run after, and is exclusive when
    /// any of its tests declares it so. A <paramref name="maxParallel"/> above 0, from
    /// <c>--vg-max-parallel</c>, lowers each group's limit to it. <paramref name="poolSizes"/> gives the
    /// size of each lease's pool, from <see cref="TestLeases.Sizes"/>.
    /// </summary>
    internal static IReadOnlyList<ScheduledTest> From(IReadOnlyList<TestDescriptor> tests, int maxParallel = 0, IReadOnlyDictionary<Type, int>? poolSizes = null)
    {
        var limits = new Dictionary<string, int>(StringComparer.Ordinal);
        var exclusive = new Dictionary<string, bool>(StringComparer.Ordinal);
        var runAfter = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var test in tests)
        {
            var limit = test.MaxParallel > 0 ? test.MaxParallel : Environment.ProcessorCount;
            if (maxParallel > 0)
            {
                limit = Math.Min(limit, maxParallel);
            }

            limits[test.ScheduleGroup] = limits.TryGetValue(test.ScheduleGroup, out var current) ? Math.Min(current, limit) : limit;
            exclusive[test.ScheduleGroup] = test.Exclusive || (exclusive.TryGetValue(test.ScheduleGroup, out var alone) && alone);
            if (!runAfter.TryGetValue(test.ScheduleGroup, out var groups))
            {
                groups = [];
                runAfter.Add(test.ScheduleGroup, groups);
            }

            foreach (var group in test.RunAfter)
            {
                if (!groups.Contains(group, StringComparer.Ordinal))
                {
                    groups.Add(group);
                }
            }
        }

        return tests.Select(test => new ScheduledTest(
            test,
            limits[test.ScheduleGroup],
            exclusive[test.ScheduleGroup],
            runAfter[test.ScheduleGroup],
            test.OwnProcess ? [] : test.Leases.Select(lease => new ScheduledLease(lease.Type.FullName ?? lease.Type.Name, lease.Count, poolSizes?.GetValueOrDefault(lease.Type) ?? 0)).ToArray())).ToArray();
    }
}

/// <summary>
/// The scheduler a test assembly uses unless <see cref="SchedulerAttribute{T}"/> names another. It runs
/// each group's tests in the given order, at most <see cref="ScheduledTest.MaxParallel"/> at once, with the
/// groups side by side. It starts a group only after the groups in its <see cref="ScheduledTest.RunAfter"/>
/// have finished. A group that waits on a group with no selected tests does not wait. An
/// <see cref="ScheduledTest.Exclusive"/> group also waits on every selected group that is not exclusive, and
/// only one exclusive group runs at a time. With <c>--vg-max-parallel</c> it also runs no more than that many
/// tests at once across groups.
/// </summary>
/// <remarks>
/// <para>
/// Each <see cref="ScheduledTest.Resources"/> key counts as a pool of one, and each of
/// <see cref="ScheduledTest.Leases"/> as <see cref="ScheduledLease.Count"/> of <see cref="ScheduledLease.Size"/>.
/// The scheduler starts a test only when every key and pool it needs has room, and takes all of them in the
/// same step. A waiting test holds nothing, and a running test waits for no key, so no tests wait on each other.
/// </para>
/// <para>
/// The first waiting test that does not fit only because of its keys and pools is the head. No other test
/// takes what the head needs, so the head starts when the running tests that hold it finish, and a test with
/// two pools does not wait forever while tests with one take its pools in turn. A test that needs more than
/// a pool holds never starts, and is reported as not run.
/// </para>
/// </remarks>
public sealed class DefaultTestScheduler : ITestScheduler
{
    /// <summary>How many tests of any group run at once. <c>--vg-max-parallel</c> sets it.</summary>
    internal int MaxRunning { get; init; } = int.MaxValue;

    /// <inheritdoc/>
    public async ValueTask RunAsync(IReadOnlyList<ScheduledTest> tests, Func<ScheduledTest, ValueTask> run, CancellationToken cancellationToken)
    {
        var groups = new List<Group>();
        var byName = new Dictionary<string, Group>(StringComparer.Ordinal);
        foreach (var test in tests)
        {
            if (!byName.TryGetValue(test.Group, out var group))
            {
                group = new Group(test.Group, Math.Max(1, test.MaxParallel), test.Exclusive, test.RunAfter);
                byName.Add(test.Group, group);
                groups.Add(group);
            }

            group.Pending.Add(new Entry(test));
            group.Unfinished++;
        }

        foreach (var group in groups)
        {
            group.WaitsOn.AddRange(group.RunAfterNames.Where(name => name != group.Name && byName.ContainsKey(name)).Select(name => byName[name]));
            if (group.Exclusive)
            {
                group.WaitsOn.AddRange(groups.Where(other => !other.Exclusive && !group.WaitsOn.Contains(other)));
            }
        }

        ThrowOnCycle(groups);

        var gate = new object();
        var finished = new SemaphoreSlim(0);
        var held = new Dictionary<string, int>(StringComparer.Ordinal);
        var reserved = new Dictionary<string, int>(StringComparer.Ordinal);
        var failures = new List<Exception>();
        var running = 0;
        Group? alone = null;
        while (true)
        {
            lock (gate)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    var head = Head(groups, held, alone);
                    reserved.Clear();
                    foreach (var need in head?.Needs ?? [])
                    {
                        reserved[need.Key] = need.Count;
                    }

                    foreach (var group in groups)
                    {
                        if (!MayStart(group, alone))
                        {
                            continue;
                        }

                        for (var i = 0; i < group.Pending.Count && group.Running < group.Limit && running < MaxRunning;)
                        {
                            var entry = group.Pending[i];
                            if (entry == head || !Fits(entry, held, reserved))
                            {
                                i++;
                                continue;
                            }

                            group.Pending.RemoveAt(i);
                            group.Running++;
                            running++;
                            foreach (var need in entry.Needs)
                            {
                                held[need.Key] = held.GetValueOrDefault(need.Key) + need.Count;
                            }

                            if (group.Exclusive)
                            {
                                alone = group;
                            }

                            _ = Task.Run(() => RunOneAsync(entry, group));
                        }
                    }
                }

                if (running == 0)
                {
                    break;
                }
            }

            await finished.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        }

        if (failures.Count > 0)
        {
            throw failures.Count == 1 ? failures[0] : new AggregateException(failures);
        }

        async Task RunOneAsync(Entry entry, Group group)
        {
            try
            {
                await run(entry.Test).ConfigureAwait(false);
            }
            catch (Exception failure)
            {
                lock (gate)
                {
                    failures.Add(failure);
                }
            }
            finally
            {
                lock (gate)
                {
                    group.Running--;
                    group.Unfinished--;
                    running--;
                    foreach (var need in entry.Needs)
                    {
                        held[need.Key] -= need.Count;
                    }

                    if (alone == group && group.Unfinished == 0)
                    {
                        alone = null;
                    }
                }

                finished.Release();
            }
        }
    }

    /// <summary>
    /// Throws when groups wait on each other, which VGT0003 reports at build time. A group that is not
    /// exclusive and runs after an exclusive group is such a loop, because the exclusive group waits on it.
    /// </summary>
    private static void ThrowOnCycle(List<Group> groups)
    {
        var ordered = new HashSet<Group>();
        var progress = true;
        while (progress)
        {
            progress = false;
            foreach (var group in groups)
            {
                if (!ordered.Contains(group) && group.WaitsOn.All(ordered.Contains))
                {
                    ordered.Add(group);
                    progress = true;
                }
            }
        }

        if (ordered.Count < groups.Count)
        {
            var stuck = groups.Where(group => !ordered.Contains(group)).ToList();
            var exclusive = stuck.Where(group => !group.Exclusive).SelectMany(group => group.WaitsOn).FirstOrDefault(group => group.Exclusive);
            var because = exclusive is null
                ? ""
                : $" The exclusive group '{exclusive.Name}' starts only after every group that is not exclusive has finished.";
            throw new InvalidOperationException(
                $"VGT0003: The schedule groups {string.Join(", ", stuck.Select(group => group.Name))} wait on each other through [RunAfter], so they cannot start.{because}");
        }
    }

    /// <summary>True when the groups that <paramref name="group"/> waits on have finished and no other exclusive group runs alone.</summary>
    private static bool MayStart(Group group, Group? alone) =>
        !group.WaitsOn.Any(other => other.Unfinished > 0) && !(group.Exclusive && alone is not null && alone != group);

    /// <summary>
    /// The first waiting test, in the order of the groups and of each group's tests, whose group may start and
    /// whose keys and pools do not have room now, though they would when nothing held them. Null when none waits so.
    /// </summary>
    private static Entry? Head(List<Group> groups, Dictionary<string, int> held, Group? alone)
    {
        foreach (var group in groups)
        {
            if (!MayStart(group, alone))
            {
                continue;
            }

            foreach (var entry in group.Pending)
            {
                if (entry.CanEverStart && !Fits(entry, held, null))
                {
                    return entry;
                }
            }
        }

        return null;
    }

    private static bool Fits(Entry entry, Dictionary<string, int> held, Dictionary<string, int>? reserved)
    {
        foreach (var need in entry.Needs)
        {
            if (held.GetValueOrDefault(need.Key) + (reserved?.GetValueOrDefault(need.Key) ?? 0) + need.Count > need.Size)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// A waiting test with what it needs: one of each <c>[Resource]</c> key, which holds one, and the count of
    /// each pool. Resource keys and pool keys are kept apart, so a key and a pool with one name do not meet.
    /// </summary>
    private sealed class Entry
    {
        public Entry(ScheduledTest test)
        {
            Test = test;
            var needs = new Dictionary<string, (int Count, int Size)>(StringComparer.Ordinal);
            foreach (var key in test.Resources)
            {
                needs["resource:" + key] = (1, 1);
            }

            foreach (var lease in test.Leases)
            {
                var key = "pool:" + lease.Key;
                needs[key] = (needs.GetValueOrDefault(key).Count + lease.Count, lease.Size);
            }

            Needs = needs.Select(pair => (pair.Key, pair.Value.Count, pair.Value.Size)).ToArray();
            CanEverStart = Needs.All(need => need.Count <= need.Size);
        }

        public ScheduledTest Test { get; }

        public (string Key, int Count, int Size)[] Needs { get; }

        /// <summary>False when the test needs more of a pool than it holds, so it could never start.</summary>
        public bool CanEverStart { get; }
    }

    private sealed class Group(string name, int limit, bool exclusive, IReadOnlyList<string> runAfter)
    {
        public string Name { get; } = name;

        public int Limit { get; } = limit;

        public bool Exclusive { get; } = exclusive;

        public IReadOnlyList<string> RunAfterNames { get; } = runAfter;

        public List<Group> WaitsOn { get; } = [];

        public List<Entry> Pending { get; } = [];

        public int Running { get; set; }

        public int Unfinished { get; set; }
    }
}
