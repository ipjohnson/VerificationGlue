using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // Snapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Snapshots of items 7 and 8 of "Facts from the user's code" in docs/design/generated-data.md: the examples the user
/// wrote become values the plan mixes in, the guard clauses of a type of the compilation become declared rules, and
/// the plan of a type outside the compilation makes its value again while its constructor throws
/// <c>ArgumentException</c>. Each spec also compiles the output against VerificationGlue.Data.
/// </summary>
public class ExampleSpecs
{
    private const string RowStandIn = """
        namespace VerificationGlue.Tests
        {
            [System.AttributeUsage(System.AttributeTargets.Method | System.AttributeTargets.Class, AllowMultiple = true)]
            public sealed class RowAttribute : System.Attribute
            {
                public RowAttribute(params object?[]? values)
                {
                }
            }
        }

        """;

    private const string Examples = """
        namespace Shop
        {
            using System;
            using System.ComponentModel;
            using System.ComponentModel.DataAnnotations;
            using VerificationGlue.Data;
            using VerificationGlue.Tests;

            public enum Status { Open, Shipped }

            public sealed record Money(decimal Amount, string Currency);

            public sealed class Order
            {
                [Range(1, 500)] public decimal Total { get; set; }

                [StringLength(8)] public string Sku { get; set; } = "";

                /// <summary>The code of the coupon.</summary>
                /// <example>SPRING25</example>
                public string Coupon { get; set; } = "";

                [DefaultValue(3)] public int Quantity { get; set; }

                [DefaultValue(typeof(DateTime), "2026-03-01T09:30:00Z")] public DateTime PlacedAt { get; set; }

                [EmailAddress] public string ContactEmail { get; set; } = "";

                public Status Status { get; set; }

                public bool Gift { get; set; }

                public Money Price { get; set; } = new(0m, "USD");
            }

            public class OrderTests
            {
                [Row(30, "SKU-1")]
                [Row(900, "SKU-LONGER-THAN-8")]
                public void Applies_a_discount(decimal total, string sku)
                {
                    var order = Generate.A<Order>();
                }

                [Row(7)]
                public void Counts(int quantity)
                {
                }

                public void Ships()
                {
                    var sample = new Order { Total = 45.5m, ContactEmail = "ava@example.com", Status = Status.Shipped, Gift = true };
                    sample.ContactEmail = "not an email";
                    var price = new Money(12.5m, "EUR");
                    var other = price with { Currency = "GBP" };
                }

                public static Order Make() => Generate.A<Order>();
            }
        }
        """;

    [VerifyTest]
    public void Rows_literals_DefaultValue_and_example_tags_are_mixed_into_the_draws_when_they_pass_the_rules()
    {
        var (harness, run) = Run(RowStandIn + Examples);

        Snapshot.Match(typeof(ExampleSpecs), nameof(Rows_literals_DefaultValue_and_example_tags_are_mixed_into_the_draws_when_they_pass_the_rules), DeclaredRuleSpecs.Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void An_example_tag_is_read_from_the_comment_when_the_compilation_does_not_parse_documentation()
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)],
                new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.None))
            .WithSource("Shop.cs", RowStandIn + Examples);

        var plans = DeclaredRuleSpecs.Plans(harness.Run());

        Assert.Contains("Member_Coupon_Examples = { \"SPRING25\" };", plans, StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void Guard_clauses_of_a_type_of_the_compilation_are_declared_rules_and_a_guard_not_read_makes_the_plan_draw_again()
    {
        var (harness, run) = Run("""
            namespace Shop;

            using System;
            using System.Text.RegularExpressions;
            using VerificationGlue.Data;

            public readonly struct Quantity
            {
                public Quantity(int value)
                {
                    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
                    ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 99);
                    Value = value;
                }

                public int Value { get; }
            }

            public sealed class Sku
            {
                public Sku(string code, string? note, int weight)
                {
                    ArgumentException.ThrowIfNullOrWhiteSpace(code);
                    if (code.Length > 12 || !Regex.IsMatch(code, "^[A-Z]{2}-[0-9]+$"))
                    {
                        throw new ArgumentException("The code is not a SKU.", nameof(code));
                    }

                    Code = code;
                    Note = note ?? throw new ArgumentNullException(nameof(note));
                    ArgumentOutOfRangeException.ThrowIfNotEqual(weight % 2, 0);
                    Weight = weight;
                }

                public string Code { get; }

                public string? Note { get; }

                public int Weight { get; }
            }

            public sealed class Percent(decimal value)
            {
                public decimal Value { get; } = value >= 0m && value <= 100m ? value : throw new ArgumentOutOfRangeException(nameof(value));
            }

            public sealed class Discount
            {
                private int _points;

                public int Points
                {
                    get => _points;
                    set
                    {
                        if (value < 0)
                        {
                            throw new ArgumentOutOfRangeException(nameof(value));
                        }

                        _points = value;
                    }
                }
            }

            public sealed class Basket
            {
                private static readonly bool s_closed = false;

                public Basket(Quantity quantity, Sku sku, Percent percent, Discount discount, string label)
                {
                    if (!IsLabel(label))
                    {
                        throw new ArgumentException("The label is not a label.", nameof(label));
                    }

                    if (s_closed)
                    {
                        throw new InvalidOperationException();
                    }

                    Quantity = quantity;
                    Sku = sku;
                    Percent = percent;
                    Discount = discount;
                    Label = label;
                }

                public Quantity Quantity { get; }

                public Sku Sku { get; }

                public Percent Percent { get; }

                public Discount Discount { get; }

                public string Label { get; }

                private static bool IsLabel(string label) => label.Length > 0;
            }

            public static class Calls
            {
                public static Basket Make() => Generate.A<Basket>();
            }
            """);

        var plans = DeclaredRuleSpecs.Plans(run);

        Snapshot.Match(typeof(ExampleSpecs), nameof(Guard_clauses_of_a_type_of_the_compilation_are_declared_rules_and_a_guard_not_read_makes_the_plan_draw_again), plans);
        Assert.Contains("public override global::Shop.Basket Create(GenerateContext context) => context.Construct(Make);", Output(run), StringComparison.Ordinal);
        Assert.DoesNotContain("public override global::Shop.Quantity Create(GenerateContext context) => context.Construct(Make);", Output(run), StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_guard_that_compares_two_parameters_is_not_read_and_makes_the_plan_draw_again()
    {
        var (harness, run) = Run("""
            namespace Shop;

            using System;
            using VerificationGlue.Data;

            public sealed class Window
            {
                public Window(int floor, int ceiling)
                {
                    if (ceiling < floor)
                    {
                        throw new ArgumentException("The ceiling is below the floor.", nameof(ceiling));
                    }

                    ArgumentOutOfRangeException.ThrowIfGreaterThan(floor, Limits.Highest);
                    Floor = floor;
                    Ceiling = ceiling;
                }

                public int Floor { get; }

                public int Ceiling { get; }
            }

            public static class Limits
            {
                public static readonly int Highest = 100;
            }

            public static class Calls
            {
                public static Window Make() => Generate.A<Window>();
            }
            """);
        var plans = DeclaredRuleSpecs.Plans(run);
        var output = Output(run);

        Assert.Matches(@"// Window guard +not read +ceiling: if \(ceiling < floor\) throw has an argument that is not a constant", plans);
        Assert.Matches(@"// Window\.ThrowIfGreaterThan +not read +floor: ThrowIfGreaterThan\(floor, Limits\.Highest\) has an argument that is not a constant", plans);
        Assert.Contains("public override global::Shop.Window Create(GenerateContext context) => context.Construct(Make);", output, StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void The_plan_of_a_type_outside_the_compilation_makes_it_again_while_its_constructor_throws_ArgumentException()
    {
        var library = CSharpCompilation.Create(
            "Library",
            [CSharpSyntaxTree.ParseText("""
                namespace Library;

                public sealed class Temperature
                {
                    public Temperature(double celsius)
                    {
                        if (celsius < -273.15)
                        {
                            throw new System.ArgumentOutOfRangeException(nameof(celsius));
                        }

                        Celsius = celsius;
                    }

                    public double Celsius { get; }
                }
                """)],
            PlatformReferences.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        Assert.True(library.Emit(image).Success);

        var (harness, _) = Run("""
            namespace Shop;

            using VerificationGlue.Data;

            public sealed class Reading
            {
                public Library.Temperature Temperature { get; set; } = null!;
            }

            public static class Calls
            {
                public static Reading Make() => Generate.A<Reading>();
            }
            """);
        harness.WithReference("Library", MetadataReference.CreateFromImage(image.ToArray()));
        var run = harness.Run();
        var output = Output(run);

        Assert.Contains("public override global::Library.Temperature Create(GenerateContext context) => context.Construct(Make);", output, StringComparison.Ordinal);
        Assert.Contains("private global::Library.Temperature Make(GenerateContext context)", output, StringComparison.Ordinal);
        Assert.Contains("// The plan makes the value again while its constructor or a setter throws ArgumentException.", output, StringComparison.Ordinal);
        Assert.DoesNotContain("public override global::Shop.Reading Create(GenerateContext context) => context.Construct(Make);", output, StringComparison.Ordinal);
        Assert.DoesNotContain("declared", DeclaredRuleSpecs.Plans(run), StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    private static string Output(GeneratorDriverRunResult run) => run.Results.Single().GeneratedSources.Single().SourceText.ToString();

    private static (GeneratorDriverHarness Harness, GeneratorDriverRunResult Run) Run(string source)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)])
            .WithSource("Shop.cs", source);
        return (harness, harness.Run());
    }
}
