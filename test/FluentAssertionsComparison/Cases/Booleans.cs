namespace FluentAssertionsComparison.Cases;

[Area("Booleans", 2)]
public static class Booleans
{
    [Case("BeTrue, BeFalse and Be")]
    public static void BeTrue_BeFalse_and_Be(Observations observe)
    {
        var on = true;
        var off = false;

        observe.Check("on.Should().BeTrue()", () => on.Should().BeTrue());
        observe.Check("off.Should().BeTrue()", () => off.Should().BeTrue());
        observe.Check("off.Should().BeFalse()", () => off.Should().BeFalse());
        observe.Check("on.Should().BeFalse()", () => on.Should().BeFalse());
        observe.Check("on.Should().Be(true)", () => on.Should().Be(true));
        observe.Check("on.Should().Be(false)", () => on.Should().Be(false));
    }

    [Case("A nullable bool")]
    public static void Nullable_bool(Observations observe)
    {
        bool? yes = true;
        bool? unknown = null;

        observe.Check("yes.Should().BeTrue()", () => yes.Should().BeTrue());
        observe.Check("unknown.Should().BeTrue()", () => unknown.Should().BeTrue());
        observe.Check("unknown.Should().BeFalse()", () => unknown.Should().BeFalse());
        observe.Check("unknown.Should().Be(null)", () => unknown.Should().Be(null));
        observe.Check("yes.Should().Be(null)", () => yes.Should().Be(null));
        observe.Check("yes.Should().Be(true)", () => yes.Should().Be(true));
    }

    [Case("The null checks of a nullable bool")]
    public static void Nullable_bool_null_checks(Observations observe)
    {
        bool? no = false;
        bool? unknown = null;

        observe.Check("unknown.Should().BeNull()", () => unknown.Should().BeNull());
        observe.Check("no.Should().BeNull()", () => no.Should().BeNull());
        observe.Check("no.Should().NotBeNull()", () => no.Should().NotBeNull());
        observe.Check("unknown.Should().NotBeNull()", () => unknown.Should().NotBeNull());
        observe.Check("no.Should().HaveValue()", () => no.Should().HaveValue());
        observe.Check("unknown.Should().HaveValue()", () => unknown.Should().HaveValue());
        observe.Check("unknown.Should().NotHaveValue()", () => unknown.Should().NotHaveValue());
        observe.Check("no.Should().NotHaveValue()", () => no.Should().NotHaveValue());
    }
}
