namespace FluentAssertionsComparison.Cases;

[Area("Approximate numbers", 5)]
public static class Approximately
{
    [Case("BeApproximately within and outside the precision")]
    public static void Within_the_precision(Observations observe)
    {
        var rate = 0.205;
        var ratio = 0.5f;

        observe.Check("rate.Should().BeApproximately(0.2, 0.01)", () => rate.Should().BeApproximately(0.2, 0.01));
        observe.Check("rate.Should().BeApproximately(0.2, 0.001)", () => rate.Should().BeApproximately(0.2, 0.001));
        observe.Check("rate.Should().BeApproximately(0.21, 0.01)", () => rate.Should().BeApproximately(0.21, 0.01));
        observe.Check("ratio.Should().BeApproximately(0.5f, 0f)", () => ratio.Should().BeApproximately(0.5f, 0f));
        observe.Check("ratio.Should().BeApproximately(0.6f, 0.05f)", () => ratio.Should().BeApproximately(0.6f, 0.05f));
    }

    [Case("BeApproximately includes the precision itself")]
    public static void At_the_precision(Observations observe)
    {
        var price = 2.05m;

        observe.Check("price.Should().BeApproximately(2m, 0.05m)", () => price.Should().BeApproximately(2m, 0.05m));
        observe.Check("price.Should().BeApproximately(2.1m, 0.05m)", () => price.Should().BeApproximately(2.1m, 0.05m));
        observe.Check("price.Should().BeApproximately(2m, 0.04m)", () => price.Should().BeApproximately(2m, 0.04m));
    }

    [Case("BeApproximately with a negative precision")]
    public static void Negative_precision(Observations observe)
    {
        var rate = 0.205;
        var price = 2.05m;

        observe.Check("rate.Should().BeApproximately(0.2, -0.1)", () => rate.Should().BeApproximately(0.2, -0.1));
        observe.Check("price.Should().BeApproximately(2m, -1m)", () => price.Should().BeApproximately(2m, -1m));
    }

    [Case("BeApproximately with NaN")]
    public static void Not_a_number(Observations observe)
    {
        var rate = 0.205;
        var nan = double.NaN;

        observe.Check("nan.Should().BeApproximately(0.2, 0.1)", () => nan.Should().BeApproximately(0.2, 0.1));
        observe.Check("rate.Should().BeApproximately(double.NaN, 0.1)", () => rate.Should().BeApproximately(double.NaN, 0.1));
        observe.Check("nan.Should().BeApproximately(double.NaN, 0.1)", () => nan.Should().BeApproximately(double.NaN, 0.1));
    }

    [Case("BeApproximately with infinity")]
    public static void Infinity(Observations observe)
    {
        var infinity = double.PositiveInfinity;

        observe.Check("infinity.Should().BeApproximately(double.PositiveInfinity, 0.1)", () => infinity.Should().BeApproximately(double.PositiveInfinity, 0.1));
        observe.Check("infinity.Should().BeApproximately(double.MaxValue, 0.1)", () => infinity.Should().BeApproximately(double.MaxValue, 0.1));
    }

    [Case("BeApproximately on a nullable number")]
    public static void Nullable(Observations observe)
    {
        double? some = 0.205;
        double? none = null;

        observe.Check("some.Should().BeApproximately(0.2, 0.01)", () => some.Should().BeApproximately(0.2, 0.01));
        observe.Check("none.Should().BeApproximately(0.2, 0.01)", () => none.Should().BeApproximately(0.2, 0.01));
    }
}
