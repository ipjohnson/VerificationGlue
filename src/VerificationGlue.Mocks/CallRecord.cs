using System;
using System.Collections.Generic;

namespace VerificationGlue.Mocks;

/// <summary>One call a mock received.</summary>
/// <param name="MemberId">The generated member ID. A property setter and an event remove accessor have the ID after their getter or add accessor.</param>
/// <param name="MemberName">The member name, such as <c>Add</c>, <c>get_Mode</c> or <c>add_Changed</c>.</param>
/// <param name="TypeArguments">The type arguments of a generic method call, or an empty array.</param>
/// <param name="Arguments">The arguments, with a setter's value last.</param>
public sealed record CallRecord(int MemberId, string MemberName, IReadOnlyList<Type> TypeArguments, IReadOnlyList<object?> Arguments)
{
    /// <summary>
    /// The position of this call among the calls every mock in the process recorded. A mock takes it
    /// while it holds its lock to record the call, so <c>Received.InOrder</c> can order calls across mocks.
    /// </summary>
    internal long Sequence { get; init; }

    /// <summary>True when the mock returned a value for this call, which <see cref="Returned"/> holds.</summary>
    public bool HasReturned { get; private set; }

    /// <summary>The value the mock returned for this call, such as a response, an auto-value or a task.</summary>
    public object? Returned { get; private set; }

    /// <summary>The exception a response or a callback threw for this call, or null.</summary>
    public Exception? Threw { get; internal set; }

    /// <summary>
    /// True when <see cref="Returned"/> is a <c>Task&lt;T&gt;</c> or <c>ValueTask&lt;T&gt;</c> that had run to
    /// completion when the mock returned it, so <see cref="TaskResult"/> holds its result.
    /// </summary>
    public bool HasTaskResult { get; private set; }

    /// <summary>The result of the task in <see cref="Returned"/>, when <see cref="HasTaskResult"/> is true.</summary>
    public object? TaskResult { get; private set; }

    internal void Return(object? value)
    {
        Returned = value;
        HasReturned = true;
    }

    internal void Return(object? value, object? taskResult)
    {
        Return(value);
        TaskResult = taskResult;
        HasTaskResult = true;
    }

    /// <inheritdoc />
    public override string ToString()
    {
        var typeArguments = TypeArguments.Count == 0 ? "" : "<" + string.Join(", ", Names(TypeArguments)) + ">";
        return MemberName + typeArguments + "(" + string.Join(", ", Values(Arguments)) + ")";
    }

    private static IEnumerable<string> Names(IReadOnlyList<Type> types)
    {
        foreach (var type in types)
        {
            yield return type.Name;
        }
    }

    private static IEnumerable<string> Values(IReadOnlyList<object?> values)
    {
        foreach (var value in values)
        {
            yield return Text(value);
        }
    }

    /// <summary>A value as a message shows it. A one-dimensional array, which is also how a span argument is recorded, shows its items.</summary>
    internal static string Text(object? value) => value switch
    {
        null => "null",
        Array { Rank: 1 } array => "[" + string.Join(", ", Items(array)) + "]",
        _ => value.ToString() ?? "",
    };

    private static IEnumerable<string> Items(Array array)
    {
        foreach (var item in array)
        {
            yield return Text(item);
        }
    }
}
