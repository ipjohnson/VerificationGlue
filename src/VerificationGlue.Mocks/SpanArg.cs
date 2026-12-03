using System;
using System.Collections.Generic;

namespace VerificationGlue.Mocks;

/// <summary>
/// Tests the items of a <see cref="Span{T}"/> or <see cref="ReadOnlySpan{T}"/> argument, for
/// <see cref="SpanArg{T}.Is(SpanPredicate{T})"/>.
/// </summary>
/// <remarks>
/// <c>Func&lt;ReadOnlySpan&lt;T&gt;, bool&gt;</c> compiles only on .NET 9 and later, where <c>Func</c>
/// allows a <c>ref struct</c> type argument. This delegate compiles on .NET 8 too.
/// </remarks>
/// <param name="items">The items of the argument.</param>
/// <returns>True when the argument matches.</returns>
public delegate bool SpanPredicate<T>(ReadOnlySpan<T> items);

/// <summary>
/// The argument of a typed <c>Setup()</c> or <c>Calls()</c> member for a <see cref="Span{T}"/> or
/// <see cref="ReadOnlySpan{T}"/> parameter, such as
/// <c>parser.Setup().Parse(SpanArg&lt;char&gt;.Is(text =&gt; text.StartsWith("N")))</c>. An array
/// converts to an exact match of its items.
/// </summary>
/// <remarks>
/// A mock receives a span argument as a copy in a new array. A matcher holds a predicate or a copy of
/// the expected items, and never a span.
/// </remarks>
/// <typeparam name="T">The item type of the span.</typeparam>
public readonly struct SpanArg<T> : IArgSource
{
    private readonly IArgMatcher? _matcher;

    private SpanArg(IArgMatcher matcher)
    {
        _matcher = matcher;
    }

    /// <summary>Matches any span, including an empty one.</summary>
    public static SpanArg<T> Any() => new(new SpanMatcher<T>(null, null, "SpanArg<" + typeof(T).Name + ">.Any()"));

    /// <summary>Matches a span for which <paramref name="predicate"/> returns true.</summary>
    public static SpanArg<T> Is(SpanPredicate<T> predicate) =>
        new(new SpanMatcher<T>(predicate ?? throw new ArgumentNullException(nameof(predicate)), null, "SpanArg<" + typeof(T).Name + ">.Is(predicate)"));

    /// <summary>Matches a span whose items equal <paramref name="items"/>, in order. A string converts to the items of a <c>SpanArg&lt;char&gt;</c>.</summary>
    public static SpanArg<T> Is(ReadOnlySpan<T> items) => new(SpanMatcher<T>.Equal(items.ToArray()));

    /// <summary>Matches a span whose items equal those of <paramref name="items"/>, in order.</summary>
    public static implicit operator SpanArg<T>(T[] items) => new(SpanMatcher<T>.Equal(items ?? []));

    /// <summary>A <c>default</c> argument matches an empty span.</summary>
    IArgMatcher IArgSource.Matcher => _matcher ?? SpanMatcher<T>.Equal([]);

    /// <inheritdoc />
    public override string ToString() => ((IArgSource)this).Matcher.ToString()!;
}

/// <summary>
/// Matches the array a generated member made from a span argument. A null array stands for an empty
/// span. A predicate that throws does not match, as for <see cref="PredicateMatcher{T}"/>.
/// </summary>
internal sealed class SpanMatcher<T>(SpanPredicate<T>? predicate, T[]? expected, string text) : IArgMatcher
{
    public int Position => -1;

    public static SpanMatcher<T> Equal(T[] items) => new(null, items, CallRecord.Text(items));

    public bool Matches(object? value)
    {
        if (value is not (T[] or null))
        {
            return false;
        }

        var items = new ReadOnlySpan<T>((T[]?)value);
        if (expected is not null)
        {
            return items.SequenceEqual(expected, EqualityComparer<T>.Default);
        }

        try
        {
            return predicate is null || predicate(items);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool IsDefaultOfMatchedType(object? value) => false;

    public override string ToString() => text;
}
