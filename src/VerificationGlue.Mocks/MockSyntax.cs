using System;
using System.Threading.Tasks;

namespace VerificationGlue.Mocks;

/// <summary>
/// NSubstitute-style setup and verification. A setup applies to the last mock call made in the
/// same async flow: <c>calc.Add(1, 2).Returns(3)</c>.
/// </summary>
public static class MockSyntax
{
    /// <summary>Makes the mock call before this one return <paramref name="value"/>.</summary>
    public static ConfiguredCall Returns<T>(this T call, T value) => Bind(_ => value);

    /// <summary>Makes the mock call before this one return each value in turn, repeating the last.</summary>
    public static ConfiguredCall Returns<T>(this T call, T first, params T[] then) => Bind(Responses.Sequence(first, then));

    /// <summary>Makes the mock call before this one return the result of <paramref name="factory"/>, which can also set <c>out</c> and <c>ref</c> arguments.</summary>
    public static ConfiguredCall Returns<T>(this T call, Func<CallInfo, T> factory) => Bind(info => factory(info));

    /// <summary>Makes the mock call before this one return a completed task with <paramref name="value"/>.</summary>
    public static ConfiguredCall Returns<T>(this Task<T> call, T value) => Bind(_ => Task.FromResult(value));

    /// <summary>Makes the mock call before this one return a completed value task with <paramref name="value"/>.</summary>
    public static ConfiguredCall Returns<T>(this ValueTask<T> call, T value) => Bind(_ => new ValueTask<T>(value));

    /// <summary>Makes the member of the mock call before this one return <paramref name="value"/> for any arguments.</summary>
    public static ConfiguredCall ReturnsForAnyArgs<T>(this T call, T value) => Bind(_ => value, anyArguments: true);

    /// <summary>Makes the member of the mock call before this one return each value in turn for any arguments, repeating the last.</summary>
    public static ConfiguredCall ReturnsForAnyArgs<T>(this T call, T first, params T[] then) => Bind(Responses.Sequence(first, then), anyArguments: true);

    /// <summary>Makes the member of the mock call before this one return the result of <paramref name="factory"/> for any arguments.</summary>
    public static ConfiguredCall ReturnsForAnyArgs<T>(this T call, Func<CallInfo, T> factory) => Bind(info => factory(info), anyArguments: true);

    /// <summary>Makes the member of the mock call before this one return a completed task with <paramref name="value"/> for any arguments.</summary>
    public static ConfiguredCall ReturnsForAnyArgs<T>(this Task<T> call, T value) => Bind(_ => Task.FromResult(value), anyArguments: true);

    /// <summary>Makes the member of the mock call before this one return a completed value task with <paramref name="value"/> for any arguments.</summary>
    public static ConfiguredCall ReturnsForAnyArgs<T>(this ValueTask<T> call, T value) => Bind(_ => new ValueTask<T>(value), anyArguments: true);

    /// <summary>Makes the mock call before this one return a span over <paramref name="items"/>. Writes to the span reach the array.</summary>
    public static ConfiguredCall Returns<T>(this Span<T> call, T[] items) => Bind(_ => items);

    /// <summary>Makes the mock call before this one return a span over the array <paramref name="factory"/> returns.</summary>
    public static ConfiguredCall Returns<T>(this Span<T> call, Func<CallInfo, T[]> factory) => Bind(info => factory(info));

    /// <summary>Makes the mock call before this one return a span over <paramref name="items"/>.</summary>
    public static ConfiguredCall Returns<T>(this ReadOnlySpan<T> call, T[] items) => Bind(_ => items);

    /// <summary>Makes the mock call before this one return a span over the array <paramref name="factory"/> returns.</summary>
    public static ConfiguredCall Returns<T>(this ReadOnlySpan<T> call, Func<CallInfo, T[]> factory) => Bind(info => factory(info));

    /// <summary>Makes the member of the mock call before this one return a span over <paramref name="items"/> for any arguments.</summary>
    public static ConfiguredCall ReturnsForAnyArgs<T>(this Span<T> call, T[] items) => Bind(_ => items, anyArguments: true);

    /// <summary>Makes the member of the mock call before this one return a span over <paramref name="items"/> for any arguments.</summary>
    public static ConfiguredCall ReturnsForAnyArgs<T>(this ReadOnlySpan<T> call, T[] items) => Bind(_ => items, anyArguments: true);

    /// <summary>Makes the mock call before this one throw <paramref name="exception"/>.</summary>
    public static ConfiguredCall Throws<T>(this T call, Exception exception) => Bind(_ => throw exception);

    /// <summary>Makes the mock call before this one throw <paramref name="exception"/>.</summary>
    public static ConfiguredCall Throws<T>(this Span<T> call, Exception exception) => Bind(_ => throw exception);

    /// <summary>Makes the mock call before this one throw <paramref name="exception"/>.</summary>
    public static ConfiguredCall Throws<T>(this ReadOnlySpan<T> call, Exception exception) => Bind(_ => throw exception);

    /// <summary>Makes the mock call before this one return a task faulted with <paramref name="exception"/>.</summary>
    public static ConfiguredCall ThrowsAsync(this Task call, Exception exception) => Bind(_ => new AsyncFault(exception));

    /// <summary>Makes the mock call before this one return a task faulted with <paramref name="exception"/>.</summary>
    public static ConfiguredCall ThrowsAsync<T>(this Task<T> call, Exception exception) => Bind(_ => new AsyncFault(exception));

    /// <summary>Makes the mock call before this one return a task faulted with a new <typeparamref name="TException"/> on each call.</summary>
    public static ConfiguredCall ThrowsAsync<TException>(this Task call)
        where TException : Exception, new() => Bind(_ => new AsyncFault(new TException()));

    /// <summary>Makes the mock call before this one return a task faulted with the exception <paramref name="createException"/> returns.</summary>
    public static ConfiguredCall ThrowsAsync(this Task call, Func<CallInfo, Exception> createException) => Bind(info => new AsyncFault(createException(info)));

    /// <summary>Makes the mock call before this one return a task faulted with the exception <paramref name="createException"/> returns.</summary>
    public static ConfiguredCall ThrowsAsync<T>(this Task<T> call, Func<CallInfo, Exception> createException) => Bind(info => new AsyncFault(createException(info)));

    /// <summary>Makes the mock call before this one return a value task faulted with <paramref name="exception"/>.</summary>
    public static ConfiguredCall ThrowsAsync(this ValueTask call, Exception exception) => Bind(_ => new AsyncFault(exception));

    /// <summary>Makes the mock call before this one return a value task faulted with <paramref name="exception"/>.</summary>
    public static ConfiguredCall ThrowsAsync<T>(this ValueTask<T> call, Exception exception) => Bind(_ => new AsyncFault(exception));

    /// <summary>Makes the mock call before this one return a value task faulted with a new <typeparamref name="TException"/> on each call.</summary>
    public static ConfiguredCall ThrowsAsync<TException>(this ValueTask call)
        where TException : Exception, new() => Bind(_ => new AsyncFault(new TException()));

    /// <summary>Makes the mock call before this one return a value task faulted with a new <typeparamref name="TException"/> on each call.</summary>
    public static ConfiguredCall ThrowsAsync<T, TException>(this ValueTask<T> call)
        where TException : Exception, new() => Bind(_ => new AsyncFault(new TException()));

    /// <summary>Makes the mock call before this one return a value task faulted with the exception <paramref name="createException"/> returns.</summary>
    public static ConfiguredCall ThrowsAsync(this ValueTask call, Func<CallInfo, Exception> createException) => Bind(info => new AsyncFault(createException(info)));

    /// <summary>Makes the mock call before this one return a value task faulted with the exception <paramref name="createException"/> returns.</summary>
    public static ConfiguredCall ThrowsAsync<T>(this ValueTask<T> call, Func<CallInfo, Exception> createException) => Bind(info => new AsyncFault(createException(info)));

    /// <summary>Makes the next call on <paramref name="mock"/> in this flow check that it was received at least once.</summary>
    public static T Received<T>(this T mock)
        where T : class => CheckNext(mock, 1, int.MaxValue);

    /// <summary>Makes the next call on <paramref name="mock"/> in this flow check that it was received exactly <paramref name="count"/> times.</summary>
    public static T Received<T>(this T mock, int count)
        where T : class
    {
        if (count < 0)
        {
            MockContext.Clear();
            throw new ArgumentOutOfRangeException(nameof(count), count, "The count cannot be negative.");
        }

        return CheckNext(mock, count, count);
    }

    /// <summary>Makes the next call on <paramref name="mock"/> in this flow check that it was never received.</summary>
    public static T DidNotReceive<T>(this T mock)
        where T : class => CheckNext(mock, 0, 0);

    /// <summary>Makes the next call on <paramref name="mock"/> in this flow check that its member was received at least once, with any arguments.</summary>
    public static T ReceivedWithAnyArgs<T>(this T mock)
        where T : class => CheckNext(mock, 1, int.MaxValue, anyArguments: true);

    /// <summary>Makes the next call on <paramref name="mock"/> in this flow check that its member was received exactly <paramref name="count"/> times, with any arguments.</summary>
    public static T ReceivedWithAnyArgs<T>(this T mock, int count)
        where T : class
    {
        if (count < 0)
        {
            MockContext.Clear();
            throw new ArgumentOutOfRangeException(nameof(count), count, "The count cannot be negative.");
        }

        return CheckNext(mock, count, count, anyArguments: true);
    }

    /// <summary>Makes the next call on <paramref name="mock"/> in this flow check that its member was never received, with any arguments.</summary>
    public static T DidNotReceiveWithAnyArgs<T>(this T mock)
        where T : class => CheckNext(mock, 0, 0, anyArguments: true);

    /// <summary>
    /// Forgets the calls <paramref name="mock"/> received, so <c>Received</c>, <c>DidNotReceive</c>
    /// and <c>Calls()</c> see only the calls made after this one. Every setup still answers.
    /// </summary>
    public static void ClearReceivedCalls<T>(this T mock)
        where T : class => AdapterOf(mock).ClearReceivedCalls();

    /// <summary>Selects the call <paramref name="call"/> makes on <paramref name="mock"/>, for a callback added with <see cref="WhenCall.Do"/>.</summary>
    public static WhenCall When<T>(this T mock, Action<T> call)
        where T : class
    {
        var adapter = AdapterOf(mock);
        MockContext.BeginCapture(adapter);
        CallSpec? spec;
        try
        {
            call(mock);
        }
        finally
        {
            spec = MockContext.EndCapture(adapter);
        }

        if (spec is null)
        {
            throw Misuse(new MockSetupException("When(...) did not call a member of the mock it was given."));
        }

        return new WhenCall(adapter, spec);
    }

    private static ConfiguredCall Bind(Func<CallInfo, object?> response, bool anyArguments = false)
    {
        var last = MockContext.TakeLastCall() ?? throw Misuse(new MockSetupException(
            "Returns or Throws was called, but no mock call came before it in this async flow. " +
            "Call it directly on a mock call, such as calc.Add(1, 2).Returns(3)."));
        var spec = anyArguments ? last.Spec.ForAnyArguments() : last.Spec;
        var setup = !anyArguments && last.Setup is { } made ? made : last.Adapter.AddSetup(spec);
        last.Adapter.BindResponse(last.Record, spec, response);
        return new ConfiguredCall(setup);
    }

    /// <summary>Clears the flow's pending state, so the next mock operation starts from nothing, and returns <paramref name="exception"/> to throw.</summary>
    private static Exception Misuse(Exception exception)
    {
        MockContext.Clear();
        return exception;
    }

    private static T CheckNext<T>(T mock, int min, int max, bool anyArguments = false)
        where T : class
    {
        MockContext.SetPendingCheck(AdapterOf(mock), min, max, anyArguments);
        return mock;
    }

    private static MockAdapter AdapterOf(object mock) =>
        MockAdapter.Find(mock) ?? throw Misuse(MockAdapter.NotAMock(mock));
}

/// <summary>
/// The response of a <c>ThrowsAsync</c> setup. The adapter returns a task of the member's own return
/// type, faulted with <see cref="Exception"/>, so a setup made through a non-generic <see cref="Task"/>
/// receiver also fits a <see cref="Task{TResult}"/> member.
/// </summary>
internal sealed class AsyncFault(Exception exception)
{
    public Exception Exception { get; } = exception;
}

/// <summary>A call selected with <see cref="MockSyntax.When{T}"/>.</summary>
public sealed class WhenCall
{
    private readonly MockAdapter _adapter;
    private readonly CallSpec _spec;
    private SetupRecord? _setup;

    internal WhenCall(MockAdapter adapter, CallSpec spec)
    {
        _adapter = adapter;
        _spec = spec;
        if (spec.HasActions)
        {
            _setup = adapter.AddSetup(spec);
            adapter.AddArgumentActions(spec);
        }
    }

    /// <summary>Runs <paramref name="callback"/> on each matching call, before the call returns.</summary>
    public ConfiguredCall Do(Action<CallInfo> callback) => Add(callback);

    /// <summary>Makes each matching call throw <paramref name="exception"/>.</summary>
    public ConfiguredCall Throw(Exception exception) => Add(_ => throw exception);

    private ConfiguredCall Add(Action<CallInfo> callback)
    {
        _setup ??= _adapter.AddSetup(_spec);
        _adapter.AddCallback(_spec, callback);
        return new ConfiguredCall(_setup);
    }
}
