using System.ComponentModel;
using System.Threading;

namespace VerificationGlue.Mocks;

/// <summary>
/// Hears each run of a call check, whether it passes or fails. A runner can set one for each test.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface ICallCheckListener
{
    /// <summary>A call check, such as <c>Received()</c> or <c>Received.InOrder</c>, ran.</summary>
    void CallCheckRan();
}

/// <summary>
/// The hook that call checks report each run to. A runner sets <see cref="Listener"/> on the async flow of
/// a test. With no listener, a call check costs one <see cref="AsyncLocal{T}"/> read.
/// </summary>
/// <remarks>
/// A <c>Received()</c> check reports when the call after it reaches the mock, before it compares the
/// received calls. <c>Received.InOrder</c> reports once, before it compares the calls of its block.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class CallCheckReports
{
    private static readonly AsyncLocal<ICallCheckListener?> CurrentListener = new();

    /// <summary>The listener of the current async flow, or null.</summary>
    public static ICallCheckListener? Listener
    {
        get => CurrentListener.Value;
        set => CurrentListener.Value = value;
    }

    /// <summary>Reports a call check to the listener of the current async flow.</summary>
    internal static void Ran() => CurrentListener.Value?.CallCheckRan();
}
