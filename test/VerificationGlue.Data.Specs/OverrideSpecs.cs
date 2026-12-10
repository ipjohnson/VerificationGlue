namespace VerificationGlue.Data.Specs;

public sealed class Shopper(string name)
{
    public string Name { get; } = name;
    public required string Email { get; init; }
    public Lane? Home { get; set; }
    public int? Age { get; set; }
}

public sealed class Lane
{
    public string City { get; set; } = "";
}

public sealed class Trolley(Shopper shopper)
{
    public Shopper Shopper { get; } = shopper;
    public List<TrolleyLine> Lines { get; set; } = [];
    public TrolleyLine[] Extras { get; set; } = [];
    public HashSet<int> Tags { get; set; } = [];
    public Dictionary<string, decimal> Prices { get; set; } = [];
    public decimal Total { get; set; }
    public DateOnly Placed { get; set; }
    public ulong Big { get; set; }
}

public sealed class TrolleyLine
{
    public string Sku { get; set; } = "";
    public int Quantity { get; set; }
    public Trolley? Trolley { get; set; }
}

/// <summary>Holds a <see cref="Sticker"/>, which a spec fills through <see cref="GenerateContext.Value{T}"/>.</summary>
public sealed class Envelope
{
    public Sticker? To { get; set; }
}

/// <summary>Its only plan throws, so a spec shows that an override keeps the plan from running.</summary>
public sealed class Sticker
{
    public string Text { get; set; } = "";
}

/// <summary>The overrides of "The fluent overrides" and "How an override reaches a plan" in docs/design/generated-data.md.</summary>
public class OverrideSpecs
{
    private const long Seed = 81723;

    private static readonly GenerateMember EnvelopeTo = new("To", typeof(Sticker), GenerateMemberKind.Property, typeof(Envelope), isNullable: true);

    [VerifyTest]
    public void Is_sets_a_constructor_parameter_an_init_member_and_a_settable_member_before_the_value_is_made()
    {
        using var scope = Generate.Scope(Seed);

        var trolley = Generate.A<Trolley>(o => o
            .Where(t => t.Shopper.Name).Is("Ada Lovelace")
            .Where(t => t.Shopper.Email).Is("ada@example.com")
            .Where(t => t.Total).Is(30m));

        Assert.Equal("Ada Lovelace", trolley.Shopper.Name);
        Assert.Equal("ada@example.com", trolley.Shopper.Email);
        Assert.Equal(30m, trolley.Total);
        Assert.InRange(trolley.Lines.Count, 1, 5);
        Assert.All(trolley.Lines, line => Assert.Same(trolley, line.Trolley));
    }

    [VerifyTest]
    public void Where_reads_the_path_from_the_selector_text()
    {
        var overrides = new Overrides<Trolley>();

        Assert.Equal("Total", overrides.Where(t => t.Total).Path);
        Assert.Equal("Shopper.Name", overrides.Where((Trolley t) => t.Shopper.Name).Path);
        Assert.Equal("Lines[0].Sku", overrides.Where(t => t.Lines[0].Sku).Path);
        Assert.Equal("Lines[12].Sku", overrides.Where( x  =>  x . Lines [ 12 ] . Sku ).Path);
        Assert.Equal("Shopper.Home.City", overrides.Where(static t => t.Shopper.Home!.City).Path);
        Assert.Equal("Lines", overrides.Where(@t => @t.Lines).Path);
    }

    [VerifyTest]
    [Row("t => t.Lines.Count()", "it calls a method")]
    [Row("t => (object)t.Total", "it casts or groups an expression")]
    [Row("t => t.Shopper.Home?.City", "it uses '?.' or '?['")]
    [Row("t => t.Lines[i].Sku", "an index is not a whole-number literal")]
    [Row("t => t.Lines[^1].Sku", "an index is not a whole-number literal")]
    [Row("t => t", "it selects the value itself")]
    [Row("t => other.Total", "it does not start at the parameter 't'")]
    [Row("t => t.Total + 1", "it has '+' after a member")]
    [Row("selector", "it is not a lambda")]
    [Row("", "it is not a lambda")]
    public void A_selector_that_is_not_a_member_path_throws_with_its_text_and_the_reason(string text, string reason)
    {
        var exception = Assert.Throws<ArgumentException>(() => OverridePath.Read(text));

        Assert.StartsWith($"The selector '{text}' of Where is not a member path: {reason}.", exception.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Where_throws_for_a_selector_that_is_not_a_member_path_and_never_calls_it()
    {
        var called = false;
#pragma warning disable VGD0007
        var exception = Assert.Throws<ArgumentException>(() => Generate.A<Trolley>(o => o.Where(t => Called(ref called, t.Total)).Is(1m)));
#pragma warning restore VGD0007

        Assert.Contains("it does not start at the parameter 't'", exception.Message, StringComparison.Ordinal);
        Assert.False(called);

        static decimal Called(ref bool called, decimal value)
        {
            called = true;
            return value;
        }
    }

    [VerifyTest]
    public void Uses_receives_the_members_context_and_draws_from_its_source()
    {
        GenerateContext? seen = null;
        string Make(long seed)
        {
            using var scope = Generate.Scope(seed);
            return Generate.A<Trolley>(o => o.Where(t => t.Shopper.Email).Uses(c =>
            {
                seen = c;
                return $"vip{c.Source.Int(1, 1_000_000)}@example.com";
            })).Shopper.Email;
        }

        Assert.Equal(Make(Seed), Make(Seed));
        Assert.NotEqual(Make(Seed), Make(Seed + 1));
        Assert.Equal("shopper.Email", seen!.Path);
        Assert.Equal("Email", seen.Member.Name);
    }

    [VerifyTest]
    public void IsOneOf_and_Between_narrow_the_draw_so_the_member_still_varies()
    {
        var quantities = new HashSet<int>();
        var totals = new HashSet<decimal>();
        for (var seed = 0; seed < 40; seed++)
        {
            using var scope = Generate.Scope(seed);
            var trolley = Generate.A<Trolley>(o => o
                .Where(t => t.Lines[0].Quantity).IsOneOf(2, 4, 8)
                .Where(t => t.Total).Between(10.5m, 20.25m)
                .Where(t => t.Placed).Between(new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 31))
                .Where(t => t.Big).Between(ulong.MaxValue - 10, ulong.MaxValue)
                .Where(t => t.Shopper.Age).Between(18, 21));

            quantities.Add(trolley.Lines[0].Quantity);
            totals.Add(trolley.Total);
            Assert.InRange(trolley.Total, 10.5m, 20.25m);
            Assert.True(decimal.Round(trolley.Total, 2) == trolley.Total);
            Assert.InRange(trolley.Placed, new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 31));
            Assert.InRange(trolley.Big, ulong.MaxValue - 10, ulong.MaxValue);
            Assert.InRange(trolley.Shopper.Age!.Value, 18, 21);
        }

        Assert.Equal(new[] { 2, 4, 8 }, quantities.Order());
        Assert.True(totals.Count > 10);
    }

    [VerifyTest]
    public void IsOneOf_and_Between_reject_what_they_cannot_draw()
    {
        var overrides = new Overrides<Trolley>();

        Assert.Throws<ArgumentException>(() => overrides.Where(t => t.Total).IsOneOf());
        Assert.Throws<ArgumentException>(() => overrides.Where(t => t.Total).Between(2m, 1m));
        Assert.Throws<ArgumentNullException>(() => overrides.Where(t => t.Shopper.Age).Between(null, 3));
        var unsupported = Assert.Throws<NotSupportedException>(() => overrides.Where(t => t.Shopper.Name).Between("a", "b"));
        Assert.StartsWith("Between of 'Shopper.Name' cannot draw a System.String.", unsupported.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Count_sets_the_number_of_items_of_a_list_an_array_a_set_and_a_dictionary()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            using var scope = Generate.Scope(seed);
            var trolley = Generate.A<Trolley>(o => o
                .Where(t => t.Lines).Count(1)
                .Where(t => t.Extras).Count(0)
                .Where(t => t.Tags).Count(2, 3)
                .Where(t => t.Prices).Count(2));

            Assert.Single(trolley.Lines);
            Assert.Empty(trolley.Extras);
            Assert.InRange(trolley.Tags.Count, 2, 3);
            Assert.Equal(2, trolley.Prices.Count);
        }
    }

    [VerifyTest]
    public void An_index_past_the_drawn_count_makes_the_list_long_enough_to_hold_it()
    {
        using var scope = Generate.Scope(Seed);

        var trolley = Generate.A<Trolley>(o => o.Where(t => t.Lines[6].Sku).Is("SKU-7"));

        Assert.Equal(7, trolley.Lines.Count);
        Assert.Equal("SKU-7", trolley.Lines[6].Sku);
        Assert.NotEqual("SKU-7", trolley.Lines[0].Sku);
    }

    [VerifyTest]
    public void An_item_a_back_reference_and_a_nullable_value_take_their_overrides()
    {
        var line = new TrolleyLine { Sku = "GIVEN" };
        using var scope = Generate.Scope(Seed);

        var trolley = Generate.A<Trolley>(o => o
            .Where(t => t.Lines[0]).Is(line)
            .Where(t => t.Lines[1].Trolley).Is(null)
            .Where(t => t.Shopper.Age).Is(null));

        Assert.Same(line, trolley.Lines[0]);
        Assert.Null(line.Trolley);
        Assert.Null(trolley.Lines[1].Trolley);
        Assert.Null(trolley.Shopper.Age);
    }

    [VerifyTest]
    public void A_path_below_a_nullable_member_keeps_the_member_from_being_null()
    {
        for (var seed = 0; seed < 60; seed++)
        {
            using var scope = Generate.Scope(seed);
            var trolley = Generate.A<Trolley>(o => o.Where(t => t.Shopper.Home!.City).Is("Oslo"));

            Assert.Equal("Oslo", trolley.Shopper.Home!.City);
        }
    }

    [VerifyTest]
    public void The_last_override_of_a_path_wins()
    {
        var trolley = Generate.A<Trolley>(o => o
            .Where(t => t.Total).Is(1m)
            .Where(t => t.Total).Is(2m));

        Assert.Equal(2m, trolley.Total);
    }

    [VerifyTest]
    public void A_seed_and_the_same_overrides_give_the_same_value()
    {
        static string Make(long seed)
        {
            using var scope = Generate.Scope(seed);
            var trolley = Generate.A<Trolley>(o => o.Where(t => t.Total).Is(5m).Where(t => t.Lines).Count(2));
            return $"{trolley.Shopper.Name}|{trolley.Shopper.Email}|{string.Join(",", trolley.Lines.Select(line => line.Sku))}|{trolley.Placed}|{trolley.Big}";
        }

        Assert.Equal(Make(Seed), Make(Seed));
        Assert.NotEqual(Make(Seed), Make(Seed + 1));
    }

    [VerifyTest]
    public void An_override_that_no_plan_reached_throws_with_its_path()
    {
        var shopper = new Shopper("Given") { Email = "given@example.com" };

        var below = Assert.Throws<InvalidOperationException>(() => Generate.A<Trolley>(o => o
            .Where(t => t.Shopper).Is(shopper)
            .Where(t => t.Shopper.Name).Is("Other")));
        var count = Assert.Throws<InvalidOperationException>(() => Generate.A<Trolley>(o => o.Where(t => t.Total).Count(1)));
        var two = Assert.Throws<InvalidOperationException>(() => Generate.A<Trolley>(o => o
            .Where(t => t.Lines).Count(1)
            .Where(t => t.Lines[3].Sku).Is("A")
            .Where(t => t.Lines[4].Sku).Is("B")));

        Assert.StartsWith("Generate.A<VerificationGlue.Data.Specs.Trolley>(overrides) at OverrideSpecs.cs:", below.Message, StringComparison.Ordinal);
        Assert.Contains("overrides 'Shopper.Name', and no plan made a value at that path.", below.Message, StringComparison.Ordinal);
        Assert.Contains("overrides 'Total', and no plan made a value at that path.", count.Message, StringComparison.Ordinal);
        Assert.Contains("overrides 'Lines[3].Sku' and 'Lines[4].Sku', and no plan made a value at those paths.", two.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void A_with_null_overrides_throws()
    {
        Assert.Throws<ArgumentNullException>(() => Generate.A<Trolley>((Action<Overrides<Trolley>>)null!));
    }

    [VerifyTest]
    public void Value_gives_the_override_in_place_of_the_plan()
    {
        var label = new Sticker { Text = "Fragile" };
        var overrides = new Overrides<Envelope>();
        overrides.Where(t => t.To).Is(label);
        var context = GenerateContext.Start(new GenerateSource(Seed), new GenerateMember("Envelope", typeof(Envelope), GenerateMemberKind.Root), instance: null, overrides: overrides.Table());

        Assert.Same(label, context.Value(EnvelopeTo, new ThrowingPlan()));
    }

    [VerifyTest]
    public void A_context_reads_its_own_entry_and_the_entries_below_it()
    {
        var overrides = new Overrides<Trolley>();
        overrides.Where(t => t.Lines[2].Quantity).Is(3).Where(t => t.Tags).Count(4);
        var root = GenerateContext.Start(new GenerateSource(Seed), new GenerateMember("Trolley", typeof(Trolley), GenerateMemberKind.Root), instance: null, overrides: overrides.Table());
        var lines = root.ForMember(new GenerateMember("Lines", typeof(List<TrolleyLine>), GenerateMemberKind.Property, typeof(Trolley)));
        var item = new GenerateMember("Lines", typeof(TrolleyLine), GenerateMemberKind.Element, typeof(Trolley));
        var quantity = lines.ForItem(item, 2).ForMember(new GenerateMember("Quantity", typeof(int), GenerateMemberKind.Property, typeof(TrolleyLine)));
        var tags = root.ForMember(new GenerateMember("TAGS", typeof(HashSet<int>), GenerateMemberKind.Property, typeof(Trolley)));

        Assert.False(lines.HasOverride);
        Assert.True(lines.HasOverrideBelow);
        Assert.InRange(lines.Count(1, 2), 3, 3);
        Assert.False(lines.ForItem(item, 0).HasOverrideBelow);
        Assert.True(quantity.HasOverride);
        Assert.Equal(3, quantity.Override<int>());
        Assert.Equal(3, quantity.Override<int?>());
        Assert.Throws<InvalidOperationException>(() => quantity.Override<string>());
        Assert.False(tags.HasOverride);
        Assert.True(tags.HasOverrideBelow);
        Assert.Equal(4, tags.Count(1, 5));
        Assert.Throws<InvalidOperationException>(() => tags.Override<HashSet<int>>());
    }

    [VerifyTest]
    public void A_context_with_no_overrides_draws_its_count_from_the_source()
    {
        var root = GenerateContext.Start(new GenerateSource(Seed), new GenerateMember("Trolley", typeof(Trolley), GenerateMemberKind.Root), instance: null);

        Assert.False(root.HasOverride);
        Assert.False(root.HasOverrideBelow);
        Assert.Equal(new GenerateSource(Seed).Count(1, 5), root.Count(1, 5));
    }

    private sealed class ThrowingPlan : GeneratePlan<Sticker>
    {
        public override Sticker Create(GenerateContext context) => throw new InvalidOperationException("The plan ran.");
    }
}
