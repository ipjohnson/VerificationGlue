using System.Collections.Concurrent;

namespace FluentAssertionsComparison.Cases;

[Area("Collections", 7)]
public static class Collections
{
    [Case("HaveCount")]
    public static void HaveCount(Observations observe)
    {
        List<string> skus = ["apple", "pear"];
        List<string>? none = null;

        observe.Check("skus.Should().HaveCount(2)", () => skus.Should().HaveCount(2));
        observe.Check("skus.Should().HaveCount(3)", () => skus.Should().HaveCount(3));
        observe.Check("none.Should().HaveCount(0)", () => none.Should().HaveCount(0));
    }

    [Case("BeEmpty and NotBeEmpty")]
    public static void BeEmpty_and_NotBeEmpty(Observations observe)
    {
        int[] counts = [1, 2, 3];
        int[] empty = [];
        int[]? none = null;

        observe.Check("empty.Should().BeEmpty()", () => empty.Should().BeEmpty());
        observe.Check("counts.Should().BeEmpty()", () => counts.Should().BeEmpty());
        observe.Check("none.Should().BeEmpty()", () => none.Should().BeEmpty());
        observe.Check("counts.Should().NotBeEmpty()", () => counts.Should().NotBeEmpty());
        observe.Check("empty.Should().NotBeEmpty()", () => empty.Should().NotBeEmpty());
        observe.Check("none.Should().NotBeEmpty()", () => none.Should().NotBeEmpty());
    }

    [Case("Contain and NotContain")]
    public static void Contain_and_NotContain(Observations observe)
    {
        List<string> skus = ["apple", "pear"];
        List<string?> gaps = ["apple", null];

        observe.Check("skus.Should().Contain(\"pear\")", () => skus.Should().Contain("pear"));
        observe.Check("skus.Should().Contain(\"plum\")", () => skus.Should().Contain("plum"));
        observe.Check("skus.Should().NotContain(\"plum\")", () => skus.Should().NotContain("plum"));
        observe.Check("skus.Should().NotContain(\"pear\")", () => skus.Should().NotContain("pear"));
        observe.Check("gaps.Should().Contain((string?)null)", () => gaps.Should().Contain((string?)null));
    }

    [Case("Contain and NotContain on a null collection")]
    public static void Contain_on_null(Observations observe)
    {
        List<string>? none = null;

        observe.Check("none.Should().Contain(\"pear\")", () => none.Should().Contain("pear"));
        observe.Check("none.Should().NotContain(\"pear\")", () => none.Should().NotContain("pear"));
    }

    [Case("OnlyContain")]
    public static void OnlyContain(Observations observe)
    {
        List<string> skus = ["apple", "pear"];
        List<string> empty = [];
        List<string>? none = null;
        var longest = 5;

        observe.Check("skus.Should().OnlyContain(sku => sku.Length >= 4)", () => skus.Should().OnlyContain(sku => sku.Length >= 4));
        observe.Check("skus.Should().OnlyContain(sku => sku.Length == 4)", () => skus.Should().OnlyContain(sku => sku.Length == 4));
        observe.Check("skus.Should().OnlyContain(sku => sku.Length <= longest)", () => skus.Should().OnlyContain(sku => sku.Length <= longest));
        observe.Check("empty.Should().OnlyContain(sku => sku.Length == 4)", () => empty.Should().OnlyContain(sku => sku.Length == 4));
        observe.Check("none.Should().OnlyContain(sku => sku.Length == 4)", () => none.Should().OnlyContain(sku => sku.Length == 4));
        observe.Check("skus.Should().OnlyContain(null!)", () => skus.Should().OnlyContain(null!));
    }

    [Case("Contain with a predicate")]
    public static void Contain_with_a_predicate(Observations observe)
    {
        List<string> skus = ["apple", "pear"];
        List<string> empty = [];
        List<string>? none = null;

        observe.Check("skus.Should().Contain(sku => sku.StartsWith(\"p\"))", () => skus.Should().Contain(sku => sku.StartsWith("p")));
        observe.Check("skus.Should().Contain(sku => sku.StartsWith(\"z\"))", () => skus.Should().Contain(sku => sku.StartsWith("z")));
        observe.Check("skus.Should().Contain(sku => sku.StartsWith(\"z\"), \"a reason\")", () => skus.Should().Contain(sku => sku.StartsWith("z"), "a reason"));
        observe.Check("skus.Should().Contain(\"pear\")", () => skus.Should().Contain("pear"));
        observe.Check("empty.Should().Contain(sku => sku.Length > 0)", () => empty.Should().Contain(sku => sku.Length > 0));
        observe.Check("none.Should().Contain(sku => sku.Length > 0)", () => none.Should().Contain(sku => sku.Length > 0));
    }

    [Case("ContainSingle gives the one item in Which")]
    public static void ContainSingle(Observations observe)
    {
        List<string> one = ["pear"];
        List<string> two = ["apple", "pear"];
        List<string> empty = [];
        List<string>? none = null;

        observe.Value("one.Should().ContainSingle().Which", () => one.Should().ContainSingle().Which);
        observe.Check("two.Should().ContainSingle()", () => two.Should().ContainSingle());
        observe.Check("empty.Should().ContainSingle()", () => empty.Should().ContainSingle());
        observe.Check("none.Should().ContainSingle()", () => none.Should().ContainSingle());
    }

    [Case("Equal compares items in order")]
    public static void Equal(Observations observe)
    {
        List<string> skus = ["apple", "pear"];

        observe.Check("skus.Should().Equal([\"apple\", \"pear\"])", () => skus.Should().Equal(["apple", "pear"]));
        observe.Check("skus.Should().Equal([\"pear\", \"apple\"])", () => skus.Should().Equal(["pear", "apple"]));
        observe.Check("skus.Should().Equal([\"apple\"])", () => skus.Should().Equal(["apple"]));
        observe.Check("skus.Should().Equal([\"apple\", \"pear\", \"plum\"])", () => skus.Should().Equal(["apple", "pear", "plum"]));
    }

    [Case("Equal on a null collection or with a null argument")]
    public static void Equal_with_null(Observations observe)
    {
        List<string> skus = ["apple", "pear"];
        List<string>? none = null;

        observe.Check("none.Should().Equal([\"apple\"])", () => none.Should().Equal(["apple"]));
        observe.Check("none.Should().Equal([])", () => none.Should().Equal([]));
        observe.Check("skus.Should().Equal((IEnumerable<string>)null!)", () => skus.Should().Equal((IEnumerable<string>)null!));
    }

    [Case("BeNull and NotBeNull")]
    public static void BeNull_and_NotBeNull(Observations observe)
    {
        int[] counts = [1, 2, 3];
        int[]? none = null;

        observe.Check("none.Should().BeNull()", () => none.Should().BeNull());
        observe.Check("counts.Should().BeNull()", () => counts.Should().BeNull());
        observe.Check("none.Should().NotBeNull()", () => none.Should().NotBeNull());
        observe.Check("counts.Should().NotBeNull()", () => counts.Should().NotBeNull());
    }

    [Case("Each collection type")]
    public static void Each_collection_type(Observations observe)
    {
        IList<int> list = [1, 2];
        IReadOnlyList<int> readOnlyList = [1, 2];
        ICollection<int> collection = [1, 2];
        IReadOnlyCollection<int> readOnlyCollection = [1, 2];
        IEnumerable<int> sequence = [1, 2];

        observe.Check("list.Should().HaveCount(2)", () => list.Should().HaveCount(2));
        observe.Check("readOnlyList.Should().Contain(2)", () => readOnlyList.Should().Contain(2));
        observe.Check("collection.Should().Equal([1, 2])", () => collection.Should().Equal([1, 2]));
        observe.Check("readOnlyCollection.Should().NotContain(3)", () => readOnlyCollection.Should().NotContain(3));
        observe.Check("sequence.Should().HaveCount(2)", () => sequence.Should().HaveCount(2));
    }

    [Case("A collection type outside the first set")]
    public static void Collection_type_outside_the_first_set(Observations observe)
    {
        string[] names = ["pear", "apple"];
        var set = new HashSet<string> { "apple" };
        var sorted = new SortedSet<int> { 2, 1 };
        var queue = new ConcurrentQueue<int>([1]);

        observe.Check("names.Order(StringComparer.Ordinal).Should().Equal([\"apple\", \"pear\"])", () => names.Order(StringComparer.Ordinal).Should().Equal(["apple", "pear"]));
        observe.Check("names.OrderBy(name => name.Length).Should().Equal([\"apple\", \"pear\"])", () => names.OrderBy(name => name.Length).Should().Equal(["apple", "pear"]));
        observe.Check("set.Should().Contain(\"apple\")", () => set.Should().Contain("apple"));
        observe.Check("set.Should().Contain(\"pear\")", () => set.Should().Contain("pear"));
        observe.Check("sorted.Should().Equal([1, 2])", () => sorted.Should().Equal([1, 2]));
        observe.Check("queue.Should().Contain(1)", () => queue.Should().Contain(1));
        observe.Check("queue.Should().HaveCount(2)", () => queue.Should().HaveCount(2));
    }

    [Case("A query is read once for a passing check")]
    public static void Query_read_once(Observations observe)
    {
        var reads = 0;
        var query = Enumerable.Range(1, 3).Select(number =>
        {
            reads++;
            return number;
        });

        observe.Check("query.Should().HaveCount(3)", () => query.Should().HaveCount(3));
        observe.Record("items read", reads);
    }

    [Case("A query is read once for a failing check")]
    [Difference(
        "VerificationGlue.Fluent reads a sequence that is not a collection once, for the check and its failure, so the code of a query runs once. " +
        "FluentAssertions reads the query again to write its failure.")]
    public static void Query_read_once_when_failing(Observations observe)
    {
        var reads = 0;
        var query = Enumerable.Range(1, 3).Select(number =>
        {
            reads++;
            return number;
        });

        observe.Check("query.Should().HaveCount(4)", () => query.Should().HaveCount(4));
        observe.Record("items read", reads);
    }
}
