namespace VerificationGlue.Data.Specs;

public class DatasetSpecs
{
    private static readonly Dataset Names = Dataset.Parse("Smith\t5\nJones\t3\nLee\t2\n", weighted: true);

    [VerifyTest]
    public void Parse_reads_the_value_the_fields_and_the_weight_of_each_line()
    {
        var cities = Dataset.Parse("New York\tNY\r\nChicago\tIL");

        Assert.Equal(["Smith", "Jones", "Lee"], Names);
        Assert.True(Names.IsWeighted);
        Assert.Equal([5L, 3, 2], Enumerable.Range(0, Names.Count).Select(Names.Weight));
        Assert.Equal("Smith", Names.Field(0, 0));
        Assert.Equal(["New York", "Chicago"], cities);
        Assert.Equal("IL", cities.Field(1, 1));
        Assert.False(cities.IsWeighted);
        Assert.Equal(1, cities.Weight(1));
    }

    [VerifyTest]
    [Row("", "The list has no entries.")]
    [Row("Smith", "Line 1 of the list, 'Smith', does not end in a weight that is a whole number from 1.")]
    [Row("Smith\t5\nJones\t0", "Line 2 of the list, 'Jones\t0', does not end in a weight that is a whole number from 1.")]
    [Row("Smith\t-5", "Line 1 of the list, 'Smith\t-5', does not end in a weight that is a whole number from 1.")]
    [Row("Smith\tfive", "Line 1 of the list, 'Smith\tfive', does not end in a weight that is a whole number from 1.")]
    public void Parse_refuses_a_list_with_no_entries_or_a_line_with_no_weight(string text, string message)
    {
        var error = Assert.Throws<FormatException>(() => Dataset.Parse(text, weighted: true));

        Assert.Equal(message, error.Message);
    }

    [VerifyTest]
    public void A_weighted_pick_maps_each_drawn_number_to_the_entry_whose_share_holds_it()
    {
        int[] picked = [.. new ulong[] { 0, 4, 5, 7, 8, 9 }.Select(drawn => Names.PickIndex(GenerateSource.Replay([drawn])))];

        Assert.Equal([0, 0, 1, 1, 2, 2], picked);
    }

    [VerifyTest]
    public void A_draw_of_0_picks_the_first_entry_so_a_reduced_value_is_the_plainest()
    {
        Assert.Equal("Smith", Names.Pick(GenerateSource.Replay([0])));
        Assert.Equal("Oak", new Dataset(["Oak", "Elm"]).Pick(GenerateSource.Replay([0])));
    }

    [VerifyTest]
    public void A_weighted_pick_takes_one_draw_and_draws_each_entry_in_proportion_to_its_weight()
    {
        var source = new GenerateSource(81723);
        var counts = new int[Names.Count];
        for (var i = 0; i < 10_000; i++)
        {
            counts[Names.PickIndex(source)]++;
        }

        Assert.Equal(10_000, source.Choices.Count);
        Assert.InRange(counts[0], 4_800, 5_200);
        Assert.InRange(counts[1], 2_800, 3_200);
        Assert.InRange(counts[2], 1_800, 2_200);
    }

    [VerifyTest]
    public void A_list_with_no_weights_picks_as_GenerateSource_Pick_does()
    {
        var words = new Dataset(["Oak", "Elm", "Maple", "Pine"]);

        var picked = Enumerable.Range(0, 8).Select(_ => words.Pick(new GenerateSource(5))).ToList();
        var expected = Enumerable.Range(0, 8).Select(_ => new GenerateSource(5).Pick(["Oak", "Elm", "Maple", "Pine"])).ToList();

        Assert.Equal(expected, picked);
    }

    [VerifyTest]
    public void A_list_of_no_values_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new Dataset([]));
    }
}
