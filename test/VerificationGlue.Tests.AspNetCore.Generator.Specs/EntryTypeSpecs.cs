using VerificationGlue.Generators.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Tests.AspNetCore.Generator.Specs;

/// <summary>
/// The entry type for each shape in <see cref="Shapes"/>. A build compiles the test project against the
/// app's reference assembly, and the IDE can see the full assembly; for an async shape the two hold
/// different entry point methods. Both entry types call the app when it runs.
/// docs/guide/generated/web-app-entry.md shows the snapshots.
/// Each app records its arguments in <see cref="AppContext"/> under its own name, and both row methods
/// run the same shapes, so the tests of this class hold one resource key and never overlap.
/// </summary>
[Resource("AppContext shape data")]
public class EntryTypeSpecs
{
    /// <summary>An app with a public <c>Program</c>, as a .NET 10 web project has, and a public type in a namespace.</summary>
    private static readonly Shape ShopApi = new(
        "ShopApi",
        0,
        [
            "const string Name = \"ShopApi\"; System.AppContext.SetData(Name, string.Join(\" \", args));",
            "public partial class Program;",
            "namespace ShopApi; public sealed class OrderService;",
        ]);

    public static IEnumerable<string> Names => Shapes.Names;

    [VerifyTest]
    [RowSource(nameof(Names))]
    public void Entry_type_from_the_reference_assembly(string name)
    {
        var shape = Shapes.Get(name);

        var source = GenerateAndRun(shape, shape.Reference);

        Snapshot.Match(typeof(EntryTypeSpecs), "Entry_type_for_" + name, source);
    }

    [VerifyTest]
    [RowSource(nameof(Names))]
    public void Entry_type_from_the_full_assembly(string name)
    {
        var shape = Shapes.Get(name);

        GenerateAndRun(shape, shape.Full);
    }

    /// <summary>
    /// The entry type for a compilation without <c>UnsafeAccessorType</c>, such as one for .NET 8. The
    /// specs run on .NET 10, which has the attribute, so they call the emitter for this form.
    /// </summary>
    [VerifyTest]
    [RowSource(nameof(Names))]
    public void Entry_type_without_UnsafeAccessorType(string name)
    {
        var shape = Shapes.Get(name);

        var fromReference = EmitWithoutUnsafeAccessorTypeAndRun(shape, shape.Reference);
        EmitWithoutUnsafeAccessorTypeAndRun(shape, shape.Full);

        Snapshot.Match(typeof(EntryTypeSpecs), "Entry_type_without_UnsafeAccessorType_for_" + name, fromReference);
    }

    /// <summary>
    /// A type the app declares and <c>[WebAppEntry]</c> alone name the same app as its assembly name.
    /// The test project also references a class library, which <c>[WebAppEntry]</c> alone does not pick.
    /// </summary>
    [VerifyTest]
    [Row("[WebAppEntry<Program>]")]
    [Row("[WebAppEntry<ShopApi.OrderService>]")]
    [Row("[WebAppEntry]")]
    public void Each_way_to_name_the_app_writes_the_same_entry_type(string attribute)
    {
        var byName = GenerateAndRun(ShopApi, "[WebAppEntry(\"ShopApi\")]", ShopApiReferences());

        var source = GenerateAndRun(ShopApi, attribute, ShopApiReferences());

        Assert.Equal(byName, source);
    }

    [VerifyTest]
    public void Entry_type_in_the_global_namespace()
    {
        var shape = Shapes.Get("VoidApp");

        var (run, _) = GeneratorHarness.Run(
            """[VerificationGlue.Tests.AspNetCore.WebAppEntry("VoidApp")] public sealed partial class VoidAppEntry;""",
            MetadataReference.CreateFromImage(shape.Reference));

        var generated = Assert.Single(run.GeneratedTrees);
        Assert.EndsWith("VoidAppEntry.WebAppEntry.g.cs", generated.FilePath);
        Assert.DoesNotContain("namespace", generated.ToString());
        Assert.Empty(run.Diagnostics);
    }

    /// <summary>
    /// Generates the entry type of <paramref name="shape"/> from <paramref name="appImage"/>, compiles it,
    /// calls its Run with the app's full assembly loaded, and returns the generated source.
    /// </summary>
    private static string GenerateAndRun(Shape shape, byte[] appImage) =>
        GenerateAndRun(shape, $"[WebAppEntry(\"{shape.Name}\")]", MetadataReference.CreateFromImage(appImage));

    /// <summary>Generates the entry type of <paramref name="shape"/> for a class marked <paramref name="attribute"/>, compiles it and calls its Run.</summary>
    private static string GenerateAndRun(Shape shape, string attribute, params MetadataReference[] references)
    {
        var (run, output) = GeneratorHarness.Run(
            $$"""
            namespace Specs;

            using VerificationGlue.Tests.AspNetCore;

            {{attribute}}
            public sealed partial class {{shape.Name}}Entry;
            """,
            references);
        Assert.Empty(run.Diagnostics);
        RunEntry(shape, output);
        return Assert.Single(run.GeneratedTrees).ToString();
    }

    private static string EmitWithoutUnsafeAccessorTypeAndRun(Shape shape, byte[] appImage)
    {
        var reference = MetadataReference.CreateFromImage(appImage);
        var app = EntryPointReader.Read(shape.Name, reference);
        Assert.True(app.EntryPoint is not null, app.Problem);
        var location = LocationModel.From(Location.None);
        var source = EntryEmitter.Emit(new EntryClassModel("Specs", shape.Name + "Entry", shape.Name, null, location, location), app.EntryPoint!, hasUnsafeAccessorType: false);

        Assert.DoesNotContain("UnsafeAccessor", source, StringComparison.Ordinal);
        var compilation = GeneratorHarness.Compilation(
                $$"""
                namespace Specs;

                [VerificationGlue.Tests.AspNetCore.WebAppEntry("{{shape.Name}}")]
                public sealed partial class {{shape.Name}}Entry;
                """,
                reference)
            .AddSyntaxTrees(CSharpSyntaxTree.ParseText(source, path: "Entry.g.cs"));
        RunEntry(shape, compilation);
        return source;
    }

    private static MetadataReference[] ShopApiReferences() =>
    [
        MetadataReference.CreateFromImage(ShopApi.Reference),
        MetadataReference.CreateFromImage(Shape.Compile("ShopApi.Contracts", ["namespace ShopApi.Contracts; public sealed record CreateOrder(int Quantity);"], OutputKind.DynamicallyLinkedLibrary).Reference),
    ];

    /// <summary>Compiles <paramref name="output"/> and calls the entry type's Run with the app's full assembly loaded.</summary>
    private static void RunEntry(Shape shape, Compilation output)
    {
        var errors = output.GetDiagnostics(CancellationToken.None).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));

        var context = new ShapeLoadContext(new() { [shape.Name] = shape.Full });
        try
        {
            var entry = context.LoadFromStream(new MemoryStream(GeneratorHarness.Emit(output))).GetType("Specs." + shape.Name + "Entry", throwOnError: true)!;
            AppContext.SetData(shape.Name, null);

            var applicationName = entry.GetProperty("ApplicationName")!.GetValue(null);
            var exitCode = entry.GetMethod("Run")!.Invoke(null, [new[] { "--applicationName=" + shape.Name, "--a=1" }]);

            Assert.Equal(shape.Name, applicationName);
            Assert.Equal(shape.ExpectedRun, exitCode);
            Assert.Equal($"--applicationName={shape.Name} --a=1", AppContext.GetData(shape.Name));
        }
        finally
        {
            context.Unload();
        }
    }
}
