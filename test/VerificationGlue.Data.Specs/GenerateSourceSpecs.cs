using System.Globalization;

namespace VerificationGlue.Data.Specs;

// The pinned values come from a model of the algorithms written apart from this code. CI runs these specs on
// Linux, macOS and Windows, so a pass on each shows that a seed gives the same values on all three.
public class GenerateSourceSpecs
{
    private const long Seed = 81723;

    [VerifyTest]
    public void SplitMix64_gives_the_reference_output()
    {
        Assert.Equal([0xE220A8397B1DCDAFUL, 0x6E789E6AA1B965F4UL, 0x06C45D188009454FUL], Next64(0, 3));
        Assert.Equal([0xEA222D8FC1CED132UL, 0x1DB8051A209669B2UL, 0xFFF96700066BC94BUL], Next64(Seed, 3));
        Assert.Equal([0xE4D971771B652C20UL, 0xE99FF867DBF682C9UL, 0x382FF84CB27281E9UL], Next64(-1, 3));
    }

    [VerifyTest]
    public void Int_gives_the_pinned_values_and_records_each_draw()
    {
        var source = new GenerateSource(Seed);

        int[] small = [source.Int(0, 99), source.Int(0, 99), source.Int(0, 99), source.Int(0, 99), source.Int(0, 99)];
        int[] wide = [source.Int(int.MinValue, int.MaxValue), source.Int(int.MinValue, int.MaxValue)];

        Assert.Equal([91, 11, 99, 0, 85], small);
        Assert.Equal([841397739, -1558667970], wide);
        Assert.Equal([91UL, 11, 99, 0, 85, 2988881387, 588815678], source.Choices);
    }

    [VerifyTest]
    public void Long_gives_the_pinned_values()
    {
        var source = new GenerateSource(Seed);

        long[] values =
        [
            source.Long(long.MinValue, long.MaxValue), source.Long(long.MinValue, long.MaxValue),
            source.Long(-1000, 1000), source.Long(-1000, 1000), source.Long(-1000, 1000),
        ];

        Assert.Equal([7647725212683653426, -7081904804266088014, 1000, -990, 708], values);
    }

    [VerifyTest]
    public void Bool_gives_the_pinned_values()
    {
        var source = new GenerateSource(Seed);

        var values = Enumerable.Range(0, 8).Select(_ => source.Bool()).ToArray();

        Assert.Equal([true, false, true, false, true, true, false, true], values);
    }

    [VerifyTest]
    public void Pick_gives_the_pinned_values()
    {
        var source = new GenerateSource(Seed);
        string[] colours = ["red", "green", "blue"];

        var values = Enumerable.Range(0, 5).Select(_ => source.Pick(colours)).ToArray();

        Assert.Equal(["blue", "red", "blue", "red", "blue"], values);
    }

    [VerifyTest]
    public void Count_gives_the_pinned_values()
    {
        var source = new GenerateSource(Seed);

        var values = Enumerable.Range(0, 5).Select(_ => source.Count(1, 5)).ToArray();

        Assert.Equal([5, 1, 5, 1, 5], values);
    }

    [VerifyTest]
    public void String_gives_the_pinned_values()
    {
        var source = new GenerateSource(Seed);

        var values = Enumerable.Range(0, 3).Select(_ => source.String(3, 8, CharSet.LettersAndDigits)).ToArray();

        Assert.Equal(["h9a0Ri7l", "jRi", "NV8q"], values);
    }

    [VerifyTest]
    public void Decimal_gives_the_pinned_values_with_the_scale_asked_for()
    {
        var source = new GenerateSource(Seed);

        string[] values =
        [
            Text(source.Decimal(0.01m, 999.99m, 2)), Text(source.Decimal(0.01m, 999.99m, 2)), Text(source.Decimal(0.01m, 999.99m, 2)),
            Text(source.Decimal(decimal.MinValue, decimal.MaxValue, 0)),
            Text(source.Decimal(-1m, 1m, 28)),
        ];

        Assert.Equal(["914.58", "116.09", "999.89", "-78402827000474850349357021569", "0.3918063536202365315528645862"], values);
    }

    [VerifyTest]
    public void Double_gives_the_pinned_bits()
    {
        var source = new GenerateSource(Seed);

        double[] values = [source.Double(0, 1), source.Double(0, 1), source.Double(-1e308, 1e308), source.Double(-2.5, 7.25)];

        Assert.Equal(
            [0x3FED4445B1F839DB, 0x3FBDB8051A209668, 0x7FE1CC08A3875018, unchecked((long)0xC00397FEA3FC6751)],
            values.Select(BitConverter.DoubleToInt64Bits).ToArray());
    }

    [VerifyTest]
    public void DateTime_gives_the_pinned_ticks_and_keeps_the_kind_of_its_bounds()
    {
        var source = new GenerateSource(Seed);
        var min = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var max = new DateTime(2030, 12, 31, 0, 0, 0, DateTimeKind.Utc).AddDays(1).AddTicks(-1);

        DateTime[] values = [source.DateTime(min, max), source.DateTime(min, max)];

        Assert.Equal([639770257263982659, 631958524721189132], values.Select(value => value.Ticks).ToArray());
        Assert.All(values, value => Assert.Equal(DateTimeKind.Utc, value.Kind));
    }

    [VerifyTest]
    public void DateTime_with_bounds_of_two_kinds_is_unspecified()
    {
        var source = new GenerateSource(Seed);

        var value = source.DateTime(DateTime.MinValue, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal(DateTimeKind.Unspecified, value.Kind);
    }

    [VerifyTest]
    public void Guid_gives_the_pinned_version_4_values()
    {
        var source = new GenerateSource(Seed);

        Guid[] values = [source.Guid(), source.Guid()];

        Assert.Equal(
            ["ea222d8f-c1ce-4132-9db8-051a209669b2", "fff96700-066b-494b-8155-59cb888588db"],
            values.Select(value => value.ToString("D")).ToArray());
    }

    [VerifyTest]
    public void Replaying_the_choices_gives_the_same_values_and_choices()
    {
        var first = new GenerateSource(Seed);
        var drawn = DrawEach(first);

        var replay = GenerateSource.Replay(first.Choices);
        var replayed = DrawEach(replay);

        Assert.Equal(drawn, replayed);
        Assert.Equal(first.Choices, replay.Choices);
        Assert.False(replay.Overran);
    }

    [VerifyTest]
    public void A_replay_lowers_a_number_above_the_bound_to_the_bound()
    {
        var replay = GenerateSource.Replay([500, 7]);

        Assert.Equal(20, replay.Int(10, 20));
        Assert.Equal(17, replay.Int(10, 20));
        Assert.Equal([10UL, 7], replay.Choices);
    }

    [VerifyTest]
    public void A_replay_past_the_end_gives_the_lower_bound_and_says_so()
    {
        var replay = GenerateSource.Replay([3]);

        Assert.Equal(13, replay.Int(10, 20));
        Assert.False(replay.Overran);
        Assert.Equal(10, replay.Int(10, 20));
        Assert.Equal(string.Empty, replay.String(0, 4, CharSet.Digits));
        Assert.True(replay.Overran);
        Assert.Equal([3UL, 0, 0], replay.Choices);
    }

    [VerifyTest]
    public void A_replay_does_not_change_when_the_recorded_list_does()
    {
        var recorded = new List<ulong> { 4 };
        var replay = GenerateSource.Replay(recorded);
        recorded[0] = 9;

        Assert.Equal(4, replay.Int(0, 10));
    }

    [VerifyTest]
    public void A_lowered_choice_gives_a_smaller_value_in_each_draw()
    {
        var replay = GenerateSource.Replay(Enumerable.Repeat(0UL, 12).ToArray());

        Assert.Equal(-5, replay.Int(-5, 5));
        Assert.Equal(long.MinValue, replay.Long(long.MinValue, long.MaxValue));
        Assert.Equal(1.5m, replay.Decimal(1.5m, 9m, 1));
        Assert.Equal(-2.5, replay.Double(-2.5, 7.25));
        Assert.False(replay.Bool());
        Assert.Equal("a", replay.Pick(["a", "b"]));
        Assert.Equal(2, replay.Count(2, 9));
        Assert.Equal("aa", replay.String(2, 9, CharSet.Lowercase));
        Assert.Equal(DateTime.MinValue, replay.DateTime(DateTime.MinValue, DateTime.MaxValue));
    }

    [VerifyTest]
    public void Each_draw_records_one_choice_for_each_whole_number_it_used()
    {
        var source = new GenerateSource(Seed);

        source.Int(1, 1);
        source.String(2, 2, CharSet.Digits);
        source.Guid();

        Assert.Equal(6, source.Choices.Count);
        Assert.Equal(0UL, source.Choices[0]);
        Assert.Equal(0UL, source.Choices[1]);
    }

    [VerifyTest]
    public void Draws_stay_within_their_bounds()
    {
        var source = new GenerateSource(Seed);
        var min = new DateTime(2020, 1, 1);
        var max = new DateTime(2020, 1, 2);

        for (var i = 0; i < 2_000; i++)
        {
            Assert.InRange(source.Int(-3, 3), -3, 3);
            Assert.InRange(source.Long(long.MaxValue - 2, long.MaxValue), long.MaxValue - 2, long.MaxValue);
            Assert.InRange(source.Decimal(-0.05m, 0.05m, 2), -0.05m, 0.05m);
            Assert.InRange(source.Decimal(0.011m, 0.019m, 3), 0.011m, 0.019m);
            Assert.InRange(source.Double(-1e-300, 1e-300), -1e-300, 1e-300);
            Assert.InRange(source.Double(-double.MaxValue, double.MaxValue), -double.MaxValue, double.MaxValue);
            Assert.InRange(source.Count(0, 2), 0, 2);
            Assert.InRange(source.String(1, 3, CharSet.Uppercase).Length, 1, 3);
            Assert.InRange(source.DateTime(min, max), min, max);
        }
    }

    [VerifyTest]
    public void Every_value_of_a_small_range_appears()
    {
        var source = new GenerateSource(Seed);

        var ints = Enumerable.Range(0, 500).Select(_ => source.Int(-2, 2)).Distinct().Order().ToArray();
        var decimals = Enumerable.Range(0, 500).Select(_ => source.Decimal(0.1m, 0.4m, 1)).Distinct().Order().ToArray();

        Assert.Equal([-2, -1, 0, 1, 2], ints);
        Assert.Equal([0.1m, 0.2m, 0.3m, 0.4m], decimals);
    }

    [VerifyTest]
    public void Decimal_rounds_bounds_inward_to_the_scale()
    {
        var replay = GenerateSource.Replay([0, ulong.MaxValue, 0, ulong.MaxValue]);

        Assert.Equal("0.02", Text(replay.Decimal(0.011m, 0.059m, 2)));
        Assert.Equal("0.05", Text(replay.Decimal(0.011m, 0.059m, 2)));
        Assert.Equal("-0.05", Text(replay.Decimal(-0.059m, -0.011m, 2)));
        Assert.Equal("-0.02", Text(replay.Decimal(-0.059m, -0.011m, 2)));
    }

    [VerifyTest]
    public void Guid_has_version_4_and_the_RFC_variant_for_any_choices()
    {
        Guid[] values = [GenerateSource.Replay([0, 0]).Guid(), GenerateSource.Replay([ulong.MaxValue, ulong.MaxValue]).Guid()];

        Assert.Equal(["00000000-0000-4000-8000-000000000000", "ffffffff-ffff-4fff-bfff-ffffffffffff"], values.Select(value => value.ToString("D")).ToArray());
    }

    [VerifyTest]
    public void Reversed_bounds_throw()
    {
        var source = new GenerateSource(Seed);

        Assert.Throws<ArgumentOutOfRangeException>(() => source.Int(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Long(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Decimal(2, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Double(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Count(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.DateTime(DateTime.MaxValue, DateTime.MinValue));
        Assert.Empty(source.Choices);
    }

    [VerifyTest]
    public void Arguments_that_no_value_meets_throw()
    {
        var source = new GenerateSource(Seed);

        Assert.Throws<ArgumentOutOfRangeException>(() => source.Count(-1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.String(-1, 3, CharSet.Digits));
        Assert.Throws<ArgumentException>(() => source.Pick(Array.Empty<int>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Decimal(0, 1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Decimal(0, 1, 29));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Decimal(0.11m, 0.19m, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Decimal(0, decimal.MaxValue, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Double(double.NaN, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Double(0, double.PositiveInfinity));
        Assert.Empty(source.Choices);
    }

    [VerifyTest]
    public void A_character_set_needs_whole_characters()
    {
        Assert.Throws<ArgumentException>(() => new CharSet(""));
        Assert.Throws<ArgumentException>(() => new CharSet("a\uD83D"));
        Assert.Equal("0123456789", CharSet.Digits.Chars);
        Assert.Equal(95, CharSet.PrintableAscii.Chars.Length);
    }

    private static ulong[] Next64(long seed, int count)
    {
        var random = new SplitMix64(unchecked((ulong)seed));
        return Enumerable.Range(0, count).Select(_ => random.Next64()).ToArray();
    }

    private static string Text(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static object[] DrawEach(GenerateSource source) =>
    [
        source.Int(-50, 50),
        source.Long(long.MinValue, long.MaxValue),
        source.Decimal(-1m, 1m, 28),
        source.Double(-2.5, 7.25),
        source.Bool(),
        source.Pick(["a", "b", "c"]),
        source.Count(0, 4),
        source.String(0, 12, CharSet.PrintableAscii),
        source.DateTime(DateTime.MinValue, DateTime.MaxValue),
        source.Guid(),
    ];
}
