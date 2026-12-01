// case: mocks-behaviour-0011
// layer: behaviour
// origin: mocks.md, Unconfigured members return auto-values: an empty collection for arrays and collection types
// expect: pass

namespace VerificationGlue.Mocks.Specs.Behaviour;

public class AutoValues
{
    [VerifyTest]
    public async Task Each_array_and_collection_member_returns_an_empty_value()
    {
        var catalog = Mock.Of<ICatalog>();

        Assert.Empty(catalog.Ids);
        Assert.Empty(catalog.Find("x")!);
        Assert.Empty(catalog.Names());
        Assert.Empty(catalog.ReadOnlyCollection());
        Assert.Empty(catalog.ReadOnlyList());
        Assert.Empty(catalog.Collection());
        Assert.Empty(catalog.List(1));
        Assert.Empty(catalog.Tags);
        Assert.Empty(catalog.Set());
        Assert.Empty(catalog.ReadOnlySet());
        Assert.Empty(catalog.HashSet());
        Assert.Empty(catalog.Stock);
        Assert.Empty(catalog.ReadOnlyStock());
        Assert.Empty(catalog.Prices());
        Assert.Empty(await catalog.IdsAsync());
        Assert.Empty(await catalog.ListAsync());
        Assert.Empty(catalog.Many<string>());
        Assert.Empty(catalog.Many<int>());
        Assert.Equal(0, await Count(catalog.StreamAsync()));
    }

    [VerifyTest]
    public async Task A_loop_over_an_unconfigured_member_runs_no_times()
    {
        var catalog = Mock.Of<ICatalog>();
        var runs = 0;

        foreach (var _ in catalog.Names())
        {
            runs++;
        }

        foreach (var _ in catalog.Stock)
        {
            runs++;
        }

        await foreach (var _ in catalog.StreamAsync())
        {
            runs++;
        }

        Assert.Equal(0, runs);
    }

    [VerifyTest]
    public void The_same_arguments_return_the_same_collection()
    {
        var catalog = Mock.Of<ICatalog>();

        Assert.Same(catalog.List(1), catalog.List(1));
        Assert.NotSame(catalog.List(1), catalog.List(2));
        Assert.Same(catalog.Tags, catalog.Tags);
        Assert.NotSame(catalog.Tags, Mock.Of<ICatalog>().Tags);
    }

    [VerifyTest]
    public void An_item_added_to_a_returned_collection_stays_for_the_same_arguments()
    {
        var catalog = Mock.Of<ICatalog>();

        catalog.List(1).Add("a");
        catalog.Stock["apple"] = 3;

        Assert.Equal(["a"], catalog.List(1));
        Assert.Empty(catalog.List(2));
        Assert.Equal(3, catalog.Stock["apple"]);
    }

    [VerifyTest]
    public async Task A_task_member_holds_the_same_collection_for_the_same_arguments()
    {
        var catalog = Mock.Of<ICatalog>();
        var task = catalog.IdsAsync();

        Assert.True(task.IsCompletedSuccessfully);
        Assert.Same(await task, await catalog.IdsAsync());
        Assert.Same(await catalog.ListAsync(), await catalog.ListAsync());
    }

    [VerifyTest]
    public async Task A_setup_replaces_the_empty_value()
    {
        var catalog = Mock.Of<ICatalog>();
        var before = catalog.List(1);

        catalog.Ids.Returns([1, 2]);
        catalog.List(1).Returns(["a"]);
        catalog.Setup().Names().Returns(["b"]);
        catalog.IdsAsync().Returns([3]);
        catalog.Setup().ListAsync().Returns(["c"]);

        Assert.Equal([1, 2], catalog.Ids);
        Assert.Equal(["a"], catalog.List(1));
        Assert.Empty(before);
        Assert.Equal(["b"], catalog.Names());
        Assert.Equal(new[] { 3 }, await catalog.IdsAsync());
        Assert.Equal(new[] { "c" }, await catalog.ListAsync());
    }

    [VerifyTest]
    public void Returns_null_wins_over_the_empty_value()
    {
        var catalog = Mock.Of<ICatalog>();

        catalog.Find("x").Returns((string[]?)null);

        Assert.Null(catalog.Find("x"));
        Assert.Empty(catalog.Find("y")!);
    }

    [VerifyTest]
    public void A_callback_without_a_response_leaves_the_empty_value()
    {
        var catalog = Mock.Of<ICatalog>();
        var calls = 0;

        catalog.When(c => c.Names()).Do(_ => calls++);

        Assert.Empty(catalog.Names());
        Assert.Equal(1, calls);
    }

    [VerifyTest]
    public void Received_counts_calls_to_a_collection_member()
    {
        var catalog = Mock.Of<ICatalog>();

        _ = catalog.List(1);
        _ = catalog.Ids;

        catalog.Received(1).List(1);
        catalog.DidNotReceive().List(2);
        _ = catalog.Received(1).Ids;
        Assert.True(catalog.Calls().List(Arg<int>.Any()) == 1);
        Assert.Same(catalog.List(1), catalog.List(1));
    }

    [VerifyTest]
    public async Task Parallel_calls_with_the_same_arguments_get_one_collection()
    {
        var catalog = Mock.Of<ICatalog>();

        var lists = await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => Task.Run(() => catalog.List(1))));

        Assert.All(lists, list => Assert.Same(lists[0], list));
    }

    [VerifyTest]
    public async Task A_generic_interface_returns_empty_collections_of_its_type_arguments()
    {
        var repository = Mock.Of<IRepository<int, string>>();

        Assert.Empty(repository.All());
        Assert.Empty(repository.Index());
        Assert.Equal(0, await Count(repository.StreamAsync()));
    }

    [VerifyTest]
    public void A_multidimensional_array_and_a_by_ref_return_keep_default()
    {
        var catalog = Mock.Of<ICatalog>();

        Assert.Null(catalog.Grid());
        Assert.Null(catalog.Slot());
    }

    private static async Task<int> Count<T>(IAsyncEnumerable<T> items)
    {
        var count = 0;
        await foreach (var _ in items)
        {
            count++;
        }

        return count;
    }
}
