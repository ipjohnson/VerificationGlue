namespace VerificationGlue.Data.Specs;

public sealed class Satchel
{
    public string Email { get; set; } = "";

    public int Weight { get; set; }

    public List<string> Tags { get; set; } = [];
}

/// <summary>
/// <see cref="GeneratedValue.Replay"/>, from "How the values get there" in docs/design/generated-data.md: a value that a
/// listener received is made again from its choice sequence, as it was generated, with the rule of each member and the
/// paths of its overrides.
/// </summary>
public class ReplaySpecs
{
    [VerifyTest]
    public void A_replay_makes_the_value_again_and_not_the_changes_made_after_it()
    {
        using var scope = Generate.Scope(5);
        Satchel made = null!;
        var values = Listen(() => made = Generate.A<Satchel>());
        var email = made.Email;
        made.Email = "changed";

        var replayed = (Satchel)Assert.Single(values).Replay().Value!;

        Assert.NotSame(made, replayed);
        Assert.Equal(email, replayed.Email);
        Assert.Equal(made.Weight, replayed.Weight);
        Assert.Equal(made.Tags, replayed.Tags);
    }

    [VerifyTest]
    public void A_replay_lists_the_rule_of_each_member_and_the_paths_of_the_overrides()
    {
        using var scope = Generate.Scope(6);
        var values = Listen(() => Generate.A<Satchel>(o => o.Where(t => t.Weight).Is(7)));

        var replayed = Assert.Single(values).Replay();

        Assert.Equal(7, ((Satchel)replayed.Value!).Weight);
        Assert.Equal(["Weight"], replayed.Overridden);
        var email = Assert.Single(replayed.Members, member => member.Path == "Email");
        Assert.Equal("email", email.Pattern);
        Assert.NotNull(email.Reason);
        Assert.Contains(replayed.Members, member => member.Path == "Tags");
        Assert.DoesNotContain(replayed.Members, member => member.Path == "Weight");
        Assert.False(replayed.Overran);
    }

    [VerifyTest]
    public void A_unique_member_replays_with_the_answers_the_scope_gave_when_it_was_made()
    {
        using var scope = Generate.Scope(23);
        List<Entities.Product> products = null!;
        var values = Listen(() => products = Generate.Many<Entities.Product>(300));

        var replayed = values.Select(value => ((Entities.Product)value.Replay().Value!).Sku).ToList();

        Assert.Equal(products.Select(product => product.Sku), replayed);
    }

    [VerifyTest]
    public void A_replay_after_the_scope_ends_reports_nothing_and_leaves_the_flow_as_it_was()
    {
        List<GeneratedValue> values;
        using (Generate.Scope(7, culture: "fr"))
        {
            values = Listen(() => Generate.A<Satchel>());
        }

        var seed = Generate.CurrentSeed;
        var previous = GenerateReports.Listener;
        var listener = new Collector();
        GenerateReports.Listener = listener;
        try
        {
            values[0].Replay();

            Assert.Same(listener, GenerateReports.Listener);
        }
        finally
        {
            GenerateReports.Listener = previous;
        }

        Assert.Empty(listener.Values);
        Assert.Equal(seed, Generate.CurrentSeed);
        Assert.Equal("en", Generate.CurrentCulture);
    }

    [VerifyTest]
    public void A_value_that_Populate_filled_is_its_instance_and_is_not_replayed()
    {
        using var scope = Generate.Scope(8);
        var satchel = new Satchel();
        var values = Listen(() => Generate.Populate(satchel));

        var value = Assert.Single(values);

        Assert.Same(satchel, value.Instance);
        var failure = Assert.Throws<InvalidOperationException>(() => value.Replay());
        Assert.Equal("Generate.Populate<VerificationGlue.Data.Specs.Satchel>() filled a value that the caller made, so a replay cannot make it again. Instance holds the value.", failure.Message);
    }

    private static List<GeneratedValue> Listen(Action make)
    {
        var previous = GenerateReports.Listener;
        var collector = new Collector();
        GenerateReports.Listener = collector;
        try
        {
            make();
        }
        finally
        {
            GenerateReports.Listener = previous;
        }

        return collector.Values;
    }

    private sealed class Collector : IGenerateListener
    {
        public List<GeneratedValue> Values { get; } = [];

        public void Generated(GeneratedValue value) => Values.Add(value);
    }
}
