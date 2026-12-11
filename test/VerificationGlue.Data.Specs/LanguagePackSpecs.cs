using System.Globalization;
using System.Text.RegularExpressions;

namespace VerificationGlue.Data.Specs;

/// <summary>
/// A language pack for the specs, under the culture <c>eo</c>, which no other spec uses. Its lists are the files in
/// <c>eo/</c>, which the build compiles into its blob as it compiles a real pack's.
/// </summary>
[LanguagePack("eo")]
public partial class TestPackData : EnglishData
{
    internal static byte[] BlobBytes => Blob.ToArray();

    internal const int TextLength = BlobLength;

    internal static LanguageLists Lists => Holder.Value;

    protected override Dataset? FindList(string name) => Holder.Value.Find(name) ?? base.FindList(name);

    public override string JoinPlace(string root, string suffix) => root + suffix;

    public override string FormatAddress(string street, string city, string state, string postalCode) => $"{street}, {postalCode} {city}";

    protected override string Ordinal(int number) => number.ToString(CultureInfo.InvariantCulture) + "-a";

    private static class Holder
    {
        internal static readonly LanguageLists Value = new(Blob, BlobLength);
    }
}

/// <summary>The pack of the region <c>eo-RG</c>, which gives its own last names and keeps every other list and rule of <c>eo</c>.</summary>
[LanguagePack("eo-RG")]
public sealed class TestRegionData : TestPackData
{
    private static readonly Dataset s_lastNames = new(["Regiona"]);

    protected override Dataset? FindList(string name) => name == Dataset.LastName ? s_lastNames : base.FindList(name);
}

public sealed class Letter
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string City { get; set; } = "";
    public string Street { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Department { get; set; } = "";
}

/// <summary>A postal code with no street or city beside it, so its plan draws it from the postal code templates and not from <see cref="EnglishData.Address"/>.</summary>
public sealed class PostBox
{
    public string PostalCode { get; set; } = "";
}

/// <summary>
/// "Languages" in docs/design/generated-data.md: the culture of the scope picks the pack, a region falls back to its
/// language and then to English for each list, a <see cref="EnglishData.WithLists"/> copy replaces lists on top of a
/// pack, and the machine's culture never changes the data.
/// </summary>
public class LanguagePackSpecs
{
    private static readonly string[] s_packNames = ["Zamenhof", "Verda", "Stelo"];

    [VerifyTest]
    public void The_registration_adds_each_pack_and_a_culture_falls_back_to_the_culture_above_it_then_to_English()
    {
        Assert.Contains("eo", Locales.Cultures, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("eo-RG", Locales.Cultures, StringComparer.OrdinalIgnoreCase);
        Assert.IsType<TestPackData>(Locales.For("eo"));
        Assert.IsType<TestPackData>(Locales.For("eo-XX"));
        Assert.IsType<TestRegionData>(Locales.For("eo-RG"));
        Assert.IsType<TestRegionData>(Locales.For("EO-rg-variant"));
        Assert.Same(Locales.English, Locales.For("eox"));
        Assert.Same(Locales.English, Locales.For("fr-CA"));
        Assert.Same(Locales.English, Locales.For("en"));
        Assert.Same(Locales.English, Locales.For(""));
        Assert.Throws<ArgumentException>(() => Locales.Add(" ", new EnglishData()));
    }

    [VerifyTest]
    public void Each_list_comes_from_the_nearest_pack_that_holds_it_and_the_rest_from_English()
    {
        var pack = Locales.For("eo");
        var region = Locales.For("eo-RG");

        Assert.Equal(["Regiona"], region.LastNames);
        Assert.Equal(s_packNames, pack.LastNames);
        Assert.True(pack.LastNames.IsWeighted);
        Assert.Same(pack.PlaceSuffixes, region.PlaceSuffixes);
        Assert.Equal(["urbo", "vilaĝo"], region.PlaceSuffixes);
        Assert.Equal(["Klara", "Lidia"], pack.FirstNames);
        Assert.Same(Locales.English.MaleFirstNames, pack.MaleFirstNames);
        Assert.Same(Locales.English.Countries, region.Countries);
        Assert.Equal("0### ######", region.Phone.Pattern);
    }

    [VerifyTest]
    public void Generated_values_use_the_pack_of_the_scope_and_English_without_one()
    {
        var letters = Letters("eo");

        Assert.All(letters, letter =>
        {
            Assert.Contains(letter.LastName, s_packNames);
            Assert.Contains(letter.FirstName, new[] { "Klara", "Lidia" });
            Assert.Matches("^0[0-9]{3} [0-9]{6}$", letter.Phone);
            Assert.Matches("^([0-9]{1,2}-a )?[A-Za-z]+strato( [0-9]{1,4})?$", letter.Street);
            Assert.Matches(", EO-[0-9]{4} ", letter.Address);
            Assert.Contains(letter.Department, Locales.English.Departments);
        });
        Assert.Contains(letters, letter => Regex.IsMatch(letter.City, "^(Arbo|Monto|Lago|Zamenhof|Verda|Stelo)(urbo|vilaĝo)$"));
        Assert.Contains(letters, letter => letter.Street.Contains("-a ", StringComparison.Ordinal));
        using (Generate.Scope(3, culture: "eo"))
        {
            Assert.All(Generate.Many<PostBox>(10), box => Assert.Matches("^EO-[0-9]{4}$", box.PostalCode));
        }

        Assert.All(Letters("eo-RG"), letter => Assert.Equal("Regiona", letter.LastName));
        Assert.All(Letters(null), letter => Assert.DoesNotContain(letter.LastName, s_packNames));
        Assert.All(Letters("fr"), letter => Assert.DoesNotContain(letter.LastName, s_packNames));
    }

    [VerifyTest]
    public void The_machine_culture_never_picks_the_pack()
    {
        var english = Letters("en").Select(letter => letter.LastName + "|" + letter.City).ToList();
        var previous = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        List<string> underMachine;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("eo");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("eo");
            underMachine = Letters(null).Select(letter => letter.LastName + "|" + letter.City).ToList();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = previous;
        }

        Assert.Equal(english, underMachine);
    }

    [VerifyTest]
    public void A_replay_after_the_scope_ends_reads_the_pack_of_the_scope_the_value_began_in()
    {
        var listener = new Collector();
        var previous = GenerateReports.Listener;
        Letter letter;
        GenerateReports.Listener = listener;
        try
        {
            using (Generate.Scope(17, culture: "eo-RG"))
            {
                letter = Generate.A<Letter>();
            }
        }
        finally
        {
            GenerateReports.Listener = previous;
        }

        var replayed = (Letter)listener.Values.Single().Replay().Value!;

        Assert.Equal("Regiona", replayed.LastName);
        Assert.Equal(letter.Address, replayed.Address);
        Assert.Equal("eo-RG", listener.Values.Single().Culture);
    }

    [VerifyTest]
    public void A_copy_with_lists_replaces_them_on_top_of_the_pack_and_keeps_its_other_lists_and_rules()
    {
        var pack = Locales.For("eo");
        var suffixes = new Dictionary<string, Dataset> { [Dataset.PlaceSuffix] = new(["burg"]) };

        var copy = pack.WithLists(suffixes);

        Assert.IsType<TestPackData>(copy);
        Assert.Equal(["burg"], copy.PlaceSuffixes);
        Assert.Same(pack.LastNames, copy.LastNames);
        Assert.Equal("Arboburg", copy.JoinPlace("Arbo", copy.PlaceSuffixes[0]));
        Assert.Equal(["urbo", "vilaĝo"], pack.PlaceSuffixes);
        Assert.Same(copy, pack.WithLists(suffixes));
        Assert.Same(pack, pack.WithLists(new Dictionary<string, Dataset>()));

        var both = copy.WithLists(new Dictionary<string, Dataset> { [Dataset.LastName] = new(["Nova"]) });

        Assert.Equal(["burg"], both.PlaceSuffixes);
        Assert.Equal(["Nova"], both.LastNames);
        Assert.Equal(["9##"], Locales.English.WithLists(new Dictionary<string, Dataset> { [Dataset.PhoneFormat] = new(["9##"]) }).PhoneFormats);
        Assert.Equal("9##", Locales.English.WithLists(new Dictionary<string, Dataset> { [Dataset.PhoneFormat] = new(["9##"]) }).Phone.Pattern);
        var error = Assert.Throws<ArgumentException>(() => pack.WithLists(new Dictionary<string, Dataset> { ["dataset:Planets"] = new(["Mars"]) }));
        Assert.Contains("'dataset:Planets' is not the Dataset constant of a built-in list", error.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void The_lists_of_a_blob_are_found_by_their_Dataset_constant_and_other_files_by_name()
    {
        var lists = TestPackData.Lists;

        Assert.Equal(
            ["first-names-female", "last-names", "phone-formats", "place-suffixes", "place-words", "postal-code-formats", "salutations", "street-address-formats"],
            lists.Files.Order(StringComparer.Ordinal));
        Assert.Equal(s_packNames, lists.Find(Dataset.LastName));
        Assert.Equal(["Klara", "Lidia"], lists.Find(Dataset.FemaleFirstName));
        Assert.Equal(["Klara", "Lidia"], lists.Find(Dataset.FirstName));
        Assert.Null(lists.Find(Dataset.MaleFirstName));
        Assert.Null(lists.Find(Dataset.Country));
        Assert.Null(lists.Find("salutations"));
        Assert.Equal(["Sinjoro", "Sinjorino"], lists.File("salutations"));
        Assert.Null(lists.File("countries"));
        Assert.Throws<InvalidOperationException>(() => new LanguageLists(TestPackData.BlobBytes, TestPackData.TextLength + 1));
    }

    [VerifyTest]
    public void English_joins_an_address_on_one_line_in_its_order_and_a_county_from_a_last_name()
    {
        var english = Locales.English;
        var drawn = new GenerateSource(9);
        var street = english.Street(drawn);
        var city = english.City(drawn);
        var state = english.UsStates.Field(english.UsStates.PickIndex(drawn), 1);
        var postalCode = english.PostalCode(drawn);

        Assert.Equal($"{street}, {city}, {state} {postalCode}", english.AddressText(new GenerateSource(9)));
        Assert.Equal("1 Main Street, Springfield, IL 62701", english.FormatAddress("1 Main Street", "Springfield", "IL", "62701"));
        Assert.Equal(english.LastNames.Pick(new GenerateSource(4)) + " County", english.County(new GenerateSource(4)));
        Assert.Equal("Arbostrato 3, EO-1234 Montourbo", Locales.For("eo").FormatAddress("Arbostrato 3", "Montourbo", "XX", "EO-1234"));
    }

    private static List<Letter> Letters(string? culture)
    {
        using var scope = Generate.Scope(3, culture: culture);
        return Generate.Many<Letter>(30);
    }

    private sealed class Collector : IGenerateListener
    {
        public List<GeneratedValue> Values { get; } = [];

        public void Generated(GeneratedValue value) => Values.Add(value);
    }
}
