using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

#pragma warning disable VGT0021 // GeneratorSnapshot.Match checks in another project, which VGT0021 does not read.

/// <summary>
/// "[Generate]" in docs/design/generated-data.md: each <c>[Generate]</c> parameter of a method or constructor gets a
/// plan from its type, its name, its validation attributes and the pattern that <c>As</c> names, registered in
/// <c>ParameterPlans</c> under the documentation ID of its method and its name. The plan checks of a <c>Generate</c>
/// call run at the parameter, and VGD0012 reports an <c>As</c> that does not fill it.
/// </summary>
public class GenerateParameterSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using VerificationGlue.Data;

        """;

    private const string Shop = """
        namespace Shop;

        public sealed class Customer
        {
            public string Name { get; set; } = "";
            public string Email { get; set; } = "";
        }

        public sealed class Order
        {
            public Customer Customer { get; set; } = new();
            public DateTime Placed { get; set; }
            public DateTime ShipBy { get; set; }
        }

        """;

    [VerifyTest]
    public void Each_parameter_gets_a_plan_from_its_type_name_attributes_and_As_registered_under_its_key()
    {
        var (harness, run) = Run(Shop + """
            public sealed class OrderTests
            {
                public void Ships(
                    [Generate] Order order,
                    [Generate] string email,
                    [Generate(As = "PostalCode")] string destination,
                    [Generate, Range(1, 10)] int quantity,
                    [Generate(Shared = true, Profile = "boundary")] Customer? customer,
                    [Generate] List<Order> history)
                {
                }
            }

            public sealed class Checkout([Generate] Customer buyer)
            {
                public Customer Buyer { get; } = buyer;
            }
            """);

        GeneratorSnapshot.Match<GenerateParameterSpecs>(run);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_project_whose_only_generated_values_are_plain_parameters_gets_their_plans()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public static class Tests
            {
                public static void Counts([Generate] int count, [Generate(As = "Email")] string contact)
                {
                }
            }
            """);

        var plans = run.Results.Single().GeneratedSources.Single().SourceText.ToString();
        Assert.Contains("ParameterPlans.Add<int>(\"M:Shop.Tests.Counts(System.Int32,System.String)#count\", ", plans);
        Assert.Contains("ParameterPlans.Add<string>(\"M:Shop.Tests.Counts(System.Int32,System.String)#contact\", ", plans);
        Assert.Contains("Values.Email(context)", plans);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void An_As_that_names_no_pattern_or_one_that_does_not_fit_the_type_is_VGD0012_at_the_attribute()
    {
        var source = Shop + """
            public static class Tests
            {
                public static void Ships(
                    [Generate(As = "Emial")] string contact,
                    [Generate(As = "Email")] int count,
                    [Generate(As = "Email")] Order order,
                    [Generate(As = "email")] string fine,
                    [Generate(As = "PostalCode")] string postcode)
                {
                }
            }
            """;
        var diagnostics = Analyze(source);

        Assert.Equal(
            [
                "VGD0012 [Generate(As = \"Emial\")] on the parameter 'contact' does not fill it: no pattern named 'emial' fits string, or another rule of the parameter fills it first. The plan fills the parameter as if As were not set.",
                "VGD0012 [Generate(As = \"Email\")] on the parameter 'count' does not fill it: no pattern named 'email' fits int, or another rule of the parameter fills it first. The plan fills the parameter as if As were not set.",
                "VGD0012 [Generate(As = \"Email\")] on the parameter 'order' does not fill it: no pattern named 'email' fits Shop.Order, or another rule of the parameter fills it first. The plan fills the parameter as if As were not set.",
            ],
            Messages(diagnostics));
        Assert.All(diagnostics, diagnostic => Assert.StartsWith("Generate(As = ", Text(source, diagnostic)));
    }

    [VerifyTest]
    public void A_parameter_whose_type_has_no_plan_gets_the_diagnostic_of_a_Generate_call_at_the_parameter()
    {
        var source = Shop + """
            public interface IPayment
            {
            }

            public static class Tests
            {
                public static void Pays([Generate] IPayment payment)
                {
                }
            }
            """;
        var diagnostics = Analyze(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGD0004", diagnostic.Id);
        Assert.Equal("payment", Text(source, diagnostic));
    }

    private static string[] Messages(ImmutableArray<Diagnostic> diagnostics) =>
        [.. diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => diagnostic.Id + " " + diagnostic.GetMessage())];

    private static string Text(string source, Diagnostic diagnostic) =>
        (Usings + source).Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length);

    private static ImmutableArray<Diagnostic> Analyze(string source)
    {
        var (harness, _) = Run(source);
        Assert.Empty(harness.OutputCompilationDiagnostics());

        return harness.OutputCompilation
            .WithAnalyzers([new PlanAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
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
