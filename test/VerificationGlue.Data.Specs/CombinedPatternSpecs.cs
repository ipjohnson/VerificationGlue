using System.Text.RegularExpressions;

namespace VerificationGlue.Data.Specs;

public class CombinedPatternSpecs
{
    private const long Seed = 81723;

    private static readonly EnglishData English = new();

    private static readonly Dictionary<string, Func<GenerateSource, string>> Patterns = new()
    {
        ["FullName"] = English.FullName,
        ["City"] = English.City,
        ["Street"] = English.Street,
        ["SecondaryAddress"] = English.SecondaryAddress,
        ["PostalCode"] = English.PostalCode,
        ["Company"] = English.Company,
        ["ProductName"] = English.ProductName,
        ["Sku"] = English.Sku,
        ["JobTitle"] = English.JobTitle,
        ["Username"] = English.Username,
    };

    public static IEnumerable<string> PatternNames => Patterns.Keys;

    [VerifyTest]
    public void Draws_of_0_give_the_plainest_value_of_each_pattern()
    {
        var reduced = Patterns.ToDictionary(pattern => pattern.Key, pattern => pattern.Value(GenerateSource.Replay([])));

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["FullName"] = "Mary Smith",
                ["City"] = "Smithton",
                ["Street"] = "1 Smith Street",
                ["SecondaryAddress"] = "Apt 000",
                ["PostalCode"] = "00000",
                ["Company"] = "Smith Inc",
                ["ProductName"] = "Classic Steel Kettle",
                ["Sku"] = "KE-00000",
                ["JobTitle"] = "Senior Sales Analyst",
                ["Username"] = "mary.smith",
            },
            reduced);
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
            Assert.Equal(source.Choices, replay.Choices);
            Assert.False(replay.Overran);
        }
    }

    [VerifyTest]
    [Row("FullName", "Nathan Jones | Rodney Smith | Benjamin Bennett | Amanda Salazar | Angela Williams")]
    [Row("City", "Philadelphia | New York | Sacramento | Williams Springs | Reedleigh")]
    [Row("Street", "PO Box 1908 | 1371 95th Road | 1514 Aspen Lane | 7607 97th Drive | 9504 Paul Way")]
    [Row("SecondaryAddress", "Building D | Building A | Building S | Apt 910 | Apt 712")]
    [Row("PostalCode", "19086-1910 | 71267 | 24957-5244 | 30269-3939 | 12062-2973")]
    [Row("Company", "Ash Freight | Ford Ltd | Salazar Group | Miller Ltd | Hernandez Enterprises")]
    [Row("ProductName", "Natural Cotton Frame | Classic Bronze Charger | Portable Cork Plate | Modern Leather Cable | Portable Plastic Mouse")]
    [Row("Sku", "WA-19086 | MU-91017 | MU-26792 | BL-95752 | BL-45302")]
    [Row("JobTitle", "Global Finance Agent | Senior Communications Supervisor | Junior Training Specialist | Senior Accounting Architect | Junior Engineering Technician")]
    [Row("Username", "nathanjones08 | joshuagarcia10 | donna.mendoza | pamela_reed92 | jrose")]
    public void A_fixed_seed_gives_the_same_values(string pattern, string values)
    {
        var source = new GenerateSource(Seed);

        Assert.Equal(values, string.Join(" | ", Enumerable.Range(0, 5).Select(_ => Patterns[pattern](source))));
    }

    [VerifyTest]
    public void A_full_name_is_a_draw_for_the_first_name_and_one_for_the_last()
    {
        var source = new GenerateSource(Seed);

        var name = English.FullName(source);

        Assert.Equal(2, source.Choices.Count);
        var parts = name.Split(' ');
        Assert.Contains(parts[0], English.FirstNames);
        Assert.Contains(parts[1], English.LastNames);
    }

    [VerifyTest]
    public void The_first_draw_of_a_city_gives_a_real_city_when_it_is_4()
    {
        Assert.Equal("New York", English.City(GenerateSource.Replay([4, 0])));
        Assert.Equal("Los Angeles", English.City(GenerateSource.Replay([4, 1])));
        Assert.Equal("Smithton", English.City(GenerateSource.Replay([3])));
    }

    [VerifyTest]
    public void About_one_city_in_five_is_real()
    {
        var source = new GenerateSource(Seed);

        var real = Enumerable.Range(0, 1000).Count(_ => English.RealCities.Contains(English.City(source)));

        Assert.InRange(real, 170, 230);
    }

    [VerifyTest]
    [Row(new ulong[] { 0, 0, 0, 0, 0 }, "Smithton", 5)]
    [Row(new ulong[] { 0, 3, 1, 1, 16 }, "Elmford", 5)]
    [Row(new ulong[] { 0, 4, 1, 0, 0, 0 }, "North Oakton", 6)]
    [Row(new ulong[] { 0, 5, 1, 0, 0 }, "Oak Falls", 5)]
    [Row(new ulong[] { 0, 5, 0, 0, 3 }, "Smith Park", 5)]
    public void A_made_city_draws_its_form_its_root_and_each_word(ulong[] choices, string city, int draws)
    {
        var source = GenerateSource.Replay(choices);

        Assert.Equal(city, English.City(source));
        Assert.Equal(draws, source.Choices.Count);
    }

    [VerifyTest]
    [Row("Smith", "ton", "Smithton")]
    [Row("Oak", "Ford", "Oakford")]
    [Row("Hill", "ley", "Hilley")]
    [Row("Moss", "stead", "Mosstead")]
    [Row("Hall", "ley", "Halley")]
    [Row("Bell", "ton", "Bellton")]
    public void English_joins_a_root_and_a_suffix_in_lower_case_without_three_letters_in_a_row(string root, string suffix, string city)
    {
        Assert.Equal(city, English.JoinPlace(root, suffix));
    }

    [VerifyTest]
    [Row(new ulong[] { 0, 4126, 2, 7, 3 }, "4127 Willow Lane")]
    [Row(new ulong[] { 1, 0, 0, 0, 4 }, "1 Smith Dr")]
    [Row(new ulong[] { 2, 5, 2, 0 }, "6 3rd Street")]
    [Row(new ulong[] { 2, 0, 10, 0 }, "1 11th Street")]
    [Row(new ulong[] { 2, 0, 11, 1 }, "1 12th Avenue")]
    [Row(new ulong[] { 2, 0, 20, 2 }, "1 21st Road")]
    [Row(new ulong[] { 2, 0, 21, 2 }, "1 22nd Road")]
    [Row(new ulong[] { 3, 1, 2, 3, 4 }, "PO Box 1234")]
    public void A_street_draws_its_format_then_each_part_in_order(ulong[] choices, string street)
    {
        var source = GenerateSource.Replay(choices);

        Assert.Equal(street, English.Street(source));
        Assert.Equal(choices.Length, source.Choices.Count);
        Assert.False(source.Overran);
    }

    [VerifyTest]
    public void A_seeded_street_has_a_house_number_from_1_to_9999_or_is_a_PO_box()
    {
        var source = new GenerateSource(Seed);

        for (var i = 0; i < 500; i++)
        {
            var street = English.Street(source);
            var match = Regex.Match(street, @"^(?:PO Box \d{4}|([1-9]\d{0,3}) [A-Z0-9][A-Za-z0-9 ]+)$");
            Assert.True(match.Success, street);
        }
    }

    [VerifyTest]
    [Row(new ulong[] { 0, 0, 1 }, "Smith LLC")]
    [Row(new ulong[] { 1, 0, 0 }, "Smith & Smith")]
    [Row(new ulong[] { 2, 0, 2 }, "Oak Logistics")]
    public void A_company_draws_its_form_then_each_word(ulong[] choices, string company)
    {
        var source = GenerateSource.Replay(choices);

        Assert.Equal(company, English.Company(source));
        Assert.Equal(3, source.Choices.Count);
    }

    [VerifyTest]
    public void A_product_name_and_a_job_title_are_three_draws_each()
    {
        var product = GenerateSource.Replay([1, 0, 0]);
        var job = GenerateSource.Replay([0, 11, 0]);

        Assert.Equal("Ergonomic Steel Kettle", English.ProductName(product));
        Assert.Equal("Senior Data Analyst", English.JobTitle(job));
        Assert.Equal(3, product.Choices.Count);
        Assert.Equal(3, job.Choices.Count);
    }

    [VerifyTest]
    public void A_sku_is_two_letters_of_a_product_noun_and_five_digits()
    {
        Assert.Equal("CH-58213", English.Sku(GenerateSource.Replay([1, 5, 8, 2, 1, 3])));
    }

    [VerifyTest]
    public void A_username_is_built_from_the_names_it_is_given()
    {
        Assert.Equal("ava.h42", English.Username(GenerateSource.Replay([1, 4, 2]), "Ava", "Harrison"));
        Assert.Equal("aharrison", English.Username(GenerateSource.Replay([2]), "Ava", "Harrison"));
        Assert.Equal("maryjane.obrien", English.Username(GenerateSource.Replay([0]), "Mary-Jane", "O'Brien"));
        Assert.Equal("user.u07", English.Username(GenerateSource.Replay([1, 0, 7]), "Åå", "Øø"));
    }

    [VerifyTest]
    public void A_format_with_a_part_that_the_value_does_not_have_throws()
    {
        var error = Assert.Throws<FormatException>(() => EnglishData.FillFormat("{number} {color}", GenerateSource.Replay([]), part => part == "number" ? "1" : null));

        Assert.Equal("The format '{number} {color}' names the part 'color', which this value does not have.", error.Message);
        Assert.Throws<FormatException>(() => EnglishData.FillFormat("{number", GenerateSource.Replay([]), _ => "1"));
    }
}
