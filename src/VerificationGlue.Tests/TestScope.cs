using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>The level of a <see cref="TestScope"/>.</summary>
public enum TestScopeKind
{
    /// <summary>The test assembly. Created when the first selected test starts and disposed after the last.</summary>
    Assembly,

    /// <summary>A test class. Created when its first selected test starts and disposed after its last.</summary>
    Class,

    /// <summary>One run of one test.</summary>
    Test,
}

/// <summary>
/// An assembly, a class or one test run, with the containers, listeners and values it owns. A narrower
/// scope reads the values, settings and overrides of the wider ones through <see cref="Parent"/>.
/// </summary>
public sealed class TestScope
{
    private readonly List<TestOverride> _overrides = [];
    private readonly List<KeyValuePair<string, string?>> _settings = [];
    private readonly Dictionary<(Type Type, object? Key), ScopeValue> _values = [];
    private readonly List<ScopeValue> _started = [];
    private readonly int _ownAttributes;
    private bool _overridesClosed;

    internal TestScope(TestScopeKind kind, string uid, TestScope? parent, IReadOnlyList<Attribute> attributes, ITestOutput output, CancellationToken cancellationToken, int ownAttributes = 0)
    {
        Kind = kind;
        Uid = uid;
        Parent = parent;
        Attributes = attributes;
        Output = output;
        CancellationToken = cancellationToken;
        _ownAttributes = ownAttributes;
    }

    /// <summary>The level of the scope.</summary>
    public TestScopeKind Kind { get; }

    /// <summary>The test UID, the full name of the class, or the name of the assembly.</summary>
    public string Uid { get; }

    /// <summary>The class scope of a test scope, the assembly scope of a class scope, or null.</summary>
    public TestScope? Parent { get; }

    /// <summary>
    /// The attributes of the scope: the assembly's, then the class's for a class or test scope, then
    /// the method's for a test scope.
    /// </summary>
    public IReadOnlyList<Attribute> Attributes { get; }

    /// <summary>
    /// The output of the running test. A class or assembly scope writes to the test whose code is
    /// writing, such as the test that created the scope, and output written outside any test is dropped.
    /// </summary>
    public ITestOutput Output { get; }

    /// <summary>
    /// Cancelled when the run is cancelled. A test scope's token is also cancelled when the test runs past
    /// its time limit.
    /// </summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>
    /// The overrides of this scope, in the order they were added. A container of this scope or a narrower
    /// one also returns them.
    /// </summary>
    public IReadOnlyList<TestOverride> Overrides => _overrides;

    /// <summary>
    /// The configuration settings of this scope, in the order they were added. A container of this scope or
    /// a narrower one reads them when its bootstrap implements <see cref="IReadsTestSettings"/>.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string?>> Settings => _settings;

    /// <summary>
    /// Registers <paramref name="instance"/> for <typeparamref name="TService"/> in each container of this
    /// scope and of the narrower scopes under it.
    /// </summary>
    /// <typeparam name="TService">The service type.</typeparam>
    /// <param name="instance">The instance. The caller keeps ownership of it.</param>
    /// <param name="key">The service key, or null.</param>
    public void AddOverride<TService>(TService instance, object? key = null)
        where TService : class =>
        AddOverride(typeof(TService), instance, key);

    /// <summary>
    /// Registers <paramref name="instance"/> for <paramref name="serviceType"/> in each container of this
    /// scope and of the narrower scopes under it.
    /// </summary>
    /// <param name="serviceType">The service type.</param>
    /// <param name="instance">The instance. The caller keeps ownership of it.</param>
    /// <param name="key">The service key, or null.</param>
    public void AddOverride(Type serviceType, object instance, object? key = null)
    {
        ThrowIfClosed();
        _overrides.Add(new TestOverride(serviceType, instance, key));
    }

    /// <summary>
    /// Adds a configuration setting for each container of this scope and of the narrower scopes under it,
    /// such as a connection string for the app of each test. A narrower scope's setting for the same key wins.
    /// </summary>
    /// <param name="key">The configuration key, with <c>:</c> between sections, such as <c>ConnectionStrings:Shop</c>.</param>
    /// <param name="value">The value.</param>
    public void AddSetting(string key, string? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ThrowIfClosed();
        _settings.Add(new(key, value));
    }

    /// <summary>
    /// Holds <paramref name="value"/> on this scope, where this scope and the narrower scopes under it read it.
    /// </summary>
    /// <typeparam name="T">The type the value is read as.</typeparam>
    /// <param name="value">The value. The caller keeps ownership of it.</param>
    /// <param name="key">A key that tells two values of one type apart, or null.</param>
    /// <exception cref="InvalidOperationException">The scope already holds a value of <typeparamref name="T"/> for <paramref name="key"/>.</exception>
    public void SetValue<T>(T value, object? key = null)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(value);
        lock (_values)
        {
            if (!_values.TryAdd((typeof(T), key), new ScopeValue(value)))
            {
                throw new InvalidOperationException($"The {KindName} scope {Uid} already holds a value of {typeof(T).Name}{KeyText(key)}.");
            }
        }
    }

    /// <summary>
    /// Looks for a value of <typeparamref name="T"/> on this scope, then on <see cref="Parent"/> and on its
    /// parent. The narrowest value wins. A value that is still starting, or that failed to start, is not found.
    /// </summary>
    /// <typeparam name="T">The type the value was set or started as.</typeparam>
    /// <param name="value">The value, or the default when none is found.</param>
    /// <param name="key">The key the value was set with, or null.</param>
    public bool TryGetValue<T>([MaybeNullWhen(false)] out T value, object? key = null)
    {
        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            ScopeValue? entry;
            lock (scope._values)
            {
                scope._values.TryGetValue((typeof(T), key), out entry);
            }

            if (entry?.TryGet(out var found) == true)
            {
                value = (T)found!;
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>
    /// The value of <typeparamref name="T"/> on this scope or the nearest wider scope that holds one.
    /// </summary>
    /// <typeparam name="T">The type the value was set or started as.</typeparam>
    /// <param name="key">The key the value was set with, or null.</param>
    /// <exception cref="InvalidOperationException">No scope from this one up holds the value.</exception>
    public T GetValue<T>(object? key = null) =>
        TryGetValue<T>(out var value, key)
            ? value
            : throw new InvalidOperationException(
                $"The {KindName} scope {Uid} and the scopes around it hold no value of {typeof(T).Name}{KeyText(key)}. " +
                $"A fixture adds its value when its scope is created, so declare [Fixture<{typeof(T).Name}>] on the assembly or the class, " +
                "before any attribute that reads it.");

    /// <summary>
    /// Starts a value of <typeparamref name="T"/> once on this scope and returns it. A caller that comes while
    /// it starts waits for it. <paramref name="start"/> runs without the <see cref="TestContext.Current"/> of
    /// the test that asked first, and its output goes to that test. The scope owns the value and disposes it
    /// after its containers. A failure is kept: each caller of a class or assembly scope fails with it, and
    /// <paramref name="start"/> does not run again.
    /// </summary>
    /// <typeparam name="T">The type the value is read as.</typeparam>
    /// <param name="key">A key that tells two values of one type apart, or null.</param>
    /// <param name="start">Starts the value. It receives this scope.</param>
    public async ValueTask<T> GetOrStartAsync<T>(object? key, Func<TestScope, ValueTask<T>> start)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(start);
        ScopeValue entry;
        lock (_values)
        {
            if (!_values.TryGetValue((typeof(T), key), out entry!))
            {
                entry = new ScopeValue(async () =>
                {
                    TestContext.Leave();
                    return await start(this);
                });
                _values.Add((typeof(T), key), entry);
                _started.Add(entry);
            }
        }

        // Each caller reads the kept failure without rethrowing it, so its stack trace stays the one of the start.
        var task = entry.GetAsync();
        await Task.WhenAny(task);
        if (task.IsCompletedSuccessfully)
        {
            return (T)task.Result;
        }

        var failure = task.Exception?.InnerException ?? new OperationCanceledException(CancellationToken);
        if (Kind == TestScopeKind.Test)
        {
            ExceptionDispatchInfo.Throw(failure);
        }

        throw Failed(this, $"could not start its {typeof(T).Name}{KeyText(key)}", failure);
    }

    internal void CloseOverrides() => _overridesClosed = true;

    /// <summary>True when <paramref name="attribute"/> is declared on this scope's own level, not on a wider one.</summary>
    internal bool Declares(Attribute attribute)
    {
        for (var i = _ownAttributes; i < Attributes.Count; i++)
        {
            if (ReferenceEquals(Attributes[i], attribute))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The overrides of the widest scope, then of each narrower one down to this one.</summary>
    internal IReadOnlyList<TestOverride> OverridesFromWidest() =>
        Parent is null ? _overrides : [.. Parent.OverridesFromWidest(), .. _overrides];

    /// <summary>The settings of the widest scope, then of each narrower one down to this one.</summary>
    internal IReadOnlyList<KeyValuePair<string, string?>> SettingsFromWidest() =>
        Parent is null ? _settings : [.. Parent.SettingsFromWidest(), .. _settings];

    /// <summary>Disposes the values that <see cref="GetOrStartAsync{T}"/> started, the newest first, and adds each failure.</summary>
    internal async ValueTask DisposeValuesAsync(List<Exception> failures, Func<string, Func<ValueTask>, ValueTask>? timed = null)
    {
        ScopeValue[] started;
        lock (_values)
        {
            started = [.. _started];
            _started.Clear();
        }

        for (var i = started.Length - 1; i >= 0; i--)
        {
            var task = started[i].GetAsync();
            await Task.WhenAny(task);
            if (!task.IsCompletedSuccessfully)
            {
                continue;
            }

            var value = task.Result;
            try
            {
                if (timed is null)
                {
                    await TestRuntime.DisposeAsync(value);
                }
                else
                {
                    await timed($"Disposing the {value.GetType().Name} that the test scope started", () => TestRuntime.DisposeAsync(value));
                }
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }
    }

    /// <summary>
    /// The exception for each test of a scope that failed. A scope skipped with <see cref="Skip"/> skips
    /// each of its tests with the same reason.
    /// </summary>
    internal static Exception Failed(TestScope scope, string what, Exception failure) =>
        failure is SkipException skip
            ? new SkipException(skip.Reason, skip)
            : new TestScopeException($"The {scope.KindName} scope {scope.Uid} {what}: {failure.Message}", failure);

    /// <summary>The listeners whose <see cref="ITestScopeListener.OnCreatedAsync"/> returned, in that order.</summary>
    internal List<ITestScopeListener> Listeners { get; } = [];

    /// <summary>The class or assembly containers, in the order they were first asked for.</summary>
    internal List<SharedContainer> Containers { get; } = [];

    /// <summary>Why the scope could not be created, or null.</summary>
    internal Exception? Failure { get; set; }

    private string KindName => Kind.ToString().ToLowerInvariant();

    private static string KeyText(object? key) => key is null ? "" : $" with the key {key}";

    private void ThrowIfClosed()
    {
        if (_overridesClosed)
        {
            throw new InvalidOperationException(
                "Overrides and settings must be added before the scope's containers are built, such as in ITestScopeListener.OnCreatedAsync.");
        }
    }

    /// <summary>A value that a caller set, or one that the scope starts once.</summary>
    private sealed class ScopeValue
    {
        private readonly object? _value;
        private readonly Lazy<Task<object>>? _started;

        public ScopeValue(object value) => _value = value;

        public ScopeValue(Func<Task<object>> start) => _started = new(start);

        public Task<object> GetAsync() => _started?.Value ?? Task.FromResult(_value!);

        public bool TryGet(out object? value)
        {
            if (_started is null)
            {
                value = _value;
                return true;
            }

            value = _started is { IsValueCreated: true, Value.IsCompletedSuccessfully: true } ? _started.Value.Result : null;
            return value is not null;
        }
    }
}

/// <summary>A class or assembly container, or why it failed to build. The first test that asks for it builds it.</summary>
internal sealed class SharedContainer
{
    private readonly Lazy<Task> _built;

    public SharedContainer(Type bootstrap, Func<ValueTask<ITestContainer>> build)
    {
        Bootstrap = bootstrap;
        _built = new(async () =>
        {
            try
            {
                Container = await build();
            }
            catch (Exception failure)
            {
                Failure = failure;
            }
        });
    }

    public Type Bootstrap { get; }

    public ITestContainer? Container { get; private set; }

    public Exception? Failure { get; private set; }

    public Task BuildAsync() => _built.Value;
}
