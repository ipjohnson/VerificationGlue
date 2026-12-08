using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// The time limit of one test, as docs/design/time-limits-and-attempts.md gives it. The clock starts when
/// the runner creates the test scope. It stops while the test waits for a class or assembly container, and
/// when the body returns or throws. At the limit it cancels <see cref="Token"/>, which is also cancelled
/// when the run is.
/// </summary>
internal sealed class TestTimeLimit : IDisposable
{
    /// <summary>How long the runner waits for the timed code to stop after the limit.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(2);

    private readonly CancellationTokenSource _limit = new();
    private readonly CancellationTokenSource _token;
    private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Stopwatch _clock = new();
    private readonly object _gate = new();
    private readonly string _source;
    private bool _stopped;
    private TestTimeLimitException? _failure;
    private Stopwatch? _cleanup;

    public TestTimeLimit(TimeSpan limit, string source, CancellationToken run)
    {
        Limit = limit;
        _source = source;
        _token = CancellationTokenSource.CreateLinkedTokenSource(run, _limit.Token);
        _limit.Token.Register(() => _reached.TrySetResult());
        _clock.Start();
        _limit.CancelAfter(limit);
    }

    public TimeSpan Limit { get; }

    /// <summary>The test's token: cancelled at the limit or when the run is cancelled.</summary>
    public CancellationToken Token => _token.Token;

    /// <summary>Completes when the limit passes.</summary>
    public Task Reached => _reached.Task;

    /// <summary>True when the limit passed before the clock stopped.</summary>
    public bool IsReached => _limit.IsCancellationRequested;

    /// <summary>How long each cleanup step may run after a timeout: the larger of the limit and <see cref="Grace"/>.</summary>
    public TimeSpan CleanupLimit => Limit > Grace ? Limit : Grace;

    /// <summary>
    /// True in a child process, which ends when its test ends. Code left running after the limit then ends
    /// with the process, so the timeout does not say it is still running, and every cleanup step after the
    /// timeout shares one window of <see cref="CleanupLimit"/>.
    /// </summary>
    public bool EndsWithProcess { get; init; }

    /// <summary>How long the next cleanup step may run: <see cref="CleanupLimit"/>, or in a child process what is left of the one window.</summary>
    private TimeSpan CleanupWindow()
    {
        if (!EndsWithProcess)
        {
            return CleanupLimit;
        }

        lock (_gate)
        {
            _cleanup ??= Stopwatch.StartNew();
            var left = CleanupLimit - _cleanup.Elapsed;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>The timeout failure, once a step has recorded it.</summary>
    public TestTimeLimitException? Recorded
    {
        get
        {
            lock (_gate)
            {
                return _failure;
            }
        }
    }

    /// <summary>Stops the clock while the test waits for work that every test of its class or assembly shares.</summary>
    public void Pause()
    {
        lock (_gate)
        {
            if (!_stopped && !IsReached)
            {
                _limit.CancelAfter(Timeout.InfiniteTimeSpan);
                _clock.Stop();
            }
        }
    }

    /// <summary>Starts the clock again with the time that is left.</summary>
    public void Resume()
    {
        lock (_gate)
        {
            if (!_stopped && !IsReached && !_clock.IsRunning)
            {
                var left = Limit - _clock.Elapsed;
                _clock.Start();
                _limit.CancelAfter(left > TimeSpan.Zero ? left : TimeSpan.FromMilliseconds(1));
            }
        }
    }

    /// <summary>Stops the clock for good. A limit that already passed stays passed.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _stopped = true;
            if (!IsReached)
            {
                _limit.CancelAfter(Timeout.InfiniteTimeSpan);
            }

            _clock.Stop();
        }
    }

    /// <summary>The timeout failure. The first call decides whether it says the code is still running.</summary>
    public TestTimeLimitException Failure(bool stillRunning)
    {
        lock (_gate)
        {
            return _failure ??= new TestTimeLimitException(Limit, _source, stillRunning && !EndsWithProcess);
        }
    }

    /// <summary>True when <paramref name="failure"/> is the cancellation of the test's token after the limit.</summary>
    public bool IsCancellation(Exception failure) =>
        IsReached && failure is OperationCanceledException cancelled && cancelled.CancellationToken == Token;

    public void Dispose()
    {
        _token.Dispose();
        _limit.Dispose();
    }

    /// <summary>
    /// Runs one cleanup step. After a timeout it runs the step on the thread pool and waits for it up to
    /// <see cref="CleanupLimit"/>. A step that has not finished by then is left running in
    /// <paramref name="run"/> and fails with a <see cref="TestCleanupTimeoutException"/> that names it.
    /// </summary>
    public static async ValueTask CleanupAsync(TestTimeLimit? limit, TimedRun run, string step, Func<ValueTask> cleanup)
    {
        if (limit is not { IsReached: true })
        {
            await cleanup();
            return;
        }

        var task = Task.Run(() => cleanup().AsTask());
        if (await Task.WhenAny(task, Task.Delay(limit.CleanupWindow())) != task)
        {
            run.LeaveRunning(task);
            throw new TestCleanupTimeoutException(step, limit.CleanupLimit);
        }

        await task;
    }
}

/// <summary>A cleanup step did not finish within its limit after a test's timeout, so the runner went on.</summary>
internal sealed class TestCleanupTimeoutException(string step, TimeSpan limit)
    : Exception($"{step} did not finish within {(long)limit.TotalMilliseconds} ms after the test's time limit, so it is still running. The runner went on with the next cleanup step.");

/// <summary>
/// The state that the timed part of one test shares with the runner: what setup created, the failures
/// it recorded, and whether the body has started. Once the runner closes it, a failure that the timed
/// code records goes to <see cref="LeftRunningTasks"/>, because the test's result is already decided.
/// </summary>
internal sealed class TimedRun(TestDescriptor test, TestOutput output, TestTimeLimit? limit, LeftRunningTasks leftRunning)
{
    private readonly List<Exception> _failures = [];
    private readonly TaskCompletionSource _bodyEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<TestPoolLease> _leases = [];
    private bool _closed;
    private ITestContainer? _container;
    private volatile bool _bodyStarted;
    private volatile bool _stillRunning;

    public TestDescriptor Test => test;

    public TestOutput Output => output;

    public TestTimeLimit? Limit => limit;

    /// <summary>The number of the attempt this run is, from 1.</summary>
    public int Attempt { get; init; } = 1;

    /// <summary>The scope that collects the check failures of this attempt.</summary>
    public required VerifyScope VerifyScope { get; init; }

    public TestScope? Scope { get; set; }

    public TestContext? Context { get; set; }

    /// <summary>The checks that the test method of this attempt ran.</summary>
    public CheckCounter Checks { get; } = new();

    /// <summary>The test's container, once it is built and accepted.</summary>
    public ITestContainer? Container
    {
        get
        {
            lock (_failures)
            {
                return _container;
            }
        }
    }

    /// <summary>True once the innermost <c>next</c> has started.</summary>
    public bool BodyStarted
    {
        get => _bodyStarted;
        set => _bodyStarted = value;
    }

    /// <summary>Completes when the innermost <c>next</c> has stopped waiting for the body and disposed what it created.</summary>
    public Task BodyEnded => _bodyEnded.Task;

    /// <summary>True when the runner left part of this test running.</summary>
    public bool IsStillRunning => _stillRunning;

    public void EndBody() => _bodyEnded.TrySetResult();

    /// <summary>
    /// Keeps <paramref name="container"/> for cleanup. False when the runner has already gone on to cleanup,
    /// so the caller must dispose it.
    /// </summary>
    public bool Accept(ITestContainer container)
    {
        lock (_failures)
        {
            if (_closed)
            {
                return false;
            }

            _container = container;
            return true;
        }
    }

    /// <summary>
    /// Keeps <paramref name="lease"/> for cleanup. False when the runner has already gone on to cleanup, so
    /// the caller must return it.
    /// </summary>
    public bool Accept(TestPoolLease lease)
    {
        lock (_failures)
        {
            if (_closed)
            {
                return false;
            }

            _leases.Add(lease);
            return true;
        }
    }

    /// <summary>The pool instances that the test took and the runner must return.</summary>
    public IReadOnlyList<TestPoolLease> Leases
    {
        get
        {
            lock (_failures)
            {
                return [.. _leases];
            }
        }
    }

    public bool Contains(Exception failure)
    {
        lock (_failures)
        {
            return _failures.Contains(failure);
        }
    }

    public void Add(Exception failure)
    {
        lock (_failures)
        {
            if (!_closed)
            {
                _failures.Add(failure);
                return;
            }
        }

        if (limit is null || (failure != limit.Recorded && !limit.IsCancellation(failure)))
        {
            leftRunning.Report(test.Uid, failure);
        }
    }

    /// <summary>Hands <paramref name="task"/> to <see cref="LeftRunningTasks"/>, which reports how it ends.</summary>
    public void LeaveRunning(Task task)
    {
        _stillRunning = true;
        leftRunning.Add(test.Uid, task, limit);
    }

    /// <summary>Returns the failures so far. Later failures go to <see cref="LeftRunningTasks"/>.</summary>
    public IReadOnlyList<Exception> Close()
    {
        lock (_failures)
        {
            _closed = true;
            return [.. _failures];
        }
    }
}

/// <summary>
/// The tasks that the runner left running after a test's time limit. A failure from one of them is written
/// to the output device under the test's ID, because the test's result is already published.
/// </summary>
internal sealed class LeftRunningTasks
{
    private readonly List<(string Uid, Task Task)> _tasks = [];

    /// <summary>Writes a failure that came after a test's result was published.</summary>
    public Action<string, Exception>? OnFailure { get; set; }

    public void Add(string uid, Task task, TestTimeLimit? limit)
    {
        lock (_tasks)
        {
            _tasks.Add((uid, task));
        }

        _ = task.ContinueWith(
            ended =>
            {
                foreach (var failure in ended.Exception?.InnerExceptions ?? Enumerable.Empty<Exception>())
                {
                    if (limit?.IsCancellation(failure) != true)
                    {
                        Report(uid, failure);
                    }
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    public void Report(string uid, Exception failure) => OnFailure?.Invoke(uid, failure);

    /// <summary>The IDs of the tests whose left tasks have not ended, in the order they were left.</summary>
    public IReadOnlyList<string> StillRunning()
    {
        lock (_tasks)
        {
            return _tasks.Where(entry => !entry.Task.IsCompleted).Select(entry => entry.Uid).Distinct(StringComparer.Ordinal).ToArray();
        }
    }
}
