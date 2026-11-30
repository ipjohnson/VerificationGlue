using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using MockSweep;
using VerificationGlue.Mocks.Generator;

namespace VerificationGlue.Mocks.Generator.Specs;

public class MockSupportSpecs
{
    // The interface as DependencyModules.Testing 1.8.0 declares it, so this project needs no DependencyModules reference.
    private const string TestingSource = """
        namespace DependencyModules.Testing.Attributes.Interfaces;

        public interface IMockSupportAttribute
        {
            object ProvideMock(System.Type type);
        }
        """;

    private const string UsesAttribute = """
        [assembly: VerificationGlue.Mocks.VerificationGlueMockSupport]

        public static class Uses
        {
            public static object Provide(System.Type type) =>
                ((DependencyModules.Testing.Attributes.Interfaces.IMockSupportAttribute)new VerificationGlue.Mocks.VerificationGlueMockSupportAttribute()).ProvideMock(type);
        }
        """;

    private static readonly Lazy<MetadataReference> Testing = new(() => Image("DependencyModules.Testing", TestingSource, []));

    [VerifyTest]
    public void Without_DependencyModules_Testing_no_attribute_is_written(CancellationToken cancellationToken)
    {
        var output = Generate("Tests", "public class C { }", [], cancellationToken);

        Assert.DoesNotContain(output.SyntaxTrees, IsMockSupport);
        Assert.Null(output.GetTypeByMetadataName(MockSupportEmitter.FullName));
    }

    [VerifyTest]
    public void With_DependencyModules_Testing_the_attribute_implements_IMockSupportAttribute(CancellationToken cancellationToken)
    {
        var output = Generate("Tests", UsesAttribute, [Testing.Value], cancellationToken);

        Assert.Empty(Warnings(output, cancellationToken));
        var attribute = output.GetTypeByMetadataName(MockSupportEmitter.FullName)!;
        Assert.Equal(Accessibility.Internal, attribute.DeclaredAccessibility);
        Assert.Contains(attribute.AllInterfaces, type => type.ToDisplayString() == MockSupportEmitter.IMockSupportAttribute);
        var usage = attribute.GetAttributes().Single(data => data.AttributeClass?.Name == "AttributeUsageAttribute");
        Assert.Equal(
            (int)(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method),
            (int)usage.ConstructorArguments[0].Value!);
    }

    [VerifyTest]
    public void A_project_that_sees_a_reference_s_attribute_through_InternalsVisibleTo_writes_none(CancellationToken cancellationToken)
    {
        var library = Library("[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"Tests\")]", cancellationToken);

        var output = Generate("Tests", UsesAttribute, [Testing.Value, library], cancellationToken);

        Assert.Empty(Warnings(output, cancellationToken));
        Assert.DoesNotContain(output.SyntaxTrees, IsMockSupport);
        Assert.Equal("Library", output.GetTypeByMetadataName(MockSupportEmitter.FullName)!.ContainingAssembly.Name);
    }

    [VerifyTest]
    public void A_project_that_cannot_see_a_reference_s_attribute_writes_its_own(CancellationToken cancellationToken)
    {
        var library = Library("", cancellationToken);

        var output = Generate("Tests", UsesAttribute, [Testing.Value, library], cancellationToken);

        Assert.Empty(Warnings(output, cancellationToken));
        Assert.Contains(output.SyntaxTrees, IsMockSupport);
    }

    private static IEnumerable<Diagnostic> Warnings(Compilation compilation, CancellationToken cancellationToken) =>
        compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning);

    private static bool IsMockSupport(SyntaxTree tree) => tree.FilePath.EndsWith(MockSupportEmitter.HintName, StringComparison.Ordinal);

    /// <summary>A project that references VerificationGlue.Mocks and DependencyModules.Testing, so its own attribute is generated.</summary>
    private static MetadataReference Library(string source, CancellationToken cancellationToken)
    {
        var output = Generate("Library", source, [Testing.Value], cancellationToken);
        Assert.Contains(output.SyntaxTrees, IsMockSupport);
        return Emit(output);
    }

    private static Compilation Generate(string name, string source, IEnumerable<MetadataReference> references, CancellationToken cancellationToken)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source, MockCompiler.ParseOptions, "Source.cs")],
            ShapeCase.FrameworkReferences.Append(MockCompiler.RuntimeReference).Concat(references),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        CSharpGeneratorDriver.Create([new MockGenerator().AsSourceGenerator()], parseOptions: MockCompiler.ParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, cancellationToken);
        return output;
    }

    private static MetadataReference Image(string name, string source, IEnumerable<MetadataReference> references) =>
        Emit(CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source, MockCompiler.ParseOptions)],
            ShapeCase.FrameworkReferences.Concat(references),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)));

    private static MetadataReference Emit(Compilation compilation)
    {
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        return MetadataReference.CreateFromImage(image.ToArray());
    }
}
