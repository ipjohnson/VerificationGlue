using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Builds a test container. <see cref="ContainerAttribute{T}"/> names the bootstrap, and the generated
/// registration calls its <see cref="BuildAsync"/>.
/// </summary>
public interface ITestContainerBootstrap
{
    /// <summary>
    /// Builds a container. <paramref name="context"/> holds the overrides of the container's scope and of
    /// every wider scope, the widest first, and the container must return each override's instance for its
    /// service type and key. A later override for the same type and key wins.
    /// </summary>
    /// <param name="context">The scope, its attributes, the overrides and the settings.</param>
    static abstract ValueTask<ITestContainer> BuildAsync(TestContainerContext context);
}

/// <summary>
/// Declares that a bootstrap's containers apply per-test overrides to a child container. Only then
/// may a test with overrides use a class or assembly container (VGT0008).
/// </summary>
public interface ISupportsChildOverrides
{
}

/// <summary>
/// Declares that a bootstrap applies <see cref="TestContainerContext.Settings"/> to the configuration of
/// the container it builds. The runner fails a test whose scopes add settings when the bootstrap of its
/// container does not implement it.
/// </summary>
public interface IReadsTestSettings
{
}

/// <summary>
/// A test container that checks the test when the test has run. The runner calls <see cref="CheckAtTestEnd"/>
/// for every test, also one that has already failed, before it reads the failure record.
/// </summary>
public interface IChecksAtTestEnd
{
    /// <summary>Returns the failure that the runner adds to the test's failures, or null.</summary>
    Exception? CheckAtTestEnd();
}

/// <summary>A container that supplies test parameters and the services they need.</summary>
public interface ITestContainer : IAsyncDisposable
{
    /// <summary>The container's services.</summary>
    IServiceProvider Services { get; }

    /// <summary>Supplies a value for <paramref name="parameter"/>, or returns false when the container has none.</summary>
    /// <param name="parameter">The test or constructor parameter.</param>
    /// <param name="value">The value.</param>
    bool TryResolve(TestParameter parameter, out object? value);

    /// <summary>
    /// Creates a child for one test. <paramref name="context"/> holds the test's overrides. A bootstrap
    /// that does not implement <see cref="ISupportsChildOverrides"/> never receives overrides here.
    /// </summary>
    /// <param name="context">The test, its attributes and its overrides.</param>
    ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context);
}

/// <summary>An instance a container returns for a service type and an optional key, such as a <c>[Mock]</c> parameter's mock.</summary>
/// <param name="ServiceType">The service type.</param>
/// <param name="Instance">The instance. The container does not own it and must not dispose it.</param>
/// <param name="Key">The service key, or null.</param>
public sealed record TestOverride(Type ServiceType, object Instance, object? Key);

/// <summary>
/// How a test's container is built. The generator writes one into each test's descriptor, such as
/// <c>static context => ShopBootstrap.BuildAsync(context)</c> for <c>[Container&lt;ShopBootstrap&gt;]</c>.
/// </summary>
public sealed class TestContainerBinding
{
    /// <summary>Creates a binding. Generated code calls this.</summary>
    /// <param name="build">Builds the container for a test, or for a class or assembly scope that shares it.</param>
    /// <param name="supportsChildOverrides">True when the children of a shared container return the test's overrides.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public TestContainerBinding(Func<TestContainerContext, ValueTask<ITestContainer>> build, bool supportsChildOverrides)
    {
        Build = build;
        SupportsChildOverrides = supportsChildOverrides;
    }

    /// <summary>Builds the container for a test, or for a class or assembly scope that shares it.</summary>
    public Func<TestContainerContext, ValueTask<ITestContainer>> Build { get; }

    /// <summary>
    /// True when the children of a shared container return the test's overrides. Only then may a test
    /// with overrides use a class or assembly container (VGT0008).
    /// </summary>
    public bool SupportsChildOverrides { get; }
}

/// <summary>What a bootstrap or a parent container needs to build a container.</summary>
public sealed class TestContainerContext
{
    internal TestContainerContext(
        TestScope scope,
        TestContext? test,
        IReadOnlyList<TestParameter> parameters,
        IReadOnlyList<TestOverride> overrides,
        IReadOnlyList<KeyValuePair<string, string?>> settings,
        ITestContainer? parent,
        ITestOutput output,
        CancellationToken cancellationToken)
    {
        Scope = scope;
        Test = test;
        Parameters = parameters;
        Overrides = overrides;
        Settings = settings;
        Parent = parent;
        Output = output;
        CancellationToken = cancellationToken;
    }

    /// <summary>The scope that will own the container.</summary>
    public TestScope Scope { get; }

    /// <summary>The test the container is built for, or null for a class or assembly container.</summary>
    public TestContext? Test { get; }

    /// <summary>The UID of the test, or of the class or assembly scope.</summary>
    public string Uid => Scope.Uid;

    /// <summary>The attributes of the scope: the assembly's, then the class's, then the method's.</summary>
    public IReadOnlyList<Attribute> Attributes => Scope.Attributes;

    /// <summary>The constructor parameters and then the method parameters of the test, or none for a class or assembly container.</summary>
    public IReadOnlyList<TestParameter> Parameters { get; }

    /// <summary>
    /// The overrides to register: those of the widest scope first, then of each narrower one, each in the
    /// order they were added. The context of a child of a shared container holds the test's overrides alone,
    /// because the parent has the wider ones.
    /// </summary>
    public IReadOnlyList<TestOverride> Overrides { get; }

    /// <summary>
    /// The configuration settings to apply, in the same order as <see cref="Overrides"/>, so a later value
    /// for a key wins. A bootstrap that applies them implements <see cref="IReadsTestSettings"/>. The context
    /// of a child of a shared container holds none.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string?>> Settings { get; }

    /// <summary>The class or assembly container this one is a child of, or null.</summary>
    public ITestContainer? Parent { get; }

    /// <summary>The output of the test that the container is built for.</summary>
    public ITestOutput Output { get; }

    /// <summary>
    /// Cancelled when the run is cancelled. The context of a test's own container, or of its child of a
    /// shared container, has the test's token, which is also cancelled at the test's time limit.
    /// </summary>
    public CancellationToken CancellationToken { get; }
}
