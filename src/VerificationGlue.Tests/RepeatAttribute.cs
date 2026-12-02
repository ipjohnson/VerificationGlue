using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Runs a test <see cref="Count"/> times in all, such as <c>[Repeat(20)]</c>, to find out whether it is flaky.
/// The runner stops at the first failed attempt, and the test fails when an attempt failed. Each attempt
/// gets a new test scope, <see cref="TestContext"/>, mocks, container, middleware and test class instance.
/// The narrowest of <see cref="RetryAttribute"/> and <see cref="RepeatAttribute"/> wins: the method's, then
/// the class's, then the assembly's. <c>[Repeat(1)]</c> turns off a wider setting.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RepeatAttribute : Attribute
{
    /// <param name="count">How many times to run the test, 1 or more.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is below 1.</exception>
    public RepeatAttribute(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        Count = count;
    }

    /// <summary>How many times to run the test.</summary>
    public int Count { get; }
}
