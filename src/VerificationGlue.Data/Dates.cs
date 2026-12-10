using System;

namespace VerificationGlue.Data;

/// <summary>
/// Dates relative to a reference date, never to the clock, so a seed gives the same dates on any day. Each method
/// takes the reference as an argument, and <see cref="Reference"/> when it is null.
/// </summary>
public static class Dates
{
    /// <summary>The date that generated dates are relative to when no other is given: 2026-01-01 00:00:00 UTC.</summary>
    public static DateTime Reference { get; } = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A time from 1 second to <paramref name="maxDays"/> days before the reference, to the second. A draw of 0
    /// gives 1 second before it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDays"/> is less than 1.</exception>
    public static DateTime Past(GenerateSource source, int maxDays = 1825, DateTime? reference = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDays, 1);
        return (reference ?? Reference).AddTicks(-Seconds(source, maxDays));
    }

    /// <summary>
    /// A time from 1 second to <paramref name="maxDays"/> days after the reference, to the second. A draw of 0
    /// gives 1 second after it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDays"/> is less than 1.</exception>
    public static DateTime Future(GenerateSource source, int maxDays = 1825, DateTime? reference = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDays, 1);
        return (reference ?? Reference).AddTicks(Seconds(source, maxDays));
    }

    /// <summary>
    /// A date of birth, at midnight, of someone who is <paramref name="minAge"/> to <paramref name="maxAge"/> years
    /// old on the reference date, both included. It is one draw of the number of days before the latest such date,
    /// so a draw of 0 gives someone who turns <paramref name="minAge"/> on the reference date.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="minAge"/> is negative or <paramref name="maxAge"/> is less than <paramref name="minAge"/>.
    /// </exception>
    public static DateTime BirthDate(GenerateSource source, int minAge = 18, int maxAge = 90, DateTime? reference = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(minAge);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAge, minAge);
        var day = (reference ?? Reference).Date;
        var latest = day.AddYears(-minAge);
        var earliest = day.AddYears(-(maxAge + 1)).AddDays(1);
        return latest.AddDays(-source.Int(0, (latest - earliest).Days));
    }

    private static long Seconds(GenerateSource source, int maxDays) =>
        source.Long(1, maxDays * 86_400L) * TimeSpan.TicksPerSecond;
}
