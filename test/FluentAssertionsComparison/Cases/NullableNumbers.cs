namespace FluentAssertionsComparison.Cases;

[Area("Nullable numbers", 4)]
public static class NullableNumbers
{
    [Case("HaveValue and NotHaveValue")]
    public static void HaveValue_and_NotHaveValue(Observations observe)
    {
        int? some = 3;
        int? none = null;

        observe.Check("some.Should().HaveValue()", () => some.Should().HaveValue());
        observe.Check("none.Should().HaveValue()", () => none.Should().HaveValue());
        observe.Check("none.Should().NotHaveValue()", () => none.Should().NotHaveValue());
        observe.Check("some.Should().NotHaveValue()", () => some.Should().NotHaveValue());
    }

    [Case("BeNull and NotBeNull")]
    public static void BeNull_and_NotBeNull(Observations observe)
    {
        int? some = 3;
        int? none = null;
        long? total = null;

        observe.Check("none.Should().BeNull()", () => none.Should().BeNull());
        observe.Check("some.Should().BeNull()", () => some.Should().BeNull());
        observe.Check("some.Should().NotBeNull()", () => some.Should().NotBeNull());
        observe.Check("none.Should().NotBeNull()", () => none.Should().NotBeNull());
        observe.Check("total.Should().BeNull()", () => total.Should().BeNull());
        observe.Check("total.Should().NotBeNull()", () => total.Should().NotBeNull());
    }

    [Case("Be and NotBe with null")]
    public static void Be_with_null(Observations observe)
    {
        int? some = 3;
        int? none = null;

        observe.Check("some.Should().Be(3)", () => some.Should().Be(3));
        observe.Check("some.Should().Be(null)", () => some.Should().Be(null));
        observe.Check("none.Should().Be(null)", () => none.Should().Be(null));
        observe.Check("none.Should().Be(3)", () => none.Should().Be(3));
        observe.Check("none.Should().NotBe(null)", () => none.Should().NotBe(null));
        observe.Check("none.Should().NotBe(3)", () => none.Should().NotBe(3));
    }

    [Case("A comparison of null fails")]
    public static void Comparison_of_null(Observations observe)
    {
        int? some = 3;
        int? none = null;

        observe.Check("some.Should().BeGreaterThan(2)", () => some.Should().BeGreaterThan(2));
        observe.Check("none.Should().BeGreaterThan(0)", () => none.Should().BeGreaterThan(0));
        observe.Check("none.Should().BeLessThan(0)", () => none.Should().BeLessThan(0));
        observe.Check("none.Should().BeGreaterThanOrEqualTo(0)", () => none.Should().BeGreaterThanOrEqualTo(0));
        observe.Check("none.Should().BeLessThanOrEqualTo(0)", () => none.Should().BeLessThanOrEqualTo(0));
        observe.Check("none.Should().BeInRange(0, 5)", () => none.Should().BeInRange(0, 5));
        observe.Check("none.Should().BePositive()", () => none.Should().BePositive());
        observe.Check("none.Should().BeNegative()", () => none.Should().BeNegative());
    }

    [Case("A nullable decimal")]
    public static void Nullable_decimal(Observations observe)
    {
        decimal? price = 2.5m;

        observe.Check("price.Should().HaveValue()", () => price.Should().HaveValue());
        observe.Check("price.Should().Be(2.5m)", () => price.Should().Be(2.5m));
        observe.Check("price.Should().BeInRange(1m, 2m)", () => price.Should().BeInRange(1m, 2m));
    }
}
