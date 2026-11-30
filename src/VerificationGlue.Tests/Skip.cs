using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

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

    /// <summary>Skips the running test when the condition <typeparamref name="T"/> answers true.</summary>
    /// <typeparam name="T">The condition.</typeparam>
    /// <param name="reason">Why the test is skipped, or null for the condition's <see cref="ISkipCondition.Description"/>.</param>
    /// <exception cref="SkipException">When the condition answers true.</exception>
    /// <exception cref="InvalidOperationException">When no test is running on this flow.</exception>
    public static void When<T>(string? reason = null)
        where T : ISkipCondition, new()
    {
        var context = Running(nameof(When));
        ISkipCondition condition = new T();
        if (condition.Skip(context))
        {
            Test(reason ?? condition.Description(context));
        }
    }

    /// <summary>Skips the running test when the condition <typeparamref name="T"/> answers false.</summary>
    /// <typeparam name="T">The condition the test needs.</typeparam>
    /// <param name="reason">Why the test is skipped, or null for a sentence that names <typeparamref name="T"/>.</param>
    /// <exception cref="SkipException">When the condition answers false.</exception>
    /// <exception cref="InvalidOperationException">When no test is running on this flow.</exception>
    public static void Unless<T>(string? reason = null)
        where T : ISkipCondition, new()
    {
        var context = Running(nameof(Unless));
        ISkipCondition condition = new T();
        if (!condition.Skip(context))
        {
            Test(reason ?? IsFalse(typeof(T)));
        }
    }

    /// <summary>Skips the running test when the condition <typeparamref name="T"/> answers true.</summary>
    /// <typeparam name="T">The condition.</typeparam>
    /// <param name="reason">Why the test is skipped, or null for the condition's <see cref="IAsyncSkipCondition.Description"/>.</param>
    /// <exception cref="SkipException">When the condition answers true.</exception>
    /// <exception cref="InvalidOperationException">When no test is running on this flow.</exception>
    public static async ValueTask WhenAsync<T>(string? reason = null)
        where T : IAsyncSkipCondition, new()
    {
        var context = Running(nameof(WhenAsync));
        IAsyncSkipCondition condition = new T();
        if (await condition.SkipAsync(context))
        {
            Test(reason ?? condition.Description(context));
        }
    }

    /// <summary>Skips the running test when the condition <typeparamref name="T"/> answers false.</summary>
    /// <typeparam name="T">The condition the test needs.</typeparam>
    /// <param name="reason">Why the test is skipped, or null for a sentence that names <typeparamref name="T"/>.</param>
    /// <exception cref="SkipException">When the condition answers false.</exception>
    /// <exception cref="InvalidOperationException">When no test is running on this flow.</exception>
    public static async ValueTask UnlessAsync<T>(string? reason = null)
        where T : IAsyncSkipCondition, new()
    {
        var context = Running(nameof(UnlessAsync));
        IAsyncSkipCondition condition = new T();
        if (!await condition.SkipAsync(context))
        {
            Test(reason ?? IsFalse(typeof(T)));
        }
    }

    /// <summary>The reason of a negated condition without one: a sentence that names the condition.</summary>
    internal static string IsFalse(Type condition) => $"Skipped because {condition.Name} is false.";

    private static TestContext Running(string method) =>
        TestContext.Current ?? throw new InvalidOperationException(
            $"Skip.{method}<T> reads TestContext.Current, and no test is running on this flow. Call it from a test, its class or code the test runs.");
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
