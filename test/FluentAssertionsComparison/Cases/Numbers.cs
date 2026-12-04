namespace FluentAssertionsComparison.Cases;

[Area("Numbers", 3)]
public static class Numbers
{
    [Case("Be and NotBe")]
    public static void Be_and_NotBe(Observations observe)
    {
        var total = 30;

        observe.Check("total.Should().Be(30)", () => total.Should().Be(30));
        observe.Check("total.Should().Be(31)", () => total.Should().Be(31));
        observe.Check("total.Should().NotBe(30)", () => total.Should().NotBe(30));
        observe.Check("total.Should().NotBe(31)", () => total.Should().NotBe(31));
    }

    [Case("Be on each number type")]
    public static void Be_on_each_type(Observations observe)
    {
        long big = 5;
        short small = 5;
        byte tiny = 5;
        sbyte signed = -5;
        ushort word = 5;
        uint count = 5;
        ulong huge = ulong.MaxValue;
        float ratio = 0.5f;
        double rate = 0.25;
        decimal price = 3.0m;

        observe.Check("big.Should().Be(5)", () => big.Should().Be(5));
        observe.Check("small.Should().Be(5)", () => small.Should().Be(5));
        observe.Check("tiny.Should().Be(5)", () => tiny.Should().Be(5));
        observe.Check("signed.Should().Be(-5)", () => signed.Should().Be(-5));
        observe.Check("word.Should().Be(5)", () => word.Should().Be(5));
        observe.Check("count.Should().Be(5)", () => count.Should().Be(5));
        observe.Check("huge.Should().Be(ulong.MaxValue)", () => huge.Should().Be(ulong.MaxValue));
        observe.Check("ratio.Should().Be(0.5f)", () => ratio.Should().Be(0.5f));
        observe.Check("rate.Should().Be(0.25)", () => rate.Should().Be(0.25));
        observe.Check("price.Should().Be(3m)", () => price.Should().Be(3m));
        observe.Check("price.Should().Be(3.01m)", () => price.Should().Be(3.01m));
    }

    [Case("The comparisons at and beside their bound")]
    public static void Comparisons(Observations observe)
    {
        var total = 30;

        observe.Check("total.Should().BeGreaterThan(29)", () => total.Should().BeGreaterThan(29));
        observe.Check("total.Should().BeGreaterThan(30)", () => total.Should().BeGreaterThan(30));
        observe.Check("total.Should().BeGreaterThanOrEqualTo(30)", () => total.Should().BeGreaterThanOrEqualTo(30));
        observe.Check("total.Should().BeGreaterThanOrEqualTo(31)", () => total.Should().BeGreaterThanOrEqualTo(31));
        observe.Check("total.Should().BeLessThan(31)", () => total.Should().BeLessThan(31));
        observe.Check("total.Should().BeLessThan(30)", () => total.Should().BeLessThan(30));
        observe.Check("total.Should().BeLessThanOrEqualTo(30)", () => total.Should().BeLessThanOrEqualTo(30));
        observe.Check("total.Should().BeLessThanOrEqualTo(29)", () => total.Should().BeLessThanOrEqualTo(29));
    }

    [Case("BeInRange includes both bounds")]
    public static void BeInRange(Observations observe)
    {
        var total = 30;

        observe.Check("total.Should().BeInRange(1, 30)", () => total.Should().BeInRange(1, 30));
        observe.Check("total.Should().BeInRange(30, 30)", () => total.Should().BeInRange(30, 30));
        observe.Check("total.Should().BeInRange(31, 40)", () => total.Should().BeInRange(31, 40));
        observe.Check("total.Should().BeInRange(40, 1)", () => total.Should().BeInRange(40, 1));
    }

    [Case("BePositive and BeNegative leave out zero")]
    public static void BePositive_and_BeNegative(Observations observe)
    {
        var one = 1;
        var zero = 0;
        var minusOne = -1;
        var negativeZero = -0.0;

        observe.Check("one.Should().BePositive()", () => one.Should().BePositive());
        observe.Check("zero.Should().BePositive()", () => zero.Should().BePositive());
        observe.Check("minusOne.Should().BePositive()", () => minusOne.Should().BePositive());
        observe.Check("minusOne.Should().BeNegative()", () => minusOne.Should().BeNegative());
        observe.Check("zero.Should().BeNegative()", () => zero.Should().BeNegative());
        observe.Check("negativeZero.Should().BeNegative()", () => negativeZero.Should().BeNegative());
    }

    [Case("NaN")]
    public static void Not_a_number(Observations observe)
    {
        var nan = double.NaN;

        observe.Check("nan.Should().Be(double.NaN)", () => nan.Should().Be(double.NaN));
        observe.Check("nan.Should().NotBe(double.NaN)", () => nan.Should().NotBe(double.NaN));
        observe.Check("nan.Should().BeGreaterThan(0)", () => nan.Should().BeGreaterThan(0));
        observe.Check("nan.Should().BeLessThan(0)", () => nan.Should().BeLessThan(0));
        observe.Check("nan.Should().BeInRange(0, 1)", () => nan.Should().BeInRange(0, 1));
        observe.Check("nan.Should().BePositive()", () => nan.Should().BePositive());
        observe.Check("nan.Should().BeNegative()", () => nan.Should().BeNegative());
    }

    [Case("Infinity")]
    public static void Infinity(Observations observe)
    {
        var infinity = double.PositiveInfinity;

        observe.Check("infinity.Should().Be(double.PositiveInfinity)", () => infinity.Should().Be(double.PositiveInfinity));
        observe.Check("infinity.Should().BePositive()", () => infinity.Should().BePositive());
        observe.Check("infinity.Should().BeGreaterThan(double.MaxValue)", () => infinity.Should().BeGreaterThan(double.MaxValue));
    }
}
