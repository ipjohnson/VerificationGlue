using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // GeneratorSnapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// "Providers in code" in docs/design/generated-data.md: a <c>[GenerateFor]</c> method or list gets a direct call in
/// each plan whose value it matches, a list with a <c>Dataset</c> constant replaces a built-in list for every culture or
/// for one, a reference shares its providers with <c>[assembly: GenerateProviders]</c>, VGD0010 reports a provider the
/// plans cannot use and VGD0011 two providers that match one value at the same rank.
/// </summary>
public class ProviderSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using System.Linq;
        using VerificationGlue.Data;

        """;

    [VerifyTest]
    public void A_provider_gets_a_direct_call_by_exact_name_then_by_wildcard_then_by_type_and_a_list_replaces_a_built_in_list()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public static class ShopData
            {
                [GenerateFor("*Sku")]
                public static string Sku(GenerateContext c) => $"SKU-{c.Source.Int(1000, 9999)}";

                [GenerateFor("VendorSku")]
                public static string Vendor(GenerateContext c) => $"V-{c.Source.Int(1, 9)}";

                [GenerateFor("ProductName")]
                public static readonly string[] ProductNames = ["Tea", "Mug", "Kettle"];

                [GenerateFor]
                public static Money Money(GenerateContext c) => new(c.Source.Decimal(0, 500, 2), "USD");

                [GenerateFor("Tags")]
                public static IReadOnlyList<string> Tags { get; } = ["new", "sale"];

                [GenerateFor("code")]
                public static Dataset Codes { get; } = Dataset.Parse("A1\t3\nB2\t1", weighted: true);

                [GenerateFor]
                public static Stamp Stamp(GenerateContext c) => new() { Value = -1 };

                [GenerateFor(Dataset.LastName)]
                public static readonly string[] Surnames = ["Smith", "Jones"];

                [GenerateFor(Dataset.FirstName, Culture = "fr")]
                public static readonly string[] FrenchFirstNames = ["Camille", "Louis"];

                [GenerateFor(Dataset.FirstName, Culture = "fr-CA")]
                public static readonly List<string> QuebecFirstNames = ["Gabrielle"];

                [GenerateFor(Dataset.RealCity, Culture = "fr-CA")]
                public static Dataset QuebecCities { get; } = Dataset.Parse("Laval\tQC\t45.57\t-73.69");
            }

            public sealed record Money(decimal Amount, string Currency);

            public sealed class SuffixGenerator : IGenerator<string>
            {
                public string Generate(GenerateContext context) => context.Default<string>() + "-x";
            }

            public sealed class StampGenerator : IGenerator<Stamp>
            {
                public Stamp Generate(GenerateContext context) => new() { Value = context.Source.Int(1, 9) };
            }

            [GenerateWith<StampGenerator>]
            public sealed class Stamp
            {
                public int Value { get; set; }
            }

            public sealed record Line(string Sku, [Range(1, 9)] int Quantity);

            public sealed class Product
            {
                public string Sku { get; set; } = "";
                public string? BackupSku { get; set; }
                public string VendorSku { get; set; } = "";
                [GenerateWith<SuffixGenerator>] public string ShelfSku { get; set; } = "";
                public string ProductName { get; set; } = "";
                public Money Price { get; set; } = new(0, "");
                public List<string> Tags { get; set; } = [];
                public string Code { get; set; } = "";
                public Stamp Stamp { get; set; } = new();
                public string FirstName { get; set; } = "";
                public string LastName { get; set; } = "";
                public string City { get; set; } = "";
                public List<Line> Lines { get; set; } = [];
            }

            public static class Calls
            {
                public static Product Make() => Generate.A<Product>();

                public static Money Price() => Generate.A<Money>();
            }
            """);

        GeneratorSnapshot.Match<ProviderSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_reference_shares_the_providers_of_the_types_its_GenerateProviders_lists_and_no_others()
    {
        var shared = Library("SharedData", """
            [assembly: GenerateProviders(typeof(SharedData.Listed))]

            namespace SharedData;

            public static class Listed
            {
                [GenerateFor("*Sku")]
                public static string Sku(GenerateContext c) => "SKU-" + c.Source.Int(1, 9);

                [GenerateFor(Dataset.LastName)]
                public static readonly string[] Names = ["Okafor"];

                [GenerateFor("Note")]
                internal static string Note(GenerateContext c) => "hidden";
            }

            public static class NotListed
            {
                [GenerateFor("Name")]
                public static string Name(GenerateContext c) => "N";
            }
            """);

        var (harness, _) = Run("""
            namespace Shop;

            public sealed class Item
            {
                public string Sku { get; set; } = "";
                public string Name { get; set; } = "";
                public string Note { get; set; } = "";
                public string LastName { get; set; } = "";
            }

            public static class Calls
            {
                public static Item Make() => Generate.A<Item>();
            }
            """);
        harness.WithReference("SharedData", shared);

        var plans = Plans(harness.Run());

        Assert.Contains("instance.Sku = c0.HasOverride ? c0.Override<string>() : global::SharedData.Listed.Sku(c0);", plans, StringComparison.Ordinal);
        Assert.Contains("public override Dataset LastNames { get; } = new global::VerificationGlue.Data.Dataset(global::SharedData.Listed.Names);", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("NotListed", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("Listed.Note", plans, StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void VGD0010_reports_each_provider_the_plans_cannot_use_with_the_reason()
    {
        var diagnostics = Analyze("""
            [assembly: GenerateProviders(typeof(Shop.Shared))]

            namespace Shop;

            public class Bad
            {
                [GenerateFor("A")] public string Instance(GenerateContext c) => "";
                [GenerateFor("B")] public static string NoContext() => "";
                [GenerateFor("C")] public static void Nothing(GenerateContext c) { }
                [GenerateFor("D")] public static T Open<T>(GenerateContext c) => default!;
                [GenerateFor("E")] public static readonly IEnumerable<string> NotAList = [];
                [GenerateFor("F", Culture = "fr")] public static string French(GenerateContext c) => "";
                [GenerateFor(Dataset.LastName)] public static string Names(GenerateContext c) => "";
                [GenerateFor("dataset:Planets")] public static readonly string[] Planets = ["Mars"];
                [GenerateFor(Dataset.LastName)] public static readonly int[] Numbers = [1];
                [GenerateFor(Dataset.RealCity)] public static readonly string[] Cities = ["Springfield"];
                [GenerateFor(Dataset.FirstName, Culture = " ")] public static readonly string[] Blank = ["A"];
                [GenerateFor(" ")] public static string Empty(GenerateContext c) => "";
                [GenerateFor("G")] private static string Hidden(GenerateContext c) => "";
                [GenerateFor("H")] public static readonly string[] Fine = ["ok"];
            }

            public static class Shared
            {
                [GenerateFor("I")] internal static string Inside(GenerateContext c) => "";
                [GenerateFor("J")] public static string Outside(GenerateContext c) => "";
            }
            """, new ProviderAnalyzer());

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGD0010", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        });
        Assert.Equal(
            [
                "[GenerateFor(\"A\")] on 'Shop.Bad.Instance(VerificationGlue.Data.GenerateContext)' is not a provider the plans can use: it is not static. The generated plans do not call it.",
                "[GenerateFor(\"B\")] on 'Shop.Bad.NoContext()' is not a provider the plans can use: it does not take exactly one parameter, a GenerateContext. The generated plans do not call it.",
                "[GenerateFor(\"C\")] on 'Shop.Bad.Nothing(VerificationGlue.Data.GenerateContext)' is not a provider the plans can use: it returns void. The generated plans do not call it.",
                "[GenerateFor(\"D\")] on 'Shop.Bad.Open<T>(VerificationGlue.Data.GenerateContext)' is not a provider the plans can use: it is generic. The generated plans do not call it.",
                "[GenerateFor(\"E\")] on 'Shop.Bad.NotAList' is not a provider the plans can use: its type 'System.Collections.Generic.IEnumerable<string>' is not a list: it implements IReadOnlyList<T> for no single T. The generated plans do not call it.",
                "[GenerateFor(\"F\", Culture = \"fr\")] on 'Shop.Bad.French(VerificationGlue.Data.GenerateContext)' is not a provider the plans can use: Culture applies only to a list that replaces a built-in list, named by a Dataset constant. The generated plans do not call it.",
                "[GenerateFor(Dataset.LastName)] on 'Shop.Bad.Names(VerificationGlue.Data.GenerateContext)' is not a provider the plans can use: a method cannot replace a built-in list. Use a static list of strings. The generated plans do not call it.",
                "[GenerateFor(\"dataset:Planets\")] on 'Shop.Bad.Planets' is not a provider the plans can use: 'dataset:Planets' names no built-in list that plans read. Use a constant of Dataset. The generated plans do not call it.",
                "[GenerateFor(Dataset.LastName)] on 'Shop.Bad.Numbers' is not a provider the plans can use: a built-in list holds strings, and it holds 'int'. The generated plans do not call it.",
                "[GenerateFor(Dataset.RealCity)] on 'Shop.Bad.Cities' is not a provider the plans can use: each entry of Dataset.RealCity has 4 fields, so it needs a Dataset whose entries have them, such as one from Dataset.Parse. The generated plans do not call it.",
                "[GenerateFor(Dataset.FirstName, Culture = \" \")] on 'Shop.Bad.Blank' is not a provider the plans can use: its Culture is empty. The generated plans do not call it.",
                "[GenerateFor(\" \")] on 'Shop.Bad.Empty(VerificationGlue.Data.GenerateContext)' is not a provider the plans can use: its name is empty. The generated plans do not call it.",
                "[GenerateFor(\"G\")] on 'Shop.Bad.Hidden(VerificationGlue.Data.GenerateContext)' is not a provider the plans can use: the generated plans cannot call it, because it or the type that holds it is not accessible. The generated plans do not call it.",
                "[GenerateFor(\"I\")] on 'Shop.Shared.Inside(VerificationGlue.Data.GenerateContext)' is not a provider the plans can use: [assembly: GenerateProviders] shares it, and a project that references this assembly can call only a public member of a public type. The generated plans do not call it.",
            ],
            Messages(diagnostics));
    }

    [VerifyTest]
    public void VGD0011_reports_two_providers_that_match_one_value_at_the_same_rank_and_two_replacements_of_one_list()
    {
        const string source = """
            namespace Shop;

            public static class ShopData
            {
                [GenerateFor("*Sku")] public static string Ending(GenerateContext c) => "a";
                [GenerateFor("Sku*")] public static string Starting(GenerateContext c) => "b";
                [GenerateFor("CodeSku")] public static string Exact(GenerateContext c) => "c";
                [GenerateFor] public static Money First(GenerateContext c) => new(1);
                [GenerateFor] public static Money Second(GenerateContext c) => new(2);
                [GenerateFor(Dataset.LastName, Culture = "fr")] public static readonly string[] Names = ["Dubois"];
                [GenerateFor(Dataset.LastName, Culture = "FR")] public static readonly string[] Others = ["Martin"];
                [GenerateFor(Dataset.LastName)] public static readonly string[] Every = ["Smith"];
            }

            public sealed record Money(decimal Amount);

            public sealed class Product
            {
                public string Sku { get; set; } = "";
                public string CodeSku { get; set; } = "";
                public Money Price { get; set; } = new(0);
            }

            public static class Calls
            {
                public static Product Make() => Generate.A<Product>();

                public static Money Price() => Generate.A<Money>();
            }
            """;

        var diagnostics = Analyze(source, new PlanAnalyzer(), new ProviderAnalyzer());

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGD0011", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        });
        Assert.Equal(
            [
                "ShopData.Names with [GenerateFor(Dataset.LastName, Culture = \"fr\")] and ShopData.Others with [GenerateFor(Dataset.LastName, Culture = \"FR\")] match the built-in list EnglishData.LastNames for fr at the same rank, so the generator cannot pick one. Remove one, or give one a name that matches fewer members.",
                "ShopData.Names with [GenerateFor(Dataset.LastName, Culture = \"fr\")] and ShopData.Others with [GenerateFor(Dataset.LastName, Culture = \"FR\")] match the built-in list EnglishData.LastNames for FR at the same rank, so the generator cannot pick one. Remove one, or give one a name that matches fewer members.",
                "ShopData.Ending with [GenerateFor(\"*Sku\")] and ShopData.Starting with [GenerateFor(\"Sku*\")] match 'Sku' of 'Shop.Product' at the same rank, so the generator cannot pick one. Remove one, or give one a name that matches fewer members.",
                "ShopData.First with [GenerateFor] and ShopData.Second with [GenerateFor] match 'Price' of 'Shop.Product' at the same rank, so the generator cannot pick one. Remove one, or give one a name that matches fewer members.",
                "ShopData.First with [GenerateFor] and ShopData.Second with [GenerateFor] match 'Shop.Money' at the same rank, so the generator cannot pick one. Remove one, or give one a name that matches fewer members.",
            ],
            Messages(diagnostics));
    }

    private static string[] Messages(ImmutableArray<Diagnostic> diagnostics) =>
        [.. diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => diagnostic.GetMessage())];

    private static ImmutableArray<Diagnostic> Analyze(string source, params DiagnosticAnalyzer[] analyzers)
    {
        var (harness, _) = Run(source);
        return harness.OutputCompilation
            .WithAnalyzers([.. analyzers])
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }

    private static string Plans(GeneratorDriverRunResult run) =>
        run.Results.Single().GeneratedSources.Single().SourceText.ToString();

    /// <summary>A library compiled from <paramref name="source"/> with the plans that the generator writes for it.</summary>
    internal static MetadataReference Library(string name, string source, params MetadataReference[] references)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(Usings + source, path: name + ".cs")],
            [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location), .. references],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver.Create(new PlanGenerator()).RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        Assert.Empty(diagnostics);
        using var image = new MemoryStream();
        var emitted = output.Emit(image);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        return MetadataReference.CreateFromImage(image.ToArray());
    }

    private static (GeneratorDriverHarness Harness, GeneratorDriverRunResult Run) Run(string source)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)])
            .WithSource("Shop.cs", Usings + source);
        return (harness, harness.Run());
    }
}
