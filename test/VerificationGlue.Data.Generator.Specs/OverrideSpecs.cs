using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

/// <summary>VGD0007 of "Diagnostics" in docs/design/generated-data.md: a <c>Where</c> selector that is not a member path.</summary>
public class OverrideSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using VerificationGlue.Data;

        """;

    private const string Types = """
        namespace Shop;

        public sealed class Address
        {
            public string City { get; set; } = "";
        }

        public sealed class Line
        {
            public decimal Price { get; set; }
        }

        public sealed class Order
        {
            public decimal Total { get; set; }
            public Address? Address { get; set; }
            public List<Line> Lines { get; set; } = [];
            public IReadOnlyList<Line> Kept { get; set; } = [];
            public Line[] Extras { get; set; } = [];
            public Dictionary<int, Line> ById { get; set; } = [];
            public string Name { get; set; } = "";
            public static decimal Rate { get; set; }
        }

        public static class Selectors
        {
            public static Func<Order, decimal> Total = t => t.Total;

            public static decimal Doubled(this Order order) => order.Total * 2;
        }

        """;

    [VerifyTest]
    public void Member_paths_are_not_reported()
    {
        var diagnostics = Analyze("""
            public static class Calls
            {
                public static Order Make() => Generate.A<Order>(o => o
                    .Where(t => t.Total).Is(1m)
                    .Where((Order t) => t.Address!.City).Is("Oslo")
                    .Where(static t => t.Lines[0].Price).Is(2m)
                    .Where(t => t.Kept[1]).Is(new Line())
                    .Where(t => t.Extras[2].Price).Is(3m)
                    .Where(t => t.Lines).Count(2));

                public static T Any<T>() where T : class => Generate.A<T>(o => o.Where(t => t).Is(null!));
            }
            """);

        Assert.Equal(["The selector 't => t' of Where is not a member path: it selects the value itself."], Reasons(diagnostics));
    }

    [VerifyTest]
    public void A_selector_that_is_not_a_member_path_is_VGD0007_at_the_selector_with_the_reason()
    {
        var source = """
            public static class Calls
            {
                public static Order Make(int i, Order other) => Generate.A<Order>(o => o
                    .Where(t => t.Lines.First().Price).Is(1m)
                    .Where(t => (object)t.Total).Is(1m)
                    .Where(t => t.Address?.City).Is("Oslo")
                    .Where(t => t.Lines[i].Price).Is(1m)
                    .Where(t => t.Lines[0x1].Price).Is(1m)
                    .Where(t => t.ById[1].Price).Is(1m)
                    .Where(t => t.Name[0]).Is('a')
                    .Where(t => other.Total).Is(1m)
                    .Where(t => t.Doubled()).Is(1m)
                    .Where(t => t.Total + 1).Is(1m)
                    .Where(t => { return t.Total; }).Is(1m)
                    .Where(Selectors.Total).Is(1m));
            }
            """;

        var diagnostics = Analyze(source);

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGD0007", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
            Assert.EndsWith(
                "Overrides read the path from the selector's text and never call it, so the call throws ArgumentException. Select a property or field of the parameter, its members and the items of an array or list at a whole-number index, such as 't => t.Lines[0].Price'.",
                diagnostic.GetMessage(),
                StringComparison.Ordinal);
        });
        Assert.Equal(
            [
                "The selector 't => t.Lines.First().Price' of Where is not a member path: it calls a method.",
                "The selector 't => (object)t.Total' of Where is not a member path: it casts or groups an expression.",
                "The selector 't => t.Address?.City' of Where is not a member path: it uses '?.' or '?['.",
                "The selector 't => t.Lines[i].Price' of Where is not a member path: an index is not a whole-number literal.",
                "The selector 't => t.Lines[0x1].Price' of Where is not a member path: an index is not a whole-number literal.",
                "The selector 't => t.ById[1].Price' of Where is not a member path: it indexes 'System.Collections.Generic.Dictionary<int, Shop.Line>', which is not an array or list.",
                "The selector 't => t.Name[0]' of Where is not a member path: it indexes 'string', which is not an array or list.",
                "The selector 't => other.Total' of Where is not a member path: it does not start at the parameter 't'.",
                "The selector 't => t.Doubled()' of Where is not a member path: it calls a method.",
                "The selector 't => t.Total + 1' of Where is not a member path: it is not a chain of members.",
                "The selector 't => { return t.Total; }' of Where is not a member path: it has a block body.",
                "The selector 'Selectors.Total' of Where is not a member path: it is not a lambda.",
            ],
            Reasons(diagnostics));
        Assert.Equal("t => t.Lines.First().Price", Text(source, diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).First()));
    }

    [VerifyTest]
    public void A_selector_with_its_text_passed_is_not_read()
    {
        var diagnostics = Analyze("""
            public static class Calls
            {
                public static Order Make() => Generate.A<Order>(o => o.Where(t => t.Lines.First().Price, "t => t.Lines[0].Price").Is(1m));
            }
            """);

        Assert.Empty(diagnostics);
    }

    private static string[] Reasons(ImmutableArray<Diagnostic> diagnostics) =>
        [.. diagnostics
            .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
            .Select(diagnostic => diagnostic.GetMessage())
            .Select(message => message[..(message.IndexOf(". Overrides read", StringComparison.Ordinal) + 1)])];

    private static string Text(string source, Diagnostic diagnostic) =>
        (Usings + Types + source).Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length);

    private static ImmutableArray<Diagnostic> Analyze(string source)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)])
            .WithSource("Shop.cs", Usings + Types + source);
        harness.Run();
        Assert.Empty(harness.OutputCompilationDiagnostics());

        return harness.OutputCompilation
            .WithAnalyzers([new OverrideAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }
}
