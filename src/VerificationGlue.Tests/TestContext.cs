using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;

namespace VerificationGlue.Tests;

/// <summary>The running test. A <see cref="TestContext"/> test parameter receives it.</summary>
public sealed class TestContext
{
    private static readonly AsyncLocal<TestContext?> s_current = new();

    private readonly TestDescriptor _test;
    private readonly Dictionary<TestParameter, object> _mocks = [];
    private volatile bool _running = true;

    internal TestContext(TestDescriptor test, TestScope scope, CancellationToken cancellationToken)
    {
        _test = test;
        Scope = scope;
        CancellationToken = cancellationToken;
    }

    /// <summary>
    /// The test that runs on this thread or async flow, or null. It is set from the start of the test's
    /// scope until the test ends, so the test's container, its services and its middleware see it. It is
    /// null once <see cref="IsRunning"/> is false, even on a flow the test started.
    /// </summary>
    public static TestContext? Current => s_current.Value is { IsRunning: true } current ? current : null;

    /// <summary>The stable test ID.</summary>
    public string Uid => _test.Uid;

    /// <summary>The name a test explorer shows.</summary>
    public string DisplayName => _test.DisplayName;

    /// <summary>The type that declares the test method.</summary>
    public Type TestClass => _test.TestClass;

    /// <summary>
    /// The test method, or null. The generated registration supplies it only where a container needs a
    /// <see cref="MethodInfo"/>.
    /// </summary>
    public MethodInfo? Method => _test.Method;

    /// <summary>True from the start of the test until it ends, after its scope and container are disposed.</summary>
    public bool IsRunning => _running;

    /// <summary>Cancelled when the run is cancelled. A <see cref="System.Threading.CancellationToken"/> test parameter receives it.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>
    /// The attributes of the assembly, the class and the method, in that order, except attributes
    /// from <c>System</c> namespaces. They are created inside the test, so a constructor that throws
    /// fails only this test.
    /// </summary>
    public IReadOnlyList<Attribute> Attributes => Scope.Attributes;

    /// <summary>The test's scope.</summary>
    public TestScope Scope { get; }

    /// <summary>The test's output. An <see cref="ITestOutput"/> test parameter receives it.</summary>
    public ITestOutput Output => Scope.Output;

    /// <summary>
    /// The test's container, or null when none applies or the test takes nothing from it: its method and
    /// constructor take no service and no <c>[Mock]</c>, and the method names no container or module.
    /// </summary>
    public ITestContainer? Container { get; internal set; }

    /// <summary>The services of the test's container, or null.</summary>
    public IServiceProvider? Services => Container?.Services;

    /// <summary>The constructor parameters of the test class, in order.</summary>
    public IReadOnlyList<TestParameter> ConstructorParameters => _test.ConstructorParameters;

    /// <summary>The parameters of the test method, in order.</summary>
    public IReadOnlyList<TestParameter> Parameters => _test.Parameters;

    internal TestDescriptor Test => _test;

    /// <summary>Makes this test <see cref="Current"/> on the calling flow.</summary>
    internal void Enter() => s_current.Value = this;

    /// <summary>Clears <see cref="Current"/> on the calling flow, for work that belongs to no single test.</summary>
    internal static void Leave() => s_current.Value = null;

    /// <summary>Ends the test: <see cref="IsRunning"/> becomes false and the calling flow has no <see cref="Current"/>.</summary>
    internal void End()
    {
        _running = false;
        s_current.Value = null;
    }

    internal void SetMock(TestParameter parameter, object mock) => _mocks[parameter] = mock;

    /// <summary>The mocks of the <c>[Mock]</c> parameters. Parameters that share a mock give it once for each.</summary>
    internal IEnumerable<object> Mocks => _mocks.Values;

    internal bool TryGetMock(TestParameter parameter, out object? mock)
    {
        var found = _mocks.TryGetValue(parameter, out var value);
        mock = value;
        return found;
    }

    /// <summary>The instances the runner constructed for parameters, in the order it constructed them.</summary>
    internal List<object> Constructed { get; } = [];

    /// <summary>The instance the runner constructed for <paramref name="type"/> in this test, or null.</summary>
    internal object? FindConstructed(Type type)
    {
        foreach (var instance in Constructed)
        {
            if (instance.GetType() == type)
            {
                return instance;
            }
        }

        return null;
    }
}
