using Microsoft.CodeAnalysis;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // Snapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// Snapshots of the rules each plan can break for "Valid and invalid" in docs/design/generated-data.md: the
/// <c>OwnRules</c> of each plan with the value that breaks each rule, the <c>Rules</c> that join them with the rules
/// of the plans it reaches, and the members whose inferred rule the plan breaks where it relates them. Each spec also
/// compiles the output against VerificationGlue.Data.
/// </summary>
public class ValiditySpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using VerificationGlue.Data;

        """;

    [VerifyTest]
    public void Each_plan_lists_the_rules_it_can_break_and_joins_those_of_the_plans_it_reaches()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Buyer
            {
                [Required, StringLength(40)] public string Name { get; set; } = "";
                [Required, EmailAddress, StringLength(30)] public string Email { get; set; } = "";
                public Address? Address { get; set; }
                public string? Nickname { get; set; }
            }

            public sealed class Address
            {
                [StringLength(2, MinimumLength = 2)] public string State { get; set; } = "";
                [RegularExpression(@"^\d{5}$")] public string PostalCode { get; set; } = "";
            }

            public sealed class Basket(Buyer buyer)
            {
                public Buyer Buyer { get; } = buyer;
                [MinLength(1), MaxLength(4)] public List<Item> Items { get; set; } = [];
                [Range(0.01, 10000.0)] public decimal Total { get; set; }
                public Employee? Clerk { get; set; }
            }

            public sealed class Item
            {
                [Required, StringLength(8)] public string Sku { get; set; } = "";
                [Range(1, 100)] public int Quantity { get; set; }
                [Required] public int Count { get; set; }
                public Basket? Basket { get; set; }
            }

            public sealed class Employee
            {
                [Range(1, 9)] public int Grade { get; set; }
                public Employee? Manager { get; set; }
            }

            public sealed class Crate
            {
                public Crate(int weight)
                {
                    ArgumentOutOfRangeException.ThrowIfNegative(weight);
                    Weight = weight;
                }

                public int Weight { get; }

                [Range(1, 5)] public int Boxes { get; set; }
            }

            public static class Calls
            {
                public static Basket Basket() => Generate.A<Basket>(Validity.Invalid);
                public static Crate Crate() => Generate.A<Crate>();
            }
            """);

        Snapshot.Match(typeof(ValiditySpecs), nameof(Each_plan_lists_the_rules_it_can_break_and_joins_those_of_the_plans_it_reaches), Rules(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_shape_breaks_each_inferred_rule_with_a_value_or_where_the_plan_relates_the_member()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Booking
            {
                public DateOnly CheckIn { get; set; }
                public DateOnly CheckOut { get; set; }
                public DateTime StartsAt { get; set; }
                public DateTime? EndsAt { get; set; }
            }

            public sealed class Account
            {
                public string Password { get; set; } = "";
                public string ConfirmPassword { get; set; } = "";
            }

            public sealed class Cart
            {
                public int ItemCount { get; set; }
                public List<string> Items { get; set; } = [];
            }

            public sealed class Category
            {
                public int Id { get; set; }
                public int? ParentId { get; set; }
                public Category? Parent { get; set; }
            }

            public sealed class Invoice
            {
                public decimal Total { get; set; }
                public InvoiceLine[] Lines { get; set; } = [];
            }

            public sealed class InvoiceLine
            {
                public decimal Amount { get; set; }
            }

            public sealed class Location
            {
                public string Street { get; set; } = "";
                public string City { get; set; } = "";
                public string State { get; set; } = "";
                public string PostalCode { get; set; } = "";
                public double Latitude { get; set; }
                public double Longitude { get; set; }
            }

            public sealed class Person
            {
                public string FirstName { get; set; } = "";
                public string LastName { get; set; } = "";
                public string FullName { get; set; } = "";
                public string Email { get; set; } = "";
                public DateOnly DateOfBirth { get; set; }
            }

            public sealed class Charge
            {
                public decimal Amount { get; set; }
                public string Currency { get; set; } = "";
            }

            public static class Calls
            {
                public static void Make()
                {
                    Generate.A<Booking>();
                    Generate.A<Account>();
                    Generate.A<Cart>();
                    Generate.A<Category>();
                    Generate.A<Invoice>();
                    Generate.A<Location>();
                    Generate.A<Person>();
                    Generate.A<Charge>();
                }
            }
            """);

        Snapshot.Match(typeof(ValiditySpecs), nameof(A_shape_breaks_each_inferred_rule_with_a_value_or_where_the_plan_relates_the_member), Rules(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_Generate_parameter_lists_the_rules_of_its_attributes_and_of_its_value()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Item
            {
                [Required, StringLength(8)] public string Sku { get; set; } = "";
            }

            public static class Tests
            {
                public static void Take(
                    [Generate(Validity = Validity.Invalid), Range(1, 10)] int quantity,
                    [Generate, MinLength(2)] List<Item> items,
                    [Generate] string name)
                {
                }
            }
            """);

        Snapshot.Match(typeof(ValiditySpecs), nameof(A_Generate_parameter_lists_the_rules_of_its_attributes_and_of_its_value), Rules(run));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    /// <summary>Each plan class, its rule lists, and each line that breaks an inferred rule or checks the override of a parameter.</summary>
    private static string Rules(GeneratorDriverRunResult run)
    {
        Assert.Null(run.Results.Single().Exception);
        Assert.Empty(run.Diagnostics);
        var lines = run.Results.Single().GeneratedSources.Single().SourceText.ToString().Split('\n');
        var end = Array.FindIndex(lines, line => line.StartsWith("    file static class Values", StringComparison.Ordinal));
        return string.Join("\n", lines.Take(end)
            .Where(line => line.StartsWith("    file sealed class", StringComparison.Ordinal) ||
                line.Contains("GenerateRule", StringComparison.Ordinal) ||
                line.Contains("BreaksRule", StringComparison.Ordinal) ||
                line.Contains("context.HasOverride ?", StringComparison.Ordinal))
            .Select(line => line.StartsWith("    file sealed class", StringComparison.Ordinal) ? "\n" + line.Trim() : line.Trim())).TrimStart('\n') + "\n";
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
