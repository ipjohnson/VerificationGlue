using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Generators.Testing;

namespace VerificationGlue.Data.Generator.Specs;

/// <summary>
/// "Languages" in docs/design/generated-data.md: the registration of an assembly puts each <c>[LanguagePack]</c> class
/// in <c>Locales</c>, an assembly that references it calls that registration, the plans read the data of the culture of
/// the value's scope, and VGD0017 reports a class that the registration cannot make. The runs use the made-up cultures
/// <c>qx</c> and <c>qx-AA</c>, because <c>Locales</c> is shared with every other spec of this process.
/// </summary>
public class LanguagePackSpecs
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using VerificationGlue.Data;

        """;

    [VerifyTest]
    public void An_assembly_with_only_a_pack_gets_a_registration_that_adds_it_after_its_references_and_plans()
    {
        var (harness, run) = Run("""
            namespace Shop;

            [LanguagePack("de")]
            public class GermanData : EnglishData
            {
            }

            [LanguagePack("de-AT")]
            internal sealed class AustrianData : GermanData
            {
            }
            """);

        var plans = Plans(run);

        Assert.Contains("[assembly: global::VerificationGlue.Data.GeneratedData(typeof(global::VerificationGlue.Data.Generated.GeneratedDataRegistration_HarnessInput))]", plans, StringComparison.Ordinal);
        Assert.Contains(
            "        {\n" +
            "            global::VerificationGlue.Data.Locales.Add(\"de-AT\", new global::Shop.AustrianData());\n" +
            "            global::VerificationGlue.Data.Locales.Add(\"de\", new global::Shop.GermanData());\n" +
            "        }\n",
            plans,
            StringComparison.Ordinal);
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void VGD0017_reports_each_pack_the_registration_cannot_make_with_the_reason_and_it_is_not_registered()
    {
        var (harness, run) = Run("""
            namespace Shop;

            [LanguagePack("aa")] public class Good : EnglishData { }
            [LanguagePack(" ")] public class Blank : EnglishData { }
            [LanguagePack("bb")] public class NotData { }
            [LanguagePack("cc")] public abstract class Abstract : EnglishData { }
            [LanguagePack("dd")] public class Open<T> : EnglishData { }
            public class Outer { [LanguagePack("ee")] private sealed class Hidden : EnglishData { } }
            [LanguagePack("ff")] public class NoDefault : EnglishData { public NoDefault(int size) { } }
            [LanguagePack("gg")] public class PrivateConstructor : EnglishData { private PrivateConstructor() { } }
            """);

        var diagnostics = harness.OutputCompilation
            .WithAnalyzers([new LanguagePackAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("VGD0017", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        });
        Assert.Equal(
            [
                "[LanguagePack] on 'Shop.Blank' is not a pack the registration can make: its culture is empty. The generator does not register it, so its culture gets English data.",
                "[LanguagePack] on 'Shop.NotData' is not a pack the registration can make: it does not derive from EnglishData. The generator does not register it, so its culture gets English data.",
                "[LanguagePack] on 'Shop.Abstract' is not a pack the registration can make: it is abstract. The generator does not register it, so its culture gets English data.",
                "[LanguagePack] on 'Shop.Open<T>' is not a pack the registration can make: it is generic. The generator does not register it, so its culture gets English data.",
                "[LanguagePack] on 'Shop.Outer.Hidden' is not a pack the registration can make: the registration of its assembly cannot name it, because it is private, protected or file-local. The generator does not register it, so its culture gets English data.",
                "[LanguagePack] on 'Shop.NoDefault' is not a pack the registration can make: it has no constructor without parameters that its assembly can call. The generator does not register it, so its culture gets English data.",
                "[LanguagePack] on 'Shop.PrivateConstructor' is not a pack the registration can make: it has no constructor without parameters that its assembly can call. The generator does not register it, so its culture gets English data.",
            ],
            [.. diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => diagnostic.GetMessage())]);
        var plans = Plans(run);
        Assert.Contains("global::VerificationGlue.Data.Locales.Add(\"aa\", new global::Shop.Good());\n        }\n", plans, StringComparison.Ordinal);
        Assert.Single(plans.Split("Locales.Add(").Skip(1));
        Assert.Empty(harness.OutputCompilationDiagnostics());
    }

    [VerifyTest]
    public void At_run_time_a_referenced_pack_gives_the_data_of_its_culture_falls_back_for_each_list_and_takes_provider_lists_on_top()
    {
        var images = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var pack = Library("Pack", """
            namespace Pack;

            [LanguagePack("qx")]
            public class QxData : EnglishData
            {
                private static readonly Dataset Names = new(["Qxname"]);
                private static readonly Dataset Words = new(["Qxword"]);

                protected override Dataset? FindList(string name) =>
                    name == Dataset.LastName ? Names : name == Dataset.PlaceWord ? Words : base.FindList(name);

                public override string JoinPlace(string root, string suffix) => root + "-" + suffix;
            }

            [LanguagePack("qx-AA")]
            public sealed class QxRegionData : QxData
            {
                private static readonly Dataset Names = new(["Regional"]);

                protected override Dataset? FindList(string name) => name == Dataset.LastName ? Names : base.FindList(name);
            }
            """, images);
        Library("App", """
            namespace App;

            public sealed class Person
            {
                public string LastName { get; set; } = "";
                public string City { get; set; } = "";
                public string Department { get; set; } = "";
            }

            public static class AppData
            {
                [GenerateFor(Dataset.PlaceSuffix, Culture = "qx")]
                public static readonly string[] Suffixes = ["burg"];
            }

            public static class Probe
            {
                public static string Run()
                {
                    var lines = new List<string>();
                    foreach (var culture in new[] { "qx", "qx-AA", "QX-aa-x", "qx-BB", "qy", "en" })
                    {
                        using (Generate.Scope(1, culture: culture))
                        {
                            var people = Generate.Many<Person>(40);
                            var names = string.Join(",", people.Select(person => person.LastName).Distinct().OrderBy(name => name, StringComparer.Ordinal).Take(2));
                            var joined = people.Any(person => person.City.EndsWith("-burg", StringComparison.Ordinal)) ? "joined" : "plain";
                            lines.Add(culture + ":" + names + ":" + joined + ":" + people.All(person => Locales.English.Departments.Contains(person.Department)));
                        }
                    }

                    return string.Join("|", lines);
                }
            }
            """, images, pack);

        var context = new ImageLoadContext(images);
        try
        {
            var probe = context.LoadFromAssemblyName(new AssemblyName("App")).GetType("App.Probe", throwOnError: true)!;
            var lines = ((string)probe.GetMethod("Run")!.Invoke(null, null)!).Split('|');

            Assert.Equal("qx:Qxname:joined:True", lines[0]);
            Assert.Equal("qx-AA:Regional:joined:True", lines[1]);
            Assert.Equal("QX-aa-x:Regional:joined:True", lines[2]);
            Assert.Equal("qx-BB:Qxname:joined:True", lines[3]);
            Assert.StartsWith("qy:", lines[4], StringComparison.Ordinal);
            Assert.DoesNotContain("Qxname", lines[4], StringComparison.Ordinal);
            Assert.EndsWith(":plain:True", lines[4], StringComparison.Ordinal);
            Assert.Equal(lines[4][3..], lines[5][3..]);
        }
        finally
        {
            context.Unload();
        }
    }

    private static string Plans(GeneratorDriverRunResult run) =>
        run.Results.Single().GeneratedSources.Single().SourceText.ToString();

    /// <summary>A library compiled from <paramref name="source"/> with the plans and the registration that the generator writes for it.</summary>
    private static MetadataReference Library(string name, string source, Dictionary<string, byte[]> images, params MetadataReference[] references)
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
        images[name] = image.ToArray();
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

    /// <summary>Loads the compiled images by name, and every other assembly, VerificationGlue.Data included, from the default context.</summary>
    private sealed class ImageLoadContext(Dictionary<string, byte[]> images) : AssemblyLoadContext(isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name is { } name && images.TryGetValue(name, out var image) ? LoadFromStream(new MemoryStream(image)) : null;
    }
}
