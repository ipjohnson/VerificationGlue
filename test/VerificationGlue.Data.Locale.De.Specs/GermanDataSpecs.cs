using System.Globalization;
using System.Text.RegularExpressions;

namespace VerificationGlue.Data.Locale.De.Specs;

/// <summary>A pack of the region <c>de-LI</c> for the specs, which gives its own last names and keeps every other list and rule of <c>de</c>.</summary>
[LanguagePack("de-LI")]
public sealed class RegionData : GermanData
{
    private static readonly Dataset s_lastNames = new(["Regional"]);

    protected override Dataset? FindList(string name) => name == Dataset.LastName ? s_lastNames : base.FindList(name);
}

public sealed class Person
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Company { get; set; } = "";
}

/// <summary>A type with the parts of an address, so its plan draws them from one <see cref="EnglishData.Address"/>.</summary>
public sealed class Home
{
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public string Country { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

/// <summary>Values whose members each draw on their own, with no address beside them.</summary>
public sealed class Letter
{
    public string City { get; set; } = "";
    public string Address { get; set; } = "";
    public string County { get; set; } = "";
}

/// <summary>
/// The German pack of "Languages" in docs/design/generated-data.md: its lists, the joining rule with the linking s,
/// the street order, the phone and postal templates, the German address, and that a <c>de</c> culture picks it while
/// the machine's culture never does.
/// </summary>
public class GermanDataSpecs
{
    private static readonly string[] s_states = ["NW", "BY", "BW", "NI", "HE", "RP", "SN", "BE", "SH", "BB", "ST", "TH", "HH", "MV", "SL", "HB"];

    private static readonly Regex s_street = new(@"^\p{Lu}\p{Ll}+(straße|weg|allee|platz|gasse|ring|str\.|pl\.) [1-9][0-9]{0,2}$");

    private static readonly Regex s_phone = new(@"^(030 23125[0-9]{3}|069 90009[0-9]{3}|040 66969[0-9]{3}|0221 4710[0-9]{3}|089 99998[0-9]{3}|0171 39200[0-9]{2}|0176 040690[0-9]{2}|\+49 30 23125[0-9]{3})$");

    private static GermanData German => (GermanData)Locales.For("de");

    [VerifyTest]
    public void The_registration_adds_the_pack_for_de_and_each_de_culture_falls_back_to_it()
    {
        Assert.Contains("de", Locales.Cultures, StringComparer.OrdinalIgnoreCase);
        Assert.IsType<GermanData>(Locales.For("de"));
        Assert.IsType<GermanData>(Locales.For("de-DE"));
        Assert.IsType<GermanData>(Locales.For("DE-at"));
        Assert.IsType<GermanData>(Locales.For("de-CH"));
        Assert.IsType<RegionData>(Locales.For("de-LI"));
        Assert.Same(Locales.English, Locales.For("en"));
        Assert.Same(Locales.English, Locales.For("fr-FR"));
        Assert.Same(Locales.English, Locales.For("den"));
    }

    [VerifyTest]
    public void The_blob_holds_one_file_for_each_German_list_and_the_rest_stay_English()
    {
        Assert.Equal(
            ["company-endings", "first-names-female", "first-names-male", "last-names", "phone-formats", "place-prefixes", "place-second-words",
             "place-suffixes", "place-words", "postal-code-formats", "real-cities", "realistic-phone-formats", "secondary-address-formats", "street-address-formats",
             "street-types", "us-states"],
            GermanData.BlobLists.Files.Order(StringComparer.Ordinal));

        var german = German;
        Assert.Equal("Müller", german.LastNames[0]);
        Assert.True(german.LastNames.IsWeighted);
        Assert.Equal(100, german.LastNames.Count);
        Assert.Equal(10000, german.LastNames.Weight(0));
        Assert.Equal(100, german.LastNames.Weight(99));
        Assert.Equal(100, german.FemaleFirstNames.Count);
        Assert.Equal(100, german.MaleFirstNames.Count);
        Assert.Equal(german.FemaleFirstNames.Concat(german.MaleFirstNames), german.FirstNames);
        Assert.True(german.FirstNames.IsWeighted);
        Assert.Equal(["dorf", "hausen", "heim", "berg", "feld", "bach", "stadt", "ingen"], german.PlaceSuffixes);
        Assert.Equal("straße", german.StreetTypes[0]);
        Assert.Equal("str.", german.StreetTypes.Field(0, 1));
        Assert.Equal(16, german.UsStates.Count);
        Assert.Equal(s_states, Enumerable.Range(0, german.UsStates.Count).Select(i => german.UsStates.Field(i, 1)));
        Assert.Equal(30, german.RealCities.Count);
        Assert.All(Enumerable.Range(0, german.RealCities.Count), i => Assert.Contains(german.RealCities.Field(i, 1), s_states));
        Assert.Equal(["#####"], german.PostalCodeFormats);
        Assert.Equal("030 23125###", german.Phone.Pattern);
        Assert.Equal("GmbH", german.CompanyEndings[0]);
        Assert.Same(Locales.English.Countries, german.Countries);
        Assert.Same(Locales.English.Departments, german.Departments);
        Assert.Same(Locales.English.EmailDomains, german.EmailDomains);
        Assert.Same(Locales.English.NameTokens, german.NameTokens);
    }

    [VerifyTest]
    [Row("Müller", "dorf", "Müllersdorf")]
    [Row("Hoffmann", "hausen", "Hoffmannshausen")]
    [Row("Wagner", "Stadt", "Wagnersstadt")]
    [Row("Linden", "berg", "Lindenberg")]
    [Row("Schulze", "dorf", "Schulzendorf")]
    [Row("Fuchs", "berg", "Fuchsberg")]
    [Row("Weiß", "heim", "Weißheim")]
    [Row("Schulz", "feld", "Schulzfeld")]
    [Row("Linden", "ingen", "Lindingen")]
    [Row("Franke", "ingen", "Frankingen")]
    [Row("Müller", "ingen", "Mülleringen")]
    [Row("Wolf", "", "Wolf")]
    public void JoinPlace_joins_with_the_linking_s_after_a_name_and_without_it_after_en_or_before_a_vowel(string root, string suffix, string city)
    {
        Assert.Equal(city, German.JoinPlace(root, suffix));
    }

    [VerifyTest]
    public void A_draw_of_0_at_each_step_gives_the_plainest_German_values()
    {
        var german = German;

        Assert.Equal("Müllersdorf", german.City(GenerateSource.Replay([])));
        Assert.Equal("Müllerstraße 1", german.Street(GenerateSource.Replay([])));
        Assert.Equal("Landkreis Müllersdorf", german.County(GenerateSource.Replay([])));
        Assert.Equal("00000", german.PostalCode(GenerateSource.Replay([])));
        Assert.Equal("030 23125000", german.PhoneNumber(GenerateSource.Replay([])));
        Assert.Equal("Wohnung 00", german.SecondaryAddress(GenerateSource.Replay([])));
        Assert.Equal("Emilia Müller", german.FullName(GenerateSource.Replay([])));
        Assert.Equal("Müller GmbH", german.Company(GenerateSource.Replay([])));
        Assert.Equal("Müllerstraße 1, 00000 Müllersdorf", german.AddressText(GenerateSource.Replay([])));

        var address = german.Address(GenerateSource.Replay([]));

        Assert.Equal(
            ("Müllerstraße 1", "Müllersdorf", "Nordrhein-Westfalen", "NW", "00000", "Deutschland", "DE", 51.21, 6.76),
            (address.Street, address.City, address.State, address.StateCode, address.PostalCode, address.Country, address.CountryCode, address.Latitude, address.Longitude));
    }

    [VerifyTest]
    public void A_city_is_a_joined_name_with_a_prefix_or_a_river_sometimes_or_a_real_city()
    {
        var german = German;
        var cities = Enumerable.Range(0, 400).Select(seed => german.City(new GenerateSource(seed))).ToList();

        Assert.Contains(cities, city => german.RealCities.Contains(city));
        Assert.Contains(cities, city => german.PlacePrefixes.Any(prefix => city.StartsWith(prefix + " ", StringComparison.Ordinal)));
        Assert.Contains(cities, city => german.PlaceSecondWords.Any(word => city.EndsWith(" " + word, StringComparison.Ordinal)));
        Assert.Contains(cities, city => city.EndsWith("ingen", StringComparison.Ordinal));
        Assert.All(
            cities.Where(city => !german.RealCities.Contains(city)),
            city => Assert.Matches("^(\\p{L}+ )?\\p{Lu}\\p{Ll}+(dorf|hausen|heim|berg|feld|bach|stadt|ingen)( (am|an der|im) \\p{Lu}\\p{Ll}+)?$", city));
    }

    [VerifyTest]
    public void A_street_puts_the_type_after_the_name_and_the_house_number_last()
    {
        var german = German;
        var streets = Enumerable.Range(0, 200).Select(seed => german.Street(new GenerateSource(seed))).ToList();

        Assert.All(streets, street => Assert.Matches(s_street, street));
        Assert.Contains(streets, street => street.Contains("str. ", StringComparison.Ordinal));
        Assert.Contains(streets, street => german.PlaceWords.Any(word => street.StartsWith(word, StringComparison.Ordinal)));
    }

    [VerifyTest]
    public void An_ordinal_has_a_full_stop()
    {
        var ordinals = German.WithLists(new Dictionary<string, Dataset> { [Dataset.StreetAddressFormat] = new(["{ordinal} {name}{type}"]) });

        Assert.Equal("1. Müllerstraße", ordinals.Street(GenerateSource.Replay([])));
        Assert.Equal("23. Müllerstraße", ordinals.Street(GenerateSource.Replay([0, 22])));
    }

    [VerifyTest]
    public void An_address_on_one_line_puts_the_postal_code_before_the_city_and_leaves_out_the_state()
    {
        Assert.Equal("Lindenstraße 12, 10115 Müllersdorf", German.FormatAddress("Lindenstraße 12", "Müllersdorf", "BE", "10115"));
        Assert.All(
            Enumerable.Range(0, 50).Select(seed => German.AddressText(new GenerateSource(seed))),
            line => Assert.Matches(@"^[^,]+ [0-9]{1,3}, [0-9]{5} [^,]+$", line));
    }

    [VerifyTest]
    public void An_address_has_the_state_of_its_real_city_and_a_point_near_the_city_or_the_state_capital()
    {
        var german = German;
        var addresses = Enumerable.Range(0, 300).Select(seed => german.Address(new GenerateSource(seed))).ToList();

        Assert.Contains(addresses, address => german.RealCities.Contains(address.City));
        Assert.All(addresses, address =>
        {
            var state = IndexOf(german.UsStates, address.StateCode);
            Assert.Equal(german.UsStates[state], address.State);
            Assert.Matches("^[0-9]{5}$", address.PostalCode);
            Assert.Matches(s_street, address.Street);
            Assert.Equal(("Deutschland", "DE"), (address.Country, address.CountryCode));

            var city = german.RealCities.ToList().IndexOf(address.City);
            var (list, at) = city >= 0 ? (german.RealCities, city) : (german.UsStates, state);
            if (city >= 0)
            {
                Assert.Equal(german.RealCities.Field(city, 1), address.StateCode);
            }

            Assert.InRange(address.Latitude, Real(list.Field(at, 2)) - 0.02, Real(list.Field(at, 2)) + 0.02);
            Assert.InRange(address.Longitude, Real(list.Field(at, 3)) - 0.02, Real(list.Field(at, 3)) + 0.02);
        });
    }

    [VerifyTest]
    public void Emails_usernames_and_company_domains_write_umlauts_and_sharp_s_in_ASCII()
    {
        var german = German;

        Assert.Equal("juergen.weiss@example.com", german.Email(GenerateSource.Replay([]), "Jürgen", "Weiß"));
        Assert.Equal("oezlem.aeschbacher@shop.example", german.Email(GenerateSource.Replay([]), "Özlem", "Äschbacher", "shop.example"));
        Assert.Equal("zoe.bruehl", german.Username(GenerateSource.Replay([]), "Zoé", "Brühl"));
        Assert.Equal("mueller.example.com", german.CompanyDomain(GenerateSource.Replay([])));
        Assert.All(
            Enumerable.Range(0, 100).Select(seed => german.Email(new GenerateSource(seed))),
            email => Assert.Matches("^[a-z0-9._]+@example\\.(com|org|net)$", email));
    }

    [VerifyTest]
    public void Generated_values_under_a_de_culture_are_German_and_English_without_one()
    {
        var german = German;
        List<Person> people;
        List<Home> homes;
        List<Letter> letters;
        using (Generate.Scope(5, culture: "de-DE"))
        {
            people = Generate.Many<Person>(40);
            homes = Generate.Many<Home>(40);
            letters = Generate.Many<Letter>(40);
        }

        Assert.All(people, person =>
        {
            Assert.Contains(person.LastName, german.LastNames);
            Assert.Contains(person.FirstName, german.FirstNames);
            Assert.Matches(s_phone, person.Phone);
            Assert.Matches("^[a-z0-9._]+@", person.Email);
        });
        Assert.Contains(people, person => german.CompanyEndings.Any(ending => person.Company.EndsWith(" " + ending, StringComparison.Ordinal)));
        Assert.All(homes, home =>
        {
            Assert.Matches(s_street, home.Street);
            Assert.Contains(home.State, s_states);
            Assert.Matches("^[0-9]{5}$", home.PostalCode);
            Assert.Equal("Deutschland", home.Country);
            Assert.InRange(home.Latitude, 47.0, 55.5);
            Assert.InRange(home.Longitude, 5.5, 15.5);
        });
        Assert.All(letters, letter =>
        {
            Assert.Matches(@"^[^,]+ [0-9]{1,3}, [0-9]{5} [^,]+$", letter.Address);
            Assert.StartsWith("Landkreis ", letter.County, StringComparison.Ordinal);
        });

        Assert.All(People("de-AT"), person => Assert.Contains(person.LastName, german.LastNames));
        Assert.All(People("de-LI"), person => Assert.Equal("Regional", person.LastName));
        foreach (var culture in new[] { null, "en-US", "fr" })
        {
            Assert.All(People(culture), person =>
            {
                Assert.Contains(person.LastName, Locales.English.LastNames);
                Assert.DoesNotMatch(s_phone, person.Phone);
            });
        }
    }

    [VerifyTest]
    public void The_machine_culture_never_picks_the_pack()
    {
        var english = People("en").Select(person => person.LastName).ToList();
        var previous = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        List<string> underMachine;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            underMachine = People(null).Select(person => person.LastName).ToList();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = previous;
        }

        Assert.Equal(english, underMachine);
    }

    [VerifyTest]
    public void A_list_replaced_on_top_of_the_pack_keeps_the_German_rules()
    {
        var copy = German.WithLists(new Dictionary<string, Dataset> { [Dataset.PlaceSuffix] = new(["burg"]) });

        Assert.IsType<GermanData>(copy);
        Assert.Equal("Müllersburg", copy.City(GenerateSource.Replay([])));
        Assert.Same(German.LastNames, copy.LastNames);
        Assert.Equal("dorf", German.PlaceSuffixes[0]);
    }

    [VerifyTest]
    public void The_same_seed_gives_the_same_German_values()
    {
        Assert.Equal(
            People("de-DE").Select(person => person.FirstName + " " + person.LastName + " " + person.Phone),
            People("de-DE").Select(person => person.FirstName + " " + person.LastName + " " + person.Phone));
    }

    private static List<Person> People(string? culture)
    {
        using var scope = Generate.Scope(11, culture: culture);
        return Generate.Many<Person>(30);
    }

    [VerifyTest]
    public void Realistic_gives_German_phone_numbers_outside_the_drama_blocks_and_the_English_com_domains()
    {
        using var scope = Generate.Scope(12, profile: Profiles.Realistic, culture: "de-DE");

        var people = Generate.Many<Person>(100);

        Assert.All(people, person =>
        {
            Assert.DoesNotMatch(s_phone, person.Phone);
            Assert.Matches(@"^(0\d{2,3} \d{7,8}|\+49 30 \d{7})$", person.Phone);
            Assert.Contains(Locales.English.RealisticEmailDomains, domain => person.Email.EndsWith("." + domain, StringComparison.Ordinal) || person.Email.EndsWith("@" + domain, StringComparison.Ordinal));
        });
        Assert.Equal(12, German.RealisticPhoneFormats.Count);
        Assert.Same(Locales.English.RealisticEmailDomains, German.RealisticEmailDomains);
    }

    private static int IndexOf(Dataset list, string code)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list.Field(i, 1) == code)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"No state has the code '{code}'.");
    }

    private static double Real(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
}
