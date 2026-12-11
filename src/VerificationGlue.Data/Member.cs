using System;
using System.Collections.Generic;

namespace VerificationGlue.Data;

/// <summary>
/// A member that <see cref="Overrides{T}.Where{TValue}"/> selected. Each method sets its override and returns the
/// overrides, so the next <c>Where</c> follows it. Two overrides of one path: the last wins.
/// </summary>
/// <typeparam name="T">The type of the value that the call makes.</typeparam>
/// <typeparam name="TValue">The type of the member.</typeparam>
public sealed class Member<T, TValue>
{
    private readonly Overrides<T> _overrides;

    internal Member(Overrides<T> overrides, string path)
    {
        _overrides = overrides;
        Path = path;
    }

    /// <summary>The path of the member from the value, such as <c>Lines[0].Price</c>.</summary>
    public string Path { get; }

    /// <summary>Fixes the value of the member. The plan takes no draw for it, so it never varies.</summary>
    /// <example><c>.Where(t =&gt; t.Total).Is(30m)</c></example>
    public Overrides<T> Is(TValue value) => Set(_ => value);

    /// <summary>
    /// Makes the value of the member with <paramref name="make"/>, which receives the member's context. Draw from
    /// <see cref="GenerateContext.Source"/>, so a seed replays the value.
    /// </summary>
    /// <example><c>.Where(t =&gt; t.Customer.Email).Uses(c =&gt; $"vip{c.Source.Int(1, 99)}@example.com")</c></example>
    public Overrides<T> Uses(Func<GenerateContext, TValue> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        return Set(make);
    }

    /// <summary>
    /// Makes the value of the member with one instance of <typeparamref name="TGenerator"/>, which receives the
    /// member's context. It replaces the plan's value, so <see cref="GenerateContext.Default{T}"/> throws in it.
    /// </summary>
    /// <example><c>.Where(t =&gt; t.Customer.Email).Uses&lt;CustomerEmailGenerator&gt;()</c></example>
    public Overrides<T> Uses<TGenerator>()
        where TGenerator : IGenerator<TValue>, new()
    {
        var generator = new TGenerator();
        return Set(context => context.Use(generator));
    }

    /// <summary>Picks the value of the member from <paramref name="values"/>, each equally likely, with one draw.</summary>
    /// <example><c>.Where(t =&gt; t.Status).IsOneOf(Status.Paid, Status.Shipped)</c></example>
    /// <exception cref="ArgumentException"><paramref name="values"/> is empty.</exception>
    public Overrides<T> IsOneOf(params TValue[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length == 0)
        {
            throw new ArgumentException($"IsOneOf of '{Path}' has no values to pick from.", nameof(values));
        }

        var copy = (TValue[])values.Clone();
        return Set(context => context.Source.Pick(copy));
    }

    /// <summary>
    /// Draws the value of the member from <paramref name="min"/> to <paramref name="max"/>, both included, in place
    /// of the member's pattern. It takes the whole-number types, <see cref="decimal"/> at the larger scale of the two
    /// bounds, <see cref="float"/>, <see cref="double"/>, <see cref="char"/>, <see cref="DateTime"/>,
    /// <see cref="DateTimeOffset"/>, <see cref="DateOnly"/>, <see cref="TimeOnly"/>, <see cref="TimeSpan"/>, and
    /// their nullable forms.
    /// </summary>
    /// <example><c>.Where(t =&gt; t.Total).Between(10m, 20m)</c></example>
    /// <exception cref="ArgumentNullException">A bound is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="min"/> is greater than <paramref name="max"/>.</exception>
    /// <exception cref="NotSupportedException"><typeparamref name="TValue"/> is not one of the types above.</exception>
    public Overrides<T> Between(TValue min, TValue max)
    {
        if (min is null)
        {
            throw new ArgumentNullException(nameof(min));
        }

        if (max is null)
        {
            throw new ArgumentNullException(nameof(max));
        }

        var draw = Range(min, max);
        if (Comparer<TValue>.Default.Compare(min, max) > 0)
        {
            throw new ArgumentException($"Between of '{Path}' has a minimum of {min}, which is greater than its maximum of {max}.", nameof(min));
        }

        return Set(context => (TValue)draw(context.Source));
    }

    /// <summary>Sets the number of items of the collection at this path.</summary>
    /// <example><c>.Where(t =&gt; t.Lines).Count(1)</c></example>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    public Overrides<T> Count(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return _overrides.Set(Path, new CountOverride(count, count));
    }

    /// <summary>Draws the number of items of the collection at this path from <paramref name="min"/> to <paramref name="max"/>, both included.</summary>
    /// <example><c>.Where(t =&gt; t.Lines).Count(2, 4)</c></example>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="min"/> is negative, or <paramref name="max"/> is less than <paramref name="min"/>.</exception>
    public Overrides<T> Count(int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        ArgumentOutOfRangeException.ThrowIfLessThan(max, min);
        return _overrides.Set(Path, new CountOverride(min, max));
    }

    /// <summary>
    /// Breaks one declared rule of the member, chosen by a recorded draw, and keeps every other member valid. It makes
    /// the value <see cref="Validity.Invalid"/>. Marking two members breaks one rule of one of them.
    /// </summary>
    /// <example><c>.Where(t =&gt; t.Customer.Email).Invalid()</c></example>
    public Overrides<T> Invalid() => _overrides.Set(Path, new BreakMark(rule: null));

    /// <summary>
    /// Breaks <paramref name="rule"/> of the member, and keeps every other member valid. It makes the value
    /// <see cref="Validity.Invalid"/>. <see cref="Data.Rule.Inferred"/> breaks a rule that the generator inferred, which
    /// nothing else breaks.
    /// </summary>
    /// <example><c>.Where(t =&gt; t.Lines).Breaks(Rule.MinLength)</c></example>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rule"/> is not a member of <see cref="Data.Rule"/>.</exception>
    public Overrides<T> Breaks(Rule rule)
    {
        if (rule is < Rule.Required or > Rule.Inferred)
        {
            throw new ArgumentOutOfRangeException(nameof(rule), rule, $"Breaks of '{Path}' takes a member of Rule.");
        }

        return _overrides.Set(Path, new BreakMark(rule));
    }

    private Overrides<T> Set(Func<GenerateContext, TValue> make) => _overrides.Set(Path, new ValueOverride<TValue>(make));

    private Func<GenerateSource, object> Range(object min, object max) => (min, max) switch
    {
        (int a, int b) => source => source.Int(a, b),
        (long a, long b) => source => source.Long(a, b),
        (short a, short b) => source => (short)source.Int(a, b),
        (ushort a, ushort b) => source => (ushort)source.Int(a, b),
        (byte a, byte b) => source => (byte)source.Int(a, b),
        (sbyte a, sbyte b) => source => (sbyte)source.Int(a, b),
        (uint a, uint b) => source => (uint)source.Long(a, b),
        (ulong a, ulong b) => source => Unsigned(source.Long(Signed(a), Signed(b))),
        (char a, char b) => source => (char)source.Int(a, b),
        (decimal a, decimal b) => source => source.Decimal(a, b, Math.Max(a.Scale, b.Scale)),
        (double a, double b) => source => source.Double(a, b),
        (float a, float b) => source => Math.Clamp((float)source.Double(a, b), a, b),
        (DateTime a, DateTime b) => source => source.DateTime(a, b),
        (DateTimeOffset a, DateTimeOffset b) => source => new DateTimeOffset(source.Long(a.UtcTicks, b.UtcTicks), TimeSpan.Zero).ToOffset(a.Offset),
        (DateOnly a, DateOnly b) => source => DateOnly.FromDayNumber(source.Int(a.DayNumber, b.DayNumber)),
        (TimeOnly a, TimeOnly b) => source => new TimeOnly(source.Long(a.Ticks, b.Ticks)),
        (TimeSpan a, TimeSpan b) => source => new TimeSpan(source.Long(a.Ticks, b.Ticks)),
        _ => throw new NotSupportedException(
            $"Between of '{Path}' cannot draw a {TypeNames.CSharp(typeof(TValue))}. It draws whole numbers, decimal, float, double, char, DateTime, DateTimeOffset, DateOnly, TimeOnly and TimeSpan. Use IsOneOf or Uses for another type."),
    };

    // Flipping the top bit maps the order of ulong onto the order of long.
    private static long Signed(ulong value) => unchecked((long)(value ^ (1UL << 63)));

    private static ulong Unsigned(long value) => unchecked((ulong)value ^ (1UL << 63));
}
