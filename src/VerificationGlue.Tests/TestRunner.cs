using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    private readonly Dictionary<(Type Class, string ClassData), int> _remaining = [];
    private readonly Dictionary<(Type Class, string ClassData), Lazy<Task<TestScope>>> _classes = [];
    private readonly List<Lazy<Task<TestScope>>> _openClasses = [];
    private readonly ForwardingOutput _sharedOutput = new();
    private readonly string _resultsDirectory;
    private readonly LeftRunningTasks _leftRunning;
    private readonly ChildProcesses? _processes;
    private readonly ChildRecordWriter? _child;
    private Lazy<Task<TestScope>>? _assembly;

    /// <summary>A runner that starts no child process. The generator specs create it by reflection with these parameters.</summary>
    public TestRunner(IEnumerable<TestDescriptor> selected, string resultsDirectory, LeftRunningTasks leftRunning, CancellationToken cancellationToken)
        : this(selected, resultsDirectory, leftRunning, cancellationToken, null, null)
    {
    }

    /// <param name="selected">The tests of the run.</param>
    /// <param name="resultsDirectory">The directory that <see cref="TestContext.AddFile"/> copies files under.</param>
    /// <param name="leftRunning">Takes the code of a timed-out test that did not stop.</param>
    /// <param name="cancellationToken">Cancelled when the run is cancelled.</param>
    /// <param name="processes">Starts a child process for each test with <c>[OwnProcess]</c>, or is null when no selected test has it.</param>
    /// <param name="child">The record file of this process when it is a child process, or null.</param>
    public TestRunner(
        IEnumerable<TestDescriptor> selected,
        string resultsDirectory,
        LeftRunningTasks leftRunning,
        CancellationToken cancellationToken,
        ChildProcesses? processes,
        ChildRecordWriter? child = null)
    {
        _cancellationToken = cancellationToken;
        _resultsDirectory = resultsDirectory;
        _leftRunning = leftRunning;
        _processes = processes;
        _child = child;
        foreach (var test in selected.Where(test => !RunsInChild(test)))
        {
            _remaining[ClassKey(test)] = _remaining.GetValueOrDefault(ClassKey(test)) + 1;
        }
    }

    /// <summary>True when this runner starts a child process for <paramref name="test"/>, so it creates no scope for it.</summary>
    private bool RunsInChild(TestDescriptor test) => test.OwnProcess && _child is null;

    /// <summary>The key of the class scope of <paramref name="test"/>. Each class row of a class has a class scope of its own.</summary>
    private static (Type Class, string ClassData) ClassKey(TestDescriptor test) => (test.TestClass, test.ClassData);

    /// <summary>
    /// Called with each attempt of a test that another attempt follows, after the attempt's cleanup and
    /// before the next attempt starts.
    /// </summary>
    public Func<TestDescriptor, TestOutcome, ValueTask>? AttemptSuperseded { get; init; }

    /// <summary>
    /// Runs one test and returns every failure in the order it happened, with the test's output. What the
    /// test's flow writes to the console from here on goes to that output. A test with <c>[Retry]</c> or
    /// <c>[Repeat]</c> runs each attempt through its own test scope, gives each superseded attempt to
    /// <see cref="AttemptSuperseded"/>, and returns the last attempt with the output of every attempt.
    /// A test with <c>[OwnProcess]</c> runs each attempt in a child process. In a child process, the
    /// runner runs the one attempt that the parent asked for, and writes the <c>start</c> record once the
    /// test's class and assembly scopes and shared container exist.
    /// </summary>
    public async Task<TestOutcome> RunAsync(TestDescriptor test)
    {
        var start = DateTimeOffset.UtcNow;
        var watch = Stopwatch.StartNew();
        var output = new TestOutput { Sink = _child };
        output.Enter();
        if (_child is not null)
        {
            output.EnterProcess();
        }

        if (test.SourceFailure is { } sourceFailure)
        {
            return Ended([sourceFailure]);
        }

        if (test.SkipConditions.Count > 0)
        {
            try
            {
                if (await AskAsync(test, SkipConditionLevel.None, null) is { } reason)
                {
                    return Ended([], reason);
                }
            }
            catch (SkipException skipped)
            {
                return Ended([], skipped.Reason);
            }
            catch (Exception failure)
            {
                return Ended([failure]);
            }
        }

        if (_child is not null)
        {
            await CreateSharedScopesAsync(test);
            _child.Start(test.Uid);
            return await RunAttemptAsync(test, output, _child.Attempt, start, watch);
        }

        if (!test.HasAttempts)
        {
            return await RunOneAttemptAsync(test, output, 1, start, watch);
        }

        var attempts = new List<TestOutcome>();
        for (var attempt = 1; ; attempt++)
        {
            if (attempt > 1)
            {
                start = DateTimeOffset.UtcNow;
                watch.Restart();
                output = new TestOutput();
                output.Enter();
            }

            var outcome = await RunOneAttemptAsync(test, output, attempt, start, watch);
            var another = AttemptResults.StartsAnother(test, outcome, attempt, _cancellationToken);
            attempts.Add(outcome with { Attempt = attempt, IsSuperseded = another });
            if (!another)
            {
                return AttemptResults.Result(test, attempts);
            }

            if (AttemptSuperseded is { } superseded)
            {
                await superseded(test, attempts[^1]);
            }

            if (test.RetryDelay > 0)
            {
                try
                {
                    await Task.Delay(test.RetryDelay, _cancellationToken);
                }
                catch (OperationCanceledException)
                {
                }
            }

            if (_cancellationToken.IsCancellationRequested)
            {
                attempts[^1] = attempts[^1] with { IsSuperseded = false };
                return AttemptResults.Result(test, attempts);
            }
        }

        TestOutcome Ended(IReadOnlyList<Exception> testFailures, string? skipReason = null)
        {
            output.End();
            return new TestOutcome(testFailures, output, skipReason) { Start = start, Duration = watch.Elapsed };
        }
    }

    /// <summary>Runs one attempt of <paramref name="test"/> in a child process when it has <c>[OwnProcess]</c>, or else in this process.</summary>
    private Task<TestOutcome> RunOneAttemptAsync(TestDescriptor test, TestOutput output, int attempt, DateTimeOffset start, Stopwatch watch) =>
        RunsInChild(test)
            ? (_processes ?? throw new InvalidOperationException("The runner has no child processes for a test with [OwnProcess].")).RunAsync(test, attempt, output, start, watch, _cancellationToken)
            : RunAttemptAsync(test, output, attempt, start, watch);

    /// <summary>
    /// Creates the class and assembly scopes of <paramref name="test"/> and the class or assembly container
    /// it uses, in a child process before the test scope. The test is the only test of the process, so it
    /// would wait for them anyway, and its time limit then starts with nothing to pause for. A failure here
    /// is kept, and the test meets it again when it runs.
    /// </summary>
    private async ValueTask CreateSharedScopesAsync(TestDescriptor test)
    {
        try
        {
            var classScope = await ClassScopeAsync(test);
            if (test.TakesNoContainer || test.Container is not { } binding)
            {
                return;
            }

            ContainerAttribute? attribute = null;
            foreach (var candidate in classScope.Attributes.Concat(test.CreateMethodAttributes()))
            {
                if (candidate is ContainerAttribute container)
                {
                    attribute = container;
                }
            }

            if (attribute is null or { Scope: ContainerScope.Test } ||
                (attribute.Scope == ContainerScope.Assembly && (classScope.Settings.Count > 0 || classScope.Overrides.Count > 0)))
            {
                return;
            }

            var owner = attribute.Scope == ContainerScope.Class ? classScope : classScope.Parent!;
            ThrowIfSettingsNotRead(owner.SettingsFromWidest(), attribute);
            await SharedContainerAsync(owner, attribute.Bootstrap, binding);
        }
        catch (Exception)
        {
            // RunAttemptAsync creates the same scopes and container, and fails the test with this failure.
        }
    }

    /// <summary>
    /// Runs one attempt of <paramref name="test"/> through a new test scope, and runs every cleanup step of
    /// the attempt before it returns.
    /// </summary>
    private async Task<TestOutcome> RunAttemptAsync(TestDescriptor test, TestOutput output, int attempt, DateTimeOffset start, Stopwatch watch)
    {
        var failures = new List<Exception>();
        var checks = VerifyScope.BeginForRunner();
        TimedRun? run = null;
        try
        {
            var classScope = await ClassScopeAsync(test);
            var limit = StartLimit(test, output);
            run = new TimedRun(test, output, limit, _leftRunning) { Attempt = attempt, VerifyScope = checks };
            if (limit is null)
            {
                await SetUpAndRunAsync(run, classScope);
            }
            else
            {
                var timed = Task.Run(() => SetUpAndRunAsync(run, classScope));
                await WaitForTimedAsync(run, limit, timed, failures);
            }
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        var timeLimit = run?.Limit;
        timeLimit?.Stop();
        failures.InsertRange(0, run?.Close() ?? []);
        var scope = run?.Scope;
        var context = run?.Context;
        var container = run?.Container;
        context?.Enter();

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

        if (container is IChecksAtTestEnd atEnd)
        {
            try
            {
                if (atEnd.CheckAtTestEnd() is { } failure)
                {
                    failures.Add(failure);
                }
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }

        // The record reads the parameters, mocks, fakes and requests before the scope and the container are disposed.
        // A failed fluent check is still in the checks scope, which ends after them.
        var failed = failures.Exists(failure => failure is not SkipException) || checks.Failures.Count > 0;
        var record = failed && context is not null ? await FailureRecord.ReadAsync(context, attempt, run!.IsStillRunning) : null;
        if (context is not null)
        {
            context.Failed = failed;
        }

        if (scope is not null)
        {
            await NotifyDisposingAsync(scope, failures, timeLimit, run!);
        }

        if (container is not null)
        {
            try
            {
                await TestTimeLimit.CleanupAsync(timeLimit, run!, "Disposing the test container", container.DisposeAsync);
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }

        // The container holds each fake as an override and does not dispose it.
        for (var i = (context?.Fakes.Count ?? 0) - 1; i >= 0; i--)
        {
            var fake = context!.Fakes[i];
            try
            {
                await TestTimeLimit.CleanupAsync(timeLimit, run!, $"Disposing the {fake.GetType().Name} of a [Fake<TService>] parameter", () => TestRuntime.DisposeAsync(fake));
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }

        if (scope is not null)
        {
            await scope.DisposeValuesAsync(failures, (step, cleanup) => TestTimeLimit.CleanupAsync(timeLimit, run!, step, cleanup));
        }

        try
        {
            checks.Dispose();
        }
        catch (VerifyException failure)
        {
            failures.Add(failure);
        }

        // The scheduler releases the test's leases when its run returns, so the reset finishes first.
        foreach (var lease in run?.Leases ?? [])
        {
            await lease.ReturnAsync(
                failures.Any(failure => failure is not SkipException),
                _cancellationToken.IsCancellationRequested,
                run!.IsStillRunning,
                output,
                _cancellationToken,
                failures,
                (step, cleanup) => TestTimeLimit.CleanupAsync(timeLimit, run, step, cleanup));
        }

        // A flow that waits for IsRunning to turn false must find the output already closed.
        output.End();
        context?.End();
        if (timeLimit is { IsReached: true })
        {
            var timeout = timeLimit.Failure(stillRunning: false);
            failures.RemoveAll(failure => failure == timeout || timeLimit.IsCancellation(failure));
            failures.Insert(0, timeout);
        }

        if (run is { IsStillRunning: false })
        {
            timeLimit?.Dispose();
        }

        var skip = failures.OfType<SkipException>().FirstOrDefault();
        failures.RemoveAll(failure => failure is SkipException);
        if (failures.Count > 0 && record is null && context is not null)
        {
            record = await FailureRecord.ReadAsync(context, attempt, run!.IsStillRunning);
        }

        return new TestOutcome(failures, output, failures.Count == 0 ? skip?.Reason : null)
        {
            Start = start,
            Duration = watch.Elapsed,
            IsStillRunning = run?.IsStillRunning ?? false,
            Record = failures.Count > 0 ? record : null,
            Checks = run?.Checks.Count ?? 0,
        };
    }

    /// <summary>
    /// Starts the clock of the test's <c>[TimeLimit]</c>, or returns null when it has none. No limit applies
    /// while a debugger is attached, and the test's output says so.
    /// </summary>
    private TestTimeLimit? StartLimit(TestDescriptor test, TestOutput output)
    {
        if (test.TimeLimit <= 0)
        {
            return null;
        }

        if (Debugger.IsAttached)
        {
            output.WriteLine($"The time limit of {test.TimeLimit} ms was not applied because a debugger is attached.");
            return null;
        }

        return new TestTimeLimit(TimeSpan.FromMilliseconds(test.TimeLimit), test.TimeLimitSource, _cancellationToken) { EndsWithProcess = _child is not null };
    }

    /// <summary>
    /// The timed part of a test: its scope, skip conditions, listeners, mocks, container, middleware and body.
    /// It records each failure in <paramref name="run"/> and never throws.
    /// </summary>
    private async Task SetUpAndRunAsync(TimedRun run, TestScope classScope)
    {
        try
        {
            var descriptor = run.Test;
            var token = run.Limit?.Token ?? _cancellationToken;
            var assemblyAttributes = TestRegistry.CreateAssemblyAttributes();
            var classAttributes = descriptor.CreateClassAttributes();
            var scope = new TestScope(
                TestScopeKind.Test,
                descriptor.Uid,
                classScope,
                [.. assemblyAttributes, .. classAttributes, .. descriptor.CreateMethodAttributes()],
                run.Output,
                token,
                assemblyAttributes.Count + classAttributes.Count);
            run.Scope = scope;
            var context = new TestContext(descriptor, scope, run.Output, _resultsDirectory, token)
            {
                TimeLimit = run.Limit?.Limit,
                Attempt = run.Attempt,
                MaxAttempts = descriptor.MaxAttempts,
            };
            run.Context = context;
            context.Enter();
            if (descriptor.SkipConditions.Count > 0 && await AskAsync(descriptor, SkipConditionLevel.Context, context) is { } reason)
            {
                throw new SkipException(reason);
            }

            if (descriptor.Leases.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                if (!await TakeLeasesAsync(run, scope))
                {
                    return;
                }
            }

            await NotifyCreatedAsync(scope);
            AddOverrides(context);
            scope.CloseOverrides();
            using var data = GeneratedData.Begin(context);
            token.ThrowIfCancellationRequested();
            var container = await BuildContainerAsync(context, classScope, run.Limit);
            if (container is not null && !run.Accept(container))
            {
                // The runner went on to cleanup while the container was built, so this code disposes it.
                await container.DisposeAsync();
                return;
            }

            context.Container = container;
            if (descriptor.SkipConditions.Count > 0 && await AskAsync(descriptor, SkipConditionLevel.Services, context) is { } servicesReason)
            {
                throw new SkipException(servicesReason);
            }

            await RunMiddlewareAsync(context, run);
        }
        catch (Exception failure)
        {
            if (!run.Contains(failure))
            {
                run.Add(failure);
            }
        }
    }

    /// <summary>
    /// Takes the test's instances from the pools on the assembly scope, which starts each pool the first time
    /// a test leases from it, and holds them on the test scope. The time limit does not run while an instance
    /// starts. False when the runner has already gone on to cleanup, so the test must stop.
    /// </summary>
    private static async ValueTask<bool> TakeLeasesAsync(TimedRun run, TestScope scope)
    {
        var assembly = scope;
        while (assembly.Parent is { } parent)
        {
            assembly = parent;
        }

        var taken = new List<TestPoolLease>();
        run.Limit?.Pause();
        try
        {
            foreach (var lease in run.Test.Leases)
            {
                var attribute = scope.Attributes.OfType<PoolAttribute>().FirstOrDefault(pool => pool.Type == lease.Type)
                    ?? throw new InvalidOperationException(TestLeases.NoPool(lease.Type));
                var pool = await assembly.GetOrStartAsync<TestPool>(lease.Type, owner => new ValueTask<TestPool>(attribute.Create(owner)));
                var instances = await pool.TakeAsync(lease.Count);
                if (!run.Accept(instances))
                {
                    await instances.ReturnAsync(true, false, true, run.Output, CancellationToken.None, [], static (_, cleanup) => cleanup());
                    return false;
                }

                taken.Add(instances);
            }
        }
        finally
        {
            run.Limit?.Resume();
        }

        foreach (var instances in taken)
        {
            instances.Configure(scope);
        }

        return true;
    }

    /// <summary>
    /// Waits for the timed part of a test with a limit. When the limit passes, it waits up to
    /// <see cref="TestTimeLimit.Grace"/> for setup to stop, or for the innermost <c>next</c> to stop
    /// waiting for the body, and then up to <see cref="TestTimeLimit.CleanupLimit"/> for the middleware to
    /// leave. Code that has not stopped by then is left running.
    /// </summary>
    private static async Task WaitForTimedAsync(TimedRun run, TestTimeLimit limit, Task timed, List<Exception> failures)
    {
        if (await Task.WhenAny(timed, limit.Reached) == timed)
        {
            return;
        }

        if (!run.BodyStarted)
        {
            if (await Task.WhenAny(timed, Task.Delay(TestTimeLimit.Grace)) == timed)
            {
                return;
            }

            if (!run.BodyStarted)
            {
                run.LeaveRunning(timed);
                limit.Failure(stillRunning: true);
                return;
            }
        }

        if (await Task.WhenAny(timed, run.BodyEnded) == timed ||
            await Task.WhenAny(timed, Task.Delay(limit.CleanupLimit)) == timed)
        {
            return;
        }

        run.LeaveRunning(timed);
        failures.Add(new TestCleanupTimeoutException("Middleware leaving", limit.CleanupLimit));
    }

    /// <summary>
    /// Disposes the test's class scope when <paramref name="test"/> was its last selected test. A test that ran
    /// in a child process does not count, because its class scope was in the child.
    /// </summary>
    public async Task<ScopeFailure?> CompleteAsync(TestDescriptor test)
    {
        if (RunsInChild(test))
        {
            return null;
        }

        Lazy<Task<TestScope>>? scope;
        lock (_gate)
        {
            var key = ClassKey(test);
            _remaining[key]--;
            if (_remaining[key] > 0 || !_classes.Remove(key, out scope))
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
                static _ => (TestRegistry.CreateAssemblyAttributes(), 0),
                test));
        }

        var assembly = await assemblyScope.Value;
        if (assembly.Failure is { } assemblyFailure)
        {
            throw TestScope.Failed(assembly, "could not be created", assemblyFailure);
        }

        Lazy<Task<TestScope>>? classScope;
        lock (_gate)
        {
            if (!_classes.TryGetValue(ClassKey(test), out classScope))
            {
                classScope = new(() => CreateSharedScopeAsync(
                    TestScopeKind.Class,
                    test.ClassScopeUid,
                    assembly,
                    static test =>
                    {
                        var assemblyAttributes = TestRegistry.CreateAssemblyAttributes();
                        return ([.. assemblyAttributes, .. test.CreateClassAttributes()], assemblyAttributes.Count);
                    },
                    test));
                _classes.Add(ClassKey(test), classScope);
                _openClasses.Add(classScope);
            }
        }

        var scope = await classScope.Value;
        if (scope.Failure is { } classFailure)
        {
            throw TestScope.Failed(scope, "could not be created", classFailure);
        }

        return scope;
    }

    /// <summary>
    /// Creates a class or assembly scope and runs its listeners. <c>Own</c> is the index of the first
    /// attribute declared on the scope's own level.
    /// </summary>
    private async Task<TestScope> CreateSharedScopeAsync(
        TestScopeKind kind,
        string uid,
        TestScope? parent,
        Func<TestDescriptor, (IReadOnlyList<Attribute> Attributes, int Own)> createAttributes,
        TestDescriptor test)
    {
        (IReadOnlyList<Attribute> Attributes, int Own) attributes;
        try
        {
            attributes = createAttributes(test);
        }
        catch (Exception failure)
        {
            return new TestScope(kind, uid, parent, [], _sharedOutput, _cancellationToken) { Failure = failure };
        }

        var scope = new TestScope(kind, uid, parent, attributes.Attributes, _sharedOutput, _cancellationToken, attributes.Own);
        try
        {
            await NotifyCreatedAsync(scope);
        }
        catch (Exception failure)
        {
            scope.Failure = failure;
        }

        scope.CloseOverrides();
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

    /// <summary>Calls each listener's <see cref="ITestScopeListener.OnDisposingAsync"/>, the newest first. After a timeout each call is timed.</summary>
    private static async ValueTask NotifyDisposingAsync(TestScope scope, List<Exception> failures, TestTimeLimit? limit = null, TimedRun? run = null)
    {
        for (var i = scope.Listeners.Count - 1; i >= 0; i--)
        {
            var listener = scope.Listeners[i];
            try
            {
                if (run is null)
                {
                    await listener.OnDisposingAsync(scope);
                }
                else
                {
                    await TestTimeLimit.CleanupAsync(limit, run, $"OnDisposingAsync of {listener.GetType().Name}", () => listener.OnDisposingAsync(scope));
                }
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

        await scope.DisposeValuesAsync(failures);
        return failures.Count == 0 ? null : new ScopeFailure(scope, failures);
    }

    /// <summary>
    /// Creates a mock for each <c>[Mock]</c> parameter and a fake for each <c>[Fake&lt;TService&gt;]</c>
    /// parameter, and registers each as an override. Parameters of the same service type and key share one
    /// instance, so the constructor, the method and the container agree.
    /// </summary>
    private static void AddOverrides(TestContext context)
    {
        var created = new Dictionary<(Type, object?), (TestParameter First, object Instance)>();
        foreach (var parameter in context.ConstructorParameters.Concat(context.Parameters))
        {
            var service = parameter.IsMock ? parameter.Type : parameter.FakeService;
            if (service is null)
            {
                continue;
            }

            var key = (service, parameter.ServiceKey);
            if (created.TryGetValue(key, out var entry))
            {
                if (entry.First.IsMock != parameter.IsMock || !parameter.Type.IsInstanceOfType(entry.Instance))
                {
                    throw TestRuntime.OverrideConflict(parameter, entry.First, service);
                }
            }
            else
            {
                entry = (parameter, parameter.IsMock ? parameter.CreateMock!() : TestRuntime.CreateFake(parameter));
                created.Add(key, entry);
                if (parameter.IsFake)
                {
                    context.Fakes.Add(entry.Instance);
                }

                context.Scope.AddOverride(service, entry.Instance, parameter.ServiceKey);
            }

            if (parameter.IsMock)
            {
                context.SetMock(parameter, entry.Instance);
            }
            else
            {
                context.SetFake(parameter, entry.Instance);
            }
        }
    }

    /// <summary>
    /// Builds the test's container with the descriptor's <see cref="TestContainerBinding"/>. The narrowest
    /// <see cref="ContainerAttribute"/> gives the scope and the key of a shared container. A binding
    /// without one builds a test-scoped container. A test that takes nothing from its container builds none.
    /// </summary>
    private async ValueTask<ITestContainer?> BuildContainerAsync(TestContext context, TestScope classScope, TestTimeLimit? limit)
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
                    $"VGT0009: The test's container {TestRuntime.ShortName(attribute.Bootstrap)} cannot be built, because the generated registration has no build call for it. " +
                    "[Container<T>] builds a container only when the test project can access T and T implements ITestContainerBootstrap or is a DependencyModules module.");
        }

        var scope = context.Scope;
        TestParameter[] parameters = [.. context.ConstructorParameters, .. context.Parameters];
        if (attribute is null || attribute.Scope == ContainerScope.Test)
        {
            var settings = scope.SettingsFromWidest();
            ThrowIfSettingsNotRead(settings, attribute);
            return await binding.Build(new TestContainerContext(scope, context, parameters, scope.OverridesFromWidest(), settings, null, scope.Output, context.CancellationToken));
        }

        if (scope.Overrides.Count > 0 && !binding.SupportsChildOverrides)
        {
            throw new InvalidOperationException(
                $"VGT0008: The test has overrides for {string.Join(", ", scope.Overrides.Select(entry => entry.ServiceType.Name))}, " +
                $"but its container {TestRuntime.ShortName(attribute.Bootstrap)} is shared with Scope = {attribute.Scope} and its bootstrap does not implement " +
                "ISupportsChildOverrides, so the child container would not return them. Use Scope = Test, or a bootstrap that implements ISupportsChildOverrides.");
        }

        if (scope.Settings.Count > 0)
        {
            throw new InvalidOperationException(
                $"The test adds the settings {Keys(scope.Settings)}, but its container {TestRuntime.ShortName(attribute.Bootstrap)} is shared with Scope = {attribute.Scope}, " +
                $"and a child container takes no settings. Use Scope = Test, or add the settings on the {attribute.Scope.ToString().ToLowerInvariant()} scope, such as with a fixture of that scope.");
        }

        if (attribute.Scope == ContainerScope.Assembly && (classScope.Settings.Count > 0 || classScope.Overrides.Count > 0))
        {
            throw new InvalidOperationException(
                $"The class scope {classScope.Uid} adds settings or overrides, but the test's container {TestRuntime.ShortName(attribute.Bootstrap)} is shared with Scope = Assembly, " +
                "which is built from the assembly scope alone. Use Scope = Class or Scope = Test, or add them on the assembly scope.");
        }

        var owner = attribute.Scope == ContainerScope.Class ? classScope : classScope.Parent!;
        ThrowIfSettingsNotRead(owner.SettingsFromWidest(), attribute);
        // Every test of the class or assembly shares the container, so the first to need it does not pay for it alone.
        ITestContainer parent;
        limit?.Pause();
        try
        {
            parent = await SharedContainerAsync(owner, attribute.Bootstrap, binding);
        }
        finally
        {
            limit?.Resume();
        }

        return await parent.CreateChildAsync(new TestContainerContext(scope, context, parameters, scope.Overrides, [], parent, scope.Output, context.CancellationToken));
    }

    /// <summary>
    /// Fails the test when its scopes add settings and its bootstrap does not implement
    /// <see cref="IReadsTestSettings"/>, so no setting is dropped without a word.
    /// </summary>
    private static void ThrowIfSettingsNotRead(IReadOnlyList<KeyValuePair<string, string?>> settings, ContainerAttribute? attribute)
    {
        if (settings.Count > 0 && attribute is not { ReadsTestSettings: true })
        {
            throw new InvalidOperationException(
                $"The scopes of the test add the settings {Keys(settings)}, but its container {(attribute is null ? "of DependencyModules modules" : TestRuntime.ShortName(attribute.Bootstrap))} " +
                "does not read settings, because its bootstrap does not implement IReadsTestSettings. " +
                "A fixture that must reach this container adds an override with TestScope.AddOverride instead of a setting.");
        }
    }

    private static string Keys(IReadOnlyList<KeyValuePair<string, string?>> settings) =>
        string.Join(", ", settings.Select(setting => setting.Key).Distinct(StringComparer.OrdinalIgnoreCase));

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
        return entry.Container ?? throw TestScope.Failed(scope, $"could not build its {bootstrap.Name} container", entry.Failure!);
    }

    /// <summary>
    /// Builds a class or assembly container from the settings and overrides of its scope and the wider ones.
    /// The first test that needs it starts the build, so the build clears <see cref="TestContext.Current"/>
    /// on its own flow, and work it starts does not see that test.
    /// </summary>
    private async ValueTask<ITestContainer> BuildSharedAsync(TestScope scope, TestContainerBinding binding)
    {
        TestContext.Leave();
        return await binding.Build(new TestContainerContext(scope, null, [], scope.OverridesFromWidest(), scope.SettingsFromWidest(), null, scope.Output, _cancellationToken));
    }

    /// <summary>
    /// Runs the middleware and the test under the culture of the narrowest <see cref="CultureAttribute"/>,
    /// and restores the culture of the test's flow afterwards. Under the narrowest <see cref="SoftChecksAttribute"/>
    /// that is enabled, the attempt's scope records failed fluent checks.
    /// </summary>
    private static async ValueTask RunMiddlewareAsync(TestContext context, TimedRun run)
    {
        var middleware = new List<ITestMiddleware>();
        CultureAttribute? culture = null;
        SoftChecksAttribute? softChecks = null;
        foreach (var attribute in context.Attributes)
        {
            if (attribute is UseAttribute use)
            {
                middleware.Add(use.Create());
            }
            else if (attribute is ITestMiddleware own)
            {
                middleware.Add(own);
            }
            else if (attribute is CultureAttribute candidate)
            {
                culture = candidate;
            }
            else if (attribute is SoftChecksAttribute soft)
            {
                softChecks = soft;
            }
        }

        if (softChecks is { Enabled: true })
        {
            run.VerifyScope.RecordFluentFailures();
        }

        Func<ValueTask> next = () => InvokeAsync(context, run);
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
    /// failure, then throws the first so middleware sees it. With a time limit, the body runs on the thread
    /// pool. At the limit this waits up to <see cref="TestTimeLimit.Grace"/> for it, then throws the
    /// <see cref="TestTimeLimitException"/> after the disposals.
    /// </summary>
    private static async ValueTask InvokeAsync(TestContext context, TimedRun run)
    {
        var test = context.Test;
        var limit = run.Limit;
        object? instance = null;
        var owned = false;
        Exception? first = null;
        run.BodyStarted = true;
        try
        {
            if (limit is null)
            {
                await BodyAsync();
            }
            else if (!limit.IsReached)
            {
                var body = Task.Run(BodyAsync);
                var stillRunning = await Task.WhenAny(body, limit.Reached) != body &&
                    await Task.WhenAny(body, Task.Delay(TestTimeLimit.Grace)) != body;
                limit.Stop();
                if (stillRunning)
                {
                    run.LeaveRunning(body);
                    limit.Failure(stillRunning: true);
                }
                else
                {
                    await body;
                }
            }
        }
        catch (Exception failure)
        {
            run.Add(failure);
            first = failure;
        }

        if (limit is { IsReached: true })
        {
            first = limit.Failure(stillRunning: false);
        }

        // Reading the state on every passing test would cost run time, so only a failed body reads it.
        if (first is not null and not SkipException || VerifyScope.Current is { Failures.Count: > 0 })
        {
            context.State = FailureRecord.ReadState(context, instance);
        }
        else if (first is null)
        {
            context.BodyPassed = true;
        }

        if (owned)
        {
            try
            {
                await TestTimeLimit.CleanupAsync(limit, run, "Disposing the test class instance", () => TestRuntime.DisposeAsync(instance!));
            }
            catch (Exception failure)
            {
                run.Add(failure);
                first ??= failure;
            }
        }

        for (var i = context.Constructed.Count - 1; i >= 0; i--)
        {
            var constructed = context.Constructed[i];
            try
            {
                await TestTimeLimit.CleanupAsync(limit, run, $"Disposing the {constructed.GetType().Name} the runner constructed", () => TestRuntime.DisposeAsync(constructed));
            }
            catch (Exception failure)
            {
                run.Add(failure);
                first ??= failure;
            }
        }

        run.EndBody();
        if (first is not null)
        {
            ExceptionDispatchInfo.Throw(first);
        }

        async Task BodyAsync()
        {
            if (test.CreateInstance is not null)
            {
                // The container cannot know a class row's values, so a test with a class row always gets the generated constructor call.
                instance = test.ClassArguments.Count > 0 ? null : context.Services?.GetService(test.TestClass);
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

            using (run.Checks.Listen())
            {
                if (BodyRunner(context) is { } runner)
                {
                    await runner.RunBodyAsync(context, () => test.Invoke(context, instance));
                }
                else
                {
                    await test.Invoke(context, instance);
                }
            }
        }
    }

    /// <summary>The attribute that runs the test's body in place of the one call, such as <c>[AllocationTest]</c>, or null.</summary>
    private static ITestBodyRunner? BodyRunner(TestContext context)
    {
        foreach (var attribute in context.Attributes)
        {
            if (attribute is ITestBodyRunner runner)
            {
                return runner;
            }
        }

        return null;
    }

    /// <summary>The output of a class or assembly scope, which goes to the test whose code writes to it.</summary>
    private sealed class ForwardingOutput : ITestOutput
    {
        public void WriteLine(string message) => TestOutput.Current?.WriteLine(message);
    }
}

/// <summary>
/// The failures of one test or one attempt, in the order they happened, and its output and files.
/// <see cref="SkipReason"/> is set when the test skipped and nothing failed.
/// </summary>
internal sealed record TestOutcome(IReadOnlyList<Exception> Failures, TestOutput Output, string? SkipReason = null)
{
    public DateTimeOffset Start { get; init; }

    public TimeSpan Duration { get; init; }

    /// <summary>The attempt's number from 1, or 0 for a test without <c>[Retry]</c> or <c>[Repeat]</c>.</summary>
    public int Attempt { get; init; }

    /// <summary>True when another attempt of the test follows this one.</summary>
    public bool IsSuperseded { get; init; }

    /// <summary>True when the runner left part of the test's code running after its time limit.</summary>
    public bool IsStillRunning { get; init; }

    /// <summary>What the runner held for the failure record, or null when the test passed or failed before it had a context.</summary>
    public RecordState? Record { get; init; }

    /// <summary>The state and failure record that a child process reported, or null for a test that ran in this process.</summary>
    public ChildReport? Child { get; init; }

    /// <summary>The checks that the test method ran in this attempt, counted by <see cref="CheckCounter"/>.</summary>
    public int Checks { get; init; }

    /// <summary>The last failed attempt of a test whose result passed on a later <c>[Retry]</c> attempt, or null.</summary>
    public TestOutcome? LastFailed { get; init; }

    /// <summary>The failure that <c>--vg-fail-on-flaky</c> publishes for a flaky result, or null. <see cref="Failures"/> stays empty.</summary>
    public FlakyTestException? FailedAsFlaky { get; init; }

    /// <summary>
    /// The skip reason that <c>--vg-quarantine</c> publishes for a failed test on the list, or null. <see cref="Failures"/>
    /// keeps the failures, so the failure file and the history record them.
    /// </summary>
    public string? Quarantined { get; init; }
}

/// <summary>The failures of disposing a class or assembly scope.</summary>
internal sealed record ScopeFailure(TestScope Scope, IReadOnlyList<Exception> Failures);

/// <summary>A test failed because its class or assembly scope failed.</summary>
internal sealed class TestScopeException(string message, Exception inner) : Exception(message, inner);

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
        string.Join("\n\n", Failures.Select(failure => failure.FailureTypeName() + ":\n" + failure.StackTrace));

    private static string Compose(IReadOnlyList<Exception> failures)
    {
        var text = new StringBuilder(failures[0].Message);
        text.Append("\n\n").Append(failures.Count - 1).Append(failures.Count == 2 ? " more failure after it:" : " more failures after it:");
        foreach (var failure in failures.Skip(1))
        {
            text.Append("\n\n").Append(failure.FailureTypeName()).Append(": ").Append(failure.Message);
        }

        return text.ToString();
    }
}
