using System;
using System.Diagnostics.CodeAnalysis;

namespace VerificationGlue.Tests;

/// <summary>
/// Stops the running test and reports it as skipped with a reason. A failure beats a skip: a check that
/// failed before the skip, another exception, or a failure while the runner disposes the test reports
/// the test as failed. Each data row is its own test, so a skip stops only its row.
/// </summary>
public static class Skip
{
    /// <summary>Skips the test when <paramref name="condition"/> is true.</summary>
    /// <param name="condition">Whether to skip.</param>
    /// <param name="reason">Why the test is skipped. The test result shows it.</param>
    /// <exception cref="SkipException">When <paramref name="condition"/> is true.</exception>
    public static void When([DoesNotReturnIf(true)] bool condition, string reason)
    {
        if (condition)
        {
            Test(reason);
        }
    }

    /// <summary>Skips the test when <paramref name="condition"/> is false.</summary>
    /// <param name="condition">Whether the test can run.</param>
    /// <param name="reason">Why the test is skipped. The test result shows it.</param>
    /// <exception cref="SkipException">When <paramref name="condition"/> is false.</exception>
    public static void Unless([DoesNotReturnIf(false)] bool condition, string reason)
    {
        if (!condition)
        {
            Test(reason);
        }
    }

    /// <summary>Skips the test.</summary>
    /// <param name="reason">Why the test is skipped. The test result shows it.</param>
    /// <exception cref="SkipException">Always.</exception>
    [DoesNotReturn]
    public static void Test(string reason) => throw new SkipException(reason);
}

/// <summary>
/// The exception that <see cref="Skip"/> throws. The runner reports a test whose only failure is this
/// exception as skipped. A middleware that catches exceptions should let this one through, so the test
/// is not reported as failed.
/// </summary>
public sealed class SkipException : Exception
{
    /// <summary>Creates the exception for a test skipped because of <paramref name="reason"/>.</summary>
    /// <param name="reason">Why the test is skipped.</param>
    public SkipException(string reason)
        : base(reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        Reason = reason;
    }

    /// <summary>Creates the exception for a test skipped because a class or assembly scope was skipped.</summary>
    /// <param name="reason">Why the test is skipped.</param>
    /// <param name="inner">The skip of the scope.</param>
    public SkipException(string reason, Exception? inner)
        : base(reason, inner)
    {
        ArgumentNullException.ThrowIfNull(reason);
        Reason = reason;
    }

    /// <summary>Why the test is skipped.</summary>
    public string Reason { get; }
}
