using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

/// <summary>
/// The VGD diagnostics of plans in "Diagnostics" of docs/design/generated-data.md: VGD0003 for a type with no
/// accessible constructor, VGD0004 for a member that no plan, generator or pattern makes, and VGD0005 for a cycle
/// that no member can stop. Each spec runs the generator first, so the analyzer sees the plans it wrote.
/// </summary>
public class PlanDiagnosticSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using VerificationGlue.Data;

        """;

    private const string Throws = "so a Generate call for it throws InvalidOperationException.";

    private const string Intended = "Put [DoNotGenerate] on the member if that is intended.";

    [VerifyTest]
    public void A_call_for_a_type_with_no_accessible_constructor_is_VGD0003_at_the_call()
    {
        var source = """
            namespace Shop;

            public sealed class Locked
            {
                private Locked() { }
                public int Value { get; set; }
            }

            public static class Calls
            {
                public static Locked Make() => Generate.A<Locked>();
            }
            """;

        var diagnostic = Assert.Single(Analyze(source));

        Assert.Equal("VGD0003", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal($"'Shop.Locked' has no constructor that this assembly can call. The generator writes no plan for 'Shop.Locked', {Throws}", diagnostic.GetMessage());
        Assert.Equal("Generate.A<Locked>()", Text(source, diagnostic));
    }

    [VerifyTest]
    public void Many_Populate_and_GenerateType_report_at_each_place_that_names_the_type()
    {
        var source = """
            [assembly: GenerateType(typeof(Shop.Locked))]

            namespace Shop;

            public sealed class Locked
            {
                private Locked() { }
                public int Value { get; set; }
            }

            public static class Calls
            {
                public static void Make(Locked locked)
                {
                    Generate.Many<Locked>(2);
                    Generate.Populate(locked);
                }
            }
            """;

        var diagnostics = Analyze(source);

        Assert.Equal(
            ["GenerateType(typeof(Shop.Locked))", "Generate.Many<Locked>(2)", "Generate.Populate(locked)"],
            diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => Text(source, diagnostic)));
        Assert.All(diagnostics, diagnostic => Assert.Equal("VGD0003", diagnostic.Id));
    }

    [VerifyTest]
    public void A_type_with_no_accessible_constructor_that_a_plan_must_pass_is_VGD0003_with_its_path()
    {
        var diagnostics = Analyze("""
            using Other;

            namespace Shop;

            public interface IShape;

            public sealed class Circle : IShape
            {
                private Circle() { }
            }

            public sealed class Customer
            {
                public required Token Token { get; init; }
            }

            public sealed class Order(Customer customer, IShape shape)
            {
                public Customer Customer { get; } = customer;
                public IShape Shape { get; } = shape;
            }

            public static class Calls
            {
                public static Order Make() => Generate.A<Order>();

                public static List<Circle> Circles() => Generate.A<List<Circle>>();
            }
            """, Reference("Other", "namespace Other; public sealed class Token { internal Token() { } }"));

        Assert.Equal(
            [
                $"'Other.Token' has no constructor that this assembly can call, and the plan of 'Shop.Order' must pass one at 'customer.Token'. The generator writes no plan for 'Shop.Order', {Throws}",
                $"'Shop.Circle' has no constructor that this assembly can call, and the plan of 'Shop.Order' must pass one at 'shape'. The generator writes no plan for 'Shop.Order', {Throws}",
                $"'Shop.Circle' has no constructor that this assembly can call, and the plan of 'System.Collections.Generic.List<Shop.Circle>' must pass one at '[]'. The generator writes no plan for 'System.Collections.Generic.List<Shop.Circle>', {Throws}",
            ],
            Messages(diagnostics));
        Assert.All(diagnostics, diagnostic => Assert.Equal("VGD0003", diagnostic.Id));
    }

    [VerifyTest]
    public void A_value_the_plan_must_pass_and_no_plan_makes_is_VGD0004_as_an_error()
    {
        var diagnostics = Analyze("""
            namespace Shop;

            public interface INothing;

            public sealed class Upload(System.IO.Stream body)
            {
                public System.IO.Stream Body { get; } = body;
            }

            public sealed class Report
            {
                public required INothing Owner { get; set; }
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Upload>();
                    Generate.A<Report>();
                    Generate.A<INothing>();
                    Generate.A<System.IO.Stream>();
                }
            }
            """);

        Assert.Equal(
            [
                $"No plan, generator or pattern makes a value of 'System.IO.Stream', and the plan of 'Shop.Upload' must pass one at 'body'. The generator writes no plan for 'Shop.Upload', {Throws}",
                $"No plan, generator or pattern makes a value of 'Shop.INothing', because no type that a plan can make implements it or derives from it, and the plan of 'Shop.Report' must pass one at 'Owner'. The generator writes no plan for 'Shop.Report', {Throws}",
                $"No plan, generator or pattern makes a value of 'Shop.INothing', because no type that a plan can make implements it or derives from it. The generator writes no plan for 'Shop.INothing', {Throws}",
                $"No plan, generator or pattern makes a value of 'System.IO.Stream'. The generator writes no plan for 'System.IO.Stream', {Throws}",
            ],
            Messages(diagnostics));
        Assert.All(diagnostics, diagnostic => Assert.Equal(("VGD0004", DiagnosticSeverity.Error), (diagnostic.Id, diagnostic.Severity)));
    }

    [VerifyTest]
    public void A_member_the_plan_leaves_alone_or_passes_default_because_no_plan_makes_it_is_VGD0004_as_a_warning()
    {
        var diagnostics = Analyze("""
            namespace Shop;

            public sealed class Locked
            {
                private Locked() { }
            }

            public sealed class Customer
            {
                public Uri? Link { get; set; }
                public string Name { get; set; } = "";
            }

            public sealed class Drawing(System.Threading.CancellationToken token)
            {
                public System.Threading.CancellationToken Token { get; } = token;
                public Customer Customer { get; set; } = new();
                public Locked? Locked { get; set; }
                public List<Locked> Lockers { get; set; } = [];
                [DoNotGenerate] public object? Tag { get; set; }
                [DoNotGenerate] public required System.IO.Stream Body { get; init; }
            }

            public static class Calls
            {
                public static Drawing Make() => Generate.A<Drawing>();
            }
            """);

        Assert.Equal(
            [
                $"No plan, generator or pattern makes a value of 'Shop.Locked', because it has no constructor that this assembly can call, so the plan of 'Shop.Drawing' leaves 'Locked' as the constructor set it. {Intended}",
                $"No plan, generator or pattern makes a value of 'Shop.Locked', because it has no constructor that this assembly can call, so the plan of 'Shop.Drawing' leaves 'Lockers' as the constructor set it. {Intended}",
                $"No plan, generator or pattern makes a value of 'System.Threading.CancellationToken', so the plan of 'Shop.Drawing' passes default for 'token'. {Intended}",
                $"No plan, generator or pattern makes a value of 'System.Uri', so the plan of 'Shop.Drawing' leaves 'Customer.Link' as the constructor set it. {Intended}",
            ],
            Messages(diagnostics));
        Assert.All(diagnostics, diagnostic => Assert.Equal(("VGD0004", DiagnosticSeverity.Warning), (diagnostic.Id, diagnostic.Severity)));
    }

    [VerifyTest]
    public void A_cycle_of_members_that_must_have_a_value_is_VGD0005()
    {
        var diagnostics = Analyze("""
            namespace Shop;

            public sealed class Node
            {
                public required Node Next { get; init; }
            }

            public sealed class Author(Book book)
            {
                public Book Book { get; } = book;
            }

            public sealed class Book
            {
                public required Author Author { get; init; }
            }

            public interface IPart;

            public sealed class Wheel : IPart
            {
                public required IPart Next { get; init; }
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Node>();
                    Generate.A<Book>();
                    Generate.A<IPart>();
                }
            }
            """);

        Assert.Equal(
            [
                "'Shop.Node' reaches a cycle that no member can stop: Shop.Node.Next -> Shop.Node. Each member of it must have a value and is neither nullable nor a collection, so a Generate call for 'Shop.Node' throws InvalidOperationException.",
                "'Shop.Book' reaches a cycle that no member can stop: Shop.Book.Author -> Shop.Author.book -> Shop.Book. Each member of it must have a value and is neither nullable nor a collection, so a Generate call for 'Shop.Book' throws InvalidOperationException.",
                "'Shop.IPart' reaches a cycle that no member can stop: Shop.IPart -> Shop.Wheel.Next -> Shop.IPart. Each member of it must have a value and is neither nullable nor a collection, so a Generate call for 'Shop.IPart' throws InvalidOperationException.",
            ],
            Messages(diagnostics));
        Assert.All(diagnostics, diagnostic => Assert.Equal(("VGD0005", DiagnosticSeverity.Error), (diagnostic.Id, diagnostic.Severity)));
    }

    [VerifyTest]
    public void Cycles_that_stop_with_null_an_empty_collection_or_a_back_reference_report_nothing()
    {
        Assert.Empty(Analyze("""
            namespace Shop;

            public interface IOrder;

            public sealed class Order : IOrder
            {
                public int Id { get; set; }
                public List<OrderLine> Lines { get; set; } = [];
                public Customer Customer { get; set; } = null!;
            }

            public sealed class OrderLine
            {
                public Order? Order { get; set; }
                public IOrder? Placed { get; set; }
            }

            public sealed class Customer(Order? first)
            {
                public Order? First { get; } = first;
                public required Order Latest { get; init; }
                public Order[] Orders { get; init; } = [];
            }

            public sealed class Category
            {
                public Category? Parent { get; set; }
                public required Dictionary<string, Category> ByName { get; init; }
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Order>();
                    Generate.A<Customer>();
                    Generate.A<Category>();
                }
            }
            """));
    }

    [VerifyTest]
    public void A_pattern_the_generator_cannot_draw_is_VGD0006_with_its_reason_at_the_call()
    {
        var source = """
            using System.ComponentModel.DataAnnotations;
            using System.Text.RegularExpressions;

            namespace ValidationModules.Constraints
            {
                public sealed class PatternAttribute : Attribute
                {
                    public PatternAttribute(Type regexProvider, string regexMember) { }
                }
            }

            namespace Shop
            {
                public static class Patterns
                {
                    public static Regex Plain() => new("^x$");
                }

                public sealed class Account
                {
                    [RegularExpression(@"^(?=.*\d).{8,}$")] public string Password { get; set; } = "";
                    [ValidationModules.Constraints.Pattern(typeof(Patterns), nameof(Patterns.Plain))] public string Code { get; set; } = "";
                    [RegularExpression("^[a-z]+$")] public string Name { get; set; } = "";
                    [RegularExpression(@"^\w+$")] public int Number { get; set; }
                }

                public sealed class Order
                {
                    public Account Owner { get; set; } = new();
                }

                public static class Calls
                {
                    public static Order Make() => Generate.A<Order>();
                }
            }
            """;

        var diagnostics = Analyze(source);

        Assert.All(diagnostics, diagnostic => Assert.Equal(("VGD0006", DiagnosticSeverity.Warning, "Generate.A<Order>()"), (diagnostic.Id, diagnostic.Severity, Text(source, diagnostic))));
        Assert.Equal(
            [
                "The pattern 'Patterns.Plain' of 'Owner.Code' names no [GeneratedRegex] member or constant pattern that the generator can read, so the plan of 'Shop.Order' gives the member a value that may not match it. Use the syntax that the page of VGD0006 lists, or set the member in the test.",
                "The pattern '^(?=.*\\d).{8,}$' of 'Owner.Password' uses a lookahead at index 1, so the plan of 'Shop.Order' gives the member a value that may not match it. Use the syntax that the page of VGD0006 lists, or set the member in the test.",
            ],
            Messages(diagnostics));
    }

    [VerifyTest]
    public void A_plan_written_by_hand_and_a_call_in_a_generic_method_report_nothing()
    {
        Assert.Empty(Analyze("""
            namespace Shop;

            public sealed class Locked
            {
                private Locked() { }
            }

            internal sealed class LockedPlan : GeneratePlan<Locked>
            {
                public override Locked Create(GenerateContext context) => throw new NotSupportedException();
            }

            public sealed class Holder
            {
                public Locked Locked { get; set; } = null!;
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Locked>();
                    Generate.A<Holder>();
                }

                public static T Helper<T>() => Generate.A<T>();

                public static List<T> Helpers<T>() => Generate.A<List<T>>();
            }
            """));
    }

    private static string[] Messages(ImmutableArray<Diagnostic> diagnostics) =>
        [.. diagnostics
            .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
            .ThenBy(diagnostic => diagnostic.GetMessage(), StringComparer.Ordinal)
            .Select(diagnostic => diagnostic.GetMessage())];

    private static string Text(string source, Diagnostic diagnostic) =>
        (Usings + source).Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length);

    private static MetadataReference Reference(string name, string source)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source)],
            PlatformReferences.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return compilation.ToMetadataReference();
    }

    private static ImmutableArray<Diagnostic> Analyze(string source, params MetadataReference[] references)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location), .. references])
            .WithSource("Shop.cs", Usings + source);
        harness.Run();
        Assert.Empty(harness.OutputCompilationDiagnostics());

        return harness.OutputCompilation
            .WithAnalyzers([new PlanAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }
}
