using System;
using System.Collections;
using System.Collections.Generic;

namespace VerificationGlue.Mocks;

internal interface IArgMatcher
{
    /// <summary>The parameter ordinal a generated interceptor read from the syntax, or -1 when it is not known.</summary>
    int Position { get; }

    bool Matches(object? value);

    /// <summary>True when <paramref name="value"/> is the default of the matched type, which is what the matcher call returned.</summary>
    bool IsDefaultOfMatchedType(object? value);
}

/// <summary>An exact argument. Arrays, such as a <c>params</c> argument, match when their elements are equal.</summary>
internal sealed class EqualsMatcher(object? expected) : IArgMatcher
{
    public int Position => -1;

    public bool Matches(object? value) => StructuralComparisons.StructuralEqualityComparer.Equals(expected, value);

    public bool IsDefaultOfMatchedType(object? value) => false;

    public override string ToString() => expected?.ToString() ?? "null";
}

/// <summary>A matcher that also runs an action with the argument of each call it matches, such as <c>Arg.Do</c>.</summary>
internal interface IArgAction
{
    void Invoke(object? value);
}

/// <summary>
/// A matcher for a value of <typeparamref name="T"/>. A predicate that throws does not match, as in
/// NSubstitute. With no predicate, a <typeparamref name="T"/> that holds <see cref="Arg.AnyType"/>
/// also matches a value whose type differs only where <see cref="Arg.AnyType"/> is.
/// </summary>
internal sealed class PredicateMatcher<T>(Func<T, bool>? predicate, string text, int position) : IArgMatcher
{
    private static readonly bool s_anyType = AnyTypes.Contains(typeof(T));

    public int Position => position;

    public bool Matches(object? value) => value switch
    {
        T typed => Holds(typed),
        null => default(T) is null && Holds(default!),
        _ => predicate is null && s_anyType && AnyTypes.Accepts(typeof(T), value.GetType()),
    };

    private bool Holds(T value)
    {
        if (predicate is null)
        {
            return true;
        }

        try
        {
            return predicate(value);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool IsDefaultOfMatchedType(object? value) =>
        value is null ? default(T) is null : value is T typed && EqualityComparer<T>.Default.Equals(typed, default!);

    public override string ToString() => text;
}

/// <summary>
/// <c>Arg.Do</c>: matches what <c>Arg.Any</c> matches, and gives the argument of each matching call
/// to its action. An argument that is not a <typeparamref name="T"/>, which only a
/// <see cref="Arg.AnyType"/> match lets through, is not given to the action.
/// </summary>
internal sealed class DoMatcher<T>(Action<T> action, string text, int position) : IArgMatcher, IArgAction
{
    private readonly PredicateMatcher<T> _any = new(null, text, position);

    public int Position => position;

    public bool Matches(object? value) => _any.Matches(value);

    public bool IsDefaultOfMatchedType(object? value) => _any.IsDefaultOfMatchedType(value);

    public void Invoke(object? value)
    {
        if (value is T typed)
        {
            action(typed);
        }
        else if (value is null && default(T) is null)
        {
            action(default!);
        }
    }

    public override string ToString() => text;
}

/// <summary>Matches types where <see cref="Arg.AnyType"/> stands for any type.</summary>
internal static class AnyTypes
{
    public static bool Contains(Type type) =>
        type == typeof(Arg.AnyType) ||
        (type.HasElementType && Contains(type.GetElementType()!)) ||
        (type.IsGenericType && Array.Exists(type.GenericTypeArguments, Contains));

    /// <summary>True when <paramref name="actual"/> is <paramref name="pattern"/> with a type in place of each <see cref="Arg.AnyType"/>.</summary>
    public static bool Matches(Type pattern, Type actual)
    {
        if (pattern == actual || pattern == typeof(Arg.AnyType))
        {
            return true;
        }

        if (pattern.IsArray)
        {
            return actual.IsArray && pattern.GetArrayRank() == actual.GetArrayRank() && Matches(pattern.GetElementType()!, actual.GetElementType()!);
        }

        if (!pattern.IsGenericType || !actual.IsGenericType || pattern.GetGenericTypeDefinition() != actual.GetGenericTypeDefinition())
        {
            return false;
        }

        var patternArguments = pattern.GenericTypeArguments;
        var actualArguments = actual.GenericTypeArguments;
        for (var i = 0; i < patternArguments.Length; i++)
        {
            if (!Matches(patternArguments[i], actualArguments[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when <paramref name="actual"/> or one of its base classes matches <paramref name="pattern"/>.</summary>
    public static bool Accepts(Type pattern, Type actual)
    {
        for (Type? type = actual; type is not null; type = type.BaseType)
        {
            if (Matches(pattern, type))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Any value, for the arguments of a <c>ForAnyArgs</c> setup or a <c>WithAnyArgs</c> check.</summary>
internal sealed class AnyMatcher : IArgMatcher
{
    public static readonly AnyMatcher Instance = new();

    public int Position => -1;

    public bool Matches(object? value) => true;

    public bool IsDefaultOfMatchedType(object? value) => false;

    public override string ToString() => "any";
}

/// <summary>Which calls a setup, a callback or a check applies to: a member, its type arguments and one matcher per argument.</summary>
internal sealed class CallSpec
{
    private readonly Type[] _typeArguments;
    private readonly IArgMatcher[] _matchers;

    private CallSpec(int memberId, string memberName, Type[] typeArguments, IArgMatcher[] matchers)
    {
        MemberId = memberId;
        MemberName = memberName;
        _typeArguments = typeArguments;
        _matchers = matchers;
    }

    public int MemberId { get; }

    public string MemberName { get; }

    /// <summary>True when a matcher, such as <c>Arg.Do</c>, runs an action on each matching call.</summary>
    public bool HasActions => Array.Exists(_matchers, matcher => matcher is IArgAction);

    /// <summary>Gives each argument of a matching call to the action of its matcher.</summary>
    public void InvokeActions(CallInfo call)
    {
        for (var i = 0; i < _matchers.Length; i++)
        {
            if (_matchers[i] is IArgAction action)
            {
                action.Invoke(call[i]);
            }
        }
    }

    public bool Matches(CallRecord call)
    {
        if (call.MemberId != MemberId || call.Arguments.Count != _matchers.Length || call.TypeArguments.Count != _typeArguments.Length)
        {
            return false;
        }

        for (var i = 0; i < _typeArguments.Length; i++)
        {
            if (!AnyTypes.Matches(_typeArguments[i], call.TypeArguments[i]))
            {
                return false;
            }
        }

        for (var i = 0; i < _matchers.Length; i++)
        {
            if (!_matchers[i].Matches(call.Arguments[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override string ToString()
    {
        var typeArguments = _typeArguments.Length == 0 ? "" : "<" + string.Join(", ", Array.ConvertAll(_typeArguments, type => type.Name)) + ">";
        return MemberName + typeArguments + "(" + string.Join(", ", (object[])_matchers) + ")";
    }

    /// <summary>A spec for the same member and type arguments that matches any arguments.</summary>
    public CallSpec ForAnyArguments()
    {
        var matchers = new IArgMatcher[_matchers.Length];
        Array.Fill(matchers, AnyMatcher.Instance);
        return new CallSpec(MemberId, MemberName, _typeArguments, matchers);
    }

    /// <summary>A spec with one matcher per argument, each already in its place, as the typed surface gives them.</summary>
    public static CallSpec FromMatchers(int memberId, string memberName, Type[]? typeArguments, IArgMatcher[] matchers) =>
        new(memberId, memberName, typeArguments ?? Type.EmptyTypes, matchers);

    /// <summary>
    /// Gives each queued matcher an argument. A matcher with a position from a generated
    /// interceptor takes that argument. The others take the free arguments in order when there is
    /// one for each, and otherwise follow NSubstitute's rule: each claims the next free argument that
    /// holds the default value the matcher call returned.
    /// </summary>
    public static CallSpec Create(int memberId, string memberName, Type[]? typeArguments, object?[] arguments, IArgMatcher[] queued)
    {
        var matchers = new IArgMatcher?[arguments.Length];
        var unplaced = new List<IArgMatcher>();
        foreach (var matcher in queued)
        {
            if (matcher.Position >= 0 && matcher.Position < arguments.Length && matchers[matcher.Position] is null)
            {
                matchers[matcher.Position] = matcher;
            }
            else
            {
                unplaced.Add(matcher);
            }
        }

        var free = new List<int>();
        for (var i = 0; i < arguments.Length; i++)
        {
            if (matchers[i] is null)
            {
                free.Add(i);
            }
        }

        if (unplaced.Count > 0 && unplaced.Count == free.Count)
        {
            for (var i = 0; i < free.Count; i++)
            {
                matchers[free[i]] = unplaced[i];
            }
        }
        else if (unplaced.Count > 0)
        {
            var next = 0;
            foreach (var index in free)
            {
                if (next < unplaced.Count && unplaced[next].IsDefaultOfMatchedType(arguments[index]))
                {
                    matchers[index] = unplaced[next++];
                }
            }

            if (next != unplaced.Count)
            {
                throw new AmbiguousArgumentsException(
                    $"Cannot tell which arguments of {memberName} the Arg matchers {string.Join(", ", unplaced)} belong to. " +
                    "Pass each Arg matcher directly as an argument of the mock call, or use a matcher for every argument.");
            }
        }

        var result = new IArgMatcher[arguments.Length];
        for (var i = 0; i < arguments.Length; i++)
        {
            result[i] = matchers[i] ?? new EqualsMatcher(arguments[i]);
        }

        return new CallSpec(memberId, memberName, typeArguments ?? Type.EmptyTypes, result);
    }
}
