using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;

namespace VerificationGlue.Data;

/// <summary>
/// The values that break one rule each, which the rules of a generated plan make for <see cref="Validity.Invalid"/>.
/// Each draws from the context's <see cref="GenerateContext.Source"/>, so a seed replays it. Generated code calls them.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class InvalidValues
{
    private static readonly string?[] s_blanks = [null, "", "   "];

    // Characters of different classes, so that one of them is outside the set a pattern reads at a position.
    private const string Strangers = "!a0Z ~";

    private static readonly string[] s_extensions = ["tmp", "bak", "dat", "xyz"];

    /// <summary>A string of <paramref name="length"/> letters a to z.</summary>
    public static string Letters(GenerateContext context, int length)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return context.Source.String(length, length, CharSet.Lowercase);
    }

    /// <summary>Null, an empty string or white space, for <c>[Required]</c> on a string with no other rule.</summary>
    public static string? Blank(GenerateContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Source.Pick(s_blanks);
    }

    /// <summary>
    /// A string of exactly <paramref name="length"/> characters, for a rule of its length. It keeps the member's other
    /// rule when it can: <paramref name="pattern"/> <c>email</c> gives an email address, <c>phone</c> digits,
    /// <c>url</c> an http URL and <c>base64</c> Base64 with spaces after it, which Base64 ignores. Otherwise it is a match
    /// of <paramref name="automaton"/> when the automaton has one of that length, or else letters.
    /// </summary>
    public static string Sized(GenerateContext context, int length, string? pattern = null, RegexAutomaton? automaton = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        switch (pattern)
        {
            case "email" when length >= 3:
                var domain = length >= 13 ? "@example.com" : "@b";
                return Letters(context, length - domain.Length) + domain;
            case "phone":
                return context.Source.String(length, length, CharSet.Digits);
            case "url" when length >= 12:
                return "http://" + Letters(context, length - 11) + ".com";
            case "base64":
                var whole = length / 4 * 4;
                return Letters(context, whole) + new string(' ', length - whole);
        }

        if (automaton is not null && automaton.Draw(context.Source, length, length) is { } drawn && drawn.Length == length)
        {
            return drawn;
        }

        return Letters(context, length);
    }

    /// <summary>
    /// A string one step from an email address, of <paramref name="min"/> to <paramref name="max"/> characters: a name
    /// and <c>@</c> with no domain, <c>@</c> and a domain with no name, or a name with no <c>@</c>.
    /// </summary>
    public static string Email(GenerateContext context, int min = 0, int max = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(context);
        var length = Length(context, min, max, least: 2, most: 24);
        if (length < 2)
        {
            return length == 1 ? "@" : "";
        }

        return context.Source.Int(0, 2) switch
        {
            0 => Letters(context, length - 1) + "@",
            1 => "@" + Letters(context, length - 1),
            _ => Letters(context, length),
        };
    }

    /// <summary>A phone number of <paramref name="min"/> to <paramref name="max"/> characters with a letter among its digits.</summary>
    public static string Phone(GenerateContext context, int min = 0, int max = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(context);
        var length = Length(context, min, max, least: 1, most: 12);
        var text = context.Source.String(length, length, CharSet.Digits).ToCharArray();
        if (text.Length > 0)
        {
            text[context.Source.Int(0, text.Length - 1)] = 'a';
        }

        return new string(text);
    }

    /// <summary>An address of <paramref name="min"/> to <paramref name="max"/> characters with no scheme, such as <c>www.ashford.com</c>.</summary>
    public static string Url(GenerateContext context, int min = 0, int max = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(context);
        var length = Length(context, min, max, least: 1, most: 20);
        return length >= 9 ? "www." + Letters(context, length - 8) + ".com" : Letters(context, length);
    }

    /// <summary>A card number of 16 digits that starts with 4 and whose last digit fails the Luhn check.</summary>
    public static string Card(GenerateContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var digits = "4" + context.Source.String(14, 14, CharSet.Digits);
        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            var digit = digits[digits.Length - 1 - i] - '0';
            if (i % 2 == 0)
            {
                digit *= 2;
                digit = digit > 9 ? digit - 9 : digit;
            }

            sum += digit;
        }

        var check = (10 - (sum % 10)) % 10;
        return digits + (char)('0' + ((check + 1) % 10));
    }

    /// <summary>A string of <paramref name="min"/> to <paramref name="max"/> characters that starts with <c>*</c>, which Base64 does not use.</summary>
    public static string Base64(GenerateContext context, int min = 0, int max = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(context);
        var length = Length(context, min, max, least: 1, most: 8);
        return length == 0 ? "" : "*" + Letters(context, length - 1);
    }

    /// <summary>
    /// A file name of <paramref name="min"/> to <paramref name="max"/> characters whose extension is not one of
    /// <paramref name="extensions"/>, such as <c>notes.tmp</c>.
    /// </summary>
    public static string Extension(GenerateContext context, string[] extensions, int min = 0, int max = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(extensions);
        var extension = Array.Find(s_extensions, each => !Array.Exists(extensions, listed => string.Equals(listed.TrimStart('.'), each, StringComparison.OrdinalIgnoreCase)))!;
        var length = Length(context, min, max, least: extension.Length + 2, most: 12);
        return Letters(context, Math.Max(1, length - extension.Length - 1)) + "." + extension;
    }

    /// <summary>
    /// A string of <paramref name="min"/> to <paramref name="max"/> characters that <paramref name="pattern"/> rejects
    /// and each pattern of <paramref name="others"/> passes, near a match that <paramref name="automaton"/> draws. It
    /// changes one character at a time, keeping each change that the other patterns pass, until the pattern rejects
    /// the string. With <paramref name="firstMatch"/>, a string is rejected when the first match does not span it, as
    /// <c>[RegularExpression]</c> checks.
    /// </summary>
    /// <param name="context">The member's context.</param>
    /// <param name="automaton">The automaton of the member's patterns, or null.</param>
    /// <param name="min">The fewest characters.</param>
    /// <param name="max">The most characters.</param>
    /// <param name="pattern">The pattern to break.</param>
    /// <param name="options">The <see cref="RegexOptions"/> of the pattern.</param>
    /// <param name="firstMatch">True when the first match must span the string.</param>
    /// <param name="others">The member's other patterns, with their options and whether the first match must span the string.</param>
    /// <exception cref="InvalidOperationException">No such string is near the match.</exception>
    public static string Pattern(GenerateContext context, RegexAutomaton? automaton, int min, int max, string pattern, int options = 0, bool firstMatch = false, params (string Pattern, int Options, bool FirstMatch)[] others)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(others);
        var target = Matcher(pattern, options, firstMatch);
        var kept = Array.ConvertAll(others, other => Matcher(other.Pattern, other.Options, other.FirstMatch));
        bool Keeps(string text) => Array.TrueForAll(kept, passes => passes(text));

        var text = automaton?.Draw(context.Source, min, max) ?? Letters(context, Math.Clamp(8, min, Math.Max(min, max)));
        var start = text.Length == 0 ? 0 : context.Source.Int(0, text.Length - 1);
        for (var step = 0; step < text.Length; step++)
        {
            var at = (start + step) % text.Length;
            string? keep = null;
            foreach (var stranger in Strangers)
            {
                var changed = string.Concat(text.AsSpan(0, at), stranger.ToString(), text.AsSpan(at + 1));
                if (!Keeps(changed))
                {
                    continue;
                }

                if (!target(changed))
                {
                    return changed;
                }

                keep ??= changed;
            }

            text = keep ?? text;
        }

        foreach (var changed in Enumerable.Range(0, text.Length).Select(at => text.Remove(at, 1)).Where(_ => text.Length > min)
            .Concat(Strangers.Select(stranger => text + stranger).Where(_ => text.Length < max)))
        {
            if (Keeps(changed) && !target(changed))
            {
                return changed;
            }
        }

        throw new InvalidOperationException(
            $"No string near '{text}' breaks the pattern {pattern} at '{context.Path}' and keeps the member's other patterns. Break another rule with Where(...).Breaks(rule), or pass the value with Where(...).Is(value).");
    }

    private static Func<string, bool> Matcher(string pattern, int options, bool firstMatch)
    {
        var regex = new Regex(pattern, (RegexOptions)options, TimeSpan.FromSeconds(1));
        return firstMatch
            ? text => regex.Match(text) is { Success: true } match && match.Index == 0 && match.Length == text.Length
            : regex.IsMatch;
    }

    /// <summary>A value just before <paramref name="start"/>: a day for a date, a minute for a time, and the least step of a number.</summary>
    /// <exception cref="InvalidOperationException"><paramref name="start"/> is the least value of its type.</exception>
    /// <exception cref="NotSupportedException"><typeparamref name="T"/> is not a date, a time or a number.</exception>
    public static T Before<T>(T start)
        where T : struct
    {
        object before = start switch
        {
            DateTime value when value > DateTime.MinValue.AddDays(1) => value.AddDays(-1),
            DateTimeOffset value when value > DateTimeOffset.MinValue.AddDays(1) => value.AddDays(-1),
            DateOnly value when value > DateOnly.MinValue => value.AddDays(-1),
            TimeOnly value when value.Ticks >= TimeSpan.TicksPerMinute => value.Add(TimeSpan.FromMinutes(-1)),
            TimeSpan value when value > TimeSpan.MinValue + TimeSpan.FromMinutes(1) => value - TimeSpan.FromMinutes(1),
            int value when value > int.MinValue => value - 1,
            long value when value > long.MinValue => value - 1,
            short value when value > short.MinValue => (short)(value - 1),
            sbyte value when value > sbyte.MinValue => (sbyte)(value - 1),
            byte value when value > 0 => (byte)(value - 1),
            ushort value when value > 0 => (ushort)(value - 1),
            uint value when value > 0 => value - 1,
            ulong value when value > 0 => value - 1,
            decimal value when value > decimal.MinValue + 1 => value - 0.01m,
            double value when value > double.MinValue => value - 1,
            float value when value > float.MinValue => value - 1,
            DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan or int or long or short or sbyte or byte or ushort or uint or ulong or decimal or double or float =>
                throw new InvalidOperationException($"The start {start} is the least value of {typeof(T).Name}, so no value is before it."),
            _ => throw new NotSupportedException($"No value before a {typeof(T).Name} is defined."),
        };

        return (T)before;
    }

    /// <summary>
    /// <paramref name="drawn"/>, or a value one step from it when it equals <paramref name="valid"/>: a string with a
    /// letter more, a number one more, a date a day later or the other <see cref="bool"/>.
    /// </summary>
    public static T Other<T>(T valid, T drawn)
    {
        if (!EqualityComparer<T>.Default.Equals(valid, drawn))
        {
            return drawn;
        }

        object? other = drawn switch
        {
            string text => text + "x",
            null when typeof(T) == typeof(string) => "x",
            bool value => !value,
            int value => unchecked(value + 1),
            long value => unchecked(value + 1),
            short value => unchecked((short)(value + 1)),
            byte value => unchecked((byte)(value + 1)),
            uint value => unchecked(value + 1),
            ulong value => unchecked(value + 1),
            decimal value => value + 1,
            double value => value + 1,
            float value => value + 1,
            char value => value == 'z' ? 'a' : (char)(value + 1),
            DateTime value => value.AddDays(value < DateTime.MaxValue.AddDays(-1) ? 1 : -1),
            DateTimeOffset value => value.AddDays(value < DateTimeOffset.MaxValue.AddDays(-1) ? 1 : -1),
            DateOnly value => value.AddDays(value < DateOnly.MaxValue ? 1 : -1),
            Guid value => Flip(value),
            _ => throw new NotSupportedException($"No value one step from a {typeof(T).Name} is defined."),
        };

        return (T)other!;
    }

    /// <summary>A US postal code of another region: its first digit moved by five, so it belongs to another state.</summary>
    public static string OtherRegion(string postalCode)
    {
        ArgumentNullException.ThrowIfNull(postalCode);
        if (postalCode.Length == 0 || !char.IsAsciiDigit(postalCode[0]))
        {
            return "0" + postalCode;
        }

        return (char)('0' + ((postalCode[0] - '0' + 5) % 10)) + postalCode[1..];
    }

    /// <summary>A US postal code of another region, as a number of five digits.</summary>
    public static int OtherRegion(int postalCode) => (int)OtherRegion((long)postalCode);

    /// <summary>A US postal code of another region, as a number of five digits.</summary>
    public static uint OtherRegion(uint postalCode) => (uint)OtherRegion((long)postalCode);

    /// <summary>A US postal code of another region, as a number of five digits.</summary>
    public static ulong OtherRegion(ulong postalCode) => (ulong)OtherRegion((long)(postalCode % 100_000));

    /// <summary>A US postal code of another region, as a number of five digits.</summary>
    public static long OtherRegion(long postalCode)
    {
        var five = Math.Abs(postalCode % 100_000);
        return ((five / 10_000) + 5) % 10 * 10_000 + (five % 10_000);
    }

    /// <summary>The code of another state: <c>CA</c>, or <c>TX</c> for <c>CA</c>.</summary>
    public static string OtherState(string state) =>
        string.Equals(state, "CA", StringComparison.OrdinalIgnoreCase) ? "TX" : "CA";

    /// <summary>A birth date that gives an age of 101 to 120 at the context's reference date, which no path allows.</summary>
    public static DateTime OldBirthDate(GenerateContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Reference.Date.AddYears(-context.Source.Int(101, 120)).AddDays(-context.Source.Int(0, 364));
    }

    private static int Length(GenerateContext context, int min, int max, int least, int most)
    {
        var low = Math.Max(0, min);
        var high = Math.Max(low, max);
        var from = Math.Clamp(least, low, high);
        var to = Math.Clamp(Math.Max(most, least), from, high);
        return context.Source.Int(from, to);
    }

    private static Guid Flip(Guid value)
    {
        Span<byte> bytes = stackalloc byte[16];
        value.TryWriteBytes(bytes);
        bytes[15] ^= 1;
        return new Guid(bytes);
    }
}
