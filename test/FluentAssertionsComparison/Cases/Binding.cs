namespace FluentAssertionsComparison.Cases;

[Area("The checks a static type gets", 12)]
public static class Binding
{
    [Case("An enum, a char and a DateTime get the checks of any value")]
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

    [Case("A string as a sequence of char")]
    public static void String_as_a_sequence(Observations observe)
    {
        IEnumerable<char> letters = "abc";

        observe.Check("letters.Should().HaveCount(3)", () => letters.Should().HaveCount(3));
        observe.Check("letters.Should().Contain('b')", () => letters.Should().Contain('b'));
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
}
