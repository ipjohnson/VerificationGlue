using System.Threading;
using Microsoft.Testing.Platform.Extensions.Messages;

namespace VerificationGlue.Tests;

/// <summary>
/// The output for a coding agent, from "Where the record goes" in docs/design/failure-record.md. It counts each
/// test once, by its last attempt, gives the <c>FLAKY</c> line of a test that failed and then passed, and the
/// summary line of the run. The runner publishes no superseded attempt, and publishes a failed test with its
/// record and without its stack trace or its output, so the terminal shows the record and nothing else of it.
/// </summary>
internal sealed class AgentOutput
{
    private int _failed;
    private int _flaky;
    private int _passed;
    private int _skipped;
    private int _scopes;

    /// <summary>
    /// Counts the result of <paramref name="test"/>, whose last attempt is <paramref name="outcome"/>, and returns
    /// the <c>FLAKY</c> line when the test passed on a <c>[Retry]</c> attempt after the first.
    /// </summary>
    public string? Count(TestDescriptor test, TestOutcome outcome, TestNodeStateProperty state)
    {
        switch (state)
        {
            case PassedTestNodeStateProperty when outcome.Attempt > 1 && test.Repeat == 0:
                Interlocked.Increment(ref _flaky);
                return "FLAKY   " + test.DisplayName + "  passed on attempt " + outcome.Attempt + " of " + test.MaxAttempts;
            case PassedTestNodeStateProperty:
                Interlocked.Increment(ref _passed);
                return null;
            case SkippedTestNodeStateProperty:
                Interlocked.Increment(ref _skipped);
                return null;
            default:
                Interlocked.Increment(ref _failed);
                return null;
        }
    }

    /// <summary>Counts a class or assembly scope whose disposal failed, which is not a test.</summary>
    public void CountScope() => Interlocked.Increment(ref _scopes);

    /// <summary>
    /// The summary line, such as <c>SUMMARY 4 tests: 1 failed, 1 flaky, 2 passed, 0 skipped</c>, with the count of
    /// <paramref name="noChecks"/>, the passed tests that ran no check, at its end when it is not zero.
    /// </summary>
    public string Summary(int noChecks = 0)
    {
        var total = _failed + _flaky + _passed + _skipped;
        var line = "SUMMARY " + FailureRecord.More(total, "test", "tests") + ": " + _failed + " failed, " + _flaky + " flaky, " + _passed + " passed, " + _skipped + " skipped";
        if (_scopes > 0)
        {
            line += ", " + FailureRecord.More(_scopes, "scope", "scopes") + " failed to dispose";
        }

        return noChecks == 0 ? line : line + ", " + noChecks + " ran no check";
    }

    /// <summary>The state without its exception, so the terminal prints the record and no stack trace.</summary>
    public static TestNodeStateProperty WithoutException(TestNodeStateProperty state) => state switch
    {
        TimeoutTestNodeStateProperty timeout => new TimeoutTestNodeStateProperty(timeout.Explanation ?? "") { Timeout = timeout.Timeout },
        ErrorTestNodeStateProperty error => new ErrorTestNodeStateProperty(error.Explanation ?? ""),
        FailedTestNodeStateProperty failed => new FailedTestNodeStateProperty(failed.Explanation ?? ""),
        _ => state,
    };
}
