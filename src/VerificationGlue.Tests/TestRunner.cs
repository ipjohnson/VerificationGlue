using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VerificationGlue.Mocks;

namespace VerificationGlue.Tests;

/// <summary>
/// Runs the selected tests of one request through their assembly, class and test scopes, in the order
/// docs/design/tests.md gives under "Scopes". Tests can run at the same time. The first test of a class
/// to start creates its class scope, and the others wait for it.
/// </summary>
internal sealed class TestRunner
{
    private readonly CancellationToken _cancellationToken;
    private readonly object _gate = new();
    private readonly Dictionary<Type, int> _remaining = [];
    private readonly Dictionary<Type, Lazy<Task<TestScope>>> _classes = [];
    private readonly List<Lazy<Task<TestScope>>> _openClasses = [];
    private readonly ForwardingOutput _sharedOutput = new();
    private Lazy<Task<TestScope>>? _assembly;

    public TestRunner(IEnumerable<TestDescriptor> selected, CancellationToken cancellationToken)
    {
        _cancellationToken = cancellationToken;
        foreach (var test in selected)
        {
            _remaining[test.TestClass] = _remaining.GetValueOrDefault(test.TestClass) + 1;
        }
    }

    /// <summary>Runs one test and returns every failure in the order it happened, with the test's output.</summary>
    public async Task<TestOutcome> RunAsync(TestDescriptor test)
    {
        if (test.SourceFailure is { } sourceFailure)
        {
            return new TestOutcome([sourceFailure], "");
        }

        if (test.SkipConditions.Count > 0)
        {
            try
            {
                if (await AskAsync(test, SkipConditionLevel.None, null) is { } reason)
                {
                    return new TestOutcome([], "", reason);
                }
            }
            catch (SkipException skipped)
            {
                return new TestOutcome([], "", skipped.Reason);
            }
            catch (Exception failure)
            {
                return new TestOutcome([failure], "");
            }
        }

        var output = new TestOutput();
        _sharedOutput.Target = output;
        var failures = new List<Exception>();
        var checks = VerifyScope.Begin();
        TestScope? scope = null;
        TestContext? context = null;
        ITestContainer? container = null;
        try
        {
            var classScope = await ClassScopeAsync(test);
            scope = new TestScope(
                TestScopeKind.Test,
                test.Uid,
                classScope,
                [.. TestRegistry.CreateAssemblyAttributes(), .. test.CreateClassAttributes(), .. test.CreateMethodAttributes()],
                output,
                _cancellationToken);
            context = new TestContext(test, scope, _cancellationToken);
            context.Enter();
            if (test.SkipConditions.Count > 0 && await AskAsync(test, SkipConditionLevel.Context, context) is { } reason)
            {
                throw new SkipException(reason);
            }

            await NotifyCreatedAsync(scope);
            AddMocks(context);
            scope.CloseOverrides();
            _cancellationToken.ThrowIfCancellationRequested();
            container = await BuildContainerAsync(context, classScope);
            context.Container = container;
            if (test.SkipConditions.Count > 0 && await AskAsync(test, SkipConditionLevel.Services, context) is { } servicesReason)
            {
                throw new SkipException(servicesReason);
            }

            await RunMiddlewareAsync(context, failures);
        }
        catch (Exception failure)
        {
            if (!failures.Contains(failure))
            {
                failures.Add(failure);
            }
        }

        // A test that already failed may have stopped before the calls its setups wait for.
        if (failures.Count == 0 && context is not null)
        {
            try
            {
                UnusedSetups.Check(context.Attributes, context.Mocks);
            }
            catch (UnusedSetupException failure)
            {
                failures.Add(failure);
            }
        }

        if (scope is not null)
        {
            await NotifyDisposingAsync(scope, failures);
        }

        if (container is not null)
        {
            await DisposeAsync(container, failures);
        }

        try
        {
            checks.Dispose();
        }
        catch (VerifyException failure)
        {
            failures.Add(failure);
        }

        context?.End();
        _sharedOutput.Target = null;
        var skip = failures.OfType<SkipException>().FirstOrDefault();
        failures.RemoveAll(failure => failure is SkipException);
        return new TestOutcome(failures, output.ToString(), failures.Count == 0 ? skip?.Reason : null);
    }

    /// <summary>Disposes the test's class scope when <paramref name="test"/> was its last selected test.</summary>
    public async Task<ScopeFailure?> CompleteAsync(TestDescriptor test)
    {
        Lazy<Task<TestScope>>? scope;
        lock (_gate)
        {
            _remaining[test.TestClass]--;
            if (_remaining[test.TestClass] > 0 || !_classes.Remove(test.TestClass, out scope))
            {
                return null;
            }

            _openClasses.Remove(scope);
        }

        return await DisposeScopeAsync(await scope.Value);
    }

    /// <summary>
    /// Disposes the class scopes still open, newest first, and then the assembly scope. Call it after
    /// every test has finished.
    /// </summary>
    public async Task<IReadOnlyList<ScopeFailure>> DisposeAsync()
    {
        var failures = new List<ScopeFailure>();
        for (var i = _openClasses.Count - 1; i >= 0; i--)
        {
            if (await DisposeScopeAsync(await _openClasses[i].Value) is { } failure)
            {
                failures.Add(failure);
            }
        }

        _openClasses.Clear();
        _classes.Clear();
        if (_assembly is not null && await DisposeScopeAsync(await _assembly.Value) is { } assemblyFailure)
        {
            failures.Add(assemblyFailure);
        }

        _assembly = null;
        return failures;
    }

    /// <summary>
    /// Asks the test's skip conditions of <paramref name="level"/> in order, and returns the reason of the
    /// first that skips, or null. A condition that throws fails the test with its exception.
    /// </summary>
    private static async ValueTask<string?> AskAsync(TestDescriptor test, SkipConditionLevel level, TestContext? context)
    {
        foreach (var condition in test.SkipConditions)
        {
            if (condition.Level == level && await condition.AskAsync(context) is { } reason)
            {
                return reason;
            }
        }

        return null;
    }

    private async ValueTask<TestScope> ClassScopeAsync(TestDescriptor test)
    {
        Lazy<Task<TestScope>> assemblyScope;
        lock (_gate)
        {
            assemblyScope = _assembly ??= new(() => CreateSharedScopeAsync(
                TestScopeKind.Assembly,
                test.TestClass.Assembly.GetName().Name ?? "",
                null,
                static _ => TestRegistry.CreateAssemblyAttributes(),
                test));
        }

        var assembly = await assemblyScope.Value;
        if (assembly.Failure is { } assemblyFailure)
        {
            throw ScopeFailed(assembly, "could not be created", assemblyFailure);
        }

        Lazy<Task<TestScope>>? classScope;
        lock (_gate)
        {
            if (!_classes.TryGetValue(test.TestClass, out classScope))
            {
                classScope = new(() => CreateSharedScopeAsync(
                    TestScopeKind.Class,
                    test.FullTypeName,
                    assembly,
                    static test => [.. TestRegistry.CreateAssemblyAttributes(), .. test.CreateClassAttributes()],
                    test));
                _classes.Add(test.TestClass, classScope);
                _openClasses.Add(classScope);
            }
        }

        var scope = await classScope.Value;
        if (scope.Failure is { } classFailure)
        {
            throw ScopeFailed(scope, "could not be created", classFailure);
        }

        return scope;
    }

    private async Task<TestScope> CreateSharedScopeAsync(
        TestScopeKind kind,
        string uid,
        TestScope? parent,
        Func<TestDescriptor, IReadOnlyList<Attribute>> createAttributes,
        TestDescriptor test)
    {
        IReadOnlyList<Attribute> attributes;
        try
        {
            attributes = createAttributes(test);
        }
        catch (Exception failure)
        {
            return new TestScope(kind, uid, parent, [], _sharedOutput, _cancellationToken) { Failure = failure };
        }

        var scope = new TestScope(kind, uid, parent, attributes, _sharedOutput, _cancellationToken);
        try
        {
            await NotifyCreatedAsync(scope);
        }
        catch (Exception failure)
        {
            scope.Failure = failure;
        }

        return scope;
    }

    private static async ValueTask NotifyCreatedAsync(TestScope scope)
    {
        foreach (var attribute in scope.Attributes)
        {
            if (attribute is ITestScopeListener listener)
            {
                await listener.OnCreatedAsync(scope);
                scope.Listeners.Add(listener);
            }
        }
    }

    private static async ValueTask NotifyDisposingAsync(TestScope scope, List<Exception> failures)
    {
        for (var i = scope.Listeners.Count - 1; i >= 0; i--)
        {
            try
            {
                await scope.Listeners[i].OnDisposingAsync(scope);
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }
    }

    private static async ValueTask DisposeAsync(IAsyncDisposable disposable, List<Exception> failures)
    {
        try
        {
            await disposable.DisposeAsync();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }
    }

    private static async Task<ScopeFailure?> DisposeScopeAsync(TestScope scope)
    {
        var failures = new List<Exception>();
        await NotifyDisposingAsync(scope, failures);
        for (var i = scope.Containers.Count - 1; i >= 0; i--)
        {
            if (scope.Containers[i].Container is { } container)
            {
                await DisposeAsync(container, failures);
            }
        }

        return failures.Count == 0 ? null : new ScopeFailure(scope, failures);
    }

    /// <summary>
    /// Creates a mock for each <c>[Mock]</c> parameter and registers it as an override. Parameters of
    /// the same type and key share one mock, so the constructor, the method and the container agree.
    /// </summary>
    private static void AddMocks(TestContext context)
    {
        var created = new Dictionary<(Type, object?), object>();
        foreach (var parameter in context.ConstructorParameters.Concat(context.Parameters))
        {
            if (parameter.CreateMock is null)
            {
                continue;
            }

            var key = (parameter.Type, parameter.ServiceKey);
            if (!created.TryGetValue(key, out var mock))
            {
                mock = parameter.CreateMock();
                created.Add(key, mock);
                context.Scope.AddOverride(parameter.Type, mock, parameter.ServiceKey);
            }

            context.SetMock(parameter, mock);
        }
    }

    /// <summary>
    /// Builds the test's container with the descriptor's <see cref="TestContainerBinding"/>. The narrowest
    /// <see cref="ContainerAttribute"/> gives the scope and the key of a shared container. A binding
    /// without one builds a test-scoped container. A test that takes nothing from its container builds none.
    /// </summary>
    private async ValueTask<ITestContainer?> BuildContainerAsync(TestContext context, TestScope classScope)
    {
        if (context.Test.TakesNoContainer)
        {
            return null;
        }

        ContainerAttribute? attribute = null;
        foreach (var candidate in context.Attributes)
        {
            if (candidate is ContainerAttribute container)
            {
                attribute = container;
            }
        }

        var binding = context.Test.Container;
        if (binding is null)
        {
            return attribute is null
                ? null
                : throw new InvalidOperationException(
                    $"VGT0009: The test's container {attribute.Bootstrap.Name} cannot be built, because the generated registration has no build call for it. " +
                    "[Container<T>] builds a container only when the test project can access T and T implements ITestContainerBootstrap or is a DependencyModules module.");
        }

        var scope = context.Scope;
        TestParameter[] parameters = [.. context.ConstructorParameters, .. context.Parameters];
        if (attribute is null || attribute.Scope == ContainerScope.Test)
        {
            return await binding.Build(new TestContainerContext(scope, context, parameters, scope.Overrides, null, scope.Output, _cancellationToken));
        }

        if (scope.Overrides.Count > 0 && !binding.SupportsChildOverrides)
        {
            throw new InvalidOperationException(
                $"VGT0008: The test has overrides for {string.Join(", ", scope.Overrides.Select(entry => entry.ServiceType.Name))}, " +
                $"but its container {attribute.Bootstrap.Name} is shared with Scope = {attribute.Scope} and its bootstrap does not implement " +
                "ISupportsChildOverrides, so the child container would not return them. Use Scope = Test, or a bootstrap that implements ISupportsChildOverrides.");
        }

        var owner = attribute.Scope == ContainerScope.Class ? classScope : classScope.Parent!;
        var parent = await SharedContainerAsync(owner, attribute.Bootstrap, binding);
        return await parent.CreateChildAsync(new TestContainerContext(scope, context, parameters, scope.Overrides, parent, scope.Output, _cancellationToken));
    }

    private async ValueTask<ITestContainer> SharedContainerAsync(TestScope scope, Type bootstrap, TestContainerBinding binding)
    {
        SharedContainer? entry;
        lock (scope.Containers)
        {
            entry = scope.Containers.Find(candidate => candidate.Bootstrap == bootstrap);
            if (entry is null)
            {
                entry = new SharedContainer(bootstrap, () => BuildSharedAsync(scope, binding));
                scope.Containers.Add(entry);
            }
        }

        await entry.BuildAsync();
        return entry.Container ?? throw ScopeFailed(scope, $"could not build its {bootstrap.Name} container", entry.Failure!);
    }

    /// <summary>
    /// Builds a class or assembly container. The first test that needs it starts the build, so the build
    /// clears <see cref="TestContext.Current"/> on its own flow, and work it starts does not see that test.
    /// </summary>
    private async ValueTask<ITestContainer> BuildSharedAsync(TestScope scope, TestContainerBinding binding)
    {
        TestContext.Leave();
        return await binding.Build(new TestContainerContext(scope, null, [], [], null, scope.Output, _cancellationToken));
    }

    /// <summary>
    /// Runs the middleware and the test under the culture of the narrowest <see cref="CultureAttribute"/>,
    /// and restores the culture of the test's flow afterwards.
    /// </summary>
    private static async ValueTask RunMiddlewareAsync(TestContext context, List<Exception> failures)
    {
        var middleware = new List<ITestMiddleware>();
        CultureAttribute? culture = null;
        foreach (var attribute in context.Attributes)
        {
            if (attribute is UseAttribute use)
            {
                middleware.Add(use.Create());
            }
            else if (attribute is CultureAttribute candidate)
            {
                culture = candidate;
            }
        }

        Func<ValueTask> next = () => InvokeAsync(context, failures);
        for (var i = middleware.Count - 1; i >= 0; i--)
        {
            var current = middleware[i];
            var inner = next;
            next = () => current.InvokeAsync(context, inner);
        }

        if (culture is null)
        {
            await next();
            return;
        }

        var formatting = new CultureInfo(culture.Name, useUserOverride: false);
        var ui = culture.UICulture is { } uiName ? new CultureInfo(uiName, useUserOverride: false) : formatting;
        var previous = CultureInfo.CurrentCulture;
        var previousUI = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = formatting;
        CultureInfo.CurrentUICulture = ui;
        try
        {
            await next();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUI;
        }
    }

    /// <summary>
    /// Creates the class, awaits its <see cref="IAsyncInitializer"/>, runs the test and disposes an instance the runner created, then each
    /// parameter the runner constructed, the last first. Records each
    /// failure, then throws the first so middleware sees it.
    /// </summary>
    private static async ValueTask InvokeAsync(TestContext context, List<Exception> failures)
    {
        var test = context.Test;
        object? instance = null;
        var owned = false;
        Exception? first = null;
        try
        {
            if (test.CreateInstance is not null)
            {
                instance = context.Services?.GetService(test.TestClass);
                if (instance is null)
                {
                    instance = test.CreateInstance(context);
                    owned = true;
                }
            }

            if (instance is IAsyncInitializer initializer)
            {
                await initializer.InitializeAsync();
            }

            await test.Invoke(context, instance);
        }
        catch (Exception failure)
        {
            failures.Add(failure);
            first = failure;
        }

        if (owned)
        {
            try
            {
                await TestRuntime.DisposeAsync(instance!);
            }
            catch (Exception failure)
            {
                failures.Add(failure);
                first ??= failure;
            }
        }

        for (var i = context.Constructed.Count - 1; i >= 0; i--)
        {
            try
            {
                await TestRuntime.DisposeAsync(context.Constructed[i]);
            }
            catch (Exception failure)
            {
                failures.Add(failure);
                first ??= failure;
            }
        }

        if (first is not null)
        {
            ExceptionDispatchInfo.Throw(first);
        }
    }

    /// <summary>
    /// The exception for each test of a scope that failed. A scope skipped with <see cref="Skip"/> skips
    /// each of its tests with the same reason.
    /// </summary>
    private static Exception ScopeFailed(TestScope scope, string what, Exception failure) =>
        failure is SkipException skip
            ? new SkipException(skip.Reason, skip)
            : new TestScopeException($"The {scope.Kind.ToString().ToLowerInvariant()} scope {scope.Uid} {what}: {failure.Message}", failure);

    /// <summary>The output of a class or assembly scope, which goes to the test whose code writes to it.</summary>
    private sealed class ForwardingOutput : ITestOutput
    {
        private readonly AsyncLocal<TestOutput?> _target = new();

        public TestOutput? Target
        {
            get => _target.Value;
            set => _target.Value = value;
        }

        public void WriteLine(string message) => Target?.WriteLine(message);
    }
}

/// <summary>
/// The failures of one test, in the order they happened, and its output. <see cref="SkipReason"/> is
/// set when the test skipped and nothing failed.
/// </summary>
internal sealed record TestOutcome(IReadOnlyList<Exception> Failures, string Output, string? SkipReason = null);

/// <summary>The failures of disposing a class or assembly scope.</summary>
internal sealed record ScopeFailure(TestScope Scope, IReadOnlyList<Exception> Failures);

/// <summary>A test failed because its class or assembly scope failed.</summary>
internal sealed class TestScopeException(string message, Exception inner) : Exception(message, inner);

/// <summary>Collects a test's output.</summary>
internal sealed class TestOutput : ITestOutput
{
    private readonly StringBuilder _text = new();

    public void WriteLine(string message)
    {
        lock (_text)
        {
            _text.Append(message).Append('\n');
        }
    }

    public override string ToString()
    {
        lock (_text)
        {
            return _text.ToString();
        }
    }
}

/// <summary>
/// More than one failure of one test. The message starts with the first failure and lists the rest in
/// the order they happened.
/// </summary>
internal sealed class TestFailuresException : Exception
{
    public TestFailuresException(IReadOnlyList<Exception> failures)
        : base(Compose(failures), failures[0])
    {
        Failures = failures;
    }

    public IReadOnlyList<Exception> Failures { get; }

    public override string? StackTrace =>
        string.Join("\n\n", Failures.Select(failure => failure.GetType().Name + ":\n" + failure.StackTrace));

    private static string Compose(IReadOnlyList<Exception> failures)
    {
        var text = new StringBuilder(failures[0].Message);
        text.Append("\n\n").Append(failures.Count - 1).Append(failures.Count == 2 ? " more failure after it:" : " more failures after it:");
        foreach (var failure in failures.Skip(1))
        {
            text.Append("\n\n").Append(failure.GetType().Name).Append(": ").Append(failure.Message);
        }

        return text.ToString();
    }
}
