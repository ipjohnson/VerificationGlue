using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Mocks.Generator;
using VerificationGlue.Tests.Generator;

namespace VerificationGlue.Tests.DependencyInjection.Generator.Specs;

/// <summary>
/// DependencyModules' generator and VerificationGlue's generators and analyzers run on one test project,
/// whose test file imports both DependencyModules.Testing.Attributes and VerificationGlue.Mocks. Each
/// <c>[Mock]</c> problem has one report, from one of them, whichever <c>MockAttribute</c> the parameter carries.
/// </summary>
public class MockDiagnosticAgreementSpecs
{
    private const string Declarations = """
        namespace Shop
        {
            public interface IClock { DateTime Now { get; } }

            public sealed class SystemClock : IClock { public DateTime Now => DateTime.UtcNow; }

            public sealed class Receipt { }
        }
        """;

    /// <summary>The alias that VerificationGlue.Tests.targets adds.</summary>
    private const string Alias = "global using MockAttribute = VerificationGlue.Mocks.MockAttribute;";

    private static readonly MetadataReference DependencyModulesTesting =
        MetadataReference.CreateFromFile(typeof(DependencyModules.Testing.Attributes.MockAttribute).Assembly.Location);

    private static readonly Lazy<ISourceGenerator[]> DependencyModulesGenerators = new(LoadDependencyModulesGenerators);

    [VerifyTest]
    public void Without_the_alias_Mock_is_CS0104()
    {
        var diagnostics = Run("public partial class OrderTests { [VerifyTest] public void Stamps([Mock] Shop.IClock clock) { } }", alias: false);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "CS0104");
    }

    /// <summary>The case that <c>VerificationGlueMockAlias=false</c> is for.</summary>
    [VerifyTest]
    public void A_file_with_its_own_MockAttribute_alias_is_CS1537_beside_the_global_alias()
    {
        var diagnostics = Run("""
            using MockAttribute = DependencyModules.Testing.Attributes.MockAttribute;

            public partial class OrderTests { [VerifyTest] public void Stamps([Mock] Shop.IClock clock) { } }
            """);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "CS1537");
    }

    [VerifyTest]
    [Row("Mock")]
    [Row("DependencyModules.Testing.Attributes.Mock")]
    [Row("VerificationGlue.Mocks.Mock")]
    public void A_mock_parameter_alone_has_no_diagnostic(string attribute)
    {
        Assert.Empty(Run($$"""
            public partial class OrderTests
            {
                [VerifyTest]
                public void Stamps([{{attribute}}] Shop.IClock clock) { }
            }
            """));
    }

    [VerifyTest]
    [Row("Mock")]
    [Row("DependencyModules.Testing.Attributes.Mock")]
    [Row("VerificationGlue.Mocks.Mock")]
    public void A_mock_and_a_test_export_of_one_service_is_DM0021_and_nothing_else(string attribute)
    {
        var diagnostics = Run($$"""
            public partial class OrderTests
            {
                [VerifyTest]
                [TestExport(typeof(Shop.IClock), Implementation = typeof(Shop.SystemClock))]
                public void Stamps([{{attribute}}] Shop.IClock clock) { }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("DM0021", diagnostic.Id);
        Assert.StartsWith("'Stamps' carries [TestExport] for 'IClock'", diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    [VerifyTest]
    [Row("Mock")]
    [Row("DependencyModules.Testing.Attributes.Mock")]
    public void A_keyed_mock_beside_the_export_has_no_diagnostic(string attribute)
    {
        Assert.Empty(Run($$"""
            public partial class OrderTests
            {
                [VerifyTest]
                [TestExport(typeof(Shop.IClock), Implementation = typeof(Shop.SystemClock))]
                public void Stamps([{{attribute}}, FromKeyedServices("fast")] Shop.IClock clock) { }
            }
            """));
    }

    [VerifyTest]
    [Row("Mock")]
    [Row("DependencyModules.Testing.Attributes.Mock")]
    [Row("VerificationGlue.Mocks.Mock")]
    public void A_type_that_cannot_be_mocked_is_VGM0001_and_nothing_else(string attribute)
    {
        var diagnostics = Run($$"""
            public partial class OrderTests
            {
                [VerifyTest]
                public void Prints([{{attribute}}] Shop.Receipt receipt) { }
            }
            """);

        Assert.Equal("VGM0001", Assert.Single(diagnostics).Id);
    }

    /// <summary>
    /// The diagnostics of DependencyModules' generators, VerificationGlue's test and mock generators, their
    /// analyzers, and the compiler's errors and warnings on the generated compilation.
    /// </summary>
    private static ImmutableArray<Diagnostic> Run(string source, bool alias = true)
    {
        var compilation = GeneratorHarness.Compilation(
                GeneratorHarness.Usings + "using DependencyModules.Testing.Attributes;\n" + source,
                Declarations,
                GeneratorHarness.DependencyModulesRuntime,
                DependencyModulesTesting);
        if (alias)
        {
            compilation = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(Alias, GeneratorHarness.ParseOptions, "/repo/Tests/GlobalUsings.cs"));
        }

        var driver = CSharpGeneratorDriver.Create(
                [.. DependencyModulesGenerators.Value, new TestGenerator().AsSourceGenerator(), new MockGenerator().AsSourceGenerator()],
                parseOptions: GeneratorHarness.ParseOptions,
                optionsProvider: GeneratorHarness.TierTwo)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, CancellationToken.None);

        var analyzers = output
            .WithAnalyzers([new TestAnalyzer(), new MockAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        return
        [
            .. driver.GetRunResult().Diagnostics,
            .. output.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning),
            .. analyzers,
        ];
    }

    private static ISourceGenerator[] LoadDependencyModulesGenerators()
    {
        var path = typeof(MockDiagnosticAgreementSpecs).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "DependencyModules.SourceGenerator")
            .Value!;

        var generators = Assembly.LoadFrom(path)
            .GetTypes()
            .Where(type => type.GetCustomAttribute<GeneratorAttribute>() is not null)
            .Select(type => Activator.CreateInstance(type) switch
            {
                IIncrementalGenerator generator => generator.AsSourceGenerator(),
                ISourceGenerator generator => generator,
                _ => throw new InvalidOperationException($"{type} is not a generator."),
            })
            .ToArray();
        Assert.NotEmpty(generators);
        return generators;
    }
}
