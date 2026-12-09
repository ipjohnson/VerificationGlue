using System;

namespace VerificationGlue.Data;

/// <summary>
/// The characters that <see cref="GenerateSource.String"/> draws from, in a fixed order, so a seed picks the same
/// character on every run.
/// </summary>
public sealed class CharSet
{
    /// <summary>A set of the characters of <paramref name="chars"/>, in their order. A repeated character is drawn more often.</summary>
    /// <exception cref="ArgumentException"><paramref name="chars"/> is empty or holds half of a surrogate pair.</exception>
    public CharSet(string chars)
    {
        ArgumentNullException.ThrowIfNull(chars);
        if (chars.Length == 0)
        {
            throw new ArgumentException("A character set needs at least one character.", nameof(chars));
        }

        foreach (var c in chars)
        {
            if (char.IsSurrogate(c))
            {
                throw new ArgumentException($"U+{(int)c:X4} is half of a surrogate pair, and a string drawn from it would not be valid UTF-16.", nameof(chars));
            }
        }

        Chars = chars;
    }

    /// <summary>The characters of the set, in the order a draw indexes them.</summary>
    public string Chars { get; }

    /// <summary>The digits 0 to 9.</summary>
    public static CharSet Digits { get; } = new("0123456789");

    /// <summary>The letters a to z.</summary>
    public static CharSet Lowercase { get; } = new("abcdefghijklmnopqrstuvwxyz");

    /// <summary>The letters A to Z.</summary>
    public static CharSet Uppercase { get; } = new("ABCDEFGHIJKLMNOPQRSTUVWXYZ");

    /// <summary>The letters a to z and A to Z.</summary>
    public static CharSet Letters { get; } = new("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ");

    /// <summary>The letters a to z and A to Z, and the digits 0 to 9.</summary>
    public static CharSet LettersAndDigits { get; } = new("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789");

    /// <summary>The printable ASCII characters, from the space at U+0020 to the tilde at U+007E.</summary>
    public static CharSet PrintableAscii { get; } = new(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~");
}
