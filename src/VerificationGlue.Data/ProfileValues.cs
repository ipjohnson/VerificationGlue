using System;

namespace VerificationGlue.Data;

/// <summary>
/// The draws of the generated plans that a profile or swarm testing changes, each from the context's
/// <see cref="GenerateContext.Source"/> and under its <see cref="GenerateContext.Profile"/> and
/// <see cref="GenerateContext.FeaturesOff"/>. Under a profile other than <see cref="Profiles.Boundary"/>, a number
/// leans to the edges of its range: a first draw from 0 to 15 gives the lowest number at 14, the highest at 15, and a
/// draw across the range below 14, so a reduced draw of 0 is a draw across the range.
/// </summary>
public static class ProfileValues
{
    /// <summary>The number of values of the draw that picks an edge. The last two pick the lower and the upper edge.</summary>
    internal const int EdgeDraws = 16;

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

        if (low < high && Edge(context) is { } upper)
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

        if (min < max && Edge(context) is { } upper)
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
        if (context.IsOff(GenerateFeatures.Nulls))
        {
            return false;
        }

        return context.Is(Profiles.Boundary) ? context.Source.Bool() : context.Source.Int(0, 9) < tenths;
    }

    /// <summary>
    /// The length of a text of <paramref name="min"/> to <paramref name="max"/> characters at an edge, or null to draw
    /// the text as the plan does. Under <see cref="Profiles.Boundary"/> it is <paramref name="min"/> or
    /// <paramref name="max"/>, and null in place of <paramref name="max"/> when it is <see cref="int.MaxValue"/>, which
    /// stands for no maximum. Under any other profile it is null and draws nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="min"/> is negative or above <paramref name="max"/>.</exception>
    public static int? Length(GenerateContext context, int min, int max)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        ArgumentOutOfRangeException.ThrowIfLessThan(max, min);
        if (!context.Is(Profiles.Boundary))
        {
            return null;
        }

        return !context.Source.Bool() ? min : max == int.MaxValue ? null : max;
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
        if (!context.Is(Profiles.Hostile))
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
