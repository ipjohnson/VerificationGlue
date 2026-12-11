namespace VerificationGlue.Data.Specs;

public static class CrateData
{
    [GenerateFor("Crate*")]
    public static string Number(GenerateContext context) => $"CR-{context.Source.Int(100, 999)}";

    [GenerateFor("CrateLabel")]
    public static readonly string[] Labels = ["Fragile", "Heavy"];

    [GenerateFor("CrateCulture")]
    public static string Culture(GenerateContext context) => context.Culture;

    [GenerateFor]
    public static CrateWeight Weight(GenerateContext context) => new(context.Source.Int(1, 50));

    [GenerateFor(Dataset.LastName, Culture = "fr")]
    public static readonly string[] FrenchNames = ["Dubois", "Lefebvre"];

    [GenerateFor(Dataset.LastName, Culture = "fr-CA")]
    public static readonly string[] QuebecNames = ["Tremblay"];
}

public sealed record CrateWeight(int Kilograms);

public sealed class Crate
{
    public string CrateNumber { get; set; } = "";
    public string CrateLabel { get; set; } = "";
    public string? CrateNote { get; set; }
    public string CrateCulture { get; set; } = "";
    public CrateWeight Weight { get; set; } = new(0);
    public List<CrateWeight> Extras { get; set; } = [];
    public Shipper Shipper { get; set; } = new();
}

public sealed class Shipper
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
}

/// <summary>"Providers in code" in docs/design/generated-data.md, run through the plans the generator wrote for this assembly.</summary>
public class ProviderSpecs
{
    [VerifyTest]
    public void A_provider_fills_each_member_it_matches_and_a_name_without_a_wildcard_wins()
    {
        List<Crate> crates;
        using (Generate.Scope(5))
        {
            crates = Generate.Many<Crate>(50);
        }

        Assert.All(crates, crate =>
        {
            Assert.Matches("^CR-[0-9]{3}$", crate.CrateNumber);
            Assert.Matches("^CR-[0-9]{3}$", crate.CrateNote!);
            Assert.Contains(crate.CrateLabel, CrateData.Labels);
            Assert.InRange(crate.Weight.Kilograms, 1, 50);
            Assert.All(crate.Extras, extra => Assert.InRange(extra.Kilograms, 1, 50));
        });
        Assert.Equal(2, crates.Select(crate => crate.CrateLabel).Distinct().Count());
    }

    [VerifyTest]
    public void A_call_for_a_type_with_a_provider_calls_it()
    {
        using var scope = Generate.Scope(5);

        Assert.InRange(Generate.A<CrateWeight>().Kilograms, 1, 50);
    }

    [VerifyTest]
    public void A_list_replaced_for_a_culture_is_used_under_that_culture_and_the_cultures_under_it()
    {
        static HashSet<string> LastNames(string? culture)
        {
            using var scope = Generate.Scope(11, culture: culture);
            return [.. Generate.Many<Shipper>(40).Select(shipper => shipper.LastName)];
        }

        Assert.DoesNotContain("Dubois", LastNames(null));
        Assert.DoesNotContain("Dubois", LastNames("frx"));
        Assert.Subset(new HashSet<string> { "Dubois", "Lefebvre" }, LastNames("fr"));
        Assert.Subset(new HashSet<string> { "Dubois", "Lefebvre" }, LastNames("FR-be"));
        Assert.Equal(["Tremblay"], LastNames("fr-CA"));
    }

    [VerifyTest]
    public void A_scope_sets_the_culture_and_a_nested_scope_without_one_keeps_it()
    {
        Assert.Equal("en", Generate.CurrentCulture);
        using (Generate.Scope(1, culture: "fr"))
        {
            Assert.Equal("fr", Generate.CurrentCulture);
            using (Generate.Scope(2))
            {
                Assert.Equal("fr", Generate.CurrentCulture);
                Assert.Equal("fr", Generate.A<Crate>().CrateCulture);
            }

            using (var inner = Generate.Scope(3, culture: "de-AT"))
            {
                Assert.Equal("de-AT", inner.Culture);
                Assert.Equal("de-AT", Generate.A<Crate>().CrateCulture);
            }

            Assert.Equal("fr", Generate.CurrentCulture);
        }

        Assert.Equal("en", Generate.CurrentCulture);
        Assert.Throws<ArgumentException>(() => Generate.Scope(1, culture: " "));
    }

    [VerifyTest]
    public void The_same_seed_and_culture_give_the_same_values()
    {
        static string Names()
        {
            using var scope = Generate.Scope(23, culture: "fr");
            return string.Join(",", Generate.Many<Shipper>(5).Select(shipper => shipper.FirstName + " " + shipper.LastName));
        }

        Assert.Equal(Names(), Names());
    }
}
