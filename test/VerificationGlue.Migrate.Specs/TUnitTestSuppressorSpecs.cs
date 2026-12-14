using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Migrate.Analyzers;

namespace VerificationGlue.Migrate.Specs;

/// <summary>
/// TUnitTestSuppressor suppresses TUnit0014 on a method with a VerificationGlue.Tests test attribute. The specs run
/// the analyzer of the TUnit.Core package that this project restores, against TUnit.Core's own attributes.
/// </summary>
public class TUnitTestSuppressorSpecs
{
    private const string Source = """
        using System.Threading.Tasks;
        using TUnit.Core;
        using VerificationGlue.Tests;

        namespace Shop;

        [System.AttributeUsage(System.AttributeTargets.Method)]
        public sealed class SmokeTestAttribute : System.Attribute, ITestAttribute
        {
        }

        public class CheckoutTests
        {
            [Test]
            public Task Still_on_TUnit() => Task.CompletedTask;

            [VerifyTest]
            public void Converted() { }

            [VerificationGlue.Tests.VerifyTest]
            public Task Converted_async() => Task.CompletedTask;

            [AllocationTest(0)]
            public void Allocates_nothing() { }

            [SmokeTest]
            public void Smoke() { }

            public void Helper() { }

            [System.Obsolete]
            public void Obsolete_helper() { }
        }
        """;

    [VerifyTest]
    public async Task TUnit_reports_TUnit0014_on_each_public_method_without_Test(CancellationToken cancellationToken)
    {
        var diagnostics = await Run(Source, withSuppressor: false, cancellationToken);

        Assert.Equal(
            [
                ("Allocates_nothing", null),
                ("Converted", null),
                ("Converted_async", null),
                ("Helper", null),
                ("Obsolete_helper", null),
                ("Smoke", null),
            ],
            diagnostics);
    }

    [VerifyTest]
    public async Task Suppresses_TUnit0014_on_a_method_with_VerifyTest_or_another_ITestAttribute(CancellationToken cancellationToken)
    {
        var diagnostics = await Run(Source, withSuppressor: true, cancellationToken);

        Assert.Equal(
            [("Allocates_nothing", "VGX0003"), ("Converted", "VGX0003"), ("Converted_async", "VGX0003"), ("Smoke", "VGX0003")],
            diagnostics.Where(diagnostic => diagnostic.SuppressedBy is not null));
    }

    [VerifyTest]
    public async Task Leaves_TUnit0014_on_a_public_method_without_a_test_attribute(CancellationToken cancellationToken)
    {
        var diagnostics = await Run(Source, withSuppressor: true, cancellationToken);

        Assert.Equal(
            [("Helper", null), ("Obsolete_helper", null)],
            diagnostics.Where(diagnostic => diagnostic.SuppressedBy is null));
    }

    [VerifyTest]
    public async Task Leaves_TUnit0014_on_a_method_whose_VerifyTest_is_not_VerificationGlues(CancellationToken cancellationToken)
    {
        const string source = """
            using System.Threading.Tasks;
            using TUnit.Core;

            namespace Shop;

            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class VerifyTestAttribute : System.Attribute
            {
            }

            public class CheckoutTests
            {
                [Test]
                public Task Still_on_TUnit() => Task.CompletedTask;

                [VerifyTest]
                public void Converted() { }
            }
            """;

        var diagnostics = await Run(source, withSuppressor: true, cancellationToken);

        Assert.Equal([("Converted", null)], diagnostics);
    }

    /// <summary>
    /// The method of each TUnit0014 that TUnit's analyzer reports for the source, in order of name, and the ID of the
    /// suppression that suppresses it, after checking that the source compiles.
    /// </summary>
    private static async Task<IReadOnlyList<(string Method, string? SuppressedBy)>> Run(string source, bool withSuppressor, CancellationToken cancellationToken)
    {
        var compilation = CSharpCompilation.Create(
            "Tests",
            [CSharpSyntaxTree.ParseText(source, MigrateHarness.ParseOptions, cancellationToken: cancellationToken)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        Assert.Empty(compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()));

        DiagnosticAnalyzer[] analyzers = withSuppressor ? [.. TUnitAnalyzers.Value, new TUnitTestSuppressor()] : [.. TUnitAnalyzers.Value];
        var options = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([]),
            onAnalyzerException: null,
            concurrentAnalysis: true,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: true);
        var diagnostics = await compilation.WithAnalyzers([.. analyzers], options).GetAnalyzerDiagnosticsAsync(cancellationToken);
        return
        [
            .. diagnostics
                .Where(diagnostic => diagnostic.Id == "TUnit0014")
                .Select(diagnostic => (
                    MethodName(diagnostic),
                    diagnostic.GetSuppressionInfo(compilation)?.ProgrammaticSuppressions.Single().Descriptor.Id))
                .OrderBy(diagnostic => diagnostic.Item1, StringComparer.Ordinal),
        ];
    }

    private static string MethodName(Diagnostic diagnostic) =>
        diagnostic.Location.SourceTree!.GetRoot().FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<MethodDeclarationSyntax>()!.Identifier.Text;

    private static string PackagePath(string key) =>
        typeof(TUnitTestSuppressorSpecs).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == key).Value!;

    private static IReadOnlyList<MetadataReference> References { get; } =
    [
        .. MigrateHarness.References,
        MetadataReference.CreateFromFile(typeof(VerifyTestAttribute).Assembly.Location),
        MetadataReference.CreateFromFile(PackagePath("TUnit.Core")),
    ];

    /// <summary>The analyzers of TUnit.Analyzers that report TUnit0014.</summary>
    private static readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> TUnitAnalyzers = new(() =>
    {
        Type?[] types;
        try
        {
            types = Assembly.LoadFrom(PackagePath("TUnit.Analyzers")).GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            types = exception.Types;
        }

        var analyzers = types
            .Where(type => type is { IsAbstract: false } && typeof(DiagnosticAnalyzer).IsAssignableFrom(type) && type.GetCustomAttributes(typeof(DiagnosticAnalyzerAttribute), false).Length > 0)
            .Select(type => (DiagnosticAnalyzer)Activator.CreateInstance(type!)!)
            .Where(analyzer => analyzer.SupportedDiagnostics.Any(descriptor => descriptor.Id == "TUnit0014"))
            .ToImmutableArray();
        Assert.NotEmpty(analyzers);
        return analyzers;
    });
}
