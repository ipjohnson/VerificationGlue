using System;
using System.Collections.Generic;
using System.ComponentModel;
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
        var context = TestContext.Current ?? throw NoTest($"Track({expression})");
        context.Tracker.Add(value, expression ?? "value", line);
        return value;
    }

    /// <summary>
    /// Writes <paramref name="value"/> as JSON now, keeps it in the running test as the capture of <typeparamref name="T"/>,
    /// and returns it. A later <see cref="DiffValue{T}"/> compares with it. Capturing <typeparamref name="T"/> again
    /// replaces the capture. The record's <c>history</c> section shows each path whose value changed, with its value
    /// at the capture and at each <see cref="DiffValue{T}"/>.
    /// </summary>
    /// <typeparam name="T">The type the capture is kept under. The registration generator writes a JSON writer for it.</typeparam>
    /// <param name="value">The value to capture.</param>
    /// <param name="_">Leave it out. It keeps a string key from binding to <paramref name="file"/>.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <returns><paramref name="value"/>.</returns>
    /// <exception cref="InvalidOperationException">No test is running on this flow.</exception>
    public static T CaptureValue<T>(
        T value,
        CallSite _ = default,
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0) =>
        Capture(CaptureKey.Of<T>(), value, line);

    /// <summary>
    /// Writes <paramref name="value"/> as JSON now, keeps it in the running test as the capture of <typeparamref name="T"/>
    /// under <paramref name="key"/>, and returns it. Captures under two keys do not mix.
    /// </summary>
    /// <typeparam name="T">The type the capture is kept under. The registration generator writes a JSON writer for it.</typeparam>
    /// <typeparam name="TKey">The type of the key, which is part of the key.</typeparam>
    /// <param name="value">The value to capture.</param>
    /// <param name="key">The key the capture is kept under, such as <c>"before"</c>.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <returns><paramref name="value"/>.</returns>
    /// <exception cref="InvalidOperationException">No test is running on this flow.</exception>
    public static T CaptureValue<T, TKey>(
        T value,
        TKey key,
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0)
        where TKey : notnull =>
        Capture(CaptureKey.Of<T, TKey>(key), value, line);

    /// <summary>
    /// Writes <paramref name="value"/> as JSON now and compares it, path by path, with the capture of <typeparamref name="T"/>.
    /// The capture stays as it was, so each call compares with it. The record's <c>history</c> section shows the
    /// value of each changed path at this call.
    /// </summary>
    /// <typeparam name="T">The type the capture is kept under.</typeparam>
    /// <param name="value">The value to compare with the capture.</param>
    /// <param name="_">Leave it out. It keeps a string key from binding to <paramref name="file"/>.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <returns>One change for each path whose value differs, in the order the paths were written. Empty when nothing changed.</returns>
    /// <exception cref="InvalidOperationException">No test is running on this flow, or the test has no capture of <typeparamref name="T"/>.</exception>
    public static IReadOnlyList<ValueChange> DiffValue<T>(
        T value,
        CallSite _ = default,
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0) =>
        Diff(CaptureKey.Of<T>(), value, line);

    /// <summary>
    /// Writes <paramref name="value"/> as JSON now and compares it, path by path, with the capture of <typeparamref name="T"/>
    /// under <paramref name="key"/>.
    /// </summary>
    /// <typeparam name="T">The type the capture is kept under.</typeparam>
    /// <typeparam name="TKey">The type of the key, which is part of the key.</typeparam>
    /// <param name="value">The value to compare with the capture.</param>
    /// <param name="key">The key the capture is kept under.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <returns>One change for each path whose value differs, in the order the paths were written. Empty when nothing changed.</returns>
    /// <exception cref="InvalidOperationException">No test is running on this flow, or the test has no capture of <typeparamref name="T"/> under <paramref name="key"/>.</exception>
    public static IReadOnlyList<ValueChange> DiffValue<T, TKey>(
        T value,
        TKey key,
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0)
        where TKey : notnull =>
        Diff(CaptureKey.Of<T, TKey>(key), value, line);

    private static T Capture<T>(CaptureKey key, T value, int line)
    {
        var context = TestContext.Current ?? throw NoTest(key.Call("CaptureValue"));
        context.Tracker.Capture(key, value, line);
        return value;
    }

    private static IReadOnlyList<ValueChange> Diff<T>(CaptureKey key, T value, int line)
    {
        var context = TestContext.Current ?? throw NoTest(key.Call("DiffValue"));
        return context.Tracker.Diff(key, value, line);
    }

    private static InvalidOperationException NoTest(string call) =>
        new($"{call} adds to the record of the running test, and no test is running on this flow. Call it from a [VerifyTest] method or code that the test runs.");
}

/// <summary>
/// The type of a parameter of the unkeyed <c>CaptureValue</c> and <c>DiffValue</c> that a test leaves out. A string
/// key cannot convert to it, so <c>CaptureValue(order, "before")</c> binds to the keyed overload and not to the
/// caller file of the unkeyed one.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public readonly struct CallSite
{
}
