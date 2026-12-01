namespace NSubstituteComparison.Cases;

[Area("Auto-values", 7)]
public static class AutoValues
{
    [Case("An unconfigured array member returns an empty array")]
    public static void Unconfigured_array(Observations observe)
    {
        var catalog = Mock.Of<ICatalog>();

        observe.Record("Ids.Length", catalog.Ids.Length);
        observe.Record("Find(\"x\").Length", catalog.Find("x").Length);
    }

    [Case("A loop over an unconfigured IEnumerable<T> runs no times")]
    public static void Unconfigured_enumerable(Observations observe)
    {
        var catalog = Mock.Of<ICatalog>();
        var runs = 0;
        foreach (var _ in catalog.Names())
        {
            runs++;
        }

        observe.Record("loop runs", runs);
        observe.Record("Names().Count()", catalog.Names().Count());
    }

    [Case("An unconfigured IReadOnlyList<T>, IList<T> and IDictionary<TKey, TValue> are empty")]
    public static void Unconfigured_collection_interfaces(Observations observe)
    {
        var catalog = Mock.Of<ICatalog>();

        observe.Record("Prices().Count", catalog.Prices().Count);
        observe.Record("List(1).Count", catalog.List(1).Count);
        observe.Record("Stock.Count", catalog.Stock.Count);
        observe.Record("Stock.ContainsKey(\"apple\")", catalog.Stock.ContainsKey("apple"));
    }

    [Case("An unconfigured IAsyncEnumerable<T> yields no items")]
    public static async Task Unconfigured_async_enumerable(Observations observe)
    {
        var catalog = Mock.Of<ICatalog>();
        var runs = 0;
        await foreach (var _ in catalog.StreamAsync())
        {
            runs++;
        }

        observe.Record("loop runs", runs);
    }

    [Case("An unconfigured Task<int[]> holds an empty array")]
    public static async Task Unconfigured_task_of_array(Observations observe)
    {
        var catalog = Mock.Of<ICatalog>();
        var task = catalog.IdsAsync();

        observe.Record("IsCompletedSuccessfully", task.IsCompletedSuccessfully);
        observe.Record("result.Length", (await task).Length);
    }

    [Case("The same arguments return the same collection")]
    public static void Same_arguments_same_collection(Observations observe)
    {
        var catalog = Mock.Of<ICatalog>();

        observe.Record("List(1) is List(1)", ReferenceEquals(catalog.List(1), catalog.List(1)));
        observe.Record("List(1) is List(2)", ReferenceEquals(catalog.List(1), catalog.List(2)));
        observe.Record("Ids is Ids", ReferenceEquals(catalog.Ids, catalog.Ids));
    }

    [Case("A setup replaces the empty collection")]
    public static void Setup_replaces_the_empty_collection(Observations observe)
    {
        var catalog = Mock.Of<ICatalog>();
        catalog.Ids.Returns(new[] { 1, 2 });
        catalog.Names().Returns(new[] { "a" });

        observe.Record("Ids.Length", catalog.Ids.Length);
        observe.Record("Names().Count()", catalog.Names().Count());
    }

    [Case("An unconfigured `List<T>` member")]
    [Difference("VerificationGlue.Mocks returns an empty `List<T>`. NSubstitute returns null, because `List<T>` is a class it cannot substitute.")]
    public static void Unconfigured_list_class(Observations observe)
    {
        var catalog = Mock.Of<ICatalog>();

        observe.Record("Tags?.Count", catalog.Tags?.Count);
    }

    [Case("An item added to an unconfigured `IList<T>`")]
    [Difference("VerificationGlue.Mocks returns a `List<T>` for `IList<T>` and returns it again for the same arguments, so the item stays. NSubstitute returns a substitute of `IList<T>`, whose `Add` does nothing.")]
    public static void Item_added_to_an_unconfigured_list(Observations observe)
    {
        var catalog = Mock.Of<ICatalog>();
        catalog.List(1).Add("a");

        observe.Record("List(1).Count", catalog.List(1).Count);
    }
}
