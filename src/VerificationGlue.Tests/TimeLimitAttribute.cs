using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Fails a test that runs for more than <see cref="Milliseconds"/>, such as <c>[TimeLimit(2_000)]</c>, and
/// the run goes on. The narrowest attribute wins: the method's, then the class's, then the assembly's.
/// <c>0</c> means no limit, so <c>[TimeLimit(0)]</c> on a method turns off the limit of its class or assembly.
/// The limit covers the test's scope, its container and its body. It does not cover the class and
/// assembly scopes, or cleanup. At the limit the runner cancels <see cref="TestContext.CancellationToken"/>,
/// waits up to 2 seconds for the test's code to stop, fails the test with a <see cref="TestTimeLimitException"/>
/// and runs each cleanup step. No limit applies while a debugger is attached.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class TimeLimitAttribute : Attribute
{
    /// <param name="milliseconds">The limit in milliseconds, or 0 for no limit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="milliseconds"/> is negative.</exception>
    public TimeLimitAttribute(int milliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
        Milliseconds = milliseconds;
    }

    /// <summary>The limit in milliseconds, or 0 for no limit.</summary>
    public int Milliseconds { get; }
}

/// <summary>
/// A test ran past its time limit. The runner records it as the test's first failure, and publishes the
/// test as timed out. The innermost <c>next</c> of an <see cref="ITestMiddleware"/> throws it at the limit.
/// </summary>
public sealed class TestTimeLimitException : Exception
{
    internal TestTimeLimitException(TimeSpan limit, string source, bool stillRunning)
        : base(Compose(limit, source, stillRunning))
    {
        Limit = limit;
        IsStillRunning = stillRunning;
    }

    /// <summary>The time limit the test ran past.</summary>
    public TimeSpan Limit { get; }

    /// <summary>True when the test's code did not stop within 2 seconds of the limit, so it is still running.</summary>
    public bool IsStillRunning { get; }

    private static string Compose(TimeSpan limit, string source, bool stillRunning)
    {
        var text = $"The test ran past its time limit of {(long)limit.TotalMilliseconds} ms, set by [TimeLimit] on {source}.";
        return stillRunning
            ? text + "\n\nIts code did not stop within 2 s of the limit, so it is still running. It can change state that later tests use. " +
                "Pass TestContext.CancellationToken to the code it waits on, or run the test in a process of its own."
            : text;
    }
}
