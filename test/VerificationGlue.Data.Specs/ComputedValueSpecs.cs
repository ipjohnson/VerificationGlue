using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace VerificationGlue.Data.Specs;

public class ComputedValueSpecs
{
    private const long Seed = 81723;

    private static readonly Dictionary<string, Func<GenerateSource, string>> Patterns = new()
    {
        ["CardNumber"] = Computed.CardNumber,
        ["Iban"] = Computed.Iban,
        ["Isbn13"] = Computed.Isbn13,
        ["Ean13"] = Computed.Ean13,
        ["UuidV7"] = source => Computed.UuidV7(source).ToString(),
        ["Password"] = source => Computed.Password(source),
    };

    public static IEnumerable<string> PatternNames => Patterns.Keys;

    [VerifyTest]
    [Row("CardNumber", "4111110000000005")]
    [Row("Iban", "DE36000000000000000000")]
    [Row("Isbn13", "9780000000002")]
    [Row("Ean13", "2000000000008")]
    [Row("UuidV7", "019b76da-a800-7000-8000-000000000000")]
    [Row("Password", "Aa0!AAAAAAAA")]
    public void Draws_of_0_give_the_plainest_value(string pattern, string value)
    {
        Assert.Equal(value, Patterns[pattern](GenerateSource.Replay([])));
    }

    [VerifyTest]
    [Row("CardNumber", "6011111908619108 | 4111117126792498 | 378282752445302 | 5555556939398128 | 4111116229735222")]
    [Row("Iban", "CH4719086191017126792 | NL19YPSN2445302693 | CH8339812062297352229 | GB24OMGJ39240440195293 | GB44PTZW22518641782166")]
    [Row("Isbn13", "9789190861912 | 9780171267921 | 9784957524451 | 9783026939394 | 9788120622975")]
    [Row("Ean13", "2919086191015 | 2712679249571 | 2524453026939 | 2939812062297 | 2735222935424")]
    [Row("UuidV7", "0194bfb7-c1b6-71db-bffe-59c0019af252 | 019b6d10-45ae-7da9-ac89-ad7adc55e19f | 019a7528-b3d1-7f43-8c53-51be02880fa9 | 019af9b3-35c1-726c-ace1-bad3eec0a6cb | 019a6c92-2af1-736a-a938-0445b481bd4c")]
    [Row("Password", "Xd9!@zK-OELz | Df6_+Th-r1lP | Lk5%CTs*Z&c+ | We2!vVV&1dnW | Gg9%ojSZW*Uf")]
    public void A_fixed_seed_gives_the_same_values(string pattern, string values)
    {
        var source = new GenerateSource(Seed);

        Assert.Equal(values, string.Join(" | ", Enumerable.Range(0, 5).Select(_ => Patterns[pattern](source))));
    }

    [VerifyTest]
    [RowSource(nameof(PatternNames))]
    public void A_recorded_value_replays_to_the_same_value(string pattern)
    {
        var make = Patterns[pattern];
        for (var seed = 0; seed < 200; seed++)
        {
            var source = new GenerateSource(seed);
            var value = make(source);

            var replay = GenerateSource.Replay(source.Choices);

            Assert.Equal(value, make(replay));
            Assert.False(replay.Overran);
        }
    }

    [VerifyTest]
    [Row("4111111111111111")]
    [Row("5555555555554444")]
    [Row("378282246310005")]
    [Row("6011111111111117")]
    public void The_Luhn_digit_of_a_published_test_card_is_its_last_digit(string card)
    {
        Assert.Equal(card[^1], Computed.LuhnDigit(card.AsSpan(0, card.Length - 1)));
        Assert.True(PassesLuhn(card));
    }

    [VerifyTest]
    public void Every_seeded_card_number_has_a_test_prefix_and_passes_the_Luhn_check()
    {
        var source = new GenerateSource(Seed);
        var prefixes = new Dictionary<string, int> { ["411111"] = 16, ["555555"] = 16, ["378282"] = 15, ["601111"] = 16 };
        var seen = new HashSet<string>();

        for (var i = 0; i < 1000; i++)
        {
            var card = Computed.CardNumber(source);
            Assert.Matches(new Regex(@"^\d+$"), card);
            Assert.Equal(prefixes[card[..6]], card.Length);
            Assert.True(PassesLuhn(card), card);
            seen.Add(card[..6]);
        }

        Assert.Equal(4, seen.Count);
    }

    [VerifyTest]
    [Row("DE", "370400440532013000", "89")]
    [Row("GB", "WEST12345698765432", "82")]
    [Row("NL", "ABNA0417164300", "91")]
    [Row("AT", "1904300234573201", "61")]
    [Row("CH", "00762011623852957", "93")]
    public void The_check_digits_of_a_published_IBAN_are_its_third_and_fourth_characters(string country, string account, string check)
    {
        Assert.Equal(check, Computed.IbanCheckDigits(country, account));
    }

    [VerifyTest]
    public void Every_seeded_IBAN_has_the_length_of_its_country_and_passes_the_mod_97_check()
    {
        var source = new GenerateSource(Seed);
        var lengths = new Dictionary<string, int> { ["DE"] = 22, ["GB"] = 22, ["NL"] = 18, ["AT"] = 20, ["CH"] = 21 };
        var seen = new HashSet<string>();

        for (var i = 0; i < 1000; i++)
        {
            var iban = Computed.Iban(source);
            Assert.Matches(new Regex(@"^[A-Z]{2}\d{2}[A-Z0-9]+$"), iban);
            Assert.Equal(lengths[iban[..2]], iban.Length);
            Assert.True(Mod97(iban) == 1, iban);
            seen.Add(iban[..2]);
        }

        Assert.Equal(5, seen.Count);
    }

    [VerifyTest]
    public void An_ISBN_draws_each_digit_after_978_and_ends_in_its_check_digit()
    {
        var source = GenerateSource.Replay([0, 3, 0, 6, 4, 0, 6, 1, 5]);

        Assert.Equal("9780306406157", Computed.Isbn13(source));
        Assert.Equal(9, source.Choices.Count);
    }

    [VerifyTest]
    public void Every_seeded_ISBN_and_EAN_passes_the_GTIN_check()
    {
        var source = new GenerateSource(Seed);

        for (var i = 0; i < 1000; i++)
        {
            var isbn = Computed.Isbn13(source);
            var ean = Computed.Ean13(source);
            Assert.Matches(new Regex(@"^978\d{10}$"), isbn);
            Assert.Matches(new Regex(@"^2\d{12}$"), ean);
            Assert.True(PassesGtin(isbn), isbn);
            Assert.True(PassesGtin(ean), ean);
        }
    }

    [VerifyTest]
    public void Every_seeded_UUID_is_version_7_with_a_time_up_to_a_year_before_the_reference()
    {
        var source = new GenerateSource(Seed);
        var latest = Milliseconds(Dates.Reference);

        for (var i = 0; i < 1000; i++)
        {
            var text = Computed.UuidV7(source).ToString();
            Assert.Equal('7', text[14]);
            Assert.Contains(text[19], "89ab");
            Assert.InRange(long.Parse(text[..8] + text[9..13], NumberStyles.HexNumber, CultureInfo.InvariantCulture), latest - (365L * 86_400_000), latest);
        }

        Assert.Equal(3000, source.Choices.Count);
    }

    [VerifyTest]
    public void A_UUID_takes_the_reference_it_is_given_and_draws_its_time_then_its_random_bits()
    {
        var reference = new DateTime(2020, 5, 1, 0, 0, 0, DateTimeKind.Utc);

        var uuid = Computed.UuidV7(GenerateSource.Replay([1000, 0xABC, 0x123]), reference).ToString();

        Assert.Equal($"{Milliseconds(reference) - 1000:x12}", uuid[..8] + uuid[9..13]);
        Assert.Equal("7abc-8000-000000000123", uuid[14..]);
        Assert.Throws<ArgumentOutOfRangeException>(() => Computed.UuidV7(GenerateSource.Replay([]), new DateTime(1970, 6, 1)));
    }

    [VerifyTest]
    [Row(12)]
    [Row(4)]
    [Row(40)]
    public void Every_seeded_password_starts_with_an_upper_case_letter_a_lower_case_letter_a_digit_and_a_symbol(int length)
    {
        var source = new GenerateSource(Seed);

        for (var i = 0; i < 500; i++)
        {
            var password = Computed.Password(source, length);
            Assert.Matches(new Regex(@"^[A-Z][a-z][0-9][!@#$%&*?\-_+=][A-Za-z0-9!@#$%&*?\-_+=]*$"), password);
            Assert.Equal(length, password.Length);
        }

        Assert.Equal(500 * length, source.Choices.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => Computed.Password(source, 3));
    }

    private static bool PassesLuhn(string digits)
    {
        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            var digit = digits[digits.Length - 1 - i] - '0';
            sum += i % 2 == 1 ? (digit * 2 > 9 ? (digit * 2) - 9 : digit * 2) : digit;
        }

        return sum % 10 == 0;
    }

    private static int Mod97(string iban)
    {
        var rearranged = iban[4..] + iban[..4];
        var number = string.Concat(rearranged.Select(c => char.IsLetter(c) ? (c - 'A' + 10).ToString(CultureInfo.InvariantCulture) : c.ToString()));
        return (int)(BigInteger.Parse(number, CultureInfo.InvariantCulture) % 97);
    }

    private static bool PassesGtin(string digits) =>
        digits.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum() % 10 == 0;

    private static long Milliseconds(DateTime time) => (time.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond;
}
