using System.Threading;

namespace VerificationGlue.Mocks;

/// <summary>
/// The state that links one setup or verification statement together, such as
/// <c>calc.Add(1, 2).Returns(3)</c>. It is an immutable value in an <see cref="AsyncLocal{T}"/>,
/// replaced on every change, so it flows across <c>await</c>, a child task starts with its parent's
/// state, and a child's changes do not reach its parent.
/// </summary>
internal static class MockContext
{
    private static readonly AsyncLocal<State?> s_state = new();

    private static State Current => s_state.Value ?? State.Empty;

    /// <summary>Queues a matcher for the next mock call in this flow.</summary>
    public static void Enqueue(IArgMatcher matcher)
    {
        var current = Current;
        var matchers = new IArgMatcher[current.Matchers.Length + 1];
        current.Matchers.CopyTo(matchers, 0);
        matchers[^1] = matcher;
        s_state.Value = current with { Matchers = matchers };
    }

    public static IArgMatcher[] TakeMatchers()
    {
        var current = Current;
        if (current.Matchers.Length == 0)
        {
            return current.Matchers;
        }

        s_state.Value = current with { Matchers = [] };
        return current.Matchers;
    }

    /// <param name="adapter">The mock that received the call.</param>
    /// <param name="record">The call.</param>
    /// <param name="spec">The spec a setup of the call uses.</param>
    /// <param name="setup">The setup the call itself made, such as one with <c>Arg.Do</c>, which a <c>Returns</c> after it joins.</param>
    public static void SetLastCall(MockAdapter adapter, CallRecord record, CallSpec spec, SetupRecord? setup = null) =>
        s_state.Value = Current with { Last = new LastCall(adapter, record, spec, setup) };

    public static LastCall? TakeLastCall()
    {
        var current = Current;
        if (current.Last is null)
        {
            return null;
        }

        s_state.Value = current with { Last = null };
        return current.Last;
    }

    /// <summary>Makes the next call on <paramref name="adapter"/> in this flow a check against its recorded calls.</summary>
    public static void SetPendingCheck(MockAdapter adapter, int min, int max, bool anyArguments) =>
        s_state.Value = Current with { Pending = new Pending(adapter, PendingKind.Check, min, max, anyArguments) };

    /// <summary>Makes the next call on <paramref name="adapter"/> in this flow a capture for <c>When</c>.</summary>
    public static void BeginCapture(MockAdapter adapter) =>
        s_state.Value = Current with { Pending = new Pending(adapter, PendingKind.Capture, 0, 0, false), Captured = null };

    /// <summary>The pending check or capture, when it belongs to <paramref name="adapter"/>.</summary>
    public static Pending? TakePending(MockAdapter adapter)
    {
        var current = Current;
        if (current.Pending is not { } pending || !ReferenceEquals(pending.Adapter, adapter))
        {
            return null;
        }

        s_state.Value = current with { Pending = null };
        return pending;
    }

    public static void SetCaptured(CallSpec spec) => s_state.Value = Current with { Captured = spec };

    /// <summary>Ends a capture and returns the call it saw, or null when the action made no call on the mock.</summary>
    public static CallSpec? EndCapture(MockAdapter adapter)
    {
        var current = Current;
        var captured = current.Captured;
        var pending = current.Pending is { Kind: PendingKind.Capture } open && ReferenceEquals(open.Adapter, adapter) ? null : current.Pending;
        s_state.Value = current with { Pending = pending, Captured = null };
        return captured;
    }

    /// <summary>
    /// Makes each mock call in this flow, and in the child tasks it starts, an expected call of
    /// <c>Received.InOrder</c> until <see cref="EndInOrder"/>. Returns the list those calls go to.
    /// </summary>
    public static InOrderCalls BeginInOrder()
    {
        var calls = new InOrderCalls();
        s_state.Value = Current with { InOrder = calls };
        return calls;
    }

    public static void EndInOrder() => s_state.Value = Current with { InOrder = null };

    /// <summary>The expected calls of the <c>Received.InOrder</c> block this flow is in, or null.</summary>
    public static InOrderCalls? InOrder => Current.InOrder;

    /// <summary>
    /// True when the next call on <paramref name="adapter"/> in this flow is one the code makes: no
    /// matchers wait, no check or capture on the adapter waits, no raise waits, and the flow is outside
    /// a <c>Received.InOrder</c> block or the call reads a property.
    /// </summary>
    public static bool IsPlainCall(MockAdapter adapter, string memberName)
    {
        var current = Current;
        return current.Matchers.Length == 0 &&
            current.Raise is null &&
            (current.Pending is null || !ReferenceEquals(current.Pending.Adapter, adapter)) &&
            (current.InOrder is null || MockAdapter.IsGetter(memberName));
    }

    /// <summary>Drops the queued matchers, the last call, the pending check or capture and the pending raise of this flow, after a misuse failure.</summary>
    public static void Clear() => s_state.Value = null;

    public static void SetPendingRaise(object?[] arguments) => s_state.Value = Current with { Raise = arguments };

    public static object?[]? TakePendingRaise()
    {
        var current = Current;
        if (current.Raise is null)
        {
            return null;
        }

        s_state.Value = current with { Raise = null };
        return current.Raise;
    }

    internal enum PendingKind
    {
        Check,
        Capture,
    }

    internal sealed record LastCall(MockAdapter Adapter, CallRecord Record, CallSpec Spec, SetupRecord? Setup);

    internal sealed record Pending(MockAdapter Adapter, PendingKind Kind, int Min, int Max, bool AnyArguments);

    private sealed record State(IArgMatcher[] Matchers, LastCall? Last, Pending? Pending, CallSpec? Captured, object?[]? Raise, InOrderCalls? InOrder)
    {
        public static readonly State Empty = new([], null, null, null, null, null);
    }
}
