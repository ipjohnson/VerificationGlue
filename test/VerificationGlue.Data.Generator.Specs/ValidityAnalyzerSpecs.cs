using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

/// <summary>
/// VGD0013 to VGD0016 of "Diagnostics" in docs/design/generated-data.md: <c>Validity.Invalid</c> with no rule to break,
/// <c>Invalid()</c> or <c>Breaks(rule)</c> on a member with no such rule, a constant override that breaks a declared
/// rule on a valid call, and a rule that construction cannot reach.
/// </summary>
public class ValidityAnalyzerSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using VerificationGlue.Data;

        """;

    private const string Types = """
        namespace Shop;

        public sealed class Note
        {
            public string? Text { get; set; }
            public int Count { get; set; }
        }

        public sealed class Stay
        {
            public DateTime CheckIn { get; set; }
            public DateTime CheckOut { get; set; }
        }

        public sealed class Customer
        {
            [Required, EmailAddress, StringLength(30)] public string Email { get; set; } = "";
            public string? Nickname { get; set; }
        }

        public sealed class Line
        {
            [Required, RegularExpression("^[A-Z]{3}-[0-9]{4}$")] public string Sku { get; set; } = "";
            [Range(1, 100)] public int Quantity { get; set; }
            public string? Comment { get; set; }
        }

        public sealed class Order
        {
            public Customer Customer { get; set; } = new();
            [MinLength(1), MaxLength(4)] public List<Line> Lines { get; set; } = [];
            [AllowedValues("EUR", "USD")] public string Currency { get; set; } = "EUR";
            [Range(0.01, 10000.0)] public decimal Total { get; set; }
            [Url] public string? Site { get; set; }
            public string? Memo { get; set; }
        }

        public sealed class Crate
        {
            public Crate(int weight)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(weight);
                Weight = weight;
            }

            public int Weight { get; }
        }

        public sealed class Box
        {
            public Box(int weight)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(weight);
                Weight = weight;
            }

            public int Weight { get; }

            [Range(1, 5)] public int Layers { get; set; }
        }

        """;

    [VerifyTest]
    public void Validity_Invalid_on_a_type_with_no_declared_rule_is_VGD0013_with_the_reason()
    {
        var source = """
            public static class Calls
            {
                public static Note Plain() => Generate.A<Note>(Validity.Invalid);

                public static Note Overridden() => Generate.A<Note>(o => o.Where(t => t.Count).Is(1), Validity.Invalid);

                public static Stay Inferred() => Generate.A<Stay>(Validity.Invalid);

                public static void Parameter([Generate(Validity = Validity.Invalid)] Note note)
                {
                }
            }
            """;

        var diagnostics = Analyze(source).Where(diagnostic => diagnostic.Id == "VGD0013").OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).ToList();

        Assert.All(diagnostics, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal(
            [
                "Validity.Invalid asks for an invalid 'Shop.Note', and 'Shop.Note' and the types its plan reaches have no validation rule the generator can read and break: a nullable annotation alone is not a rule. It cannot make an invalid value, so the call throws InvalidOperationException. Add a validation attribute or a validator rule to a member, or remove Validity.Invalid.",
                "Validity.Invalid asks for an invalid 'Shop.Note', and 'Shop.Note' and the types its plan reaches have no validation rule the generator can read and break: a nullable annotation alone is not a rule. It cannot make an invalid value, so the call throws InvalidOperationException. Add a validation attribute or a validator rule to a member, or remove Validity.Invalid.",
                "Validity.Invalid asks for an invalid 'Shop.Stay', and 'Shop.Stay' and the types its plan reaches have no validation rule the generator can read and break: its rules are inferred, and only Where(...).Breaks(Rule.Inferred) breaks one. It cannot make an invalid value, so the call throws InvalidOperationException. Add a validation attribute or a validator rule to a member, or remove Validity.Invalid.",
                "[Generate(Validity = Validity.Invalid)] asks for an invalid 'Shop.Note', and 'Shop.Note' and the types its plan reaches have no validation rule the generator can read and break: a nullable annotation alone is not a rule. It cannot make an invalid value, so the call throws InvalidOperationException. Add a validation attribute or a validator rule to a member, or remove Validity.Invalid.",
            ],
            diagnostics.Select(diagnostic => diagnostic.GetMessage()));
        Assert.Equal(
            ["Validity.Invalid", "Validity.Invalid", "Validity.Invalid", "Generate(Validity = Validity.Invalid)"],
            diagnostics.Select(diagnostic => Text(source, diagnostic)));
    }

    [VerifyTest]
    public void Validity_Invalid_on_a_type_with_a_rule_to_break_and_a_valid_call_report_nothing()
    {
        var diagnostics = Analyze("""
            public static class Calls
            {
                public static Order Reached() => Generate.A<Order>(Validity.Invalid);

                public static Line Own() => Generate.A<Line>(o => o.Where(t => t.Comment).Is("x"), Validity.Invalid);

                public static Note Valid() => Generate.A<Note>(Validity.Valid);

                public static Note Default() => Generate.A<Note>();

                public static void Parameter([Generate(Validity = Validity.Invalid)] [Range(1, 5)] int grade, [Generate(Validity = Validity.Invalid)] Line line)
                {
                }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void A_mark_on_a_member_with_no_such_rule_is_VGD0014_at_the_mark_with_the_rules_the_member_has()
    {
        var source = """
            public static class Calls
            {
                public static Order None() => Generate.A<Order>(o => o.Where(t => t.Memo).Invalid());

                public static Order Other() => Generate.A<Order>(o => o.Where(t => t.Customer.Email).Breaks(Rule.Range));

                public static Order Item() => Generate.A<Order>(o => o.Where(t => t.Lines[2].Comment).Invalid());

                public static Crate Guarded() => Generate.A<Crate>(o => o.Where(t => t.Weight).Invalid());

                public static Stay Inferred() => Generate.A<Stay>(o => o.Where(t => t.CheckOut).Invalid());

                public static Action<Overrides<Order>> Kept() => o => o.Where(t => t.Memo).Breaks(Rule.Required);
            }
            """;

        var diagnostics = Analyze(source).Where(diagnostic => diagnostic.Id == "VGD0014").OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).ToList();

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.EndsWith(". The call throws InvalidOperationException.", diagnostic.GetMessage(), StringComparison.Ordinal);
        });
        Assert.Equal(
            [
                "Invalid() on 'Memo' of 'Shop.Order' asks for a declared rule that the generator can break, and 'Memo' has none: it has no rule that the generator can read, and a nullable annotation alone is not a rule.",
                "Breaks(Rule.Range) on 'Customer.Email' of 'Shop.Order' asks for a Range rule that the generator can break, and 'Customer.Email' has none: the rules it can break are Rule.Required from [Required], Rule.EmailAddress from [EmailAddress], Rule.StringLength from [StringLength].",
                "Invalid() on 'Lines[2].Comment' of 'Shop.Order' asks for a declared rule that the generator can break, and 'Lines[2].Comment' has none: it has no rule that the generator can read, and a nullable annotation alone is not a rule.",
                "Invalid() on 'Weight' of 'Shop.Crate' asks for a declared rule that the generator can break, and 'Weight' has none: a guard clause of 'Shop.Crate' reads it, so construction throws on a value that breaks its rules.",
                "Invalid() on 'CheckOut' of 'Shop.Stay' asks for a declared rule that the generator can break, and 'CheckOut' has none: it has only inferred rules, which Breaks(Rule.Inferred) breaks.",
                "Breaks(Rule.Required) on 'Memo' of 'Shop.Order' asks for a Required rule that the generator can break, and 'Memo' has none: it has no rule that the generator can read, and a nullable annotation alone is not a rule.",
            ],
            diagnostics.Select(diagnostic => diagnostic.GetMessage()[..(diagnostic.GetMessage().Length - " The call throws InvalidOperationException.".Length)]));
        Assert.Equal(
            ["Invalid()", "Breaks(Rule.Range)", "Invalid()", "Invalid()", "Invalid()", "Breaks(Rule.Required)"],
            diagnostics.Select(diagnostic => Text(source, diagnostic)));
    }

    [VerifyTest]
    public void A_mark_on_a_member_with_the_rule_at_any_index_reports_nothing()
    {
        var diagnostics = Analyze("""
            public static class Calls
            {
                public static Order Range() => Generate.A<Order>(o => o.Where(t => t.Lines[1].Quantity).Breaks(Rule.Range));

                public static Order Declared() => Generate.A<Order>(o => o.Where(t => t.Customer.Email).Invalid());

                public static Order Count() => Generate.A<Order>(o => o.Where(t => t.Lines).Breaks(Rule.MinLength));

                public static Stay Inferred() => Generate.A<Stay>(o => o.Where(t => t.CheckOut).Breaks(Rule.Inferred));

                public static Order Passed() => Generate.A<Order>(o => o.Where(t => t.Memo, "t => t.Total").Invalid());
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void A_constant_override_that_breaks_a_declared_rule_on_a_valid_call_is_VGD0015_at_the_constant()
    {
        var source = """
            public static class Calls
            {
                public static Order Make() => Generate.A<Order>(o => o
                    .Where(t => t.Lines[0].Quantity).Is(500)
                    .Where(t => t.Customer.Email).Is("ava.harrison@")
                    .Where(t => t.Customer.Nickname).Is("Ava")
                    .Where(t => t.Currency).Is("GBP")
                    .Where(t => t.Total).Is(0m)
                    .Where(t => t.Site).Is("example.com")
                    .Where(t => t.Lines[1].Sku).Is("ABC-12"));

                public static Order Required() => Generate.A<Order>(o => o.Where(t => t.Customer.Email).Is(null!), Validity.Valid);

                public static Order Long() => Generate.A<Order>(o => o.Where(t => t.Customer.Email).Is("averyveryverylongname@example.com"));
            }
            """;

        var diagnostics = Analyze(source).OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).ToList();

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGD0015", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        });
        Assert.Equal(
            [
                "Is(500) on 'Lines[0].Quantity' of 'Shop.Order' breaks the rule [Range]: Quantity is 1 to 100. The call asks for a valid value, so the value is not valid and the test does not test the valid path. Set a value that passes the rule, or use Breaks(Rule.Range) to test the invalid path.",
                "Is(\"ava.harrison@\") on 'Customer.Email' of 'Shop.Order' breaks the rule [EmailAddress]",
                "Is(\"GBP\") on 'Currency' of 'Shop.Order' breaks the rule [AllowedValues]",
                "Is(0m) on 'Total' of 'Shop.Order' breaks the rule [Range]",
                "Is(\"example.com\") on 'Site' of 'Shop.Order' breaks the rule [Url]",
                "Is(\"ABC-12\") on 'Lines[1].Sku' of 'Shop.Order' breaks the rule [RegularExpression]",
                "Is(null!) on 'Customer.Email' of 'Shop.Order' breaks the rule [Required]",
                "Is(\"averyveryverylongname@example.com\") on 'Customer.Email' of 'Shop.Order' breaks the rule [StringLength]",
            ],
            diagnostics.Select((diagnostic, index) => index == 0 ? diagnostic.GetMessage() : diagnostic.GetMessage()[..diagnostic.GetMessage().IndexOf(':')]));
        Assert.Equal(
            ["500", "\"ava.harrison@\"", "\"GBP\"", "0m", "\"example.com\"", "\"ABC-12\"", "null!", "\"averyveryverylongname@example.com\""],
            diagnostics.Select(diagnostic => Text(source, diagnostic)));
    }

    [VerifyTest]
    public void An_override_that_passes_the_rules_or_is_not_on_a_valid_call_reports_nothing()
    {
        var diagnostics = Analyze("""
            public static class Calls
            {
                public static Order Passes() => Generate.A<Order>(o => o
                    .Where(t => t.Lines[0].Quantity).Is(100)
                    .Where(t => t.Customer.Email).Is("ava@example.com")
                    .Where(t => t.Currency).Is("USD")
                    .Where(t => t.Total).Is(0.01m)
                    .Where(t => t.Site).Is("https://example.com")
                    .Where(t => t.Site).Is(null)
                    .Where(t => t.Lines[0].Sku).Is("ABC-1234"));

                public static Order Invalid() => Generate.A<Order>(o => o.Where(t => t.Lines[0].Quantity).Is(500), Validity.Invalid);

                public static Order Marked() => Generate.A<Order>(o => o.Where(t => t.Lines[0].Quantity).Is(500).Where(t => t.Total).Invalid());

                public static Order Variable(int quantity) => Generate.A<Order>(o => o.Where(t => t.Lines[0].Quantity).Is(quantity));

                public static Action<Overrides<Order>> Kept() => o => o.Where(t => t.Lines[0].Quantity).Is(500);
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void A_rule_of_a_member_that_a_guard_clause_reads_is_VGD0016_at_EachInvalid_and_Validity_Invalid()
    {
        var source = """
            public static class Calls
            {
                public static IReadOnlyList<InvalidCase<Box>> Cases() => Generate.EachInvalid<Box>();

                public static Box Invalid() => Generate.A<Box>(Validity.Invalid);

                public static Box Valid() => Generate.A<Box>();
            }
            """;

        var diagnostics = Analyze(source).OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).ToList();

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGD0016", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Info, diagnostic.Severity);
            Assert.Equal(
                "The rule Box.ThrowIfNegative of 'Weight' of 'Shop.Box', weight is at least 0, is left out: a guard clause of 'Shop.Box' reads the member, so construction throws on a value that breaks it. Validity.Invalid and EachInvalid break the other rules.",
                diagnostic.GetMessage());
        });
        Assert.Equal(["Generate.EachInvalid<Box>()", "Validity.Invalid"], diagnostics.Select(diagnostic => Text(source, diagnostic)));
    }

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
            .WithAnalyzers([new ValidityAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }
}
