using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VerificationGlue.Mocks;

/// <summary>
/// Records the calls of one mock and answers them. Every generated member calls its mock's adapter.
/// </summary>
/// <remarks>
/// Each <c>Call</c> method takes the generated member ID, the member name, the type arguments of a
/// generic method or null, and the arguments. Generated code writes <c>ref</c> and <c>out</c>
/// values back from the argument array after the call. An unconfigured call returns the auto-value
/// for its return type: an empty string, <c>default</c>, a completed <see cref="Task"/> or
/// <see cref="ValueTask"/> holding that value, a recursive mock from <see cref="CallMock{TResult}"/>,
/// or the empty array or collection that generated code passes to the <c>Call</c> overloads that
/// take an auto-value.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class MockAdapter
{
    internal const int ListedCallLimit = 20;

    private static long s_sequence;

    /// <summary>The call the last <see cref="Dispatch(int, string, Type[], object[], out object, out bool)"/> on this thread recorded, until its result is recorded.</summary>
    [ThreadStatic]
    private static CallRecord? t_recorded;

    private readonly string[] _parameterNames = [];
    private readonly object _gate = new();
    private readonly List<CallRecord> _calls = [];
    private readonly List<(CallSpec Spec, Func<CallInfo, object?> Response)> _responses = [];
    private readonly List<(CallSpec Spec, Action<CallInfo> Callback)> _callbacks = [];
    private readonly List<(CallSpec Spec, object? Value)> _autoValues = [];
    private readonly List<SetupRecord> _setups = [];

    /// <summary>The views a <c>Setup()</c> or <c>Calls()</c> surface of one of the mocked interfaces uses, by that interface's mock name.</summary>
    private readonly Dictionary<string, MockAdapter>? _views;

    /// <summary>The adapter a view forwards to, or null.</summary>
    private readonly MockAdapter? _root;

    /// <summary>The root's member ID for each member ID of the surface that uses this view.</summary>
    private readonly int[]? _ids;

    /// <summary>Creates the adapter for one mock.</summary>
    /// <param name="mockName">The generated mock class name, used in messages.</param>
    public MockAdapter(string mockName)
    {
        MockName = mockName;
    }

    /// <summary>Creates the adapter for one mock, with the parameter names of its members.</summary>
    /// <param name="mockName">The generated mock class name, used in messages.</param>
    /// <param name="parameterNames">At each member ID, the names of the recorded arguments joined with commas.</param>
    public MockAdapter(string mockName, string[] parameterNames)
    {
        MockName = mockName;
        _parameterNames = parameterNames;
    }

    /// <summary>Creates the adapter of a mock of several interfaces.</summary>
    /// <param name="mockName">The generated mock class name, used in messages.</param>
    /// <param name="surfaceIds">
    /// For each mocked interface, the name of its own generated mock and, at each member ID of that
    /// mock, the ID of the same member in this one. The <c>Setup()</c> and <c>Calls()</c> surfaces
    /// of the interface use the IDs of its own mock.
    /// </param>
    public MockAdapter(string mockName, IReadOnlyDictionary<string, int[]> surfaceIds)
        : this(mockName, surfaceIds, [])
    {
    }

    /// <summary>Creates the adapter of a mock of several interfaces, with the parameter names of its members.</summary>
    /// <param name="mockName">The generated mock class name, used in messages.</param>
    /// <param name="surfaceIds">The member ID map of each interface's surface, as <see cref="MockAdapter(string, IReadOnlyDictionary{string, int[]})"/> takes it.</param>
    /// <param name="parameterNames">At each member ID, the names of the recorded arguments joined with commas.</param>
    public MockAdapter(string mockName, IReadOnlyDictionary<string, int[]> surfaceIds, string[] parameterNames)
    {
        MockName = mockName;
        _parameterNames = parameterNames;
        _views = new Dictionary<string, MockAdapter>(StringComparer.Ordinal);
        foreach (var pair in surfaceIds)
        {
            _views[pair.Key] = new MockAdapter(this, pair.Value);
        }
    }

    private MockAdapter(MockAdapter root, int[] ids)
    {
        MockName = root.MockName;
        _root = root;
        _ids = ids;
    }

    private MockAdapter(string mockName, bool callsBase, string[] parameterNames)
    {
        MockName = mockName;
        CallsBase = callsBase;
        _parameterNames = parameterNames;
    }

    /// <summary>
    /// Creates the adapter of a class mock, with the options of the construction
    /// <see cref="ClassMock.BeginConstruction"/> started on this thread.
    /// </summary>
    /// <param name="mockName">The generated mock class name, used in messages.</param>
    public static MockAdapter ForClass(string mockName) => ForClass(mockName, []);

    /// <summary>Creates the adapter of a class mock, with the parameter names of its members.</summary>
    /// <param name="mockName">The generated mock class name, used in messages.</param>
    /// <param name="parameterNames">At each member ID, the names of the recorded arguments joined with commas.</param>
    public static MockAdapter ForClass(string mockName, string[] parameterNames) =>
        new(mockName, (ClassMock.TakeOptions() & MockOptions.NoBase) == 0, parameterNames);

    /// <summary>
    /// The names of the arguments that <paramref name="call"/> recorded, in order, or an empty list when
    /// the generated mock gave none, as a mock generated by an older version does.
    /// </summary>
    public IReadOnlyList<string> ParameterNames(CallRecord call)
    {
        var names = (_root ?? this)._parameterNames;
        if (call.MemberId < 0 || call.MemberId >= names.Length || names[call.MemberId].Length == 0)
        {
            return [];
        }

        var split = names[call.MemberId].Split(',');
        return split.Length == call.Arguments.Count ? split : [];
    }

    /// <summary>The generated mock class name.</summary>
    public string MockName { get; }

    /// <summary>True for a class mock that calls the base member of each virtual member no setup answers.</summary>
    public bool CallsBase { get; }

    /// <summary>The calls this mock received, in order. Calls that set up a response or made a check are not included.</summary>
    public IReadOnlyList<CallRecord> ReceivedCalls()
    {
        lock (_gate)
        {
            return _calls.ToArray();
        }
    }

    /// <summary>
    /// Forgets the calls this mock received. Later checks see only the calls made after this one.
    /// Responses, callbacks, property values and the auto-values the mock returned are kept. A setup
    /// that a forgotten call matched stays used.
    /// </summary>
    public void ClearReceivedCalls()
    {
        lock (_gate)
        {
            MarkUsedSetups();
            _calls.Clear();
        }
    }

    /// <summary>Records a setup made from <paramref name="spec"/>, with the location of the statement that made it.</summary>
    internal SetupRecord AddSetup(CallSpec spec)
    {
        var setup = new SetupRecord(spec, Interlocked.Increment(ref s_sequence), SetupLocation.Capture());
        lock (_gate)
        {
            _setups.Add(setup);
        }

        return setup;
    }

    /// <summary>
    /// The setups that no call made after them matched and that are not allowed to go unused. Adds the
    /// recursive mocks this mock returned to <paramref name="children"/>.
    /// </summary>
    internal List<SetupRecord> UnusedSetups(List<MockAdapter> children)
    {
        var unused = new List<SetupRecord>();
        lock (_gate)
        {
            MarkUsedSetups();
            foreach (var setup in _setups)
            {
                if (!setup.Used && !setup.Allowed)
                {
                    unused.Add(setup);
                }
            }

            foreach (var (_, value) in _autoValues)
            {
                if (value is IMock child)
                {
                    children.Add(child.Adapter);
                }
            }
        }

        return unused;
    }

    /// <summary>Marks each setup that a recorded call made after it matches. The caller holds <see cref="_gate"/>.</summary>
    private void MarkUsedSetups()
    {
        foreach (var setup in _setups)
        {
            if (setup.Used)
            {
                continue;
            }

            foreach (var call in _calls)
            {
                if (call.Sequence > setup.Sequence && setup.Spec.Matches(call))
                {
                    setup.Used = true;
                    break;
                }
            }
        }
    }

    /// <summary>
    /// The first step of a call to a class mock member that has a base member. Returns true, after
    /// recording the call and running its callbacks, when the generated member should call the base
    /// member: <see cref="CallsBase"/> is true, no setup answers the call, and the call is not part of a
    /// setup with <c>Arg</c> matchers, a <c>Received</c> check, a <c>When</c> capture, a raised event
    /// or the expected calls of <c>Received.InOrder</c>. Otherwise it changes nothing and returns false,
    /// and the generated member makes its usual call to the adapter.
    /// </summary>
    public bool CallBase(int memberId, string name, Type[]? typeArguments, object?[] arguments)
    {
        if (!CallsBase || !MockContext.IsPlainCall(this, name))
        {
            return false;
        }

        var call = new CallRecord(memberId, name, typeArguments ?? Type.EmptyTypes, arguments);
        lock (_gate)
        {
            if (LastResponse(call) is not null)
            {
                return false;
            }
        }

        Dispatch(memberId, name, typeArguments, arguments, out _);
        return true;
    }

    /// <summary>A call to a member that returns <c>void</c>.</summary>
    public void CallVoid(int memberId, string name, Type[]? typeArguments, object?[] arguments) =>
        Dispatch(memberId, name, typeArguments, arguments, out _);

    /// <summary>A call to a member that returns a value.</summary>
    public TResult Call<TResult>(int memberId, string name, Type[]? typeArguments, object?[] arguments) =>
        Returned(Answer<TResult>(Dispatch(memberId, name, typeArguments, arguments, out var result), result));

    /// <summary>
    /// A call to a member whose return type has a generated mock. An unconfigured call returns a
    /// mock of <typeparamref name="TResult"/>, created on the first call and returned again for the
    /// same arguments. A call that <c>Received()</c> checks returns <c>default</c>.
    /// </summary>
    public TResult CallMock<TResult>(int memberId, string name, Type[]? typeArguments, object?[] arguments)
        where TResult : class
    {
        // A callback can write to the arguments. The mock belongs to the arguments the caller passed.
        var passed = (object?[])arguments.Clone();
        if (Dispatch(memberId, name, typeArguments, arguments, out var result, out var recorded))
        {
            return Returned(result is TResult typed ? typed : default!);
        }

        return Returned(recorded && MockFactory<TResult>.Create is { } create
            ? Remembered(memberId, name, typeArguments, passed, create)
            : default!);
    }

    /// <summary>
    /// A call to a member whose return type has an empty auto-value, such as an array or a
    /// collection. An unconfigured call returns the value <paramref name="autoValue"/> creates, on
    /// the first call, and returns it again for the same arguments. A call that <c>Received()</c>
    /// checks returns <c>default</c>.
    /// </summary>
    public TResult Call<TResult>(int memberId, string name, Type[]? typeArguments, object?[] arguments, Func<TResult> autoValue)
    {
        var passed = (object?[])arguments.Clone();
        if (Dispatch(memberId, name, typeArguments, arguments, out var result, out var recorded))
        {
            return Returned(result is TResult typed ? typed : default!);
        }

        return Returned(recorded ? Remembered(memberId, name, typeArguments, passed, autoValue) : default!);
    }

    /// <summary>A call to a member that returns by reference. The reference points at a new location holding the response or the auto-value.</summary>
    public ref TResult CallRef<TResult>(int memberId, string name, Type[]? typeArguments, object?[] arguments)
    {
        var value = Returned(Answer<TResult>(Dispatch(memberId, name, typeArguments, arguments, out var result), result));
        return ref new StrongBox<TResult>(value).Value!;
    }

    /// <summary>A call to a member that returns <see cref="Task"/>.</summary>
    public Task CallTask(int memberId, string name, Type[]? typeArguments, object?[] arguments) =>
        Returned(Dispatch(memberId, name, typeArguments, arguments, out var result) switch
        {
            true when result is Task task => task,
            true when result is AsyncFault fault => Task.FromException(fault.Exception),
            _ => Task.CompletedTask,
        });

    /// <summary>A call to a member that returns <see cref="Task{TResult}"/>.</summary>
    public Task<TResult> CallTask<TResult>(int memberId, string name, Type[]? typeArguments, object?[] arguments) =>
        Returned(Dispatch(memberId, name, typeArguments, arguments, out var result) && AsTask<TResult>(result) is { } task
            ? task
            : Task.FromResult(AutoValue<TResult>()));

    /// <summary>A call to a member that returns <see cref="ValueTask"/>.</summary>
    public ValueTask CallValueTask(int memberId, string name, Type[]? typeArguments, object?[] arguments) =>
        Returned(Dispatch(memberId, name, typeArguments, arguments, out var result) switch
        {
            true when result is ValueTask task => task,
            true when result is AsyncFault fault => ValueTask.FromException(fault.Exception),
            _ => default,
        });

    /// <summary>A call to a member that returns <see cref="ValueTask{TResult}"/>.</summary>
    public ValueTask<TResult> CallValueTask<TResult>(int memberId, string name, Type[]? typeArguments, object?[] arguments) =>
        Returned(Dispatch(memberId, name, typeArguments, arguments, out var result) && AsValueTask<TResult>(result) is { } task
            ? task
            : new ValueTask<TResult>(AutoValue<TResult>()));

    /// <summary>A call to a member that returns <see cref="Task{TResult}"/> of a type with an empty auto-value. The task holds the value <see cref="Call{TResult}(int, string, Type[], object[], Func{TResult})"/> would return.</summary>
    public Task<TResult> CallTask<TResult>(int memberId, string name, Type[]? typeArguments, object?[] arguments, Func<TResult> autoValue)
    {
        var passed = (object?[])arguments.Clone();
        return Returned(Dispatch(memberId, name, typeArguments, arguments, out var result, out var recorded) && AsTask<TResult>(result) is { } task
            ? task
            : Task.FromResult(recorded ? Remembered(memberId, name, typeArguments, passed, autoValue) : default!));
    }

    /// <summary>A call to a member that returns <see cref="ValueTask{TResult}"/> of a type with an empty auto-value. The task holds the value <see cref="Call{TResult}(int, string, Type[], object[], Func{TResult})"/> would return.</summary>
    public ValueTask<TResult> CallValueTask<TResult>(int memberId, string name, Type[]? typeArguments, object?[] arguments, Func<TResult> autoValue)
    {
        var passed = (object?[])arguments.Clone();
        return Returned(Dispatch(memberId, name, typeArguments, arguments, out var result, out var recorded) && AsValueTask<TResult>(result) is { } task
            ? task
            : new ValueTask<TResult>(recorded ? Remembered(memberId, name, typeArguments, passed, autoValue) : default!));
    }

    /// <summary>A response of type <see cref="Task{TResult}"/>, or a faulted one for an <see cref="AsyncFault"/>, or null for another value.</summary>
    private static Task<TResult>? AsTask<TResult>(object? result) => result switch
    {
        Task<TResult> task => task,
        AsyncFault fault => Task.FromException<TResult>(fault.Exception),
        _ => null,
    };

    /// <summary>A response of type <see cref="ValueTask{TResult}"/>, or a faulted one for an <see cref="AsyncFault"/>, or null for another value.</summary>
    private static ValueTask<TResult>? AsValueTask<TResult>(object? result) => result switch
    {
        ValueTask<TResult> task => task,
        AsyncFault fault => ValueTask.FromException<TResult>(fault.Exception),
        _ => null,
    };

    /// <summary>An <see cref="IAsyncEnumerable{T}"/> with no items, the auto-value generated code passes for that type.</summary>
    public static IAsyncEnumerable<T> EmptyAsyncEnumerable<T>() => EmptyAsync<T>.Instance;

    /// <summary>
    /// Copies the items of <paramref name="copy"/> into <paramref name="destination"/>. A generated
    /// member passes a <see cref="Span{T}"/> argument to the adapter as a copy in a new array, which a
    /// response or callback can write to or replace, and calls this after the call to write the items
    /// back into the caller's span. Items past the end of the span are dropped.
    /// </summary>
    /// <param name="copy">The argument after the call: the array, a replacement array, or null.</param>
    /// <param name="destination">The caller's span.</param>
    public static void CopyBack<T>(object? copy, Span<T> destination)
    {
        if (copy is T[] items)
        {
            items.AsSpan(0, Math.Min(items.Length, destination.Length)).CopyTo(destination);
        }
    }

    /// <summary>
    /// A property or indexer setter. The recorded arguments are the index arguments followed by the
    /// value. A recorded set makes the getter return the value for the same index arguments.
    /// </summary>
    /// <param name="getterId">The getter's member ID, or -1 when the property has no getter.</param>
    /// <param name="setterId">The setter's member ID.</param>
    /// <param name="name">The setter name, such as <c>set_Mode</c>.</param>
    /// <param name="indexArguments">The indexer arguments, or an empty array for a property.</param>
    /// <param name="value">The assigned value.</param>
    public void SetProperty(int getterId, int setterId, string name, object?[] indexArguments, object? value)
    {
        var arguments = new object?[indexArguments.Length + 1];
        indexArguments.CopyTo(arguments, 0);
        arguments[^1] = value;

        Dispatch(setterId, name, null, arguments, out _, out var recorded);
        if (recorded && getterId >= 0)
        {
            var getter = CallSpec.Create(getterId, "get_" + name.Substring(4), null, indexArguments, []);
            lock (_gate)
            {
                _responses.Add((getter, _ => value));
            }
        }
    }

    /// <summary>
    /// An event add accessor. Returns true when the assignment was <c>Raise.Event</c>. The generated
    /// accessor then invokes its handlers with <paramref name="raiseArguments"/> instead of adding one.
    /// </summary>
    public bool EventAdd(int memberId, string name, Delegate? handler, out object?[] raiseArguments)
    {
        if (MockContext.TakePendingRaise() is { } pending)
        {
            raiseArguments = pending;
            return true;
        }

        raiseArguments = [];
        Dispatch(memberId, name, null, [handler], out _);
        return false;
    }

    /// <summary>An event remove accessor.</summary>
    public void EventRemove(int memberId, string name, Delegate? handler) =>
        Dispatch(memberId, name, null, [handler], out _);

    /// <summary>The adapter of a generated mock.</summary>
    /// <exception cref="ArgumentException"><paramref name="mock"/> is not a generated mock.</exception>
    public static MockAdapter Of(object mock) => Find(mock) ?? throw NotAMock(mock);

    /// <summary>
    /// The adapter the generated <c>Setup()</c> and <c>Calls()</c> surface of the mock named
    /// <paramref name="mockName"/> uses. For a mock of several interfaces it maps the surface's member
    /// IDs to the IDs of the mock, so a setup made through any of the interfaces reaches the same mock.
    /// </summary>
    public static MockAdapter Of(object mock, string mockName)
    {
        var adapter = Of(mock);
        return adapter._views is { } views && views.TryGetValue(mockName, out var view) ? view : adapter;
    }

    /// <summary>
    /// The adapter of a generated mock, or null. A delegate mock is a delegate whose target is the
    /// generated class, so the adapter is found through <see cref="Delegate.Target"/>.
    /// </summary>
    internal static MockAdapter? Find(object? mock) => mock switch
    {
        IMock generated => generated.Adapter,
        Delegate { Target: IMock target } => target.Adapter,
        _ => null,
    };

    internal static ArgumentException NotAMock(object? mock) =>
        new($"{mock?.GetType().ToString() ?? "null"} is not a generated mock. Create one with Mock.Of<T>().", nameof(mock));

    /// <summary>The target of a generated <c>Setup()</c> member that returns a value. Each argument is an <see cref="Arg{T}"/>.</summary>
    public MockSetup<TResult> SetupCall<TResult>(int memberId, string name, Type[]? typeArguments, object?[] arguments) =>
        _root is { } root
            ? root.SetupCall<TResult>(_ids![memberId], name, typeArguments, arguments)
            : new(this, SetupSpec(memberId, name, typeArguments, arguments));

    /// <summary>The target of a generated <c>Setup()</c> member that returns <c>void</c>. Each argument is an <see cref="Arg{T}"/>.</summary>
    public MockSetup SetupVoidCall(int memberId, string name, Type[]? typeArguments, object?[] arguments) =>
        _root is { } root
            ? root.SetupVoidCall(_ids![memberId], name, typeArguments, arguments)
            : new(this, SetupSpec(memberId, name, typeArguments, arguments));

    /// <summary>The spec of a typed setup. An <see cref="Arg{T}.Do"/> argument runs its action from the next matching call.</summary>
    private CallSpec SetupSpec(int memberId, string name, Type[]? typeArguments, object?[] arguments)
    {
        var spec = CallSpec.FromMatchers(memberId, name, typeArguments, Responses.Matchers(arguments));
        AddArgumentActions(spec);
        return spec;
    }

    /// <summary>Runs the actions of the <c>Arg.Do</c> matchers in <paramref name="spec"/> on each matching call.</summary>
    internal void AddArgumentActions(CallSpec spec)
    {
        if (spec.HasActions)
        {
            AddCallback(spec, spec.InvokeActions);
        }
    }

    /// <summary>The target of a generated <c>Calls()</c> member: the number of recorded calls that match. Each argument is an <see cref="Arg{T}"/>.</summary>
    public CallCount CountCalls(int memberId, string name, Type[]? typeArguments, object?[] arguments)
    {
        if (_root is { } root)
        {
            return root.CountCalls(_ids![memberId], name, typeArguments, arguments);
        }

        var spec = CallSpec.FromMatchers(memberId, name, typeArguments, Responses.Matchers(arguments));
        var toMember = new List<CallRecord>();
        var count = 0;
        lock (_gate)
        {
            foreach (var call in _calls)
            {
                if (call.MemberId != memberId)
                {
                    continue;
                }

                toMember.Add(call);
                if (spec.Matches(call))
                {
                    count++;
                }
            }
        }

        return new CallCount(count, name, toMember);
    }

    internal void AddResponse(CallSpec spec, Func<CallInfo, object?> response)
    {
        lock (_gate)
        {
            _responses.Add((spec, response));
        }
    }

    internal void BindResponse(CallRecord setupCall, CallSpec spec, Func<CallInfo, object?> response)
    {
        lock (_gate)
        {
            _calls.Remove(setupCall);
            _responses.Add((spec, response));
        }
    }

    internal void AddCallback(CallSpec spec, Action<CallInfo> callback)
    {
        lock (_gate)
        {
            _callbacks.Add((spec, callback));
        }
    }

    /// <summary>The value of an unconfigured call: an empty string for <see cref="string"/>, and <c>default</c> otherwise.</summary>
    private static TResult AutoValue<TResult>() => typeof(TResult) == typeof(string) ? (TResult)(object)"" : default!;

    /// <summary>The auto-value an earlier call with the same arguments created, or a new one from <paramref name="create"/>.</summary>
    private TResult Remembered<TResult>(int memberId, string name, Type[]? typeArguments, object?[] passed, Func<TResult> create)
    {
        var call = new CallRecord(memberId, name, typeArguments ?? Type.EmptyTypes, passed);
        lock (_gate)
        {
            foreach (var (spec, value) in _autoValues)
            {
                if (spec.Matches(call) && value is TResult existing)
                {
                    return existing;
                }
            }

            var created = create();
            _autoValues.Add((CallSpec.Create(memberId, name, typeArguments, passed, []), created));
            return created;
        }
    }

    /// <summary>The response when a configured response answered the call, including a null response, and the auto-value otherwise.</summary>
    private static TResult Answer<TResult>(bool answered, object? result) =>
        !answered ? AutoValue<TResult>() : result is TResult typed ? typed : default!;

    private bool Dispatch(int memberId, string name, Type[]? typeArguments, object?[] arguments, out object? result) =>
        Dispatch(memberId, name, typeArguments, arguments, out result, out _);

    private bool Dispatch(int memberId, string name, Type[]? typeArguments, object?[] arguments, out object? result, out bool recorded)
    {
        result = null;
        recorded = false;
        t_recorded = null;

        var queued = MockContext.TakeMatchers();
        var pending = MockContext.TakePending(this);
        CallSpec spec;
        try
        {
            spec = CallSpec.Create(memberId, name, typeArguments, arguments, queued);
        }
        catch (AmbiguousArgumentsException)
        {
            MockContext.Clear();
            throw;
        }

        if (pending is { Kind: MockContext.PendingKind.Capture })
        {
            MockContext.SetCaptured(spec);
            return false;
        }

        if (pending is { Kind: MockContext.PendingKind.Check })
        {
            CallCheckReports.Ran();
            Check(pending.AnyArguments ? spec.ForAnyArguments() : spec, pending.Min, pending.Max);
            return false;
        }

        if (MockContext.InOrder is { } inOrder)
        {
            if (!IsGetter(name))
            {
                inOrder.Add(this, spec);
                return false;
            }

            // A property read in the block, such as an argument of an expected call, is answered and
            // is not an expected call. Its recursive mock is the one the code under test received.
            recorded = true;
            return Respond(new CallRecord(memberId, name, typeArguments ?? Type.EmptyTypes, arguments), arguments, typeArguments, out result);
        }

        if (spec.HasActions)
        {
            // As in NSubstitute, a call that holds Arg.Do sets up its actions. It is not a received
            // call and runs no callbacks, but a Returns after it still binds to it.
            AddArgumentActions(spec);
            recorded = true;
            MockContext.SetLastCall(this, new CallRecord(memberId, name, typeArguments ?? Type.EmptyTypes, (object?[])arguments.Clone()), spec, AddSetup(spec));
            return false;
        }

        CallRecord record;
        Func<CallInfo, object?>? response = null;
        List<Action<CallInfo>>? callbacks = null;
        lock (_gate)
        {
            record = new CallRecord(memberId, name, typeArguments ?? Type.EmptyTypes, (object?[])arguments.Clone())
            {
                Sequence = Interlocked.Increment(ref s_sequence),
            };
            _calls.Add(record);

            foreach (var (callbackSpec, callback) in _callbacks)
            {
                if (callbackSpec.Matches(record))
                {
                    (callbacks ??= []).Add(callback);
                }
            }

            response = LastResponse(record);
        }

        recorded = true;
        MockContext.SetLastCall(this, record, spec);

        if (callbacks is null && response is null)
        {
            t_recorded = record;
            return false;
        }

        var info = new CallInfo(arguments, typeArguments);
        try
        {
            if (callbacks is not null)
            {
                foreach (var callback in callbacks)
                {
                    callback(info);
                }
            }

            if (response is not null)
            {
                result = response(info);
            }
        }
        catch (Exception thrown)
        {
            record.Threw = thrown;
            throw;
        }

        // A callback or response may call a mock, which records its own call on this thread first.
        t_recorded = record;
        return response is not null;
    }

    /// <summary>Records <paramref name="value"/> as the result of the call this thread's last dispatch recorded, and returns it.</summary>
    private static T Returned<T>(T value)
    {
        if (t_recorded is { } record)
        {
            t_recorded = null;
            record.Return(value);
        }

        return value;
    }

    /// <summary>Records <paramref name="task"/> as the result of the call, with its result when it has run to completion.</summary>
    private static Task<T> Returned<T>(Task<T> task)
    {
        if (t_recorded is { } record)
        {
            t_recorded = null;
            if (task.Status == TaskStatus.RanToCompletion)
            {
                record.Return(task, task.Result);
            }
            else
            {
                record.Return(task);
            }
        }

        return task;
    }

    /// <summary>Records <paramref name="task"/> as the result of the call, with its result when it has run to completion.</summary>
    private static ValueTask<T> Returned<T>(ValueTask<T> task)
    {
        if (t_recorded is { } record)
        {
            t_recorded = null;
            if (task.IsCompletedSuccessfully)
            {
                record.Return(task, task.Result);
            }
            else
            {
                record.Return(task);
            }
        }

        return task;
    }

    /// <summary>True for a property or indexer getter, which <c>Received.InOrder</c> leaves out, as NSubstitute does.</summary>
    internal static bool IsGetter(string memberName) => memberName.StartsWith("get_", StringComparison.Ordinal);

    /// <summary>Answers <paramref name="call"/> from the setups without recording it or running callbacks.</summary>
    private bool Respond(CallRecord call, object?[] arguments, Type[]? typeArguments, out object? result)
    {
        Func<CallInfo, object?>? response;
        lock (_gate)
        {
            response = LastResponse(call);
        }

        result = response?.Invoke(new CallInfo(arguments, typeArguments));
        return response is not null;
    }

    /// <summary>The response of the last setup that matches <paramref name="call"/>, or null. The caller holds <see cref="_gate"/>.</summary>
    private Func<CallInfo, object?>? LastResponse(CallRecord call)
    {
        for (var i = _responses.Count - 1; i >= 0; i--)
        {
            if (_responses[i].Spec.Matches(call))
            {
                return _responses[i].Response;
            }
        }

        return null;
    }

    private void Check(CallSpec spec, int min, int max)
    {
        CallRecord[] calls;
        lock (_gate)
        {
            calls = _calls.ToArray();
        }

        var count = 0;
        foreach (var call in calls)
        {
            if (spec.Matches(call))
            {
                count++;
            }
        }

        if (count >= min && count <= max)
        {
            return;
        }

        var expected = (min, max) switch
        {
            (0, 0) => "no calls",
            (1, int.MaxValue) => "at least one call",
            (1, 1) => "exactly 1 call",
            _ => $"exactly {min} calls",
        };

        var message = new StringBuilder()
            .Append("Expected ").Append(expected).Append(" to ").Append(MockName).Append('.').Append(spec)
            .Append(", but received ").Append(count).Append('.');
        if (calls.Length == 0)
        {
            message.Append("\nThe mock received no calls.");
        }
        else
        {
            message.Append("\nCalls received:");
            for (var i = 0; i < calls.Length && i < ListedCallLimit; i++)
            {
                message.Append("\n  ").Append(calls[i]).Append(spec.Matches(calls[i]) ? "  (matches)" : "");
            }

            if (calls.Length > ListedCallLimit)
            {
                message.Append("\n  and ").Append(calls.Length - ListedCallLimit).Append(" more");
            }
        }

        throw new ReceivedCallsException(message.ToString());
    }

    private sealed class EmptyAsync<T> : IAsyncEnumerable<T>, IAsyncEnumerator<T>
    {
        public static readonly EmptyAsync<T> Instance = new();

        public T Current => default!;

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) => this;

        public ValueTask<bool> MoveNextAsync() => new(false);

        public ValueTask DisposeAsync() => default;
    }
}
