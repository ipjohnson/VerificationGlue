using System;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Threading;

namespace VerificationGlue;

/// <summary>
/// The calls of <c>[VerifyHelper]</c> methods that the current code runs inside. Generated code
/// enters one before a call and disposes it after.
/// </summary>
/// <remarks>
/// The calls flow with the async context, so a failure after an <c>await</c> in a helper still
/// names the line that called it.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public readonly struct VerifyHelperCall : IDisposable
{
    private static readonly AsyncLocal<Frame?> Current = new();

    private readonly Frame? _previous;

    private VerifyHelperCall(Frame? previous)
    {
        _previous = previous;
    }

    /// <summary>Records a call of a helper at <paramref name="file"/> and <paramref name="line"/> until the result is disposed.</summary>
    /// <param name="file">The file of the call.</param>
    /// <param name="line">The line of the call.</param>
    public static VerifyHelperCall Enter(string file, int line)
    {
        var previous = Current.Value;
        Current.Value = new Frame(file, line, previous);
        return new VerifyHelperCall(previous);
    }

    /// <summary>
    /// Runs <paramref name="helper"/>, the helper call of an expression whose value is used, and
    /// disposes <paramref name="call"/> when it returns or throws.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="call">The call that <see cref="Enter"/> returned.</param>
    /// <param name="helper">The helper call.</param>
    public static T Run<T>(VerifyHelperCall call, Func<T> helper)
    {
        try
        {
            return helper();
        }
        finally
        {
            call.Dispose();
        }
    }

    /// <summary>Ends the call, so a later failure no longer names its line.</summary>
    public void Dispose() => Current.Value = _previous;

    /// <summary>Appends a <c>called from</c> line for each call that the current code runs inside, the innermost first.</summary>
    internal static void AppendCallers(StringBuilder text)
    {
        for (var frame = Current.Value; frame is not null; frame = frame.Caller)
        {
            text.Append("\n  called from ").Append(frame.File).Append(':').Append(frame.Line.ToString(CultureInfo.InvariantCulture));
        }
    }

    private sealed class Frame
    {
        public Frame(string file, int line, Frame? caller)
        {
            File = file;
            Line = line;
            Caller = caller;
        }

        public string File { get; }

        public int Line { get; }

        public Frame? Caller { get; }
    }
}
