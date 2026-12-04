namespace FluentAssertionsComparison.Cases;

[Area("Reasons and chains", 11)]
public static class Reasons
{
    [Case("A failure shows the reason")]
    public static void Failure_shows_the_reason(Observations observe)
    {
        var total = 27;
        var sku = "apple-7";
        Action refund = () => { };

        observe.Reason("total.Should().Be(30, \"a refund restores the total\")", () => total.Should().Be(30, "a refund restores the total"), "a refund restores the total");
        observe.Reason("sku.Should().StartWith(\"pear\", \"the sku names the fruit\")", () => sku.Should().StartWith("pear", "the sku names the fruit"), "the sku names the fruit");
        observe.Reason("refund.Should().Throw<Exception>(\"line 9 is missing\")", () => refund.Should().Throw<Exception>("line 9 is missing"), "line 9 is missing");
    }

    [Case("becauseArgs are formatted into the reason")]
    public static void BecauseArgs(Observations observe)
    {
        var total = 27;

        observe.Reason("total.Should().Be(30, \"order {0} was refunded\", 7)", () => total.Should().Be(30, "order {0} was refunded", 7), "order 7 was refunded");
    }

    [Case("A reason that cannot be formatted")]
    public static void Reason_that_cannot_be_formatted(Observations observe)
    {
        var total = 27;

        observe.Reason("total.Should().Be(30, \"order {1} was refunded\", 7)", () => total.Should().Be(30, "order {1} was refunded", 7), "order {1} was refunded");
    }

    [Case("And continues on the same subject")]
    public static void And(Observations observe)
    {
        var total = 6;
        var sku = "apple-7";

        observe.Check("total.Should().BeGreaterThan(0).And.BeLessThan(10)", () => total.Should().BeGreaterThan(0).And.BeLessThan(10));
        observe.Check("total.Should().BeGreaterThan(0).And.BeLessThan(5)", () => total.Should().BeGreaterThan(0).And.BeLessThan(5));
        observe.Check("sku.Should().StartWith(\"apple\").And.EndWith(\"-7\").And.HaveLength(7)", () => sku.Should().StartWith("apple").And.EndWith("-7").And.HaveLength(7));
    }

    [Case("Which continues on the item")]
    public static void Which(Observations observe)
    {
        List<string> skus = ["apple", "pear"];

        observe.Check("Where(p).Should().ContainSingle().Which.Should().Be(\"pear\")", () => skus.Where(sku => sku.StartsWith('p')).Should().ContainSingle().Which.Should().Be("pear"));
        observe.Check("Where(p).Should().ContainSingle().Which.Should().Be(\"plum\")", () => skus.Where(sku => sku.StartsWith('p')).Should().ContainSingle().Which.Should().Be("plum"));
    }
}
