namespace FluentAssertionsComparison.Cases;

[Area("Strings", 6)]
public static class Strings
{
    [Case("Be and NotBe compare ordinally")]
    public static void Be_and_NotBe(Observations observe)
    {
        var sku = "apple-7";
        string? none = null;

        observe.Check("sku.Should().Be(\"apple-7\")", () => sku.Should().Be("apple-7"));
        observe.Check("sku.Should().Be(\"Apple-7\")", () => sku.Should().Be("Apple-7"));
        observe.Check("sku.Should().Be(null)", () => sku.Should().Be(null));
        observe.Check("none.Should().Be(null)", () => none.Should().Be(null));
        observe.Check("none.Should().Be(\"apple-7\")", () => none.Should().Be("apple-7"));
        observe.Check("sku.Should().NotBe(\"apple-7\")", () => sku.Should().NotBe("apple-7"));
        observe.Check("sku.Should().NotBe(\"pear\")", () => sku.Should().NotBe("pear"));
        observe.Check("none.Should().NotBe(null)", () => none.Should().NotBe(null));
    }

    [Case("Be with a composed and a decomposed accent")]
    public static void Be_with_accents(Observations observe)
    {
        var composed = "café";

        observe.Check("composed.Should().Be(\"cafe\\u0301\")", () => composed.Should().Be("café"));
    }

    [Case("BeNull and NotBeNull")]
    public static void BeNull_and_NotBeNull(Observations observe)
    {
        var sku = "apple-7";
        string? none = null;

        observe.Check("none.Should().BeNull()", () => none.Should().BeNull());
        observe.Check("sku.Should().BeNull()", () => sku.Should().BeNull());
        observe.Check("none.Should().NotBeNull()", () => none.Should().NotBeNull());
        observe.Check("sku.Should().NotBeNull()", () => sku.Should().NotBeNull());
    }

    [Case("BeEmpty and NotBeEmpty")]
    public static void BeEmpty_and_NotBeEmpty(Observations observe)
    {
        var sku = "apple-7";
        var empty = "";
        string? none = null;

        observe.Check("empty.Should().BeEmpty()", () => empty.Should().BeEmpty());
        observe.Check("sku.Should().BeEmpty()", () => sku.Should().BeEmpty());
        observe.Check("none.Should().BeEmpty()", () => none.Should().BeEmpty());
        observe.Check("sku.Should().NotBeEmpty()", () => sku.Should().NotBeEmpty());
        observe.Check("empty.Should().NotBeEmpty()", () => empty.Should().NotBeEmpty());
    }

    [Case("NotBeEmpty on a null string")]
    [Difference(
        "VerificationGlue.Fluent fails `NotBeEmpty` on a null string, as it does on a null collection, so the check does not pass on a value that is missing. " +
        "FluentAssertions passes it, because a null string is not the empty string. Use `BeNull` or `NotBeNullOrEmpty` to say which you mean.")]
    public static void NotBeEmpty_on_null(Observations observe)
    {
        string? none = null;

        observe.Check("none.Should().NotBeEmpty()", () => none.Should().NotBeEmpty());
    }

    [Case("BeNullOrEmpty and NotBeNullOrEmpty")]
    public static void BeNullOrEmpty(Observations observe)
    {
        var sku = "apple-7";
        var empty = "";
        var blank = "  ";
        string? none = null;

        observe.Check("none.Should().BeNullOrEmpty()", () => none.Should().BeNullOrEmpty());
        observe.Check("empty.Should().BeNullOrEmpty()", () => empty.Should().BeNullOrEmpty());
        observe.Check("blank.Should().BeNullOrEmpty()", () => blank.Should().BeNullOrEmpty());
        observe.Check("sku.Should().NotBeNullOrEmpty()", () => sku.Should().NotBeNullOrEmpty());
        observe.Check("blank.Should().NotBeNullOrEmpty()", () => blank.Should().NotBeNullOrEmpty());
        observe.Check("none.Should().NotBeNullOrEmpty()", () => none.Should().NotBeNullOrEmpty());
    }

    [Case("BeNullOrWhiteSpace and NotBeNullOrWhiteSpace")]
    public static void BeNullOrWhiteSpace(Observations observe)
    {
        var sku = "apple-7";
        var empty = "";
        var blank = " \t\n";
        string? none = null;

        observe.Check("none.Should().BeNullOrWhiteSpace()", () => none.Should().BeNullOrWhiteSpace());
        observe.Check("empty.Should().BeNullOrWhiteSpace()", () => empty.Should().BeNullOrWhiteSpace());
        observe.Check("blank.Should().BeNullOrWhiteSpace()", () => blank.Should().BeNullOrWhiteSpace());
        observe.Check("sku.Should().BeNullOrWhiteSpace()", () => sku.Should().BeNullOrWhiteSpace());
        observe.Check("sku.Should().NotBeNullOrWhiteSpace()", () => sku.Should().NotBeNullOrWhiteSpace());
        observe.Check("blank.Should().NotBeNullOrWhiteSpace()", () => blank.Should().NotBeNullOrWhiteSpace());
        observe.Check("none.Should().NotBeNullOrWhiteSpace()", () => none.Should().NotBeNullOrWhiteSpace());
    }

    [Case("StartWith and EndWith")]
    public static void StartWith_and_EndWith(Observations observe)
    {
        var sku = "apple-7";
        string? none = null;

        observe.Check("sku.Should().StartWith(\"apple\")", () => sku.Should().StartWith("apple"));
        observe.Check("sku.Should().StartWith(\"Apple\")", () => sku.Should().StartWith("Apple"));
        observe.Check("none.Should().StartWith(\"apple\")", () => none.Should().StartWith("apple"));
        observe.Check("sku.Should().EndWith(\"-7\")", () => sku.Should().EndWith("-7"));
        observe.Check("sku.Should().EndWith(\"-8\")", () => sku.Should().EndWith("-8"));
        observe.Check("none.Should().EndWith(\"-7\")", () => none.Should().EndWith("-7"));
    }

    [Case("StartWith and EndWith with an empty or null argument")]
    public static void StartWith_an_empty_argument(Observations observe)
    {
        var sku = "apple-7";

        observe.Check("sku.Should().StartWith(\"\")", () => sku.Should().StartWith(""));
        observe.Check("sku.Should().EndWith(\"\")", () => sku.Should().EndWith(""));
        observe.Check("sku.Should().StartWith(null!)", () => sku.Should().StartWith(null!));
        observe.Check("sku.Should().EndWith(null!)", () => sku.Should().EndWith(null!));
    }

    [Case("StartWith a letter that carries a combining accent")]
    public static void StartWith_a_combining_accent(Observations observe)
    {
        var decomposed = "éclair";

        observe.Check("decomposed.Should().StartWith(\"e\")", () => decomposed.Should().StartWith("e"));
        observe.Check("decomposed.Should().Contain(\"e\")", () => decomposed.Should().Contain("e"));
    }

    [Case("Contain and NotContain")]
    public static void Contain_and_NotContain(Observations observe)
    {
        var sku = "apple-7";
        string? none = null;

        observe.Check("sku.Should().Contain(\"le-\")", () => sku.Should().Contain("le-"));
        observe.Check("sku.Should().Contain(\"LE\")", () => sku.Should().Contain("LE"));
        observe.Check("none.Should().Contain(\"le\")", () => none.Should().Contain("le"));
        observe.Check("sku.Should().NotContain(\" \")", () => sku.Should().NotContain(" "));
        observe.Check("sku.Should().NotContain(\"le\")", () => sku.Should().NotContain("le"));
        observe.Check("none.Should().NotContain(\"le\")", () => none.Should().NotContain("le"));
    }

    [Case("Contain and NotContain with an empty or null argument")]
    public static void Contain_an_empty_argument(Observations observe)
    {
        var sku = "apple-7";

        observe.Check("sku.Should().Contain(\"\")", () => sku.Should().Contain(""));
        observe.Check("sku.Should().NotContain(\"\")", () => sku.Should().NotContain(""));
        observe.Check("sku.Should().Contain(null!)", () => sku.Should().Contain(null!));
        observe.Check("sku.Should().NotContain(null!)", () => sku.Should().NotContain(null!));
    }

    [Case("HaveLength")]
    public static void HaveLength(Observations observe)
    {
        var sku = "apple-7";
        string? none = null;

        observe.Check("sku.Should().HaveLength(7)", () => sku.Should().HaveLength(7));
        observe.Check("sku.Should().HaveLength(6)", () => sku.Should().HaveLength(6));
        observe.Check("none.Should().HaveLength(0)", () => none.Should().HaveLength(0));
    }
}
