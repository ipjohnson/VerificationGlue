using System.Text.RegularExpressions;

namespace VerificationGlue.Data.Specs;

public sealed class PatronEmailGenerator : IGenerator<string>
{
    public string Generate(GenerateContext context) => $"patron{context.Source.Int(1, 99999)}@shop.test";
}

public sealed class PatronEmailAttribute : GenerateWithAttribute<PatronEmailGenerator>;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class DiceAttribute(int sides) : Attribute, IGenerator<int>
{
    public int Generate(GenerateContext context) => context.Source.Int(1, sides);
}

/// <summary>Adds a suffix to the value the plan would give, so a spec sees <see cref="GenerateContext.Default{T}"/>.</summary>
public sealed class SuffixGenerator : IGenerator<string>
{
    public string Generate(GenerateContext context) => context.Default<string>() + "-x";
}

/// <summary>Asks for a value of the wrong type, so a spec sees <see cref="GenerateContext.Default{T}"/> throw.</summary>
public sealed class WrongTypeGenerator : IGenerator<string>
{
    public string Generate(GenerateContext context) => context.Default<int>().ToString(System.Globalization.CultureInfo.InvariantCulture);
}

public sealed class BufferGenerator : IGenerator<Stream>
{
    public Stream Generate(GenerateContext context) => new MemoryStream(new byte[context.Source.Int(1, 8)]);
}

public sealed class Patron([PatronEmail] string contact)
{
    public string Contact { get; } = contact;

    [Dice(6)]
    public int Roll { get; set; }

    [GenerateWith<SuffixGenerator>]
    public string Email { get; set; } = "";

    [GenerateWith<BufferGenerator>]
    public required Stream Body { get; init; }
}

public sealed class Misfit
{
    [GenerateWith<WrongTypeGenerator>]
    public string Name { get; set; } = "";
}

public sealed class TabLine
{
    public decimal Price { get; set; }
    public int Quantity { get; set; }
}

public sealed class TabGenerator : IGenerator<Tab>
{
    public Tab Generate(GenerateContext context)
    {
        var tab = context.Default<Tab>();
        tab.Label = $"{tab.Lines.Count} lines at '{context.Path}'";
        tab.City = context.A<Lane>().City;
        return tab;
    }
}

[GenerateWith<TabGenerator>]
public sealed class Tab
{
    public List<TabLine> Lines { get; set; } = [];
    public decimal Total { get; set; }

    [DoNotGenerate]
    public string? Label { get; set; }

    [DoNotGenerate]
    public string? City { get; set; }
}

public sealed class Counter
{
    public Tab Tab { get; set; } = null!;
    public List<Tab> Open { get; set; } = [];
}

public sealed class SealGenerator : IGenerator<Seal>
{
    public Seal Generate(GenerateContext context) => context.Default<Seal>();
}

/// <summary>Has no constructor a plan can call, so only its generator makes it, and its generator asks for the default.</summary>
[GenerateWith<SealGenerator>]
public sealed class Seal
{
    private Seal(int number) => Number = number;

    public int Number { get; }
}

/// <summary>The generators of "Generators" in docs/design/generated-data.md, called by the plans the generator writes.</summary>
public class GeneratorSpecs
{
    private const long Seed = 81723;

    [VerifyTest]
    public void A_generator_attribute_on_a_member_or_a_parameter_makes_its_value()
    {
        using var scope = Generate.Scope(Seed);

        var patrons = Generate.Many<Patron>(50);

        Assert.All(patrons, patron =>
        {
            Assert.Matches(new Regex(@"^patron\d+@shop\.test$"), patron.Contact);
            Assert.InRange(patron.Roll, 1, 6);
            Assert.IsType<MemoryStream>(patron.Body);
        });
        Assert.Equal([1, 2, 3, 4, 5, 6], patrons.Select(patron => patron.Roll).Distinct().Order());
    }

    [VerifyTest]
    public void Default_gives_the_value_the_plan_makes_without_the_generator()
    {
        using var scope = Generate.Scope(Seed);

        var patron = Generate.A<Patron>();

        Assert.Matches(new Regex(@"^[^@\s]+@[^@\s]+-x$"), patron.Email);
    }

    [VerifyTest]
    public void A_seed_replays_the_values_of_generators()
    {
        Patron First()
        {
            using var scope = Generate.Scope(Seed);
            return Generate.A<Patron>();
        }

        var first = First();
        var second = First();

        Assert.Equal(first.Contact, second.Contact);
        Assert.Equal(first.Roll, second.Roll);
        Assert.Equal(first.Email, second.Email);
        Assert.Equal(first.Body.Length, second.Body.Length);
    }

    [VerifyTest]
    public void A_generator_on_a_type_makes_every_value_of_the_type_in_its_context()
    {
        using var scope = Generate.Scope(Seed);

        var tab = Generate.A<Tab>();
        var counter = Generate.A<Counter>();

        Assert.Equal($"{tab.Lines.Count} lines at ''", tab.Label);
        Assert.False(string.IsNullOrEmpty(tab.City));
        Assert.Equal($"{counter.Tab.Lines.Count} lines at 'Tab'", counter.Tab.Label);
        Assert.NotEmpty(counter.Open);
        Assert.All(counter.Open.Select((open, index) => (open, index)), pair =>
            Assert.Equal($"{pair.open.Lines.Count} lines at 'Open[{pair.index}]'", pair.open.Label));
    }

    [VerifyTest]
    public void An_override_wins_over_a_generator_and_reaches_the_default_of_a_type_generator()
    {
        using var scope = Generate.Scope(Seed);
        var fixedTab = new Tab { Label = "fixed" };

        var patron = Generate.A<Patron>(o => o
            .Where(t => t.Roll).Is(99)
            .Where(t => t.Contact).Is("ada@example.com"));
        var counter = Generate.A<Counter>(o => o
            .Where(t => t.Tab).Is(fixedTab)
            .Where(t => t.Open[0].Total).Is(5m));

        Assert.Equal(99, patron.Roll);
        Assert.Equal("ada@example.com", patron.Contact);
        Assert.Same(fixedTab, counter.Tab);
        Assert.Equal(5m, counter.Open[0].Total);
        Assert.Equal($"{counter.Open[0].Lines.Count} lines at 'Open[0]'", counter.Open[0].Label);
    }

    [VerifyTest]
    public void Uses_with_a_generator_makes_the_value_and_has_no_default()
    {
        using var scope = Generate.Scope(Seed);

        var patron = Generate.A<Patron>(o => o.Where(t => t.Email).Uses<PatronEmailGenerator>());
        var error = Assert.Throws<InvalidOperationException>(() => Generate.A<Patron>(o => o.Where(t => t.Contact).Uses<SuffixGenerator>()));

        Assert.Matches(new Regex(@"^patron\d+@shop\.test$"), patron.Email);
        Assert.Equal(
            "Default<System.String>() at 'contact' has no value, because the plan makes no System.String here without the generator. The type has no plan of its own, or the generator comes from Uses<TGenerator>(), which replaces the plan's value. Make the value in the generator, or call A<T>() for a value of another type.",
            error.Message);
    }

    [VerifyTest]
    public void Default_throws_for_a_type_that_only_its_generator_makes()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Generate.A<Seal>());

        Assert.StartsWith("Default<VerificationGlue.Data.Specs.Seal>() at '' has no value, because the plan makes no VerificationGlue.Data.Specs.Seal here without the generator.", error.Message, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Default_throws_for_another_type_and_outside_a_generator()
    {
        var wrong = Assert.Throws<InvalidOperationException>(() => Generate.A<Misfit>());
        var outside = Assert.Throws<InvalidOperationException>(() => Generate.A<Patron>(o => o.Where(t => t.Email).Uses(c => c.Default<string>())));

        Assert.Equal("Default<System.Int32>() at 'Name' asks for System.Int32, and the plan makes System.String here. Call Default<System.String>().", wrong.Message);
        Assert.Equal("Default<System.String>() at 'Email' was called on a context that no plan passed to a generator. Call it from IGenerator<T>.Generate, on the context the plan passes.", outside.Message);
    }

    [VerifyTest]
    public void Populate_fills_the_members_and_does_not_call_the_generator_of_the_type()
    {
        using var scope = Generate.Scope(Seed);
        var tab = new Tab();

        Generate.Populate(tab);

        Assert.NotEmpty(tab.Lines);
        Assert.Null(tab.Label);
    }
}
