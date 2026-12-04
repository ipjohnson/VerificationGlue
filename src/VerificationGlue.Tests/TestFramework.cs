using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Testing.Extensions.TrxReport.Abstractions;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Capabilities.TestFramework;
using Microsoft.Testing.Platform.Extensions.Messages;
using Microsoft.Testing.Platform.Extensions.OutputDevice;
using Microsoft.Testing.Platform.Extensions.TestFramework;
using Microsoft.Testing.Platform.OutputDevice;
using Microsoft.Testing.Platform.Requests;
using Microsoft.Testing.Platform.TestHost;

namespace VerificationGlue.Tests;

/// <summary>
/// The MTP test framework. It discovers the tests in <see cref="TestRegistry"/>, honours the UID
/// filter, and runs the selected tests with an <see cref="ITestScheduler"/>.
/// </summary>
internal sealed class TestFramework : ITestFramework, IDataProducer, IOutputDeviceDataProducer
{
    private readonly TrxCapability _trx;
    private readonly TestSelection? _selection;
    private readonly IOutputDevice? _outputDevice;
    /// <summary>The value of <c>--vg-max-parallel</c>, or 0 when it is not set.</summary>
    private readonly int _maxParallel;
    /// <summary>The value of <c>--results-directory</c>, or MTP's default.</summary>
    private readonly string _resultsDirectory;
    /// <summary>The value of <c>--partition</c>, or null when it is not set.</summary>
    private readonly TestPartition? _partition;
    /// <summary>The test, record file and attempt of this process when <c>--vg-child</c> makes it a child process, or null.</summary>
    private readonly ChildMode? _child;
    private readonly LeftRunningTasks _leftRunning = new();
    private IReadOnlyList<TestDescriptor> _tests = [];
    /// <summary>Starts the child processes of the tests with <c>[OwnProcess]</c>, or is null when no test has it.</summary>
    private ChildProcesses? _processes;

    public TestFramework(
        TrxCapability trx,
        string resultsDirectory,
        TestSelection? selection = null,
        IOutputDevice? outputDevice = null,
        int maxParallel = 0,
        TestPartition? partition = null,
        ChildMode? child = null)
    {
        _trx = trx;
        _resultsDirectory = resultsDirectory;
        _selection = selection;
        _outputDevice = outputDevice;
        _maxParallel = maxParallel;
        _partition = partition;
        _child = child;
        _leftRunning.OnFailure = (uid, failure) => _ = DisplayAsync(
            $"{uid} failed after its result was published, in code that ran past its time limit. The test run summary does not count this failure.\n  " +
            $"{failure.GetType().Name}: {failure.Message}\n{failure.StackTrace}");
    }

    /// <summary>
    /// The tests that <c>--vg-filter</c> and <c>--filter</c> select, or null when neither is set. With both,
    /// a test must match both, and an explicit test must be named by one of them.
    /// <see cref="TestFilterOption"/> has validated them.
    /// </summary>
    internal static TestSelection? ReadSelection(ICommandLineOptions options)
    {
        var vgFilter = options.TryGetOptionArgumentList(TestFilter.OptionName, out var vgArguments)
            ? TestFilter.TryParse(vgArguments[0], out var vgError) ?? throw new InvalidOperationException(vgError)
            : null;
        var filter = options.TryGetOptionArgumentList(VsTestFilter.OptionName, out var arguments)
            ? VsTestFilter.TryParse(arguments[0], out var error) ?? throw new InvalidOperationException(error)
            : null;
        return (vgFilter, filter) switch
        {
            (null, null) => null,
            ({ } only, null) => new TestSelection(only.Matches, only.Names),
            (null, { } only) => new TestSelection(only.Matches, only.Names),
            ({ } first, { } second) => new TestSelection(
                test => first.Matches(test) && second.Matches(test),
                test => first.Names(test) || second.Names(test)),
        };
    }

    public string Uid => "VerificationGlue.Tests";

    public string Version { get; } =
        typeof(TestFramework).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    public string DisplayName => "VerificationGlue.Tests";

    public string Description => "Runs [VerifyTest] methods registered by the VerificationGlue.Tests generator.";

    public Type[] DataTypesProduced => [typeof(TestNodeUpdateMessage)];

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    /// <summary>
    /// Reads the registry, keeps the classes of the <c>--partition</c> when it is set, and expands each test
    /// that has data sources into its rows. This runs in every process, so a fresh process that a retry
    /// starts computes the same partition and the same row IDs from the same data. A test whose leases no
    /// pool of the assembly can grant fails at discovery and never reaches the scheduler. A child process
    /// expands only the data sources of the method whose test it runs. When a test has <c>[OwnProcess]</c>,
    /// this reads the environment and the current directory that each child process starts with.
    /// </summary>
    public async Task<CreateTestSessionResult> CreateTestSessionAsync(CreateTestSessionContext context)
    {
        var registered = _child is { } child
            ? TestRegistry.Tests.Where(child.Selects).ToArray()
            : await SelectPartitionAsync(TestRegistry.Tests);
        if (_child is null && registered.Any(test => test.OwnProcess))
        {
            _processes = ChildProcesses.Snapshot(_resultsDirectory, TestRun.Parameters);
        }

        var expanded = TestLeases.Check(await RowExpansion.ExpandAsync(registered, context.CancellationToken), TestRegistry.CreateAssemblyAttributes);
        var tests = expanded.OrderBy(test => test.Uid, StringComparer.Ordinal).ToArray();
        var duplicates = tests.GroupBy(test => test.Uid, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
        if (duplicates.Length > 0)
        {
            return new CreateTestSessionResult
            {
                IsSuccess = false,
                ErrorMessage = "More than one test has the ID " + string.Join(", ", duplicates) + ". Each test ID must be unique.",
            };
        }

        _tests = tests;
        return new CreateTestSessionResult { IsSuccess = true };
    }

    /// <summary>
    /// The tests of the classes in the <c>--partition</c>, or every test when it is not set. The units come
    /// from the whole registry, before rows are expanded and before any filter, so every process computes
    /// the same split and a retry finds each failed test in its own partition.
    /// </summary>
    private async Task<IReadOnlyList<TestDescriptor>> SelectPartitionAsync(IReadOnlyList<TestDescriptor> registered)
    {
        if (_partition is not { } partition)
        {
            return registered;
        }

        var units = PartitionUnit.Build(registered);
        var selected = units.Where(unit => unit.Partition(partition.Count) == partition.Index).ToArray();
        var classes = selected.SelectMany(unit => unit.Classes).ToHashSet(StringComparer.Ordinal);
        if (_outputDevice is not null)
        {
            await _outputDevice.DisplayAsync(this, new TextOutputDeviceData(PartitionUnit.Describe(partition, units, selected)), CancellationToken.None);
        }

        return registered.Where(test => classes.Contains(test.FullTypeName)).ToArray();
    }

    /// <summary>
    /// Names the tests whose code ran past their time limit and has not stopped. It ends with the process.
    /// Deletes the folder of the child processes' record files.
    /// </summary>
    public async Task<CloseTestSessionResult> CloseTestSessionAsync(CloseTestSessionContext context)
    {
        _processes?.Delete();
        if (_leftRunning.StillRunning() is { Count: > 0 } running)
        {
            await DisplayAsync("The code of these tests ran past their time limit and is still running. It ends with the process:\n  " + string.Join("\n  ", running));
        }

        return new CloseTestSessionResult { IsSuccess = true };
    }

    private Task DisplayAsync(string text) =>
        _outputDevice?.DisplayAsync(this, new WarningMessageOutputDeviceData(text), CancellationToken.None) ?? Task.CompletedTask;

    public async Task ExecuteRequestAsync(ExecuteRequestContext context)
    {
        try
        {
            switch (context.Request)
            {
                case DiscoverTestExecutionRequest discover:
                    var discoverFilter = Filter(discover.Filter, discovering: true);
                    foreach (var test in _tests.Where(discoverFilter))
                    {
                        if (test.SourceFailure is { } failure)
                        {
                            await Publish(context, discover.Session.SessionUid, test, new ErrorTestNodeStateProperty(failure, failure.Message), failure);
                        }
                        else
                        {
                            await Publish(context, discover.Session.SessionUid, test, DiscoveredTestNodeStateProperty.CachedInstance, null);
                        }
                    }

                    break;

                case RunTestExecutionRequest run when _child is { } child:
                    await RunInChildAsync(context, run.Session.SessionUid, _tests.Where(Filter(run.Filter, discovering: false)).ToArray(), child);
                    break;

                case RunTestExecutionRequest run:
                    await RunAsync(context, run.Session.SessionUid, _tests.Where(Filter(run.Filter, discovering: false)).ToArray());
                    break;
            }
        }
        finally
        {
            context.Complete();
        }
    }

    /// <summary>
    /// Runs <paramref name="selected"/> with the scheduler that <c>[Scheduler&lt;T&gt;]</c> names, or
    /// <see cref="DefaultTestScheduler"/>. A test the scheduler does not run is skipped, and when the
    /// scheduler throws, each test it did not run fails with its exception. With <c>--vg-max-parallel</c>,
    /// a custom scheduler's call to run a test waits while that many tests run. While it runs, a console
    /// write from a test's flow goes to that test's result.
    /// </summary>
    private async Task RunAsync(ExecuteRequestContext context, SessionUid session, TestDescriptor[] selected)
    {
        using var console = TestConsole.Capture();
        var cancellationToken = context.CancellationToken;
        var runner = new TestRunner(selected, _resultsDirectory, _leftRunning, cancellationToken, _processes)
        {
            AttemptSuperseded = (test, outcome) => new ValueTask(PublishOutcome(context, session, test, outcome)),
        };
        var scheduled = ScheduledTest.From(selected, _maxParallel, PoolSizes(selected));
        var started = new HashSet<TestDescriptor>(ReferenceEqualityComparer.Instance);
        using var slots = _maxParallel > 0 ? new SemaphoreSlim(_maxParallel) : null;
        Exception? schedulerFailure = null;
        try
        {
            try
            {
                await CreateScheduler(_maxParallel).RunAsync(scheduled, RunOneAsync, cancellationToken);
            }
            catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
            {
                schedulerFailure = failure;
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                foreach (var test in selected.Where(test => !started.Contains(test)))
                {
                    if (schedulerFailure is null)
                    {
                        await Publish(context, session, test, new SkippedTestNodeStateProperty("The test scheduler did not run this test."), null);
                    }
                    else
                    {
                        var failure = new InvalidOperationException("The test scheduler failed before it ran this test: " + schedulerFailure.Message, schedulerFailure);
                        await Publish(context, session, test, new ErrorTestNodeStateProperty(failure, failure.Message), failure);
                    }
                }
            }
        }
        finally
        {
            foreach (var scopeFailure in await runner.DisposeAsync())
            {
                await PublishScope(context, session, scopeFailure);
            }
        }

        async ValueTask RunOneAsync(ScheduledTest scheduledTest)
        {
            var test = scheduledTest.Test;
            lock (started)
            {
                if (!started.Add(test))
                {
                    throw new InvalidOperationException($"The test scheduler ran {test.Uid} more than once.");
                }
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (slots is null)
            {
                await RunStartedAsync(test);
                return;
            }

            await slots.WaitAsync(CancellationToken.None);
            try
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    await RunStartedAsync(test);
                }
            }
            finally
            {
                slots.Release();
            }
        }

        async ValueTask RunStartedAsync(TestDescriptor test)
        {
            await Publish(context, session, test, InProgressTestNodeStateProperty.CachedInstance, null);
            var outcome = await runner.RunAsync(test);
            await PublishOutcome(context, session, test, outcome);
            await DisplayIfCancelledAsync(context, test.Uid, outcome.Failures);
            if (await runner.CompleteAsync(test) is { } classFailure)
            {
                await PublishScope(context, session, classFailure);
            }
        }
    }

    /// <summary>
    /// Runs the one test of a child process and writes its records: <c>missing</c> when the UID selects no
    /// test, or else <c>start</c>, the output, <c>result</c>, a <c>scope</c> record for each class or
    /// assembly scope whose disposal failed, and <c>end</c>. Every console write while the test runs goes
    /// to its output. The run is cancelled when the runner writes <c>cancel</c> or closes the input.
    /// </summary>
    private async Task RunInChildAsync(ExecuteRequestContext context, SessionUid session, TestDescriptor[] selected, ChildMode child)
    {
        using var records = new ChildRecordWriter(child.RecordPath, child.Attempt);
        if (selected.Length == 0)
        {
            records.Missing(child.Uid);
            records.End();
            return;
        }

        var test = selected[0];
        var runner = new TestRunner([test], _resultsDirectory, _leftRunning, ChildInput.Listen(context.CancellationToken), null, records);
        TestOutcome outcome;
        using (TestConsole.Capture())
        {
            outcome = await runner.RunAsync(test);
            records.CloseOutput();
        }

        var (state, _, record) = Decide(test, outcome);
        records.Result(StateName(state), outcome.Start, outcome.Duration, outcome.SkipReason, record, (state as TimeoutTestNodeStateProperty)?.Timeout, outcome.Failures);
        foreach (var scopeFailure in await runner.DisposeAsync())
        {
            records.Scope(scopeFailure.Scope.Kind == TestScopeKind.Class ? "class" : "assembly", scopeFailure.Scope.Uid, scopeFailure.Failures);
        }

        records.End();
        await PublishOutcome(context, session, test, outcome);
    }

    /// <summary>The name of a state in a child's <c>result</c> record.</summary>
    private static string StateName(TestNodeStateProperty state) => state switch
    {
        PassedTestNodeStateProperty => "passed",
        SkippedTestNodeStateProperty => "skipped",
        TimeoutTestNodeStateProperty => "timedOut",
        ErrorTestNodeStateProperty => "error",
        _ => "failed",
    };

    /// <summary>The size of each pool of the assembly, or none when no selected test leases or the attributes cannot be created.</summary>
    private static Dictionary<Type, int>? PoolSizes(TestDescriptor[] selected)
    {
        if (Array.TrueForAll(selected, test => test.Leases.Count == 0))
        {
            return null;
        }

        try
        {
            return TestLeases.Sizes(TestRegistry.CreateAssemblyAttributes());
        }
        catch (Exception)
        {
            // The session dropped the leases of every test when the attributes failed, and the assembly scope reports the failure.
            return null;
        }
    }

    /// <summary>
    /// The scheduler of the last <c>[Scheduler&lt;T&gt;]</c> on the assembly, or the default one, which runs
    /// at most <paramref name="maxParallel"/> tests at once when it is above 0.
    /// </summary>
    private static ITestScheduler CreateScheduler(int maxParallel)
    {
        SchedulerAttribute? chosen = null;
        try
        {
            foreach (var attribute in TestRegistry.CreateAssemblyAttributes())
            {
                if (attribute is SchedulerAttribute scheduler)
                {
                    chosen = scheduler;
                }
            }
        }
        catch (Exception)
        {
            // The assembly scope reports this failure on every test.
        }

        return chosen?.Create() ?? new DefaultTestScheduler { MaxRunning = maxParallel > 0 ? maxParallel : int.MaxValue };
    }

    /// <summary>
    /// Passed with no failures. Otherwise timed out when the first failure is a <see cref="TestTimeLimitException"/>,
    /// failed when it is a <see cref="VerifyException"/> or the test has a failure record, and an error for
    /// any other exception. More than one failure is reported as one, with every message. The explanation
    /// is the record when there is one, because the terminal prints the explanation of a failed test and
    /// puts the exception's type before the explanation of an error.
    /// </summary>
    private static (TestNodeStateProperty State, Exception? Failure) State(IReadOnlyList<Exception> failures, string? record = null)
    {
        if (failures.Count == 0)
        {
            return (PassedTestNodeStateProperty.CachedInstance, null);
        }

        var failure = failures.Count == 1 ? failures[0] : new TestFailuresException(failures);
        var explanation = record ?? failure.Message;
        if (failures[0] is TestTimeLimitException timeout)
        {
            return (new TimeoutTestNodeStateProperty(failure, explanation) { Timeout = timeout.Limit }, failure);
        }

        return record is not null || failures[0] is VerifyException
            ? (new FailedTestNodeStateProperty(failure, explanation), failure)
            : (new ErrorTestNodeStateProperty(failure, explanation), failure);
    }

    /// <summary>
    /// Publishes the result of a test or of one of its attempts, with its state, timing and output. An
    /// attempt carries a <see cref="RetryAttemptProperty"/>, superseded when another attempt follows it.
    /// </summary>
    private Task PublishOutcome(ExecuteRequestContext context, SessionUid session, TestDescriptor test, TestOutcome outcome)
    {
        var timing = new TimingProperty(new TimingInfo(outcome.Start, outcome.Start + outcome.Duration, outcome.Duration));
        var (state, failure, record) = Decide(test, outcome);
        var attempt = outcome.Attempt > 0 ? new RetryAttemptProperty(outcome.Attempt, outcome.IsSuperseded) : null;
        return Publish(context, session, test, state, failure, timing, outcome.Output, attempt, record);
    }

    /// <summary>
    /// The state, the failure and the failure record that the result of <paramref name="outcome"/> publishes.
    /// For a test that ran in a child process, the child decided the state and wrote the record, where the
    /// real exception types exist.
    /// </summary>
    private static (TestNodeStateProperty State, Exception? Failure, string? Record) Decide(TestDescriptor test, TestOutcome outcome)
    {
        if (outcome.Child is { } child)
        {
            return DecideChild(child, outcome);
        }

        var record = outcome.SkipReason is null && outcome.Failures.Count > 0
            ? FailureRecord.Write(test, outcome.Failures, outcome.Record, outcome.IsSuperseded)
            : null;
        var (state, failure) = outcome.SkipReason is { } reason
            ? (new SkippedTestNodeStateProperty(reason), null)
            : State(outcome.Failures, record);
        return (state!, failure, record);
    }

    /// <summary>
    /// The state of a test that ran in a child process, from the state the child reported. The child wrote
    /// the record as the test's result, so a superseded attempt's record starts with <c>RETRIED</c> here.
    /// </summary>
    private static (TestNodeStateProperty State, Exception? Failure, string? Record) DecideChild(ChildReport child, TestOutcome outcome)
    {
        var failures = outcome.Failures;
        if (failures.Count == 0)
        {
            return outcome.SkipReason is { } reason
                ? (new SkippedTestNodeStateProperty(reason), null, null)
                : (PassedTestNodeStateProperty.CachedInstance, null, null);
        }

        var failure = failures.Count == 1 ? failures[0] : new TestFailuresException(failures);
        var record = child.Record is { } text && outcome.IsSuperseded && text.StartsWith("FAILED  ", StringComparison.Ordinal)
            ? "RETRIED " + text["FAILED  ".Length..]
            : child.Record;
        var explanation = record ?? failure.Message;
        TestNodeStateProperty state = child.State switch
        {
            "timedOut" => new TimeoutTestNodeStateProperty(failure, explanation) { Timeout = child.TimeLimit },
            "error" => new ErrorTestNodeStateProperty(failure, explanation),
            _ => new FailedTestNodeStateProperty(failure, explanation),
        };
        return (state, failure, record);
    }

    /// <summary>Publishes a failed node for a class or assembly scope whose disposal failed.</summary>
    private async Task PublishScope(ExecuteRequestContext context, SessionUid session, ScopeFailure scopeFailure)
    {
        var (state, failure) = State(scopeFailure.Failures);
        var scope = scopeFailure.Scope;
        var properties = new PropertyBag(state!);
        if (_trx.IsEnabled)
        {
            properties.Add(new TrxFullyQualifiedTypeNameProperty(scope.Uid));
            properties.Add(new TrxExceptionProperty(failure!.Message, failure.StackTrace));
        }

        var kind = scope.Kind == TestScopeKind.Class ? "class" : "assembly";
        var node = new TestNode { Uid = scope.Uid + "#" + kind + "-scope", DisplayName = $"Disposing the {kind} scope {scope.Uid}", Properties = properties };
        await context.MessageBus.PublishAsync(this, new TestNodeUpdateMessage(session, node));
        await DisplayIfCancelledAsync(context, node.DisplayName, scopeFailure.Failures);
    }

    /// <summary>
    /// Writes <paramref name="failures"/> to the output device when the run is cancelled. MTP drops every
    /// test node published after the cancellation, so this is the only place those failures appear.
    /// </summary>
    private async Task DisplayIfCancelledAsync(ExecuteRequestContext context, string name, IReadOnlyList<Exception> failures)
    {
        if (failures.Count == 0 || !context.CancellationToken.IsCancellationRequested || _outputDevice is null)
        {
            return;
        }

        var text = new StringBuilder();
        text.Append(name).Append(" failed after the run was cancelled. The test run summary does not count this failure.");
        foreach (var failure in failures)
        {
            text.Append("\n  ").Append(failure.FailureTypeName()).Append(": ").Append(failure.Message);
            if (failure.StackTrace is { } stackTrace)
            {
                text.Append('\n').Append(stackTrace);
            }
        }

        await _outputDevice.DisplayAsync(this, new ErrorMessageOutputDeviceData(text.ToString()), CancellationToken.None);
    }

    private Task Publish(
        ExecuteRequestContext context,
        SessionUid session,
        TestDescriptor test,
        TestNodeStateProperty state,
        Exception? failure,
        TimingProperty? timing = null,
        TestOutput? testOutput = null,
        RetryAttemptProperty? attempt = null,
        string? record = null)
    {
        var output = testOutput?.Text;
        var error = testOutput?.Error;
        var position = new LinePosition(test.Line, -1);
        var properties = new PropertyBag(
            state,
            new TestFileLocationProperty(test.FilePath, new LinePositionSpan(position, position)),
            new TestMethodIdentifierProperty(
                test.TestClass.Assembly.FullName ?? "",
                test.Namespace,
                test.TypeName,
                test.MethodName,
                test.MethodTypeArguments.Count,
                [.. test.ParameterTypeNames],
                test.ReturnTypeName));

        foreach (var trait in test.Traits)
        {
            properties.Add(new TestMetadataProperty(trait.Key, trait.Value));
        }

        if (timing is not null)
        {
            properties.Add(timing);
        }

        if (attempt is not null)
        {
            properties.Add(attempt);
        }

        if (!string.IsNullOrEmpty(output))
        {
            properties.Add(new StandardOutputProperty(output));
        }

        if (!string.IsNullOrEmpty(error))
        {
            properties.Add(new StandardErrorProperty(error));
        }

        foreach (var file in testOutput?.Files ?? [])
        {
            properties.Add(new FileArtifactProperty(new FileInfo(file.Path), Path.GetFileName(file.Path), file.Description));
        }

        if (_trx.IsEnabled)
        {
            properties.Add(new TrxFullyQualifiedTypeNameProperty(test.FullTypeName));
            if (failure is not null)
            {
                properties.Add(new TrxExceptionProperty(record ?? failure.Message, failure.StackTrace));
            }
            else if (state is SkippedTestNodeStateProperty { Explanation: { } reason })
            {
                properties.Add(new TrxExceptionProperty(reason, null));
            }

            var messages = new List<TrxMessage>();
            if (!string.IsNullOrEmpty(output))
            {
                messages.Add(new StandardOutputTrxMessage(output));
            }

            if (!string.IsNullOrEmpty(error))
            {
                messages.Add(new StandardErrorTrxMessage(error));
            }

            if (messages.Count > 0)
            {
                properties.Add(new TrxMessagesProperty([.. messages]));
            }
        }

        var node = new TestNode { Uid = test.Uid, DisplayName = test.DisplayName, Properties = properties };
        return context.MessageBus.PublishAsync(this, new TestNodeUpdateMessage(session, node));
    }

    /// <summary>
    /// The tests a request selects: those that match <c>--vg-filter</c>, <c>--filter</c> and the request's
    /// filter, so a retry of a filtered run with <c>--filter-uid</c> stays inside the selection. An explicit
    /// test also needs a filter that names it: the request's UID list, or a term that
    /// <see cref="TestSelection.Names"/> accepts. Discovery with no filter lists every test, so an IDE
    /// shows the explicit ones and can run one by its UID.
    /// </summary>
    private Func<TestDescriptor, bool> Filter(ITestExecutionFilter? filter, bool discovering)
    {
        var request = RequestFilter(filter);
        var selection = _selection;
        if (request is null && selection is null)
        {
            return discovering ? static _ => true : static test => !test.IsExplicit;
        }

        return test =>
            (selection is null || selection.Matches(test)) &&
            (request is null || request(test)) &&
            (!test.IsExplicit || request is not null || selection!.Names(test));
    }

    /// <summary>
    /// The tests a request's filter selects. <c>--filter-uid</c> and the IDEs send a <see cref="TestNodeUidListFilter"/>.
    /// The other MTP 3 filters are experimental (TPEXP), and docs/design/tests.md rules them out. The ID
    /// of a row also selects the failed node of its method's data sources, so a retry of that row in a
    /// process where the source fails reports the failure and runs no other row. Null when the request
    /// has no filter.
    /// </summary>
    private static Func<TestDescriptor, bool>? RequestFilter(ITestExecutionFilter? filter)
    {
        switch (filter)
        {
            case null or NopFilter:
                return null;
            case TestNodeUidListFilter list:
                var uids = list.TestNodeUids.Select(uid => uid.Value).ToHashSet(StringComparer.Ordinal);
                return test => uids.Contains(test.Uid) || (test.SourceFailure is not null && uids.Any(uid => uid.StartsWith(test.Uid + "#", StringComparison.Ordinal)));
            default:
                throw new NotSupportedException(
                    $"VerificationGlue.Tests does not support the {filter.GetType().Name} filter. Select tests with --filter-uid.");
        }
    }
}

/// <summary>
/// What <c>--vg-filter</c> and <c>--filter</c> select. <see cref="Matches"/> is true for a test that every
/// given filter matches. <see cref="Names"/> is true for a test that a filter names without a wildcard,
/// which an explicit test needs as well.
/// </summary>
internal sealed record TestSelection(Func<TestDescriptor, bool> Matches, Func<TestDescriptor, bool> Names);

/// <summary>Tells the TRX extension that test nodes carry TRX properties once it enables them.</summary>
internal sealed class TrxCapability : ITrxReportCapability
{
    public bool IsEnabled { get; private set; }

    public bool IsSupported => true;

    public void Enable() => IsEnabled = true;
}

internal sealed class TestFrameworkCapabilities(TrxCapability trx) : ITestFrameworkCapabilities
{
    public IReadOnlyCollection<ITestFrameworkCapability> Capabilities { get; } = [trx];
}
