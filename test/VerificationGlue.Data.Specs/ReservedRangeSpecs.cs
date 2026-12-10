using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace VerificationGlue.Data.Specs;

public class ReservedRangeSpecs
{
    private const long Seed = 81723;

    private static readonly EnglishData English = new();

    private static readonly Dictionary<string, Func<GenerateSource, string>> Patterns = new()
    {
        ["Email"] = English.Email,
        ["PhoneNumber"] = English.PhoneNumber,
        ["DocumentationIPv4"] = source => Computed.DocumentationIPv4(source).ToString(),
        ["DocumentationIPv6"] = source => Computed.DocumentationIPv6(source).ToString(),
    };

    public static IEnumerable<string> PatternNames => Patterns.Keys;

    [VerifyTest]
    [Row("Email", "mary.smith@example.com")]
    [Row("PhoneNumber", "(000) 555-0100")]
    [Row("DocumentationIPv4", "192.0.2.1")]
    [Row("DocumentationIPv6", "2001:db8::")]
    public void Draws_of_0_give_the_plainest_value(string pattern, string value)
    {
        Assert.Equal(value, Patterns[pattern](GenerateSource.Replay([])));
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
    [Row("Email", "nathan@example.com | benjaminbennett@example.net | angelawilliams@example.net | deborahh@example.net | cody_anderson@example.net")]
    [Row("PhoneNumber", "555-0119 | (861) 555-0191 | (171) 555-0126 | +1 924 555 0195 | +1 524 555 0145")]
    [Row("DocumentationIPv4", "203.0.113.30 | 203.0.113.2 | 203.0.113.177 | 192.0.2.243 | 192.0.2.17")]
    [Row("DocumentationIPv6", "2001:db8:ea22:2d8f:1db8:51a:2096:69b2 | 2001:db8:fff9:6700:155:59cb:8885:88db | 2001:db8:da9f:c033:b226:b5eb:7157:867e | 2001:db8:2318:9d3e:f434:2448:235e:42bc | 2001:db8:314d:46f8:110b:886d:28f:cb94")]
    public void A_fixed_seed_gives_the_same_values(string pattern, string values)
    {
        var source = new GenerateSource(Seed);

        Assert.Equal(values, string.Join(" | ", Enumerable.Range(0, 5).Select(_ => Patterns[pattern](source))));
    }

    [VerifyTest]
    [Row(new ulong[] { 0, 0 }, "ava.harrison@example.com")]
    [Row(new ulong[] { 4, 4, 2, 1 }, "ava.harrison42@example.org")]
    [Row(new ulong[] { 2, 2 }, "aharrison@example.net")]
    [Row(new ulong[] { 6, 0 }, "harrison.ava@example.com")]
    public void An_email_draws_its_format_then_each_part_in_order(ulong[] choices, string email)
    {
        var source = GenerateSource.Replay(choices);

        Assert.Equal(email, English.Email(source, "Ava", "Harrison"));
        Assert.Equal(choices.Length, source.Choices.Count);
    }

    [VerifyTest]
    public void An_email_leaves_out_what_is_not_a_letter_or_a_digit()
    {
        Assert.Equal("maryjane.obrien@example.com", English.Email(GenerateSource.Replay([]), "Mary-Jane", "O'Brien"));
    }

    [VerifyTest]
    public void Every_seeded_email_is_valid_and_at_a_reserved_domain()
    {
        var source = new GenerateSource(Seed);
        var attribute = new EmailAddressAttribute();

        for (var i = 0; i < 1000; i++)
        {
            var email = English.Email(source);
            Assert.Matches(new Regex(@"^[a-z0-9._]+@example\.(com|org|net)$"), email);
            Assert.True(attribute.IsValid(email), email);
        }
    }

    [VerifyTest]
    public void Every_seeded_phone_number_is_in_555_0100_to_555_0199()
    {
        var source = new GenerateSource(Seed);
        var attribute = new PhoneAttribute();

        for (var i = 0; i < 1000; i++)
        {
            var phone = English.PhoneNumber(source);
            Assert.Matches(new Regex(@"55501\d\d$"), Regex.Replace(phone, @"\D", ""));
            Assert.True(attribute.IsValid(phone), phone);
        }
    }

    [VerifyTest]
    public void A_phone_number_draws_its_format_then_each_digit()
    {
        var source = GenerateSource.Replay([0, 6, 1, 4, 4, 8]);

        Assert.Equal("(614) 555-0148", English.PhoneNumber(source));
        Assert.Equal(6, source.Choices.Count);
    }

    [VerifyTest]
    public void Every_seeded_IPv4_address_is_a_host_of_a_documentation_range()
    {
        var source = new GenerateSource(Seed);
        var ranges = new[] { "192.0.2.", "198.51.100.", "203.0.113." };
        var seen = new HashSet<string>();

        for (var i = 0; i < 1000; i++)
        {
            var address = Computed.DocumentationIPv4(source).ToString();
            var range = Assert.Single(ranges, address.StartsWith);
            Assert.InRange(int.Parse(address[range.Length..]), 1, 254);
            seen.Add(range);
        }

        Assert.Equal(3, seen.Count);
        Assert.Equal("203.0.113.14", Computed.DocumentationIPv4(GenerateSource.Replay([2, 13])).ToString());
    }

    [VerifyTest]
    public void Every_seeded_IPv6_address_is_in_2001_db8()
    {
        var source = new GenerateSource(Seed);

        for (var i = 0; i < 1000; i++)
        {
            var address = Computed.DocumentationIPv6(source);
            Assert.Equal(AddressFamily.InterNetworkV6, address.AddressFamily);
            Assert.Equal(new byte[] { 0x20, 0x01, 0x0d, 0xb8 }, address.GetAddressBytes()[..4]);
        }

        Assert.Equal(2000, source.Choices.Count);
        Assert.Equal(IPAddress.Parse("2001:db8:0:1::2"), Computed.DocumentationIPv6(GenerateSource.Replay([1, 2])));
    }
}
