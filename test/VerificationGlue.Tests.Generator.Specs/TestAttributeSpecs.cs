using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// A method is a test when one of its attributes is written with a name that ends in <c>Test</c> and its class
/// implements <c>ITestAttribute</c>. VGT0024 reports an attribute that implements the interface and whose name
/// does not end in <c>Test</c>.
/// </summary>
public class TestAttributeSpecs
{
    private const string Attributes = """

        namespace My.Namespace
        {
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class SmokeTestAttribute : System.Attribute, VerificationGlue.Tests.ITestAttribute;

            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class TypedTestAttribute<T> : System.Attribute, VerificationGlue.Tests.ITestAttribute;

            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class PlainTestAttribute : System.Attribute;

            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class SmokeAttribute : System.Attribute, VerificationGlue.Tests.ITestAttribute;
        }

        namespace NUnit.Framework
        {
            public class TestAttribute : System.Attribute { }
        }
        """;

    [VerifyTest]
    [Row("[SmokeTest]")]
    [Row("[SmokeTestAttribute]")]
    [Row("[My.Namespace.SmokeTest]")]
    [Row("[global::My.Namespace.SmokeTestAttribute]")]
    [Row("[TypedTest<int>]")]
    [Row("[My.Namespace.TypedTest<int>]")]
    [Row("[SmokeTest, VerifyTest]")]
    public void A_method_with_a_test_attribute_that_implements_ITestAttribute_is_registered_once(string attributes)
    {
        Assert.Equal(["OrderTests.Adds_tax()"], Uids(Test(attributes)));
    }

    [VerifyTest]
    [Row("[PlainTest]")]
    [Row("[NUnit.Framework.Test]")]
    [Row("[Smoke]")]
    public void A_method_without_a_test_attribute_named_Test_that_implements_ITestAttribute_is_not_registered(string attributes)
    {
        Assert.Empty(Uids(Test(attributes)));
    }

    [VerifyTest]
    public async Task NUnits_Test_without_ITestAttribute_reports_VGT0023()
    {
        var diagnostics = await Analyze([new OtherFrameworkAnalyzer()], Test("[NUnit.Framework.Test]"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VGT0023", diagnostic.Id);
        Assert.Equal("NUnit", diagnostic.Properties["Framework"]);
    }

    [VerifyTest]
    [Row("[VerifyTest]", "VGT0004")]
    [Row("[SmokeTest]", "VGT0004")]
    [Row("[My.Namespace.TypedTest<int>]", "VGT0004")]
    [Row("[PlainTest]", "")]
    public async Task A_method_with_a_test_attribute_reports_what_a_VerifyTest_method_reports(string attributes, string expected)
    {
        var diagnostics = await Analyze([new TestAnalyzer()], Test(attributes, "internal"));

        Assert.Equal(expected, string.Join(",", diagnostics.Select(diagnostic => diagnostic.Id)));
    }

    [VerifyTest]
    public async Task An_attribute_that_implements_ITestAttribute_and_whose_name_does_not_end_in_Test_reports_VGT0024()
    {
        var source = Test("[Smoke]");

        var diagnostic = Assert.Single(await Analyze([new TestAttributeNameAnalyzer()], source));

        Assert.Equal("VGT0024", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(
            "'Adds_tax' has [Smoke], whose class implements ITestAttribute, but the generator does not discover 'Adds_tax' as a test, because the name of a test attribute must end in Test. Name the attribute class so that it ends in Test, and write the attribute with that name.",
            diagnostic.GetMessage());
        Assert.Equal("Smoke", source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
    }

    [VerifyTest]
    public async Task An_alias_whose_name_does_not_end_in_Test_reports_VGT0024()
    {
        var diagnostics = await Analyze([new TestAttributeNameAnalyzer()], "using Quick = My.Namespace.SmokeTestAttribute;\n" + Test("[Quick]"));

        Assert.Equal("VGT0024", Assert.Single(diagnostics).Id);
    }

    [VerifyTest]
    [Row("[SmokeTest]")]
    [Row("[Smoke, VerifyTest]")]
    [Row("[PlainTest]")]
    [Row("[NUnit.Framework.Test]")]
    public async Task A_discovered_test_or_a_method_without_ITestAttribute_reports_no_VGT0024(string attributes)
    {
        Assert.Empty(await Analyze([new TestAttributeNameAnalyzer()], Test(attributes)));
    }

    private static string Test(string attributes, string access = "public") => $$"""
        using VerificationGlue.Tests;
        using My.Namespace;

        public partial class OrderTests
        {
            {{attributes}}
            {{access}} void Adds_tax() { }
        }
        """ + Attributes;

    /// <summary>The ID of each test that the generator registers for <paramref name="source"/>, in order.</summary>
    private static string[] Uids(string source) =>
        ScheduleSpecs.Descriptors(source, read => read("Uid")).Keys.Order(StringComparer.Ordinal).ToArray();

    private static async Task<ImmutableArray<Diagnostic>> Analyze(ImmutableArray<DiagnosticAnalyzer> analyzers, string source)
    {
        var compilation = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        return await compilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync(CancellationToken.None);
    }
}
