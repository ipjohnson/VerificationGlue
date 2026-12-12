using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace VerificationGlue.Data.Specs;

public class EnglishDataSpecs
{
    private static readonly EnglishData English = new();

    public static IEnumerable<string> ListFiles =>
    [
        "first-names-female", "first-names-male", "last-names", "place-words", "place-suffixes", "place-prefixes",
        "place-second-words", "real-cities", "street-types", "us-states", "countries", "currencies", "company-endings",
        "industries", "departments", "job-seniorities", "job-roles", "product-adjectives", "product-materials",
        "product-nouns", "lorem-words", "phone-formats", "postal-code-formats", "street-address-formats",
        "secondary-address-formats", "email-formats", "email-domains", "realistic-email-domains", "realistic-phone-formats",
        "name-tokens",
    ];

    [VerifyTest]
    public void Every_list_file_has_a_list()
    {
        var files = Directory.GetFiles(ListDirectory(), "*.txt").Select(Path.GetFileNameWithoutExtension);

        Assert.Equal(ListFiles.Order(StringComparer.Ordinal), files.Order(StringComparer.Ordinal));
    }

    [VerifyTest]
    public void The_blob_holds_the_text_of_every_list_file()
    {
        var files = Directory.GetFiles(ListDirectory(), "*.txt")
            .ToDictionary(file => Path.GetFileNameWithoutExtension(file)!, file => File.ReadAllText(file).Replace("\r\n", "\n").TrimEnd('\n'));

        var blob = EnglishData.ExpandBlob();

        Assert.Equal(files.Keys.Order(StringComparer.Ordinal), blob.Keys.Order(StringComparer.Ordinal));
        foreach (var (name, text) in files)
        {
            Assert.Equal(text, blob[name]);
        }
    }

    [VerifyTest]
    [RowSource(nameof(ListFiles))]
    public void Each_list_reads_its_file_with_its_entries_in_order(string file)
    {
        var (list, count) = Read(file);
        var values = File.ReadLines(Path.Combine(ListDirectory(), file + ".txt")).Select(line => line.Split('\t')[0]);

        Assert.Equal(count, list.Count);
        Assert.Equal(values, list);
    }

    [VerifyTest]
    [RowSource(nameof(ListFiles))]
    public void A_weighted_list_starts_with_its_heaviest_entry(string file)
    {
        var list = Read(file).List;
        if (!list.IsWeighted)
        {
            return;
        }

        var weights = Enumerable.Range(0, list.Count).Select(list.Weight).ToList();
        Assert.Equal(weights.Max(), weights[0]);
    }

    [VerifyTest]
    public void The_first_names_are_the_female_names_then_the_male_names_with_their_weights()
    {
        var all = English.FirstNames;

        Assert.Equal(English.FemaleFirstNames.Concat(English.MaleFirstNames), all);
        Assert.Equal(English.MaleFirstNames.Weight(0), all.Weight(English.FemaleFirstNames.Count));
    }

    [VerifyTest]
    public void The_lists_are_expanded_once_and_shared()
    {
        Assert.Same(English.LastNames, new EnglishData().LastNames);
        Assert.Same(English.PlaceSuffixes, new EnglishData().PlaceSuffixes);
    }

    [VerifyTest]
    public void A_reduced_city_reads_Smithton()
    {
        var source = GenerateSource.Replay([0, 0]);

        var city = English.JoinPlace(English.LastNames.Pick(source), English.PlaceSuffixes.Pick(source));

        Assert.Equal("Smithton", city);
    }

    [VerifyTest]
    public void A_real_city_has_its_state_and_coordinates_in_the_United_States_and_a_street_type_its_abbreviation()
    {
        Assert.Equal(("New York", "NY", "40.71", "-74.01"), (English.RealCities[0], English.RealCities.Field(0, 1), English.RealCities.Field(0, 2), English.RealCities.Field(0, 3)));
        Assert.Equal(("Street", "St"), (English.StreetTypes[0], English.StreetTypes.Field(0, 1)));
        Assert.All(Enumerable.Range(0, English.RealCities.Count), i =>
        {
            Assert.Matches("^[A-Z]{2}$", English.RealCities.Field(i, 1));
            Assert.InRange(double.Parse(English.RealCities.Field(i, 2), CultureInfo.InvariantCulture), 24.5, 49.4);
            Assert.InRange(double.Parse(English.RealCities.Field(i, 3), CultureInfo.InvariantCulture), -124.8, -66.9);
        });
    }

    [VerifyTest]
    public void Phone_is_the_first_phone_format()
    {
        Assert.Equal(English.PhoneFormats[0], English.Phone.Pattern);
    }

    [VerifyTest]
    public void Every_phone_format_is_in_the_range_reserved_for_fiction()
    {
        var source = new GenerateSource(81723);

        foreach (var format in English.PhoneFormats)
        {
            for (var i = 0; i < 20; i++)
            {
                Assert.Matches(new Regex(@"(^|\D)555[-. ]?01\d{2}$"), new Template(format).Fill(source));
            }
        }
    }

    [VerifyTest]
    public void A_state_has_its_postal_abbreviation_and_the_most_populous_comes_first()
    {
        var states = English.UsStates;

        Assert.Equal(("California", "CA", "900", "961"), (states[0], states.Field(0, 1), states.Field(0, 2), states.Field(0, 3)));
        Assert.True(states.IsWeighted);
        Assert.Equal(50, Enumerable.Range(0, states.Count).Select(i => states.Field(i, 1)).Distinct().Count());
        Assert.All(Enumerable.Range(0, states.Count), i => Assert.Matches("^[A-Z]{2}$", states.Field(i, 1)));
    }

    [VerifyTest]
    public void The_ZIP_prefix_ranges_of_the_states_are_three_digits_and_do_not_overlap()
    {
        var states = English.UsStates;
        var ranges = Enumerable.Range(0, states.Count)
            .Select(i => (Low: int.Parse(states.Field(i, 2), CultureInfo.InvariantCulture), High: int.Parse(states.Field(i, 3), CultureInfo.InvariantCulture)))
            .OrderBy(range => range.Low)
            .ToList();

        Assert.All(Enumerable.Range(0, states.Count), i => Assert.Matches("^[0-9]{3} [0-9]{3}$", states.Field(i, 2) + " " + states.Field(i, 3)));
        Assert.All(ranges, range => Assert.True(range.Low <= range.High, $"{range.Low} to {range.High}"));
        Assert.All(ranges.Zip(ranges.Skip(1)), pair => Assert.True(pair.First.High < pair.Second.Low, $"{pair.First} and {pair.Second}"));
    }

    [VerifyTest]
    public void A_country_has_its_alpha_2_and_alpha_3_codes_and_the_United_States_comes_first()
    {
        var countries = English.Countries;
        var indexes = Enumerable.Range(0, countries.Count).ToList();

        Assert.Equal(("United States", "US", "USA"), (countries[0], countries.Field(0, 1), countries.Field(0, 2)));
        Assert.All(indexes, i => Assert.Matches("^[A-Z]{2}$", countries.Field(i, 1)));
        Assert.All(indexes, i => Assert.Matches("^[A-Z]{3}$", countries.Field(i, 2)));
        Assert.Equal(countries.Count, indexes.Select(i => countries.Field(i, 1)).Distinct().Count());
        Assert.Equal(countries.Count, indexes.Select(i => countries.Field(i, 2)).Distinct().Count());
    }

    [VerifyTest]
    public void A_currency_has_its_name_number_and_decimal_places_and_USD_comes_first()
    {
        var currencies = English.Currencies;
        var indexes = Enumerable.Range(0, currencies.Count).ToList();
        var euro = currencies.ToList().IndexOf("EUR");
        var yen = currencies.ToList().IndexOf("JPY");

        Assert.Equal(("USD", "US Dollar", "840", "2"), (currencies[0], currencies.Field(0, 1), currencies.Field(0, 2), currencies.Field(0, 3)));
        Assert.Equal(("Euro", "2"), (currencies.Field(euro, 1), currencies.Field(euro, 3)));
        Assert.Equal("0", currencies.Field(yen, 3));
        Assert.All(indexes, i => Assert.Matches("^[A-Z]{3}$", currencies[i]));
        Assert.All(indexes, i => Assert.Matches("^[0-9]{3}$", currencies.Field(i, 2)));
        Assert.All(indexes, i => Assert.Matches("^[0-4]$", currencies.Field(i, 3)));
    }

    [VerifyTest]
    public void The_lorem_words_start_with_lorem_ipsum_and_are_lower_case()
    {
        Assert.Equal(["lorem", "ipsum", "dolor", "sit", "amet"], English.LoremWords.Take(5));
        Assert.All(English.LoremWords, word => Assert.Matches("^[a-z]{2,}$", word));
    }

    [VerifyTest]
    public void An_email_format_ends_at_a_domain_that_is_reserved_for_examples()
    {
        Assert.All(English.EmailFormats, format => Assert.EndsWith("@{domain}", format));
        Assert.Equal(["example.com", "example.org", "example.net"], English.EmailDomains);
    }

    [VerifyTest]
    public void An_address_format_names_only_the_parts_the_combinations_fill()
    {
        var parts = English.StreetAddressFormats.Concat(English.SecondaryAddressFormats).Concat(English.EmailFormats)
            .SelectMany(format => Regex.Matches(format, @"\{([a-z]+)\}").Select(match => match.Groups[1].Value))
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(["abbreviation", "domain", "f", "first", "l", "last", "name", "number", "ordinal", "type"], parts);
        Assert.All(English.PostalCodeFormats, format => Assert.Matches("^[#-]+$", format));
    }

    [VerifyTest]
    public void A_name_token_has_a_kind_and_an_alias_stands_for_a_token_that_is_not_an_alias()
    {
        var tokens = English.NameTokens;
        var kinds = Enumerable.Range(0, tokens.Count).ToDictionary(i => tokens[i], i => tokens.Field(i, 1));

        Assert.All(kinds.Keys, token => Assert.Matches("^[a-z0-9]+$", token));
        Assert.All(kinds.Values, kind => Assert.Contains(kind, new[] { "pattern", "alias", "prefix", "modifier", "unit", "context" }));
        Assert.All(Enumerable.Range(0, tokens.Count).Where(i => tokens.Field(i, 1) == "alias"), i =>
        {
            Assert.True(kinds.TryGetValue(tokens.Field(i, 2), out var kind), $"'{tokens[i]}' stands for '{tokens.Field(i, 2)}', which is not a token.");
            Assert.NotEqual("alias", kind);
        });
        Assert.Equal(("qty", "alias", "quantity"), Token("qty"));
        Assert.Equal(("email", "pattern", "email"), Token("email"));

        (string, string, string) Token(string token)
        {
            var i = tokens.ToList().IndexOf(token);
            return (tokens[i], tokens.Field(i, 1), tokens.Field(i, 2));
        }
    }

    [VerifyTest]
    public void A_language_pack_overrides_what_differs_and_keeps_the_rest()
    {
        var pack = new PackData();

        Assert.Equal("Müllersdorf", pack.JoinPlace("Müller", pack.PlaceSuffixes[0]));
        Assert.Equal("0### #######", pack.Phone.Pattern);
        Assert.Same(English.LastNames, pack.LastNames);
    }

    private static (Dataset List, int Count) Read(string file) => file switch
    {
        "first-names-female" => (English.FemaleFirstNames, 100),
        "first-names-male" => (English.MaleFirstNames, 100),
        "last-names" => (English.LastNames, 200),
        "place-words" => (English.PlaceWords, 60),
        "place-suffixes" => (English.PlaceSuffixes, 33),
        "place-prefixes" => (English.PlacePrefixes, 9),
        "place-second-words" => (English.PlaceSecondWords, 10),
        "real-cities" => (English.RealCities, 50),
        "street-types" => (English.StreetTypes, 15),
        "us-states" => (English.UsStates, 50),
        "countries" => (English.Countries, 249),
        "currencies" => (English.Currencies, 155),
        "company-endings" => (English.CompanyEndings, 15),
        "industries" => (English.Industries, 20),
        "departments" => (English.Departments, 20),
        "job-seniorities" => (English.JobSeniorities, 13),
        "job-roles" => (English.JobRoles, 20),
        "product-adjectives" => (English.ProductAdjectives, 60),
        "product-materials" => (English.ProductMaterials, 20),
        "product-nouns" => (English.ProductNouns, 60),
        "lorem-words" => (English.LoremWords, 200),
        "phone-formats" => (English.PhoneFormats, 5),
        "postal-code-formats" => (English.PostalCodeFormats, 2),
        "street-address-formats" => (English.StreetAddressFormats, 4),
        "secondary-address-formats" => (English.SecondaryAddressFormats, 6),
        "email-formats" => (English.EmailFormats, 8),
        "email-domains" => (English.EmailDomains, 3),
        "realistic-email-domains" => (English.RealisticEmailDomains, 10),
        "realistic-phone-formats" => (English.RealisticPhoneFormats, 11),
        "name-tokens" => (English.NameTokens, 347),
        _ => throw new ArgumentOutOfRangeException(nameof(file), file, "No list reads this file."),
    };

    private static string ListDirectory()
    {
        var project = typeof(EnglishDataSpecs).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "VerificationGlue.ProjectDirectory").Value!;
        return Path.GetFullPath(Path.Combine(project, "..", "..", "src", "VerificationGlue.Data", "en"));
    }

    private sealed class PackData : EnglishData
    {
        private static readonly Dataset Suffixes = new(["dorf", "hausen"]);

        public override Dataset PlaceSuffixes => Suffixes;

        public override Template Phone => "0### #######";

        public override string JoinPlace(string root, string suffix) => root + "s" + suffix;
    }
}
