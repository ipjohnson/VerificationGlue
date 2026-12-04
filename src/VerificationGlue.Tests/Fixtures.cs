using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// A value that starts once for a scope and that every test under the scope shares, such as a database
/// server. <see cref="FixtureAttribute{T}"/> starts it, and the scope disposes it after its last test.
/// </summary>
/// <typeparam name="TSelf">The fixture type.</typeparam>
public interface ITestFixture<TSelf> : IAsyncDisposable
    where TSelf : ITestFixture<TSelf>
{
    /// <summary>
    /// Starts the fixture. It runs once for the scope that owns the fixture, and the tests under the scope
    /// wait for it. A fixture declared before this one is read with <c>context.Scope.GetValue&lt;T&gt;()</c>.
    /// </summary>
    /// <param name="context">The scope that owns the fixture, its output and its token.</param>
    static abstract ValueTask<TSelf> StartAsync(TestFixtureContext context);

    /// <summary>
    /// Adds settings and overrides that the containers under <paramref name="scope"/> read, such as a
    /// connection string with <see cref="TestScope.AddSetting"/>. The default adds none.
    /// </summary>
    /// <param name="scope">The scope whose containers read the fixture.</param>
    void Configure(TestScope scope)
    {
    }
}

/// <summary>What a fixture's <see cref="ITestFixture{TSelf}.StartAsync"/> receives.</summary>
public sealed class TestFixtureContext
{
    private static readonly string s_processToken = Guid.NewGuid().ToString("N").Substring(0, 8);
    private static int s_started;

    internal TestFixtureContext(TestScope scope, int slot = 0)
    {
        Scope = scope;
        Slot = slot;
        InstanceName = s_processToken + "_" + Interlocked.Increment(ref s_started).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The scope that owns the fixture. It reads the values of fixtures declared before this one. For an
    /// instance of a <see cref="PoolAttribute{T}"/>, it is the assembly scope.
    /// </summary>
    public TestScope Scope { get; }

    /// <summary>
    /// The slot of an instance of a <see cref="PoolAttribute{T}"/>, from 0 to its size minus 1. A replaced
    /// instance starts in the slot of the one it replaces. 0 for a fixture.
    /// </summary>
    public int Slot { get; }

    /// <summary>
    /// A name that no other fixture of this process or of another test process has, such as the name of a
    /// database on a server that several test processes share. It holds lower-case letters, digits and <c>_</c>.
    /// </summary>
    public string InstanceName { get; }

    /// <summary>The output of the test whose start started the fixture.</summary>
    public ITestOutput Output => Scope.Output;

    /// <summary>Cancelled when the run is cancelled.</summary>
    public CancellationToken CancellationToken => Scope.CancellationToken;
}

/// <summary>
/// Starts <typeparamref name="T"/> once for a scope, calls its <see cref="ITestFixture{TSelf}.Configure"/> on
/// that scope, and supplies a test parameter of type <typeparamref name="T"/>. The scope owns the fixture and
/// disposes it after its last selected test.
/// </summary>
/// <remarks>
/// <see cref="Scope"/> chooses the scope. On the assembly it defaults to <see cref="TestScopeKind.Assembly"/>:
/// the fixture starts when the first selected test starts. On a class it defaults to
/// <see cref="TestScopeKind.Class"/>. <c>Scope = TestScopeKind.Assembly</c> on a class starts one fixture for
/// the assembly when the first class that names it starts, and configures each class that names it.
/// <c>Scope = TestScopeKind.Test</c> starts one for each test.
/// </remarks>
/// <typeparam name="T">The fixture type.</typeparam>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class, AllowMultiple = true)]
public sealed class FixtureAttribute<T> : Attribute, ITestScopeListener, ITestParameterProvider
    where T : notnull, ITestFixture<T>
{
    private TestScopeKind? _scope;

    /// <summary>
    /// The scope that owns the fixture. When it is not set, the fixture belongs to the level the attribute
    /// is placed on: the assembly or the class.
    /// </summary>
    public TestScopeKind Scope
    {
        get => _scope ?? TestScopeKind.Assembly;
        set => _scope = value;
    }

    /// <inheritdoc/>
    public async ValueTask OnCreatedAsync(TestScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        TestScope owner;
        switch (scope.Kind)
        {
            case TestScopeKind.Assembly when (_scope ?? TestScopeKind.Assembly) == TestScopeKind.Assembly:
            case TestScopeKind.Test when _scope == TestScopeKind.Test:
                owner = scope;
                break;
            case TestScopeKind.Class:
                var onClass = scope.Declares(this);
                var kind = _scope ?? (onClass ? TestScopeKind.Class : TestScopeKind.Assembly);
                if (kind == TestScopeKind.Class)
                {
                    owner = scope;
                }
                else if (kind == TestScopeKind.Assembly && onClass)
                {
                    owner = scope.Parent!;
                }
                else
                {
                    return;
                }

                break;
            default:
                return;
        }

        var fixture = await owner.GetOrStartAsync<T>(null, static owner => T.StartAsync(new TestFixtureContext(owner)));
        fixture.Configure(scope);
    }

    /// <inheritdoc/>
    public ValueTask OnDisposingAsync(TestScope scope) => default;

    /// <inheritdoc/>
    public bool TryProvide(TestContext context, TestParameter parameter, out object? value)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parameter);
        if (parameter.Type == typeof(T) && context.Scope.TryGetValue<T>(out var fixture))
        {
            value = fixture;
            return true;
        }

        value = null;
        return false;
    }
}
