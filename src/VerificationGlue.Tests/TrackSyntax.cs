using System;
using System.Runtime.CompilerServices;

namespace VerificationGlue.Tests;

/// <summary>
/// Names a value that the failure record shows. The package's targets import this class with a global
/// <c>using static</c>, so a test calls <c>Track(order)</c> with no <c>using</c>.
/// </summary>
public static class TrackSyntax
{
    /// <summary>
    /// Adds <paramref name="value"/> to the <c>tracked</c> section of the running test's failure record, with
    /// its source text and the line of this call, and returns it. The record writes a reference type as it is
    /// when the record is built, and a value type as it was at this call.
    /// </summary>
    /// <typeparam name="T">The type of the value. The registration generator writes a JSON writer for it.</typeparam>
    /// <param name="value">The value to show.</param>
    /// <param name="expression">The source text of <paramref name="value"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <returns><paramref name="value"/>.</returns>
    /// <exception cref="InvalidOperationException">No test is running on this flow.</exception>
    public static T Track<T>(
        T value,
        [CallerArgumentExpression(nameof(value))] string? expression = null,
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0)
    {
        Running("Track", expression).Tracker.Add(value, expression ?? "value", line, fully: false);
        return value;
    }

    /// <summary>
    /// Does what <see cref="Track{T}"/> does, and also writes the value at this call and after each of our checks
    /// that runs on the test's flow. The record's <c>history</c> section shows each path whose value changed.
    /// Each check writes each of these values, so use it for the values whose changes you need.
    /// </summary>
    /// <inheritdoc cref="Track{T}"/>
    public static T TrackFully<T>(
        T value,
        [CallerArgumentExpression(nameof(value))] string? expression = null,
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0)
    {
        Running("TrackFully", expression).Tracker.Add(value, expression ?? "value", line, fully: true);
        return value;
    }

    private static TestContext Running(string method, string? expression) =>
        TestContext.Current ?? throw new InvalidOperationException(
            $"{method}({expression}) adds to the record of the running test, and no test is running on this flow. Call it from a [VerifyTest] method or code that the test runs.");
}
