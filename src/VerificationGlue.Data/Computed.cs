using System;
using System.Buffers.Binary;
using System.Net;

namespace VerificationGlue.Data;

/// <summary>
/// Values that a rule makes from draws, with no list: addresses in the ranges reserved for documentation, codes with
/// check digits, version 7 UUIDs and passwords. Each passes the format check of its kind. Every language uses the
/// same rules.
/// </summary>
public static class Computed
{
    private const string Uppercase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Lowercase = "abcdefghijklmnopqrstuvwxyz";
    private const string Digits = "0123456789";
    private const string Symbols = "!@#$%&*?-_+=";
    private const string PasswordChars = Uppercase + Lowercase + Digits + Symbols;
    private const long MaxUuidAgeMilliseconds = 365L * 24 * 60 * 60 * 1000;

    private static readonly byte[][] s_documentationIPv4 = [[192, 0, 2], [198, 51, 100], [203, 0, 113]];

    // The first six digits of the test numbers that Visa, Mastercard, American Express and Discover publish.
    private static readonly (string Prefix, int Length)[] s_testCards = [("411111", 16), ("555555", 16), ("378282", 15), ("601111", 16)];

    // The basic bank account number of each country, in the characters of a Template. Each has no national check digit.
    private static readonly (string Country, string Account)[] s_ibanAccounts =
    [
        ("DE", "##################"),
        ("GB", "????##############"),
        ("NL", "????##########"),
        ("AT", "################"),
        ("CH", "#################"),
    ];

    /// <summary>
    /// A card number that passes the Luhn check, with the prefix of a published test card, such as
    /// <c>4111111234567893</c>. The card is drawn first, then each digit after the prefix. The last digit is the
    /// Luhn check digit.
    /// </summary>
    public static string CardNumber(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var (prefix, length) = source.Pick(s_testCards);
        var digits = new char[length];
        prefix.CopyTo(digits);
        FillDigits(source, digits.AsSpan(prefix.Length, length - prefix.Length - 1));
        digits[^1] = LuhnDigit(digits.AsSpan(0, length - 1));
        return new string(digits);
    }

    /// <summary>
    /// An IBAN in its electronic form, with no spaces, such as <c>DE89370400440532013000</c>. The country is drawn
    /// first, from Germany, the United Kingdom, the Netherlands, Austria and Switzerland, then each character of the
    /// account. The two digits after the country are the ISO 13616 check digits.
    /// </summary>
    public static string Iban(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var (country, pattern) = source.Pick(s_ibanAccounts);
        var account = new Template(pattern).Fill(source);
        return country + IbanCheckDigits(country, account) + account;
    }

    /// <summary>An ISBN-13 with the prefix 978 and no hyphens, such as <c>9780306406157</c>. Each of the nine digits after the prefix is a draw, and the last is the check digit.</summary>
    public static string Isbn13(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Gtin13(source, "978");
    }

    /// <summary>
    /// An EAN-13 that starts with 2, which GS1 keeps for numbers used inside one company, so it names no product on
    /// sale. Each of the eleven digits after the 2 is a draw, and the last is the check digit.
    /// </summary>
    public static string Ean13(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Gtin13(source, "2");
    }

    /// <summary>
    /// A version 7 UUID whose time is up to a year before the reference, which is <see cref="Dates.Reference"/>
    /// when null and is read as UTC. It is three draws: the milliseconds before the reference, then the 12 random
    /// bits after the version, then the 62 random bits after the variant.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The reference is before 1971.</exception>
    public static Guid UuidV7(GenerateSource source, DateTime? reference = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var milliseconds = ((reference ?? Dates.Reference).Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond;
        if (milliseconds < MaxUuidAgeMilliseconds)
        {
            throw new ArgumentOutOfRangeException(nameof(reference), reference, "A version 7 UUID needs a reference date after 1971.");
        }

        var time = (ulong)(milliseconds - source.Long(0, MaxUuidAgeMilliseconds));
        var randomA = source.Draw(0xFFF);
        var randomB = source.Draw((1UL << 62) - 1);

        Span<byte> bytes = stackalloc byte[16];
        BinaryPrimitives.WriteUInt64BigEndian(bytes, (time << 16) | 0x7000 | randomA);
        BinaryPrimitives.WriteUInt64BigEndian(bytes[8..], (1UL << 63) | randomB);
        return new Guid(bytes, bigEndian: true);
    }

    /// <summary>
    /// A password of <paramref name="length"/> characters, such as <c>Tq7!m2Vx9pLa</c>: an upper-case letter, a
    /// lower-case letter, a digit and one of <c>!@#$%&amp;*?-_+=</c>, then characters of any of those kinds. Each
    /// character is a draw.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is less than 4.</exception>
    public static string Password(GenerateSource source, int length = 12)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 4);
        var text = new char[length];
        text[0] = PickChar(source, Uppercase);
        text[1] = PickChar(source, Lowercase);
        text[2] = PickChar(source, Digits);
        text[3] = PickChar(source, Symbols);
        for (var i = 4; i < length; i++)
        {
            text[i] = PickChar(source, PasswordChars);
        }

        return new string(text);
    }

    /// <summary>The Luhn check digit of <paramref name="digits"/>.</summary>
    internal static char LuhnDigit(ReadOnlySpan<char> digits)
    {
        var sum = 0;
        var doubled = true;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var digit = digits[i] - '0';
            if (doubled)
            {
                digit *= 2;
                if (digit > 9)
                {
                    digit -= 9;
                }
            }

            sum += digit;
            doubled = !doubled;
        }

        return (char)('0' + ((10 - (sum % 10)) % 10));
    }

    /// <summary>The two ISO 13616 check digits of an IBAN of <paramref name="country"/> and <paramref name="account"/>.</summary>
    internal static string IbanCheckDigits(string country, string account)
    {
        var remainder = 0;
        foreach (var c in account + country + "00")
        {
            remainder = c is >= '0' and <= '9'
                ? ((remainder * 10) + (c - '0')) % 97
                : ((remainder * 100) + (c - 'A' + 10)) % 97;
        }

        return (98 - remainder).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string Gtin13(GenerateSource source, string prefix)
    {
        var digits = new char[13];
        prefix.CopyTo(digits);
        FillDigits(source, digits.AsSpan(prefix.Length, 12 - prefix.Length));
        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            sum += (digits[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        digits[12] = (char)('0' + ((10 - (sum % 10)) % 10));
        return new string(digits);
    }

    private static void FillDigits(GenerateSource source, Span<char> digits)
    {
        for (var i = 0; i < digits.Length; i++)
        {
            digits[i] = (char)('0' + source.Int(0, 9));
        }
    }

    private static char PickChar(GenerateSource source, string chars) => chars[source.Int(0, chars.Length - 1)];

    /// <summary>
    /// An IPv4 address in one of the ranges reserved for documentation, 192.0.2.0/24, 198.51.100.0/24 and
    /// 203.0.113.0/24, such as <c>192.0.2.14</c>. The range is drawn first, then the host from 1 to 254.
    /// </summary>
    public static IPAddress DocumentationIPv4(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var block = source.Pick(s_documentationIPv4);
        var host = (byte)source.Int(1, 254);
        return new IPAddress(new[] { block[0], block[1], block[2], host });
    }

    /// <summary>
    /// An IPv6 address in 2001:db8::/32, the range reserved for documentation. Its other 96 bits are a draw of 32
    /// bits, then one of 64 bits.
    /// </summary>
    public static IPAddress DocumentationIPv6(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bytes = new byte[16];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, 0x20010db8);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), (uint)source.Draw(uint.MaxValue));
        BinaryPrimitives.WriteUInt64BigEndian(bytes.AsSpan(8), source.Draw(ulong.MaxValue));
        return new IPAddress(bytes);
    }
}
