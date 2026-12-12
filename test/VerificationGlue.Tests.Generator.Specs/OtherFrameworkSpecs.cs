using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// VGT0023 reports a method with a test attribute of xunit, NUnit, MSTest or TUnit and no <c>[VerifyTest]</c>, because
/// VerificationGlue.Tests does not run it. The attribute types are stubs with the frameworks' metadata names.
/// </summary>
public class OtherFrameworkSpecs
{
    private const string Frameworks = """
        namespace Xunit
        {
            public class FactAttribute : System.Attribute { }
            public class TheoryAttribute : FactAttribute { }
        }

        namespace NUnit.Framework
        {
            public class TestAttribute : System.Attribute { }
            public class TestCaseAttribute : System.Attribute { public TestCaseAttribute(params object[] arguments) { } }
            public class TestCaseSourceAttribute : System.Attribute { public TestCaseSourceAttribute(string sourceName) { } }
            public class TheoryAttribute : System.Attribute { }
        }

        namespace Microsoft.VisualStudio.TestTools.UnitTesting
        {
            public class TestMethodAttribute : System.Attribute { }
            public class DataTestMethodAttribute : TestMethodAttribute { }
        }

        namespace TUnit.Core
        {
            public class TestAttribute : System.Attribute { }
        }

        namespace Shop
        {
            public sealed class SlowFactAttribute : Xunit.FactAttribute { }
        }
        """;

    [VerifyTest]
    [Row("[Xunit.Fact]", "xunit", "Xunit.FactAttribute", "Fact")]
    [Row("[Xunit.Theory]", "xunit", "Xunit.TheoryAttribute", "Theory")]
    [Row("[SlowFact]", "xunit", "Xunit.FactAttribute", "SlowFact")]
    [Row("[NUnit.Framework.Test]", "NUnit", "NUnit.Framework.TestAttribute", "Test")]
    [Row("[NUnit.Framework.TestCase(3)]", "NUnit", "NUnit.Framework.TestCaseAttribute", "TestCase")]
    [Row("[NUnit.Framework.TestCaseSource(\"Cases\")]", "NUnit", "NUnit.Framework.TestCaseSourceAttribute", "TestCaseSource")]
    [Row("[NUnit.Framework.Theory]", "NUnit", "NUnit.Framework.TheoryAttribute", "Theory")]
    [Row("[NUnit.Framework.Test, NUnit.Framework.TestCase(3)]", "NUnit", "NUnit.Framework.TestAttribute", "Test")]
    [Row("[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]", "MSTest", "Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute", "TestMethod")]
    [Row("[Microsoft.VisualStudio.TestTools.UnitTesting.DataTestMethod]", "MSTest", "Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute", "DataTestMethod")]
    [Row("[TUnit.Core.Test]", "TUnit", "TUnit.Core.TestAttribute", "Test")]
    public async Task A_method_with_a_test_attribute_of_another_framework_reports_VGT0023(string attributes, string framework, string attribute, string written)
    {
        var diagnostics = await Analyze(Test(attributes) + Frameworks);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0023", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(framework, diagnostic.Properties["Framework"]);
        Assert.Equal(attribute, diagnostic.Properties["Attribute"]);
        Assert.Equal(
            $"'Totals' has the {framework} attribute [{written}] and no [VerifyTest]. VerificationGlue.Tests does not run it. Write the test with [VerifyTest].",
            diagnostic.GetMessage());
        Assert.Equal("Totals", Text(diagnostic.Location));
        Assert.StartsWith(attributes.TrimStart('[').Split(',', '(', ']')[0], Text(Assert.Single(diagnostic.AdditionalLocations)));
    }

    [VerifyTest]
    [Row("[Xunit.Fact]")]
    [Row("[NUnit.Framework.Test]")]
    [Row("[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]")]
    [Row("[TUnit.Core.Test]")]
    public async Task A_method_that_also_has_VerifyTest_reports_nothing(string attributes)
    {
        var diagnostics = await Analyze(Test(attributes + "\n[VerifyTest]") + Frameworks);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public async Task A_project_without_the_framework_attributes_registers_no_action()
    {
        const string source = """
            using VerificationGlue.Tests;

            namespace Shop;

            public class FactAttribute : System.Attribute { }

            public class OrderTests
            {
                [Fact]
                public void Totals(int value) { }

                [VerifyTest]
                public void Starts() { }
            }
            """;
        var analyzer = new OtherFrameworkAnalyzer();
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]).WithAnalyzers([analyzer]);

        var diagnostics = await compilation.GetAnalyzerDiagnosticsAsync(CancellationToken.None);
        var telemetry = await compilation.GetAnalyzerTelemetryInfoAsync(analyzer, CancellationToken.None);

        Assert.Empty(diagnostics);
        Assert.Equal(1, telemetry.CompilationStartActionsCount);
        Assert.Equal(0, telemetry.SymbolActionsCount);
    }

    private static string Test(string attributes) => $$"""
        using VerificationGlue.Tests;

        namespace Shop
        {
            public class OrderTests
            {
                {{attributes}}
                public void Totals(int value) { }

                public void Helper() { }
            }
        }

        """;

    private static string Text(Location location) => location.SourceTree!.GetText().ToString(location.SourceSpan);

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string source)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        return await compilation.WithAnalyzers([new OtherFrameworkAnalyzer()]).GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }
}
