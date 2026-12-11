using Microsoft.CodeAnalysis;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // Snapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Snapshots of the facts the generator reads from the user's code, items 1, 3, 9 and 10 of "Facts from the user's
/// code" in docs/design/generated-data.md: the draw of each member and the declared rules in the table above each
/// plan. Each spec also compiles the output against VerificationGlue.Data.
/// </summary>
public class DeclaredRuleSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using System.Text.Json.Serialization;
        using VerificationGlue.Data;

        """;

    [VerifyTest]
    public void Each_DataAnnotations_attribute_is_a_declared_rule_and_the_draw_passes_it()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public enum Level { Low, Medium, High }

            public sealed class SignUp
            {
                [Required] public string? Nickname { get; set; }
                [Required] public int? Age { get; set; }
                [Required, EmailAddress, StringLength(30)] public string Email { get; set; } = "";
                [Phone] public string Mobile { get; set; } = "";
                [Url] public string Website { get; set; } = "";
                [Range(18, 65)] public int Years { get; set; }
                [Range(0.5, 2.5)] public double Factor { get; set; }
                [Range(typeof(decimal), "0.01", "99.99")] public decimal Price { get; set; }
                [Range(1, 10, MinimumIsExclusive = true, MaximumIsExclusive = true)] public int Inside { get; set; }
                [Range(0.0, 1.0, MinimumIsExclusive = true)] public double Share { get; set; }
                [Range(typeof(DateTime), "2024-01-01", "2024-12-31")] public DateTime Booked { get; set; }
                [Range(typeof(TimeSpan), "00:10:00", "02:00:00")] public TimeSpan Slot { get; set; }
                [StringLength(12, MinimumLength = 4)] public string Code { get; set; } = "";
                [MaxLength(8)] public string FirstName { get; set; } = "";
                [Length(2, 3)] public List<string> Tags { get; set; } = [];
                [AllowedValues("draft", "active")] public string State { get; set; } = "";
                [AllowedValues(1, 2, 3)] public int Tier { get; set; }
                [AllowedValues(Level.Low, Level.High)] public Level Priority { get; set; }
                [DeniedValues("admin", "root")] public string Username { get; set; } = "";
                [DeniedValues(Level.Medium)] public Level Other { get; set; }
                [Base64String, StringLength(16)] public string Payload { get; set; } = "";
                [FileExtensions(Extensions = "pdf, .DOCX")] public string Attachment { get; set; } = "";
                [RegularExpression("^[A-Z]{3}$")] public string Sku { get; set; } = "";
            }

            public sealed record Person([property: Required] string? Name, [property: Range(1, 5)] int Rank);

            public static class Calls
            {
                public static SignUp Make() => Generate.A<SignUp>();
                public static Person Person() => Generate.A<Person>();
            }
            """);

        Snapshot.Match(typeof(DeclaredRuleSpecs), nameof(Each_DataAnnotations_attribute_is_a_declared_rule_and_the_draw_passes_it), Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void ValidationModules_attributes_and_rules_classes_are_read_by_name_as_the_attributes_they_match()
    {
        var (harness, run) = Run("""
            namespace ValidationModules.Constraints
            {
                public abstract class ValidationConstraintAttribute : Attribute { }
                public sealed class RequiredAttribute : ValidationConstraintAttribute { public bool AllowEmptyStrings { get; init; } }
                public sealed class StringLengthAttribute : ValidationConstraintAttribute
                {
                    public StringLengthAttribute() { }
                    public StringLengthAttribute(int max) => Max = max;
                    public int Min { get; init; }
                    public int Max { get; init; } = int.MaxValue;
                }
                public sealed class RangeAttribute : ValidationConstraintAttribute
                {
                    public RangeAttribute() { }
                    public RangeAttribute(int min, int max) { }
                    public RangeAttribute(string min, string max) { }
                    public object? Min { get; init; }
                    public object? Max { get; init; }
                    public bool ExclusiveMin { get; init; }
                    public bool ExclusiveMax { get; init; }
                }
                public sealed class MultipleOfAttribute : ValidationConstraintAttribute
                {
                    public MultipleOfAttribute(int divisor) { }
                    public MultipleOfAttribute(string divisor) { }
                }
                public sealed class PatternAttribute : ValidationConstraintAttribute { public PatternAttribute(string pattern) { } }
                public sealed class EmailAddressAttribute : ValidationConstraintAttribute { }
                public sealed class PhoneAttribute : ValidationConstraintAttribute { }
                public sealed class UrlAttribute : ValidationConstraintAttribute { }
                public sealed class CreditCardAttribute : ValidationConstraintAttribute { }
                public sealed class Base64StringAttribute : ValidationConstraintAttribute { }
                public sealed class FileExtensionsAttribute : ValidationConstraintAttribute { public string? Extensions { get; init; } }
                public sealed class AllowedValuesAttribute : ValidationConstraintAttribute { public AllowedValuesAttribute(params object[] values) { } }
                public sealed class DeniedValuesAttribute : ValidationConstraintAttribute { public DeniedValuesAttribute(params object[] values) { } }
                public sealed class EnumDefinedAttribute : ValidationConstraintAttribute { }
                public sealed class ItemCountAttribute : ValidationConstraintAttribute
                {
                    public ItemCountAttribute() { }
                    public ItemCountAttribute(int min = 0, int max = int.MaxValue) { }
                    public int Min { get; init; }
                    public int Max { get; init; } = int.MaxValue;
                }
                public sealed class UniqueItemsAttribute : ValidationConstraintAttribute { }
            }

            namespace ValidationModules
            {
                public interface IValidationRulesFor<T>
                {
                    static abstract void Describe(ValidationRules<T> rules, T x);
                }

                public sealed class ValidationRules<T>
                {
                    public RuleChain Require(object? value) => new();
                    public RuleChain For(object? value, string? field = null) => new();
                    public RuleChain Range<TValue>(TValue value, TValue min, TValue max) => new();
                    public RuleChain RangeAtLeast<TValue>(TValue value, TValue min) => new();
                    public RuleChain RangeAtMost<TValue>(TValue value, TValue max) => new();
                    public RuleChain Count<TItem>(IEnumerable<TItem>? items, int min, int max) => new();
                    public RuleChain AllowedValues<TValue>(TValue value, params TValue[] allowed) => new();
                    public RuleChain MultipleOf<TValue>(TValue value, TValue divisor) => new();
                    public RuleChain Unique<TItem>(IEnumerable<TItem>? items) => new();
                    public RuleChain Each<TItem>(IEnumerable<TItem>? items) => new();
                    public void Ensure(bool condition, string? message = null) { }
                }

                public sealed class RuleChain
                {
                    public RuleChain Length(int min, int max) => this;
                    public RuleChain Range<TValue>(TValue min, TValue max) => this;
                    public RuleChain Each() => this;
                }
            }

            namespace Shop
            {
                using ValidationModules;
                using VM = ValidationModules.Constraints;

                public enum Grade { A, B, C }

                public sealed class Listing
                {
                    [VM.Required] public string? Title { get; set; }
                    [VM.StringLength(20, Min = 5)] public string Summary { get; set; } = "";
                    [VM.StringLength(Min = 3)] public string Remark { get; set; } = "";
                    [VM.Range(10, 20)] public int Stock { get; set; }
                    [VM.Range("0.5", "1.5")] public decimal Weight { get; set; }
                    [VM.Range(Min = 100)] public int Views { get; set; }
                    [VM.Range(0, 10, ExclusiveMax = true)] public int Below { get; set; }
                    [VM.MultipleOf(5)] public int Pack { get; set; }
                    [VM.Range(1, 2), VM.MultipleOf("0.25")] public decimal Step { get; set; }
                    [VM.Pattern("^[a-z]+$")] public string Slug { get; set; } = "";
                    [VM.EmailAddress] public string Contact { get; set; } = "";
                    [VM.Phone] public string Reach { get; set; } = "";
                    [VM.Url] public string Site { get; set; } = "";
                    [VM.CreditCard] public string Pan { get; set; } = "";
                    [VM.Base64String] public string Blob { get; set; } = "";
                    [VM.FileExtensions(Extensions = "csv")] public string Export { get; set; } = "";
                    [VM.FileExtensions] public string Image { get; set; } = "";
                    [VM.AllowedValues("new", "used")] public string Condition { get; set; } = "";
                    [VM.DeniedValues(0)] public int Slot { get; set; }
                    [VM.EnumDefined] public Grade Grade { get; set; }
                    [VM.ItemCount(2, 4), VM.UniqueItems] public List<Grade> Grades { get; set; } = [];
                    [VM.ItemCount(max: 2)] public Grade[] Few { get; set; } = [];
                }

                public sealed class Booking
                {
                    public string? Guest { get; set; }
                    public int Guests { get; set; }
                    public decimal Rate { get; set; }
                    public decimal Discount { get; set; }
                    public List<string>? Requests { get; set; }
                    public string? Room { get; set; }
                    public string Code { get; set; } = "";
                    public List<int> Nights { get; set; } = [];
                }

                public sealed class BookingRules : IValidationRulesFor<Booking>
                {
                    public static void Describe(ValidationRules<Booking> rules, Booking x)
                    {
                        rules.Require(x.Guest).Length(2, 12);
                        rules.Range(x.Guests, 1, 4);
                        rules.RangeAtLeast(x.Rate, 50m);
                        rules.RangeAtMost(x.Discount, 0.5m);
                        rules.Count(x.Requests, 1, 2).Each();
                        rules.AllowedValues(x.Room, "single", "double");
                        rules.For(x.Code, field: "code").Length(3, 6);
                        rules.Unique(x.Nights);
                        rules.Ensure(x.Guests > 0, message: "Guests");
                    }
                }

                public static class Calls
                {
                    public static Listing Make() => Generate.A<Listing>();
                    public static Booking Book() => Generate.A<Booking>();
                }
            }
            """);

        Snapshot.Match(typeof(DeclaredRuleSpecs), nameof(ValidationModules_attributes_and_rules_classes_are_read_by_name_as_the_attributes_they_match), Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void JSON_contracts_list_the_types_that_get_plans_and_declare_the_legal_values()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public enum Status { Open, Closed }

            [JsonConverter(typeof(JsonStringEnumConverter<Kind>))]
            public enum Kind { Retail, Wholesale }

            public enum Plain { One, Two }

            [JsonDerivedType(typeof(Circle), "circle")]
            [JsonDerivedType(typeof(Square), "square")]
            public abstract class Shape;

            public sealed class Circle : Shape { public double Radius { get; set; } }

            public sealed class Square : Shape { public double Side { get; set; } }

            public sealed class Envelope
            {
                [JsonRequired] public string? Id { get; set; }
                [JsonRequired] public int? Version { get; set; }
                [JsonConverter(typeof(JsonStringEnumConverter))] public Status Status { get; set; }
                public Kind Kind { get; set; }
                public Plain Plain { get; set; }
                public Shape Shape { get; set; } = null!;
            }

            public sealed class Receipt
            {
                public decimal Total { get; set; }
            }

            [JsonSerializable(typeof(Envelope))]
            [JsonSerializable(typeof(Receipt))]
            [JsonSerializable(typeof(string))]
            [JsonSerializable(typeof(List<Receipt>))]
            public sealed class WireContext;
            """);

        Snapshot.Match(typeof(DeclaredRuleSpecs), nameof(JSON_contracts_list_the_types_that_get_plans_and_declare_the_legal_values), Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_context_that_writes_enums_by_name_declares_it_for_every_enum()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public enum Plain { One, Two }

            public sealed class Holder
            {
                public Plain Plain { get; set; }
            }

            [JsonSourceGenerationOptions(UseStringEnumConverter = true)]
            [JsonSerializable(typeof(Holder))]
            public sealed class WireContext;
            """);

        Snapshot.Match(typeof(DeclaredRuleSpecs), nameof(A_context_that_writes_enums_by_name_declares_it_for_every_enum), Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void Switch_arms_enum_members_and_const_fields_of_the_compilation_give_the_values_of_a_string_member()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public enum TicketPriority { Low, Normal, Urgent }

            public static class Channels
            {
                public const string Email = "email";
                public const string Phone = "phone";
                public const int Count = 2;
            }

            public static class SizeNames
            {
                public const string Small = "S";
                public const string Large = "Extra large";
            }

            public static class Queues
            {
                public const string Billing = "billing";
                public const string Support = "support";
            }

            public sealed class Ticket
            {
                public string Status { get; set; } = "";
                public string Stage { get; set; } = "";
                public string Priority { get; set; } = "";
                public string Channel { get; set; } = "";
                [MaxLength(5)] public string Size { get; set; } = "";
                [DeniedValues("billing")] public string Queue { get; set; } = "";
                [AllowedValues("x", "y")] public string Region { get; set; } = "";
                [EmailAddress] public string Email { get; set; } = "";
                public string Notes { get; set; } = "";
            }

            public static class Router
            {
                public static int Route(Ticket ticket)
                {
                    switch (ticket.Status)
                    {
                        case "Open":
                        case Closed:
                            return 1;
                        case var other when other.Length > 10:
                            return 2;
                        default:
                            return 0;
                    }
                }

                public static string Next(Ticket ticket) => ticket.Stage switch
                {
                    "New" or "Triaged" => "Working",
                    ("Done") => "Done",
                    _ => "New",
                };

                private const string Closed = "Closed";
            }

            public static class Calls
            {
                public static Ticket Make() => Generate.A<Ticket>();
            }
            """);

        Snapshot.Match(typeof(DeclaredRuleSpecs), nameof(Switch_arms_enum_members_and_const_fields_of_the_compilation_give_the_values_of_a_string_member), Plans(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    /// <summary>The table above each plan, its value lists, its automata and each line that fills a member, from the generated file.</summary>
    internal static string Plans(GeneratorDriverRunResult run)
    {
        Assert.Null(run.Results.Single().Exception);
        Assert.Empty(run.Diagnostics);
        var lines = run.Results.Single().GeneratedSources.Single().SourceText.ToString().Split('\n');
        var end = Array.FindIndex(lines, line => line.StartsWith("    file static class Values", StringComparison.Ordinal));
        return string.Join("\n", lines.Take(end)
            .Where(line => line.StartsWith("    // ", StringComparison.Ordinal) ||
                line.StartsWith("    file sealed class", StringComparison.Ordinal) ||
                line.StartsWith("            Plans<", StringComparison.Ordinal) ||
                line.Contains("_Choices = ", StringComparison.Ordinal) ||
                line.Contains("_Denied = ", StringComparison.Ordinal) ||
                line.Contains("_Examples = ", StringComparison.Ordinal) ||
                line.Contains(".Source.Pick(", StringComparison.Ordinal) ||
                line.Contains("_Regex", StringComparison.Ordinal) ||
                line.Contains("GenerateRule.", StringComparison.Ordinal) ||
                line.Contains("Values.", StringComparison.Ordinal))
            .Select(line => line.StartsWith("    // Member ", StringComparison.Ordinal) ? "\n" + line.Trim() : line.Trim())).TrimStart('\n') + "\n";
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
