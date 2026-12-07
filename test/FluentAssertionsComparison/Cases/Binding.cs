namespace FluentAssertionsComparison.Cases;

[Area("The checks a static type gets", 12)]
public static class Binding
{
    [Case("An enum, a char and a DateTime get Be, NotBe and BeNull")]
    public static void Other_value_types(Observations observe)
    {
        var day = DayOfWeek.Monday;
        var letter = 'a';
        var start = new DateTime(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);
        DateTime? none = null;

        observe.Check("day.Should().Be(DayOfWeek.Monday)", () => day.Should().Be(DayOfWeek.Monday));
        observe.Check("day.Should().NotBe(DayOfWeek.Monday)", () => day.Should().NotBe(DayOfWeek.Monday));
        observe.Check("letter.Should().Be('a')", () => letter.Should().Be('a'));
        observe.Check("start.Should().Be(start.AddTicks(1))", () => start.Should().Be(start.AddTicks(1)));
        observe.Check("none.Should().BeNull()", () => none.Should().BeNull());
        observe.Check("none.Should().Be(null)", () => none.Should().Be(null));
    }

    [Case("A TimeSpan, a nullable TimeSpan and a Version get the ordering checks")]
    public static void Comparable_types(Observations observe)
    {
        var wait = TimeSpan.FromSeconds(2);
        TimeSpan? none = null;
        var version = new Version(1, 2);

        observe.Check("wait.Should().BeGreaterThan(TimeSpan.FromSeconds(1))", () => wait.Should().BeGreaterThan(TimeSpan.FromSeconds(1)));
        observe.Check("wait.Should().BeGreaterThan(TimeSpan.FromSeconds(2))", () => wait.Should().BeGreaterThan(TimeSpan.FromSeconds(2)));
        observe.Check("wait.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(2))", () => wait.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(2)));
        observe.Check("wait.Should().BeLessThan(TimeSpan.FromSeconds(3))", () => wait.Should().BeLessThan(TimeSpan.FromSeconds(3)));
        observe.Check("wait.Should().BeLessThanOrEqualTo(TimeSpan.FromSeconds(1))", () => wait.Should().BeLessThanOrEqualTo(TimeSpan.FromSeconds(1)));
        observe.Check("none.Should().BeGreaterThan(TimeSpan.Zero)", () => none.Should().BeGreaterThan(TimeSpan.Zero));
        observe.Check("none.Should().BeLessThan(TimeSpan.Zero)", () => none.Should().BeLessThan(TimeSpan.Zero));
        observe.Check("version.Should().BeGreaterThan(new Version(1, 0))", () => version.Should().BeGreaterThan(new Version(1, 0)));
        observe.Check("version.Should().BeLessThanOrEqualTo(new Version(1, 1))", () => version.Should().BeLessThanOrEqualTo(new Version(1, 1)));
        observe.Check("version.Should().BeInRange(new Version(1, 0), new Version(2, 0))", () => version.Should().BeInRange(new Version(1, 0), new Version(2, 0)));
        observe.Check("version.Should().BeInRange(new Version(2, 0), new Version(3, 0))", () => version.Should().BeInRange(new Version(2, 0), new Version(3, 0)));
    }

    [Case("A string as a sequence of char")]
    public static void String_as_a_sequence(Observations observe)
    {
        IEnumerable<char> letters = "abc";

        observe.Check("letters.Should().HaveCount(3)", () => letters.Should().HaveCount(3));
        observe.Check("letters.Should().Contain('b')", () => letters.Should().Contain('b'));
    }

    [Case("A user's own collection gets the collection checks")]
    public static void Own_collection(Observations observe)
    {
        var shelf = new Shelf();

        observe.Check("shelf.Should().Equal([\"tea\", \"jam\"])", () => shelf.Should().Equal(["tea", "jam"]));
        observe.Check("shelf.Should().Contain(\"rye\")", () => shelf.Should().Contain("rye"));
        observe.Check("shelf.Should().NotBeNull()", () => shelf.Should().NotBeNull());
    }

    [Case("A dictionary type outside the first set gets the dictionary checks")]
    public static void Dictionary_type_outside_the_first_set(Observations observe)
    {
        var sorted = new SortedDictionary<string, int> { ["apple"] = 4 };
        var empty = new SortedDictionary<string, int>();

        observe.Check("sorted.Should().ContainKey(\"apple\")", () => sorted.Should().ContainKey("apple"));
        observe.Check("sorted.Should().NotContainKey(\"apple\")", () => sorted.Should().NotContainKey("apple"));
        observe.Check("empty.Should().BeEmpty()", () => empty.Should().BeEmpty());
    }

    [Case("A number in an object compared with a number of another type")]
    [Difference(
        "VerificationGlue.Fluent compares with `EqualityComparer<T>.Default`, so a `long` 5 does not equal an `int` 5. " +
        "FluentAssertions converts one number to the type of the other before it compares two numbers held as objects.")]
    public static void Boxed_number(Observations observe)
    {
        object same = 5;
        object wider = 5L;

        observe.Check("same.Should().Be(5)", () => same.Should().Be(5));
        observe.Check("wider.Should().Be(5)", () => wider.Should().Be(5));
    }

    [Case("A collection of objects holding numbers of another type")]
    [Difference(
        "VerificationGlue.Fluent compares items with `EqualityComparer<T>.Default`, so a `long` 5 does not equal an `int` 5. " +
        "FluentAssertions converts numbers held as objects in `Equal`, but not in `Contain`.")]
    public static void Boxed_numbers_in_a_collection(Observations observe)
    {
        List<object> mixed = [5L, 6L];

        observe.Check("mixed.Should().Contain(5)", () => mixed.Should().Contain(5));
        observe.Check("mixed.Should().Equal([5, 6])", () => mixed.Should().Equal([5, 6]));
    }

    private sealed class Shelf : IEnumerable<string>
    {
        public IEnumerator<string> GetEnumerator()
        {
            yield return "tea";
            yield return "jam";
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
