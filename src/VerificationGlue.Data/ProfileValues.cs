using System;

namespace VerificationGlue.Data;

/// <summary>
/// The draws of the generated plans that a profile changes, each from the context's <see cref="GenerateContext.Source"/>
/// and under its <see cref="GenerateContext.Profile"/>. Under <see cref="Profiles.Typical"/> each one draws exactly as
/// the plan did before profiles, so a seed gives the values it gave then.
/// </summary>
public static class ProfileValues
{
    /// <summary>
    /// A whole number from <paramref name="min"/> to <paramref name="max"/>, both included. Under
    /// <see cref="Profiles.Boundary"/>, <paramref name="min"/> or <paramref name="max"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="min"/> is above <paramref name="max"/>.</exception>
    public static long Long(GenerateContext context, long min, long max)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (min > max || !context.Is(Profiles.Boundary))
        {
            return context.Source.Long(min, max);
        }

        return context.Source.Bool() ? max : min;
    }

    /// <summary>
    /// A number from <paramref name="min"/> to <paramref name="max"/>, both included, with <paramref name="scale"/>
    /// digits after the decimal point. Under <see cref="Profiles.Boundary"/>, the lowest or the highest number of that
    /// scale in the range.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The range holds no number of that scale, as <see cref="GenerateSource.Decimal"/> says.</exception>
    public static decimal Decimal(GenerateContext context, decimal min, decimal max, int scale)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (scale is < 0 or > 28 || min > max || !context.Is(Profiles.Boundary))
        {
            return context.Source.Decimal(min, max, scale);
        }

        var zero = new decimal(0, 0, 0, false, (byte)scale);
        var low = decimal.Round(min, scale, MidpointRounding.ToPositiveInfinity) + zero;
        var high = decimal.Round(max, scale, MidpointRounding.ToNegativeInfinity) + zero;
        if (low > high)
        {
            return context.Source.Decimal(min, max, scale);
        }

        return context.Source.Bool() ? high : low;
    }

    /// <summary>
    /// A number from <paramref name="min"/> to <paramref name="max"/>, both included. Under
    /// <see cref="Profiles.Boundary"/>, <paramref name="min"/> or <paramref name="max"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A bound is NaN or infinite, or <paramref name="min"/> is above <paramref name="max"/>.</exception>
    public static double Double(GenerateContext context, double min, double max)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!double.IsFinite(min) || !double.IsFinite(max) || min > max || !context.Is(Profiles.Boundary))
        {
            return context.Source.Double(min, max);
        }

        return context.Source.Bool() ? max : min;
    }

    /// <summary>
    /// Whether a nullable value is null: <paramref name="tenths"/> times in ten, or half the time under
    /// <see cref="Profiles.Boundary"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="tenths"/> is not from 0 to 10.</exception>
    public static bool IsNull(GenerateContext context, int tenths)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegative(tenths);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tenths, 10);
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
    /// required. Under any other profile it is null and draws nothing.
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

        var count = 0;
        foreach (var text in NaughtyStrings.All)
        {
            count += Fits(text, min, max) ? 1 : 0;
        }

        if (count == 0)
        {
            return null;
        }

        var pick = context.Source.Int(0, count - 1);
        foreach (var text in NaughtyStrings.All)
        {
            if (Fits(text, min, max) && pick-- == 0)
            {
                return text;
            }
        }

        throw new InvalidOperationException("The count of the naughty strings that fit changed between two passes.");
    }

    private static bool Fits(string text, int min, int max) =>
        text.Length >= min && text.Length <= max && (min == 0 || !string.IsNullOrWhiteSpace(text));
}
