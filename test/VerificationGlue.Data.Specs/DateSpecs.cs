using System.Globalization;

namespace VerificationGlue.Data.Specs;

public class DateSpecs
{
    private const long Seed = 81723;

    private static readonly Dictionary<string, Func<GenerateSource, DateTime>> Patterns = new()
    {
        ["Past"] = source => Dates.Past(source),
        ["Future"] = source => Dates.Future(source),
        ["BirthDate"] = source => Dates.BirthDate(source),
    };

    [VerifyTest]
    public void The_reference_date_is_the_start_of_2026_in_UTC()
    {
        Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), Dates.Reference);
        Assert.Equal(DateTimeKind.Utc, Dates.Reference.Kind);
    }

    [VerifyTest]
    [Row("Past", "2025-12-31T23:59:59.0000000Z")]
    [Row("Future", "2026-01-01T00:00:01.0000000Z")]
    [Row("BirthDate", "2008-01-01T00:00:00.0000000Z")]
    public void Draws_of_0_give_the_date_nearest_the_reference(string pattern, string date)
    {
        Assert.Equal(date, Patterns[pattern](GenerateSource.Replay([])).ToString("O", CultureInfo.InvariantCulture));
    }

    [VerifyTest]
    [Row("Past", "2021-06-06T21:13:12.0000000Z | 2025-06-03T03:17:39.0000000Z | 2025-12-22T11:51:48.0000000Z | 2021-09-25T10:47:43.0000000Z | 2022-07-10T23:26:27.0000000Z")]
    [Row("Future", "2030-07-28T02:46:48.0000000Z | 2026-07-31T20:42:21.0000000Z | 2026-01-10T12:08:12.0000000Z | 2030-04-08T13:12:17.0000000Z | 2029-06-24T00:33:33.0000000Z")]
    [Row("BirthDate", "1941-03-28T00:00:00.0000000Z | 1999-07-12T00:00:00.0000000Z | 1935-01-04T00:00:00.0000000Z | 2007-08-16T00:00:00.0000000Z | 1945-08-29T00:00:00.0000000Z")]
    public void A_fixed_seed_gives_the_same_values(string pattern, string values)
    {
        var source = new GenerateSource(Seed);

        Assert.Equal(values, string.Join(" | ", Enumerable.Range(0, 5).Select(_ => Patterns[pattern](source).ToString("O", CultureInfo.InvariantCulture))));
    }

    [VerifyTest]
    public void Each_date_is_one_draw()
    {
        foreach (var make in Patterns.Values)
        {
            var source = new GenerateSource(Seed);
            make(source);
            Assert.Single(source.Choices);
        }
    }

    [VerifyTest]
    public void A_past_date_is_up_to_its_days_before_the_reference_to_the_second()
    {
        var source = new GenerateSource(Seed);
        var earliest = Dates.Reference.AddDays(-30);

        for (var i = 0; i < 1000; i++)
        {
            var date = Dates.Past(source, maxDays: 30);
            Assert.InRange(date, earliest, Dates.Reference.AddSeconds(-1));
            Assert.Equal(0, date.Ticks % TimeSpan.TicksPerSecond);
            Assert.Equal(DateTimeKind.Utc, date.Kind);
        }

        Assert.Equal(earliest, Dates.Past(GenerateSource.Replay([ulong.MaxValue]), maxDays: 30));
    }

    [VerifyTest]
    public void A_future_date_is_up_to_its_days_after_the_reference_to_the_second()
    {
        var source = new GenerateSource(Seed);
        var latest = Dates.Reference.AddDays(30);

        for (var i = 0; i < 1000; i++)
        {
            var date = Dates.Future(source, maxDays: 30);
            Assert.InRange(date, Dates.Reference.AddSeconds(1), latest);
            Assert.Equal(0, date.Ticks % TimeSpan.TicksPerSecond);
        }

        Assert.Equal(latest, Dates.Future(GenerateSource.Replay([ulong.MaxValue]), maxDays: 30));
    }

    [VerifyTest]
    public void A_date_takes_the_reference_it_is_given()
    {
        var reference = new DateTime(2020, 5, 1, 12, 0, 0, DateTimeKind.Local);

        Assert.Equal(new DateTime(2020, 5, 1, 11, 59, 59, DateTimeKind.Local), Dates.Past(GenerateSource.Replay([]), reference: reference));
        Assert.Equal(new DateTime(2020, 5, 1, 12, 0, 1, DateTimeKind.Local), Dates.Future(GenerateSource.Replay([]), reference: reference));
        Assert.Equal(new DateTime(2002, 5, 1), Dates.BirthDate(GenerateSource.Replay([]), reference: reference));
        Assert.Equal(DateTimeKind.Local, Dates.Past(GenerateSource.Replay([]), reference: reference).Kind);
    }

    [VerifyTest]
    [Row(18, 90, "2026-01-01")]
    [Row(0, 100, "2026-01-01")]
    [Row(18, 90, "2024-02-29")]
    [Row(30, 30, "2024-02-29")]
    public void A_birth_date_gives_an_age_in_its_range_on_the_reference_date(int minAge, int maxAge, string referenceText)
    {
        var reference = DateTime.Parse(referenceText, CultureInfo.InvariantCulture);
        var source = new GenerateSource(Seed);
        var ages = new HashSet<int>();

        for (var i = 0; i < 2000; i++)
        {
            var birth = Dates.BirthDate(source, minAge, maxAge, reference);
            Assert.Equal(TimeSpan.Zero, birth.TimeOfDay);
            var age = Age(birth, reference);
            Assert.InRange(age, minAge, maxAge);
            ages.Add(age);
        }

        Assert.Equal(minAge, Age(Dates.BirthDate(GenerateSource.Replay([]), minAge, maxAge, reference), reference));
        Assert.Equal(maxAge, Age(Dates.BirthDate(GenerateSource.Replay([ulong.MaxValue]), minAge, maxAge, reference), reference));
        Assert.Equal(maxAge + 1, Age(Dates.BirthDate(GenerateSource.Replay([ulong.MaxValue]), minAge, maxAge, reference).AddDays(-1), reference));
        Assert.True(ages.Count > (maxAge - minAge) / 2);
    }

    [VerifyTest]
    public void A_range_that_holds_no_date_throws()
    {
        var source = GenerateSource.Replay([]);

        Assert.Throws<ArgumentOutOfRangeException>(() => Dates.Past(source, maxDays: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Dates.Future(source, maxDays: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Dates.BirthDate(source, minAge: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Dates.BirthDate(source, minAge: 30, maxAge: 29));
        Assert.Empty(source.Choices);
    }

    private static int Age(DateTime birth, DateTime on)
    {
        var age = on.Year - birth.Year;
        return birth.Date > on.Date.AddYears(-age) ? age - 1 : age;
    }
}
