using System.Collections.Immutable;
using VerificationGlue.Generators.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>VGT0012: a VerificationGlue <c>[Mock]</c> on a parameter that the runner does not supply.</summary>
public class UnreadMockSpecs
{
    private const string GlobalAlias = "global using MockAttribute = VerificationGlue.Mocks.MockAttribute;";

    private const string DependencyModulesHint =
        ". DependencyModules.Testing.Attributes.MockAttribute is the likely intent. The global alias binds the bare [Mock], so add 'using DependencyModulesMock = DependencyModules.Testing.Attributes.MockAttribute;' and write [DependencyModulesMock]";

    [VerifyTest]
    [Row("public static IClock Resolve([Mock] IClock clock) => clock;", "OrderTests.Resolve(IClock)")]
    [Row("public void Arrange(int count, [Mock] IClock clock) { }", "OrderTests.Arrange(int, IClock)")]
    [Row("public class Helper { public Helper([Mock] IClock clock) { } }", "OrderTests.Helper.Helper(IClock)")]
    public async Task A_bare_mock_on_a_parameter_the_runner_does_not_supply_reports_VGT0012(string member, string owner)
    {
        var diagnostics = await Analyze(Source(member), DependencyModulesSpecs.References);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0012", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/VGT0012.md", diagnostic.Descriptor.HelpLinkUri);
        Assert.Equal("Mock", diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
        Assert.Equal(
            $"The [Mock] on the parameter 'clock' of '{owner}' is VerificationGlue.Mocks.MockAttribute, and the runner supplies only the parameters of a [VerifyTest] method and of its class's constructor, so VerificationGlue.Tests does not read it{DependencyModulesHint}",
            diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task Without_DependencyModules_Testing_the_message_does_not_name_its_attribute()
    {
        var diagnostics = await Analyze(Source("public static IClock Resolve([Mock] IClock clock) => clock;"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0012", diagnostic.Id);
        Assert.Equal(
            "The [Mock] on the parameter 'clock' of 'OrderTests.Resolve(IClock)' is VerificationGlue.Mocks.MockAttribute, and the runner supplies only the parameters of a [VerifyTest] method and of its class's constructor, so VerificationGlue.Tests does not read it. Remove the [Mock], or take the mock as a parameter of the test",
            diagnostic.GetMessage());
    }

    [VerifyTest]
    public async Task A_written_out_VerificationGlue_mock_reports_VGT0012()
    {
        var diagnostics = await Analyze(Source("public static IClock Resolve([VerificationGlue.Mocks.Mock] IClock clock) => clock;"), DependencyModulesSpecs.References);

        Assert.Equal("VGT0012", Assert.Single(diagnostics).Id);
    }

    [VerifyTest]
    [Row("public OrderTests([Mock] IClock clock) { }")]
    [Row("public OrderTests() { } public OrderTests(int count, [Mock] IClock clock) { }")]
    [Row("[VerifyTest] public void Uses_a_mock([Mock] IClock clock) { }")]
    [Row("public class MemoryOrderTests : OrderTests { public MemoryOrderTests([Mock] IClock clock) { } }")]
    [Row("public static IClock Resolve([DependencyModules.Testing.Attributes.Mock] IClock clock) => clock;")]
    [Row("public static IClock Resolve([DependencyModulesMock] IClock clock) => clock;")]
    public async Task A_mock_the_runner_supplies_or_a_DependencyModules_mock_reports_nothing(string member)
    {
        var diagnostics = await Analyze(Source(member), DependencyModulesSpecs.References);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public async Task A_partial_method_reports_each_mock_once()
    {
        var diagnostics = await Analyze(Source("""
            public static partial IClock Resolve([Mock] IClock clock);
            public static partial IClock Resolve(IClock clock) => clock;
            """));

        Assert.Equal("VGT0012", Assert.Single(diagnostics).Id);
    }

    [VerifyTest]
    public async Task Without_VerificationGlue_Tests_a_mock_reports_nothing()
    {
        var compilation = CSharpCompilation.Create(
            "SpecsInput",
            [CSharpSyntaxTree.ParseText(GlobalAlias + """

                namespace Shop;

                public interface IClock { System.DateTime Now { get; } }

                public static class Helpers
                {
                    public static IClock Resolve([Mock] IClock clock) => clock;
                }
                """)],
            [.. PlatformReferences.All, MetadataReference.CreateFromFile(typeof(VerificationGlue.Mocks.Mock).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        Assert.Empty(await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(CancellationToken.None));
    }

    private static string Source(string members) => $$"""
        {{GlobalAlias}}
        using DependencyModulesMock = DependencyModules.Testing.Attributes.MockAttribute;
        using VerificationGlue.Tests;

        namespace Shop;

        public interface IClock { DateTime Now { get; } }

        public partial class OrderTests
        {
            [VerifyTest]
            public void Plain() { }

            {{members}}
        }
        """;

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string source, params MetadataReference[] references)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)], references);
        return await compilation.WithAnalyzers([new TestAnalyzer()]).GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }
}
