using System.ComponentModel;
using System.Threading;

namespace VerificationGlue;

/// <summary>
/// Hears each run of one of our checks, whether it passes or fails. <c>VerificationGlue.Tests</c> sets one
/// for each test, so <c>TrackFully</c> can take a snapshot after each check.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface ICheckListener
{
    /// <summary>A check ran at <paramref name="line"/> of <paramref name="file"/>.</summary>
    /// <param name="file">The file of the check as the compiler gave it, or null.</param>
    /// <param name="line">The line of the check, or 0 when it has no file.</param>
    void CheckRan(string? file, int line);
}

/// <summary>
/// The hook that our checks report each run to. A runner sets <see cref="Listener"/> on the async flow of a
/// test. With no listener, a check costs one <see cref="AsyncLocal{T}"/> read.
/// </summary>
/// <remarks>
/// A fluent check reports when <c>Should()</c> is called, because the checks after it only read the subject.
/// A check that runs code, such as <c>Throws</c> or <c>Should().Throw()</c>, reports after the code ran.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class CheckReports
{
    private static readonly AsyncLocal<ICheckListener?> CurrentListener = new();

    /// <summary>The listener of the current async flow, or null.</summary>
    public static ICheckListener? Listener
    {
        get => CurrentListener.Value;
        set => CurrentListener.Value = value;
    }

    /// <summary>Reports a check at <paramref name="line"/> of <paramref name="file"/> to the listener of the current async flow.</summary>
    internal static void Ran(string? file, int line)
    {
        if (CurrentListener.Value is { } listener)
        {
            listener.CheckRan(string.IsNullOrEmpty(file) ? null : file, line);
        }
    }
}
