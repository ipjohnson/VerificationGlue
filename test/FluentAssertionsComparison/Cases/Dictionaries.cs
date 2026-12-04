namespace FluentAssertionsComparison.Cases;

[Area("Dictionaries", 8)]
public static class Dictionaries
{
    [Case("ContainKey and NotContainKey")]
    public static void ContainKey(Observations observe)
    {
        var stock = new Dictionary<string, int> { ["apple"] = 4, ["pear"] = 0 };

        observe.Check("stock.Should().ContainKey(\"apple\")", () => stock.Should().ContainKey("apple"));
        observe.Check("stock.Should().ContainKey(\"plum\")", () => stock.Should().ContainKey("plum"));
        observe.Check("stock.Should().NotContainKey(\"plum\")", () => stock.Should().NotContainKey("plum"));
        observe.Check("stock.Should().NotContainKey(\"apple\")", () => stock.Should().NotContainKey("apple"));
    }

    [Case("ContainKey uses the dictionary's comparer")]
    public static void ContainKey_uses_the_comparer(Observations observe)
    {
        var stock = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Apple"] = 4 };

        observe.Check("stock.Should().ContainKey(\"apple\")", () => stock.Should().ContainKey("apple"));
        observe.Check("stock.Should().NotContainKey(\"APPLE\")", () => stock.Should().NotContainKey("APPLE"));
    }

    [Case("ContainKey and NotContainKey on a null dictionary")]
    public static void ContainKey_on_null(Observations observe)
    {
        Dictionary<string, int>? none = null;

        observe.Check("none.Should().ContainKey(\"apple\")", () => none.Should().ContainKey("apple"));
        observe.Check("none.Should().NotContainKey(\"apple\")", () => none.Should().NotContainKey("apple"));
    }

    [Case("The collection calls on a dictionary")]
    public static void Collection_calls(Observations observe)
    {
        var stock = new Dictionary<string, int> { ["apple"] = 4, ["pear"] = 0 };
        var empty = new Dictionary<string, int>();

        observe.Check("stock.Should().HaveCount(2)", () => stock.Should().HaveCount(2));
        observe.Check("stock.Should().HaveCount(3)", () => stock.Should().HaveCount(3));
        observe.Check("empty.Should().BeEmpty()", () => empty.Should().BeEmpty());
        observe.Check("stock.Should().NotBeEmpty()", () => stock.Should().NotBeEmpty());
        observe.Check("stock.Should().Contain(new KeyValuePair<string, int>(\"apple\", 4))", () => stock.Should().Contain(new KeyValuePair<string, int>("apple", 4)));
        observe.Check("stock.Should().Contain(new KeyValuePair<string, int>(\"apple\", 5))", () => stock.Should().Contain(new KeyValuePair<string, int>("apple", 5)));
        observe.Check("stock.Should().NotContain(new KeyValuePair<string, int>(\"pear\", 0))", () => stock.Should().NotContain(new KeyValuePair<string, int>("pear", 0)));
    }

    [Case("ContainSingle on a dictionary")]
    public static void ContainSingle(Observations observe)
    {
        var stock = new Dictionary<string, int> { ["apple"] = 4 };

        observe.Value("stock.Should().ContainSingle().Which.Key", () => stock.Should().ContainSingle().Which.Key);
    }

    [Case("Equal with the same entries in the same order")]
    public static void Equal_in_order(Observations observe)
    {
        var stock = new Dictionary<string, int> { ["apple"] = 4, ["pear"] = 0 };
        var same = new Dictionary<string, int> { ["apple"] = 4, ["pear"] = 0 };
        var other = new Dictionary<string, int> { ["apple"] = 5, ["pear"] = 0 };

        observe.Check("stock.Should().Equal(same)", () => stock.Should().Equal(same));
        observe.Check("stock.Should().Equal(other)", () => stock.Should().Equal(other));
    }

    [Case("Equal with the same entries in another order")]
    public static void Equal_in_another_order(Observations observe)
    {
        var stock = new Dictionary<string, int> { ["apple"] = 4, ["pear"] = 0 };
        var reordered = new Dictionary<string, int> { ["pear"] = 0, ["apple"] = 4 };

        observe.Check("stock.Should().Equal(reordered)", () => stock.Should().Equal(reordered));
    }

    [Case("Each dictionary type")]
    public static void Each_dictionary_type(Observations observe)
    {
        IDictionary<string, int> dictionary = new Dictionary<string, int> { ["apple"] = 4 };
        IReadOnlyDictionary<string, int> readOnly = new Dictionary<string, int> { ["apple"] = 4 };

        observe.Check("dictionary.Should().ContainKey(\"apple\")", () => dictionary.Should().ContainKey("apple"));
        observe.Check("readOnly.Should().ContainKey(\"apple\")", () => readOnly.Should().ContainKey("apple"));
        observe.Check("readOnly.Should().NotContainKey(\"pear\")", () => readOnly.Should().NotContainKey("pear"));
    }
}
