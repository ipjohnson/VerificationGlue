using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

/// <summary>
/// "Loading across assemblies" in docs/design/generated-data.md: each assembly with plans gets
/// <c>[assembly: GeneratedData]</c> and a <c>Register()</c> that registers each reference first, once, and then its own
/// plans, so the nearest plan wins, and a parent writes its own plan for a type that two sibling references plan.
/// The libraries are compiled with the generator and the consumer runs in a collectible load context.
/// </summary>
public class RegistrationSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using VerificationGlue.Data;

        """;

    private const string Common = """
        namespace Common;

        public sealed class Address
        {
            public string Street { get; set; } = "";
        }

        public sealed class Product
        {
            public string Name { get; set; } = "";
        }
        """;

    /// <summary>A library whose plan of <c>Address</c> gives the street <paramref name="street"/>.</summary>
    private static string Sibling(string name, string street) => $$"""
        namespace {{name}};

        internal static class Streets
        {
            [GenerateFor("Street")]
            public static string Street(GenerateContext c) => "{{street}}";

            [GenerateFor("Name")]
            public static string Name(GenerateContext c) => "{{name}} product";
        }

        public static class Shelf
        {
            public static Common.Address Address() => Generate.A<Common.Address>();

            public static Common.Product Product() => Generate.A<Common.Product>();

            public static int Touch() => 1;
        }
        """;

    [VerifyTest]
    public void The_registration_calls_each_reference_first_and_lists_the_planned_types()
    {
        var common = Compile("Common", Common);
        var catalog = Library("Catalog", Sibling("Catalog", "1 Catalog Street"), common);
        var (harness, run) = Run("""
            namespace Shop;

            public static class Calls
            {
                public static Common.Product Make() => Generate.A<Common.Product>();
            }
            """, ("Common", common), ("Catalog", catalog));

        var plans = Plans(run);

        Assert.Contains("[assembly: global::VerificationGlue.Data.GeneratedData(typeof(global::VerificationGlue.Data.Generated.GeneratedDataRegistration_HarnessInput), typeof(global::Common.Product))]", plans, StringComparison.Ordinal);
        Assert.Contains(
            "        static GeneratedDataRegistration_HarnessInput()\n" +
            "        {\n" +
            "            global::VerificationGlue.Data.Generated.GeneratedDataRegistration_Catalog.Register();\n" +
            "            Plans<global::Common.Product>.Instance = Common_Product_Plan.Instance;\n" +
            "        }\n",
            plans,
            StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void An_assembly_with_no_plans_of_its_own_registers_its_references()
    {
        var common = Compile("Common", Common);
        var catalog = Library("Catalog", Sibling("Catalog", "1 Catalog Street"), common);
        var (harness, run) = Run("""
            namespace Shop;

            public static class Helpers
            {
                public static T Some<T>() => Generate.A<T>();
            }
            """, ("Common", common), ("Catalog", catalog));

        var plans = Plans(run);

        Assert.Contains("[assembly: global::VerificationGlue.Data.GeneratedData(typeof(global::VerificationGlue.Data.Generated.GeneratedDataRegistration_HarnessInput))]", plans, StringComparison.Ordinal);
        Assert.Contains("            global::VerificationGlue.Data.Generated.GeneratedDataRegistration_Catalog.Register();\n        }\n", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("_Plan", plans, StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_parent_writes_its_own_plan_for_a_type_that_two_sibling_references_plan()
    {
        var common = Compile("Common", Common);
        var catalog = Library("Catalog", Sibling("Catalog", "1 Catalog Street"), common);
        var billing = Library("Billing", Sibling("Billing", "2 Billing Street"), common);
        var (harness, run) = Run("""
            namespace Shop;

            public static class Helpers
            {
                public static T Some<T>() => Generate.A<T>();
            }
            """, ("Common", common), ("Catalog", catalog), ("Billing", billing));

        var plans = Plans(run);

        Assert.Contains(
            "            global::VerificationGlue.Data.Generated.GeneratedDataRegistration_Billing.Register();\n" +
            "            global::VerificationGlue.Data.Generated.GeneratedDataRegistration_Catalog.Register();\n" +
            "            Plans<global::Common.Address>.Instance = Common_Address_Plan.Instance;\n" +
            "            Plans<global::Common.Product>.Instance = Common_Product_Plan.Instance;\n",
            plans,
            StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void A_library_that_references_the_other_is_nearer_so_the_parent_writes_no_plan_of_its_own()
    {
        var common = Compile("Common", Common);
        var catalog = Library("Catalog", Sibling("Catalog", "1 Catalog Street"), common);
        var billing = Library("Billing", Sibling("Billing", "2 Billing Street") + "\npublic static class Uses { public static int Shelf() => Catalog.Shelf.Touch(); }", common, catalog);
        var (harness, run) = Run("""
            namespace Shop;

            public static class Helpers
            {
                public static T Some<T>() => Generate.A<T>();
            }
            """, ("Common", common), ("Catalog", catalog), ("Billing", billing));

        var plans = Plans(run);

        Assert.DoesNotContain("_Plan", plans, StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void At_run_time_the_nearest_plan_wins_each_registration_runs_once_and_the_parents_plan_settles_a_conflict()
    {
        var images = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var common = Compile("Common", Common, images);
        var catalog = Library("Catalog", Sibling("Catalog", "1 Catalog Street"), images, common);
        var billing = Library("Billing", Sibling("Billing", "2 Billing Street"), images, common);
        Library("App", """
            namespace App;

            public static class AppData
            {
                [GenerateFor("Street")]
                public static string Street(GenerateContext c) => "3 App Street";

                [GenerateFor("Name")]
                public static string Name(GenerateContext c) => "App product";
            }

            public static class Probe
            {
                public static string Run()
                {
                    var values = new List<string>();
                    using (Generate.Scope(1))
                    {
                        values.Add(Some<Common.Address>().Street);
                        values.Add(Generate.A<Common.Product>().Name);
                        values.Add(Catalog.Shelf.Touch().ToString() + Billing.Shelf.Touch().ToString());
                        values.Add(Catalog.Shelf.Product().Name);
                        global::VerificationGlue.Data.Generated.GeneratedDataRegistration_Catalog.Register();
                        values.Add(Some<Common.Product>().Name);
                        values.Add(Catalog.Shelf.Address().Street);
                    }

                    return string.Join("|", values);
                }

                private static T Some<T>() => Generate.A<T>();
            }
            """, images, common, catalog, billing);

        var context = new ImageLoadContext(images);
        try
        {
            var probe = context.LoadFromAssemblyName(new AssemblyName("App")).GetType("App.Probe", throwOnError: true)!;
            var result = (string)probe.GetMethod("Run")!.Invoke(null, null)!;

            Assert.Equal("3 App Street|App product|11|App product|App product|3 App Street", result);
        }
        finally
        {
            context.Unload();
        }
    }

    private static string Plans(GeneratorDriverRunResult run) =>
        run.Results.Single().GeneratedSources.Single().SourceText.ToString();

    private static MetadataReference Compile(string name, string source, Dictionary<string, byte[]>? images = null) =>
        Emit(CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(source)], PlatformReferences.All, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)), images);

    private static MetadataReference Library(string name, string source, params MetadataReference[] references) =>
        Library(name, source, null, references);

    /// <summary>A library compiled from <paramref name="source"/> with the plans and the registration that the generator writes for it.</summary>
    private static MetadataReference Library(string name, string source, Dictionary<string, byte[]>? images, params MetadataReference[] references)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(Usings + source, path: name + ".cs")],
            [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location), .. references],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver.Create(new PlanGenerator()).RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        Assert.Empty(diagnostics);
        return Emit(output, images);
    }

    private static MetadataReference Emit(Compilation compilation, Dictionary<string, byte[]>? images)
    {
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        if (images is not null)
        {
            images[compilation.AssemblyName!] = image.ToArray();
        }

        return MetadataReference.CreateFromImage(image.ToArray());
    }

    private static (GeneratorDriverHarness Harness, GeneratorDriverRunResult Run) Run(string source, params (string Name, MetadataReference Reference)[] references)
    {
        var harness = new GeneratorDriverHarness(
                new PlanGenerator(),
                [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(Generate).Assembly.Location)])
            .WithSource("Shop.cs", Usings + source);
        foreach (var (name, reference) in references)
        {
            harness.WithReference(name, reference);
        }

        return (harness, harness.Run());
    }

    /// <summary>Loads the compiled images by name, and every other assembly, VerificationGlue.Data included, from the default context.</summary>
    private sealed class ImageLoadContext(Dictionary<string, byte[]> images) : AssemblyLoadContext(isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name is { } name && images.TryGetValue(name, out var image) ? LoadFromStream(new MemoryStream(image)) : null;
    }
}
