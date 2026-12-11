namespace VerificationGlue.Data.Specs;

public class GenerateScopeSpecs
{
    [VerifyTest]
    public void A_scope_sets_the_current_seed_until_it_is_disposed()
    {
        var before = Generate.CurrentSeed;

        using (var scope = Generate.Scope(81723))
        {
            Assert.Equal(81723, scope.Seed);
            Assert.Equal(81723, Generate.CurrentSeed);
        }

        Assert.Equal(before, Generate.CurrentSeed);
    }

    [VerifyTest]
    public void A_nested_scope_gives_back_the_outer_seed_when_it_ends()
    {
        using var outer = Generate.Scope(1);
        using (Generate.Scope(2))
        {
            Assert.Equal(2, Generate.CurrentSeed);
        }

        Assert.Equal(1, Generate.CurrentSeed);
    }

    [VerifyTest]
    public void Disposing_a_scope_twice_does_not_end_the_scope_that_replaced_it()
    {
        using var outer = Generate.Scope(1);
        var inner = Generate.Scope(2);
        inner.Dispose();
        using var next = Generate.Scope(3);

        inner.Dispose();

        Assert.Equal(3, Generate.CurrentSeed);
    }

    [VerifyTest]
    public void Disposing_an_outer_scope_first_ends_both()
    {
        var before = Generate.CurrentSeed;
        var outer = Generate.Scope(1);
        var inner = Generate.Scope(2);

        outer.Dispose();
        Assert.Equal(before, Generate.CurrentSeed);
        inner.Dispose();

        Assert.Equal(before, Generate.CurrentSeed);
    }

    [VerifyTest]
    public async Task A_scope_flows_into_tasks_it_starts()
    {
        using var scope = Generate.Scope(41);

        var seen = await Task.Run(() => Generate.CurrentSeed);

        Assert.Equal(41, seen);
    }

    [VerifyTest]
    public async Task A_scope_opened_in_an_awaited_method_does_not_reach_its_caller()
    {
        using var scope = Generate.Scope(1);

        await OpenScopeAsync(2);

        Assert.Equal(1, Generate.CurrentSeed);
    }

    [VerifyTest]
    public async Task Parallel_flows_each_keep_their_own_scope()
    {
        var seeds = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => Task.Run(async () =>
        {
            using var scope = Generate.Scope(index);
            await Task.Yield();
            return Generate.CurrentSeed;
        })));

        Assert.Equal(Enumerable.Range(0, 8).Select(index => (long)index).ToArray(), seeds);
    }

    [VerifyTest]
    public void Each_value_of_a_type_gets_the_seed_for_its_index()
    {
        using var scope = Generate.Scope(81723);

        var first = scope.NextSource("Shop.Order").Source.Long(long.MinValue, long.MaxValue);
        var second = scope.NextSource("Shop.Order").Source.Long(long.MinValue, long.MaxValue);

        Assert.Equal(new GenerateSource(GenerateSeed.ForValue(81723, "Shop.Order", 0)).Long(long.MinValue, long.MaxValue), first);
        Assert.Equal(new GenerateSource(GenerateSeed.ForValue(81723, "Shop.Order", 1)).Long(long.MinValue, long.MaxValue), second);
        Assert.NotEqual(first, second);
    }

    [VerifyTest]
    public void A_value_of_another_type_drawn_before_leaves_a_value_as_it_was()
    {
        long OrderAfter(bool customerFirst)
        {
            using var scope = Generate.Scope(81723);
            if (customerFirst)
            {
                scope.NextSource("Shop.Customer").Source.Long(0, 100);
            }

            return scope.NextSource("Shop.Order").Source.Long(long.MinValue, long.MaxValue);
        }

        Assert.Equal(OrderAfter(customerFirst: false), OrderAfter(customerFirst: true));
    }

    [VerifyTest]
    public void A_new_scope_with_the_same_seed_gives_the_same_values_again()
    {
        long[] Draw()
        {
            using var scope = Generate.Scope(7);
            return [scope.NextSource("Shop.Order").Source.Long(0, long.MaxValue), scope.NextSource("Shop.Order").Source.Long(0, long.MaxValue)];
        }

        Assert.Equal(Draw(), Draw());
    }

    [VerifyTest]
    [Row("81723", 81723)]
    [Row(" -42 ", -42)]
    [Row("9223372036854775807", long.MaxValue)]
    public void The_process_seed_is_the_value_of_VG_DATA_SEED(string variable, long seed)
    {
        Assert.Equal("VG_DATA_SEED", Generate.SeedVariable);
        Assert.Equal(seed, Generate.ProcessSeed(variable));
    }

    [VerifyTest]
    [Row(null)]
    [Row("")]
    [Row("  ")]
    public void With_no_VG_DATA_SEED_the_process_seed_is_a_random_whole_number(string? variable)
    {
        Assert.InRange(Generate.ProcessSeed(variable), 0, int.MaxValue);
    }

    [VerifyTest]
    [Row("abc")]
    [Row("1.5")]
    [Row("9223372036854775808")]
    public void A_VG_DATA_SEED_that_is_not_a_whole_number_throws(string variable)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Generate.ProcessSeed(variable));

        Assert.Contains($"VG_DATA_SEED is '{variable}'", exception.Message);
    }

    [VerifyTest]
    public void With_no_scope_the_current_seed_is_the_same_on_each_call_and_thread()
    {
        // VerificationGlue.Tests opens a scope for each test, and a thread started with UnsafeStart does not see it.
        var (first, second) = (0L, 0L);
        var thread = new Thread(() => (first, second) = (Generate.CurrentSeed, Generate.CurrentSeed));
        thread.UnsafeStart();
        thread.Join();
        var onThread = 0L;
        var other = new Thread(() => onThread = Generate.CurrentSeed);
        other.UnsafeStart();
        other.Join();

        Assert.Equal(first, second);
        Assert.Equal(first, onThread);
    }

    private static async Task OpenScopeAsync(long seed)
    {
        Generate.Scope(seed);
        await Task.Yield();
        Assert.Equal(seed, Generate.CurrentSeed);
    }
}
