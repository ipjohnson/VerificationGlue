using System.Reflection;
using System.Text.RegularExpressions;

namespace VerificationGlue.Data.Specs;

public class EnglishDataSpecs
{
    private static readonly EnglishData English = new();

    public static IEnumerable<string> ListFiles =>
    [
        "first-names-female", "first-names-male", "last-names", "place-words", "place-suffixes", "place-prefixes",
        "place-second-words", "real-cities", "street-types",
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
    public void A_real_city_has_its_state_and_a_street_type_its_abbreviation()
    {
        Assert.Equal(("New York", "NY"), (English.RealCities[0], English.RealCities.Field(0, 1)));
        Assert.Equal(("Street", "St"), (English.StreetTypes[0], English.StreetTypes.Field(0, 1)));
        Assert.All(Enumerable.Range(0, English.RealCities.Count), i => Assert.Matches("^[A-Z]{2}$", English.RealCities.Field(i, 1)));
    }

    [VerifyTest]
    public void Phone_is_in_the_range_reserved_for_fiction()
    {
        var source = new GenerateSource(81723);

        for (var i = 0; i < 100; i++)
        {
            Assert.Matches(new Regex(@"^\(\d{3}\) 555-01\d{2}$"), English.Phone.Fill(source));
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
