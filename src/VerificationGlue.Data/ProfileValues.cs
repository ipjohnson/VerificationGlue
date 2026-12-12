using System;

namespace VerificationGlue.Data;

/// <summary>
/// The draws of the generated plans that a profile or swarm testing changes, each from the context's
/// <see cref="GenerateContext.Source"/> and under its <see cref="GenerateContext.Profile"/> and
/// <see cref="GenerateContext.FeaturesOff"/>. Under a profile other than <see cref="Profiles.Boundary"/>, a number
/// leans to the edges of its range: a first draw from 0 to 15 gives the lowest number at 14, the highest at 15, and a
/// draw across the range below 14, so a reduced draw of 0 is a draw across the range. In a case of
/// <see cref="Generate.Pairwise{T}"/>, each draw gives the <see cref="ValueClass"/> that the case gives its member,
/// with no draw of an edge: <see cref="ValueClass.Minimum"/> and <see cref="ValueClass.Maximum"/> give the edges of a
/// range, a length or a count, <see cref="ValueClass.Empty"/> no characters or items, <see cref="ValueClass.Null"/>
/// null, and <see cref="ValueClass.Typical"/> a value that is not null and lies inside the edges when the range holds
/// one, under any profile.
/// </summary>
public static class ProfileValues
{
    /// <summary>The number of values of the draw that picks an edge. The last two pick the lower and the upper edge.</summary>
    internal const int EdgeDraws = 16;

    /// <summary>
    /// How far past the fewest characters a <see cref="ValueClass.Typical"/> text with no maximum can be, in a case of
    /// <see cref="Generate.Pairwise{T}"/>.
    /// </summary>
    private const int TypicalLengths = 40;

    /// <summary>The number of bands of <see cref="Amount(GenerateContext, decimal, decimal, int)"/>.</summary>
    private const int AmountBands = 3;

    /// <summary>
    /// A whole number from <paramref name="min"/> to <paramref name="max"/>, both included, that leans to the two
    /// bounds. Under <see cref="Profiles.Boundary"/>, <paramref name="min"/> or <paramref name="max"/>. When swarm
    /// testing turned off <see cref="GenerateFeatures.Negatives"/> and the range holds 0, it is from 0.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="min"/> is above <paramref name="max"/>.</exception>
    public static long Long(GenerateContext context, long min, long max)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (min > max)
        {
            return context.Source.Long(min, max);
        }

        var inside = max - min >= 2;
        if (min < max && context.Class(Edges(inside)) is { } forced)
        {
            return forced switch
            {
                ValueClass.Minimum => min,
                ValueClass.Maximum => max,
                _ => inside ? context.Source.Long(min + 1, max - 1) : context.Source.Long(min, max),
            };
        }

        if (context.IsOff(GenerateFeatures.Negatives) && min < 0 && max >= 0)
        {
            min = 0;
        }

        if (context.Is(Profiles.Boundary))
        {
            return context.Source.Bool() ? max : min;
        }

        if (min < max && Edge(context) is { } upper)
        {
            return upper ? max : min;
        }

        return context.Source.Long(min, max);
    }

    /// <summary>
    /// A number from <paramref name="min"/> to <paramref name="max"/>, both included, with <paramref name="scale"/>
    /// digits after the decimal point, that leans to the lowest and the highest number of that scale in the range.
    /// Under <see cref="Profiles.Boundary"/>, one of those two. When swarm testing turned off
    /// <see cref="GenerateFeatures.Negatives"/> and the range holds 0, it is from 0.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The range holds no number of that scale, as <see cref="GenerateSource.Decimal"/> says.</exception>
    public static decimal Decimal(GenerateContext context, decimal min, decimal max, int scale)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (scale is < 0 or > 28 || min > max)
        {
            return context.Source.Decimal(min, max, scale);
        }

        if (context.IsOff(GenerateFeatures.Negatives) && min < 0 && max >= 0)
        {
            min = 0m;
        }

        var (low, high) = Ends(min, max, scale);
        if (low > high)
        {
            return context.Source.Decimal(min, max, scale);
        }

        if (low < high && Forced(context, low, high, scale) is { } forced)
        {
            return forced.Edge ?? context.Source.Decimal(forced.Low, forced.High, scale);
        }

        if (context.Is(Profiles.Boundary))
        {
            return context.Source.Bool() ? high : low;
        }

        if (low < high && Edge(context) is { } upper)
        {
            return upper ? high : low;
        }

        return context.Source.Decimal(min, max, scale);
    }

    /// <summary>
    /// A number from <paramref name="min"/> to <paramref name="max"/>, both included, that leans to the two bounds.
    /// Under <see cref="Profiles.Boundary"/>, <paramref name="min"/> or <paramref name="max"/>. When swarm testing
    /// turned off <see cref="GenerateFeatures.Negatives"/> and the range holds 0, it is from 0.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A bound is NaN or infinite, or <paramref name="min"/> is above <paramref name="max"/>.</exception>
    public static double Double(GenerateContext context, double min, double max)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!double.IsFinite(min) || !double.IsFinite(max) || min > max)
        {
            return context.Source.Double(min, max);
        }

        if (min < max && context.Class(Edges(inside: true)) is { } forced)
        {
            return forced switch
            {
                ValueClass.Minimum => min,
                ValueClass.Maximum => max,
                _ => context.Source.Double(min, max),
            };
        }

        if (context.IsOff(GenerateFeatures.Negatives) && min < 0 && max >= 0)
        {
            min = 0;
        }

        if (context.Is(Profiles.Boundary))
        {
            return context.Source.Bool() ? max : min;
        }

        if (min < max && Edge(context) is { } upper)
        {
            return upper ? max : min;
        }

        return context.Source.Double(min, max);
    }

    /// <summary>
    /// An amount of money from <paramref name="min"/> to <paramref name="max"/>, both included, with
    /// <paramref name="scale"/> digits after the decimal point, that leans to small amounts. It leans to the edges as
    /// <see cref="Decimal"/> does, and otherwise a draw from 0 to 2 picks the lowest hundredth of the range, the lowest
    /// tenth or all of it, and a second draw picks the amount in it. Under <see cref="Profiles.Boundary"/> it is what
    /// <see cref="Decimal"/> gives.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The range holds no number of that scale, as <see cref="GenerateSource.Decimal"/> says.</exception>
    public static decimal Amount(GenerateContext context, decimal min, decimal max, int scale)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (scale is < 0 or > 28 || min > max || context.Is(Profiles.Boundary))
        {
            return Decimal(context, min, max, scale);
        }

        if (context.IsOff(GenerateFeatures.Negatives) && min < 0 && max >= 0)
        {
            min = 0m;
        }

        var (low, high) = Ends(min, max, scale);
        if (low > high)
        {
            return context.Source.Decimal(min, max, scale);
        }

        var forced = low < high ? Forced(context, low, high, scale) : null;
        if (forced?.Edge is { } edge)
        {
            return edge;
        }

        if (forced is { } typical)
        {
            (low, high) = (typical.Low, typical.High);
        }
        else if (low < high && Edge(context) is { } upper)
        {
            return upper ? high : low;
        }

        var band = context.Source.Int(0, AmountBands - 1);
        var top = high;
        for (var i = band; i < AmountBands - 1; i++)
        {
            top = low + ((top - low) / 10m);
        }

        return context.Source.Decimal(low, Math.Max(low, decimal.Round(top, scale, MidpointRounding.ToNegativeInfinity)), scale);
    }

    /// <summary>
    /// An amount of money from <paramref name="min"/> to <paramref name="max"/>, both included, that leans to small
    /// amounts as <see cref="Amount(GenerateContext, decimal, decimal, int)"/> does. Under
    /// <see cref="Profiles.Boundary"/> it is what <see cref="Double"/> gives.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A bound is NaN or infinite, or <paramref name="min"/> is above <paramref name="max"/>.</exception>
    public static double Amount(GenerateContext context, double min, double max)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!double.IsFinite(min) || !double.IsFinite(max) || min > max || context.Is(Profiles.Boundary))
        {
            return Double(context, min, max);
        }

        if (context.IsOff(GenerateFeatures.Negatives) && min < 0 && max >= 0)
        {
            min = 0;
        }

        var forced = min < max ? context.Class(Edges(inside: true)) : null;
        if (forced is ValueClass.Minimum or ValueClass.Maximum)
        {
            return forced == ValueClass.Minimum ? min : max;
        }

        if (forced is null && min < max && Edge(context) is { } upper)
        {
            return upper ? max : min;
        }

        var band = context.Source.Int(0, AmountBands - 1);
        var top = max;
        for (var i = band; i < AmountBands - 1 && double.IsFinite(top - min); i++)
        {
            top = min + ((top - min) / 10);
        }

        return context.Source.Double(min, Math.Clamp(top, min, max));
    }

    /// <summary>
    /// Whether a nullable value is null: <paramref name="tenths"/> times in ten, or half the time under
    /// <see cref="Profiles.Boundary"/>. When swarm testing turned off <see cref="GenerateFeatures.Nulls"/>, it is
    /// false and takes no draw.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="tenths"/> is not from 0 to 10.</exception>
    public static bool IsNull(GenerateContext context, int tenths)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegative(tenths);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tenths, 10);
        if (context.Class(ValueClasses.Null | ValueClasses.Typical) is { } forced)
        {
            return forced == ValueClass.Null;
        }

        if (context.IsOff(GenerateFeatures.Nulls) || context.IsProbe)
        {
            return false;
        }

        return context.Is(Profiles.Boundary) ? context.Source.Bool() : context.Source.Int(0, 9) < tenths;
    }

    /// <summary>
    /// The length of a text of <paramref name="min"/> to <paramref name="max"/> characters at an edge, or null to draw
    /// the text as the plan does. Under <see cref="Profiles.Boundary"/> it is <paramref name="min"/> or
    /// <paramref name="max"/>, and null in place of <paramref name="max"/> when it is <see cref="int.MaxValue"/>, which
    /// stands for no maximum. Under any other profile it is null and draws nothing. In a case of
    /// <see cref="Generate.Pairwise{T}"/>, <see cref="ValueClass.Typical"/> is a length drawn from one more than
    /// <paramref name="min"/> to one less than <paramref name="max"/>, or to 40 more than <paramref name="min"/> when
    /// there is no maximum.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="min"/> is negative or above <paramref name="max"/>.</exception>
    public static int? Length(GenerateContext context, int min, int max)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        ArgumentOutOfRangeException.ThrowIfLessThan(max, min);
        var bounded = max != int.MaxValue;
        var inside = !bounded || max - min >= 2;
        var offered = (min == 0 ? ValueClasses.Empty : ValueClasses.Minimum) | (bounded ? ValueClasses.Maximum : 0) | (inside ? ValueClasses.Typical : 0);
        if (min < max && context.Class(offered) is { } forced)
        {
            return forced switch
            {
                ValueClass.Empty or ValueClass.Minimum => min,
                ValueClass.Maximum when bounded => max,
                _ when bounded && inside => context.Source.Int(min + 1, max - 1),
                _ when !bounded => context.Source.Int(min + 1, (int)Math.Min((long)min + TypicalLengths, int.MaxValue - 1)),
                _ => null,
            };
        }

        if (!context.Is(Profiles.Boundary))
        {
            return null;
        }

        return !context.Source.Bool() ? min : bounded ? max : null;
    }

    /// <summary>
    /// Under <see cref="Profiles.Hostile"/>, one of the strings of the Big List of Naughty Strings whose length is from
    /// <paramref name="min"/> to <paramref name="max"/>, each equally likely, or null when none is. A string that is
    /// empty or only white space is left out when <paramref name="min"/> is above 0, so a required value stays
    /// required. When swarm testing turned off <see cref="GenerateFeatures.NonAscii"/>, a string with a character
    /// outside ASCII is left out. Under any other profile it is null and draws nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="min"/> is negative or above <paramref name="max"/>.</exception>
    public static string? Hostile(GenerateContext context, int min, int max)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        ArgumentOutOfRangeException.ThrowIfLessThan(max, min);
        if (!context.Is(Profiles.Hostile) || (context.ClassAt is { } forced && forced != ValueClass.Typical))
        {
            return null;
        }

        var ascii = context.IsOff(GenerateFeatures.NonAscii);
        var count = 0;
        foreach (var text in NaughtyStrings.All)
        {
            count += Fits(text, min, max, ascii) ? 1 : 0;
        }

        if (count == 0)
        {
            return null;
        }

        var pick = context.Source.Int(0, count - 1);
        foreach (var text in NaughtyStrings.All)
        {
            if (Fits(text, min, max, ascii) && pick-- == 0)
            {
                return text;
            }
        }

        throw new InvalidOperationException("The count of the naughty strings that fit changed between two passes.");
    }

    /// <summary>
    /// Under a profile other than <see cref="Profiles.Boundary"/>, whether a draw takes an edge of its range: false for
    /// the lower edge, true for the upper, or null for a draw across the range. It takes one draw from 0 to 15, or none
    /// when swarm testing turned off <see cref="GenerateFeatures.Edges"/>. The caller draws it only for a range of more
    /// than one value.
    /// </summary>
    internal static bool? Edge(GenerateContext context)
    {
        if (context.IsOff(GenerateFeatures.Edges))
        {
            return null;
        }

        return context.Source.Int(0, EdgeDraws - 1) switch
        {
            EdgeDraws - 2 => false,
            EdgeDraws - 1 => true,
            _ => null,
        };
    }

    /// <summary>The classes of a range of more than one value: its two edges, and a typical value when <paramref name="inside"/> says that a value lies between them.</summary>
    private static int Edges(bool inside) => ValueClasses.Minimum | ValueClasses.Maximum | (inside ? ValueClasses.Typical : 0);

    /// <summary>
    /// The class that a case of <see cref="Generate.Pairwise{T}"/> gives a decimal from <paramref name="low"/> to
    /// <paramref name="high"/>: the edge for <see cref="ValueClass.Minimum"/> or <see cref="ValueClass.Maximum"/>, or the
    /// range of a typical value, which is one step of the scale inside each edge when the range holds such a value.
    /// Null when the case gives the member no class.
    /// </summary>
    private static (decimal? Edge, decimal Low, decimal High)? Forced(GenerateContext context, decimal low, decimal high, int scale)
    {
        var step = new decimal(1, 0, 0, false, (byte)scale);
        var inside = low + step <= high - step;
        return context.Class(Edges(inside)) switch
        {
            null => null,
            ValueClass.Minimum => (low, low, high),
            ValueClass.Maximum => (high, low, high),
            _ when inside => (null, low + step, high - step),
            _ => (null, low, high),
        };
    }

    /// <summary>The lowest and the highest number with <paramref name="scale"/> digits after the decimal point in the range.</summary>
    private static (decimal Low, decimal High) Ends(decimal min, decimal max, int scale)
    {
        var zero = new decimal(0, 0, 0, false, (byte)scale);
        return (decimal.Round(min, scale, MidpointRounding.ToPositiveInfinity) + zero, decimal.Round(max, scale, MidpointRounding.ToNegativeInfinity) + zero);
    }

    private static bool Fits(string text, int min, int max, bool ascii) =>
        text.Length >= min && text.Length <= max && (min == 0 || !string.IsNullOrWhiteSpace(text)) && (!ascii || IsAscii(text));

    private static bool IsAscii(string text)
    {
        foreach (var c in text)
        {
            if (c > '\x7F')
            {
                return false;
            }
        }

        return true;
    }
}
