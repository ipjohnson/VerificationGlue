using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Runs a failed test again in the same process, up to <see cref="Count"/> more times, such as
/// <c>[Retry(2)]</c> for at most three attempts. The test passes when an attempt passes. Each attempt gets a
/// new test scope, <see cref="TestContext"/>, mocks, container, middleware and test class instance, and every
/// cleanup step of one attempt runs before the next starts. The class and assembly scopes, their containers
/// and static state are shared by every attempt. The narrowest of <see cref="RetryAttribute"/> and
/// <see cref="RepeatAttribute"/> wins: the method's, then the class's, then the assembly's. <c>[Retry(0)]</c>
/// turns off a wider setting. No other attempt starts after a skip, after a timeout whose code did not stop,
/// after the run is cancelled, or when the class or assembly scope failed.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RetryAttribute : Attribute
{
    private int _delay;

    /// <param name="count">How many more times to run a failed test. <c>0</c> runs it once.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    public RetryAttribute(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        Count = count;
    }

    /// <summary>How many more times to run a failed test.</summary>
    public int Count { get; }

    /// <summary>The milliseconds to wait after the cleanup of a failed attempt and before the next attempt starts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Delay
    {
        get => _delay;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _delay = value;
        }
    }
}
