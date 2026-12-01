using System;
using System.Threading.Tasks;

namespace VerificationGlue.Mocks;

/// <summary>
/// The setup of a member that returns <typeparamref name="TResult"/>, from a typed <c>Setup()</c>
/// member such as <c>calc.Setup().Add(1, Arg&lt;int&gt;.Any())</c>.
/// </summary>
/// <typeparam name="TResult">The member's return type.</typeparam>
public sealed class MockSetup<TResult>
{
    private readonly MockAdapter _adapter;
    private readonly CallSpec _spec;
    private SetupRecord? _setup;

    internal MockSetup(MockAdapter adapter, CallSpec spec)
    {
        _adapter = adapter;
        _spec = spec;
        if (spec.HasActions)
        {
            _setup = adapter.AddSetup(spec);
        }
    }

    /// <summary>Makes each matching call return <paramref name="value"/>.</summary>
    public ConfiguredCall Returns(TResult value) => Respond(_ => value);

    /// <summary>Makes the matching calls return each value in turn, repeating the last.</summary>
    public ConfiguredCall Returns(TResult first, params TResult[] then) => Respond(Responses.Sequence(first, then));

    /// <summary>Makes each matching call return the result of <paramref name="factory"/>, which can also set <c>out</c> and <c>ref</c> arguments.</summary>
    public ConfiguredCall Returns(Func<CallInfo, TResult> factory) => Respond(info => factory(info));

    /// <summary>Makes each matching call throw <paramref name="exception"/>.</summary>
    public ConfiguredCall Throws(Exception exception) => Respond(_ => throw exception);

    /// <summary>Runs <paramref name="callback"/> on each matching call, before the call returns.</summary>
    /// <returns>This setup, so a response can follow.</returns>
    public MockSetup<TResult> Does(Action<CallInfo> callback)
    {
        _setup ??= _adapter.AddSetup(_spec);
        _adapter.AddCallback(_spec, callback);
        return this;
    }

    /// <summary>Lets this setup match no call without failing the test.</summary>
    /// <returns>This setup, so a response can follow.</returns>
    public MockSetup<TResult> AllowUnused()
    {
        (_setup ??= _adapter.AddSetup(_spec)).Allowed = true;
        return this;
    }

    private ConfiguredCall Respond(Func<CallInfo, object?> response)
    {
        _setup ??= _adapter.AddSetup(_spec);
        _adapter.AddResponse(_spec, response);
        return new ConfiguredCall(_setup);
    }
}

/// <summary>The setup of a member that returns <c>void</c>, from a typed <c>Setup()</c> member such as <c>calc.Setup().Reset()</c>.</summary>
public sealed class MockSetup
{
    private readonly MockAdapter _adapter;
    private readonly CallSpec _spec;
    private SetupRecord? _setup;

    internal MockSetup(MockAdapter adapter, CallSpec spec)
    {
        _adapter = adapter;
        _spec = spec;
        if (spec.HasActions)
        {
            _setup = adapter.AddSetup(spec);
        }
    }

    /// <summary>Makes each matching call throw <paramref name="exception"/>.</summary>
    public ConfiguredCall Throws(Exception exception)
    {
        _setup ??= _adapter.AddSetup(_spec);
        _adapter.AddResponse(_spec, _ => throw exception);
        return new ConfiguredCall(_setup);
    }

    /// <summary>Runs <paramref name="callback"/> on each matching call, before the call returns.</summary>
    /// <returns>This setup.</returns>
    public MockSetup Does(Action<CallInfo> callback)
    {
        _setup ??= _adapter.AddSetup(_spec);
        _adapter.AddCallback(_spec, callback);
        return this;
    }

    /// <summary>Lets this setup match no call without failing the test.</summary>
    /// <returns>This setup.</returns>
    public MockSetup AllowUnused()
    {
        (_setup ??= _adapter.AddSetup(_spec)).Allowed = true;
        return this;
    }
}

/// <summary>Setups that wrap a value in the task an async member returns.</summary>
public static class MockSetupExtensions
{
    /// <summary>Makes each matching call return a completed task with <paramref name="value"/>.</summary>
    public static ConfiguredCall Returns<T>(this MockSetup<Task<T>> setup, T value) => setup.Returns(_ => Task.FromResult(value));

    /// <summary>Makes each matching call return a completed value task with <paramref name="value"/>.</summary>
    public static ConfiguredCall Returns<T>(this MockSetup<ValueTask<T>> setup, T value) => setup.Returns(_ => new ValueTask<T>(value));
}
