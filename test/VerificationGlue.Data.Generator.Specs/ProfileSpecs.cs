using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

/// <summary>
/// "Profiles" in docs/design/generated-data.md: the plan is the same for every profile and draws through
/// <c>ProfileValues</c>, <c>[assembly: GenerateProfile]</c> makes its profile the default from the registration, and
/// VGD0018 reports a name that is no profile.
/// </summary>
public class ProfileSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using System.Linq;
        using VerificationGlue.Data;

        """;

    [VerifyTest]
    public void Free_text_draws_through_Text_a_string_with_a_form_keeps_Fitted_and_a_collection_passes_its_fewest_items()
    {
        var (harness, run) = Run("""
            namespace Shop;

            public sealed class Contact
            {
                [Required, MaxLength(8)] public string FirstName { get; set; } = "";
                public string Comment { get; set; } = "";
                [EmailAddress, StringLength(30)] public string Email { get; set; } = "";
                public List<string> Tags { get; set; } = [];
                [MinLength(2)] public List<int> Scores { get; set; } = [];
                public string? Nickname { get; set; }
            }

            public static class Use
            {
                public static Contact Make() => Generate.A<Contact>();
            }
            """);

        var plans = Plans(run);

        Assert.Contains("Values.Text(c0, static t1 => Values.FirstName(t1), 1, 8)", plans, StringComparison.Ordinal);
        Assert.Contains("Values.Text(c1, static t1 => Values.Sentences(t1, 1, 2), 0, 2147483647)", plans, StringComparison.Ordinal);
        Assert.Contains("Values.Fitted(c2, static f1 => Values.Email(f1), 1, 30)", plans, StringComparison.Ordinal);
        Assert.Contains("Values.List<string>(c3, Member_Tags_Item, 1, 5, 0, ", plans, StringComparison.Ordinal);
        Assert.Contains("Values.List<int>(c4, Member_Scores_Item, 2, 5, 2, ", plans, StringComparison.Ordinal);
        Assert.Contains("ProfileValues.IsNull(context, 1)", plans, StringComparison.Ordinal);
        Assert.Contains("global::VerificationGlue.Data.Locales.For(context)", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("Profiles.UseByDefault", plans, StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void An_assembly_attribute_makes_its_profile_the_default_after_the_registrations_of_its_references()
    {
        var (harness, run) = Run("""
            [assembly: GenerateProfile("Boundary")]

            namespace Shop;
            """);

        var plans = Plans(run);

        Assert.Contains(
            "        {\n" +
            "            global::VerificationGlue.Data.Profiles.UseByDefault(\"boundary\");\n" +
            "        }\n",
            plans,
            StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_scope_with_no_profile_takes_the_profile_of_the_assembly_attribute()
    {
        var images = new Dictionary<string, byte[]>();
        Compile("App", """
            [assembly: GenerateProfile(Profiles.Boundary)]

            namespace App;

            public sealed class Box
            {
                [Range(1, 9)] public int Size { get; set; }
            }

            public static class Probe
            {
                public static string Run()
                {
                    using var scope = Generate.Scope(1);
                    var sizes = Generate.Many<Box>(40).Select(box => box.Size).Distinct().OrderBy(size => size);
                    using var typical = Generate.Scope(2, profile: Profiles.Typical);
                    var spread = Generate.Many<Box>(40).Select(box => box.Size).Distinct().Count();
                    return scope.Profile + "|" + string.Join(",", sizes) + "|" + (spread > 2);
                }
            }
            """, images);

        var context = new IsolatedLoadContext(images);
        try
        {
            var probe = context.LoadFromAssemblyName(new AssemblyName("App")).GetType("App.Probe", throwOnError: true)!;

            Assert.Equal("boundary|1,9|True", (string)probe.GetMethod("Run")!.Invoke(null, null)!);
            Assert.Equal("typical", Profiles.Default);
        }
        finally
        {
            context.Unload();
        }
    }

    [VerifyTest]
    public void VGD0018_reports_a_name_that_is_no_profile_and_the_registration_does_not_set_it()
    {
        var (harness, run) = Run("""
            [assembly: GenerateProfile("boundry")]

            namespace Shop;

            public sealed class Box
            {
                public int Size { get; set; }
            }

            public static class Tests
            {
                public static void Rough([Generate(Profile = "rough")] Box box) { }
                public static void Loud([Generate(Profile = "HOSTILE")] Box box) { }
                public static void Unset([Generate(Profile = null)] Box box) { }
                public static void Named([Generate(Profile = Profiles.Realistic)] Box box) { }
            }
            """);

        var diagnostics = harness.OutputCompilation
            .WithAnalyzers([new ProfileAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult()
            .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
            .ToList();

        Assert.Collection(
            diagnostics,
            diagnostic =>
            {
                Assert.Equal("VGD0018", diagnostic.Id);
                Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
                Assert.Equal("\"boundry\"", diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
                Assert.Equal("'boundry' is not a profile of generated data. The profiles are typical, boundary, realistic and hostile. The registration of the assembly does not set it.", diagnostic.GetMessage());
            },
            diagnostic =>
            {
                Assert.Equal("VGD0018", diagnostic.Id);
                Assert.Equal("\"rough\"", diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
                Assert.Equal("'rough' is not a profile of generated data. The profiles are typical, boundary, realistic and hostile. The test that takes the parameter fails with ArgumentException.", diagnostic.GetMessage());
            });
        Assert.DoesNotContain("Profiles.UseByDefault", Plans(run), StringComparison.Ordinal);
    }

    private static string Plans(GeneratorDriverRunResult run) =>
        run.Results.Single().GeneratedSources.Single().SourceText.ToString();

    private static (GeneratorDriverHarness Harness, GeneratorDriverRunResult Run) Run(string source)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)])
            .WithSource("Shop.cs", Usings + source);
        return (harness, harness.Run());
    }

    /// <summary>An assembly compiled from <paramref name="source"/> with the plans and the registration that the generator writes for it.</summary>
    private static void Compile(string name, string source, Dictionary<string, byte[]> images)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(Usings + source, path: name + ".cs")],
            [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver.Create(new PlanGenerator()).RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        Assert.Empty(diagnostics);
        using var image = new MemoryStream();
        var emitted = output.Emit(image);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        images[name] = image.ToArray();
    }

    /// <summary>
    /// Loads the compiled images by name and a copy of VerificationGlue.Data of its own, so the default profile that the
    /// registration sets stays out of the other specs of this process.
    /// </summary>
    private sealed class IsolatedLoadContext(Dictionary<string, byte[]> images) : AssemblyLoadContext(isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name is { } name && images.TryGetValue(name, out var image) ? LoadFromStream(new MemoryStream(image))
            : assemblyName.Name == typeof(Generate).Assembly.GetName().Name ? LoadFromAssemblyPath(typeof(Generate).Assembly.Location)
            : null;
    }
}
