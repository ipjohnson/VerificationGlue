using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Generator.Specs;

public class TierAnalyzerSpecs
{
    private const string Header = """
        using System;
        using System.Linq;
        using System.Threading.Tasks;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Xunit { public class FactAttribute : Attribute { } }
        namespace NUnit.Framework { public class TestAttribute : Attribute { } }
        namespace Microsoft.VisualStudio.TestTools.UnitTesting { public class TestMethodAttribute : Attribute { } }
        namespace Runner { [VerificationGlue.VerifyRewrite] public class RunTestAttribute : Attribute { } }

        public record Order(int Id, int Total, string? Customer = null);

        """;

    private const string Prefix = "'Verify' does not list the value of each part on failure. ";

    [VerifyTest]
    [Row("[Xunit.Fact]", "Fact")]
    [Row("[NUnit.Framework.Test]", "Test")]
    [Row("[Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]", "TestMethod")]
    [Row("[Verify, Xunit.Fact]", "Fact")]
    public void VG0013_reports_Verify_bool_in_a_test_method_that_the_framework_runs(string attributes, string runner)
    {
        var diagnostic = Assert.Single(Analyze(Method(attributes, "var order = new Order(7, 40); Verify(order.Total == 40);")));

        Assert.Equal("VG0013", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(Prefix + $"The test framework of [{runner}] runs 'M' itself, not a tier 3 copy.", diagnostic.GetMessage());
        Assert.Equal("order.Total == 40", Text(diagnostic));
        Assert.Empty(diagnostic.Properties);
    }

    [VerifyTest]
    public void VG0013_names_Check()
    {
        var diagnostic = Assert.Single(Analyze(Method("[Xunit.Fact]", "var order = new Order(7, 40); Check(order.Total == 40);")));

        Assert.Equal("'Check' does not list the value of each part on failure. The test framework of [Fact] runs 'M' itself, not a tier 3 copy.", diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("public static partial class Helpers { public static void M(Order order) { Verify(order.Total == 40); } }",
        "'M' is not rewritten, because it has no [Verify] attribute")]
    [Row("public static class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40); } }",
        "'M' is not rewritten, because 'Helpers' is not partial")]
    [Row("file sealed class Hidden { } public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40); } }",
        "'M' is not rewritten, because its file declares the file type 'Hidden'")]
    [Row("public partial class Helpers { [Verify] public virtual void M(Order order) { Verify(order.Total == 40); } }",
        "'M' is not rewritten, because it is not eligible for a tier 3 copy")]
    [Row("public partial class Helpers { public Helpers(Order order) { Verify(order.Total == 40); } }",
        "Tier 3 rewrites only methods, and this call is not in one")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Action check = () => Verify(order.Total == 40); check(); } }",
        "The statement is not rewritten, because it is inside a lambda or a local function")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Local(); void Local() => Verify(order.Total == 40); } }",
        "The statement is not rewritten, because it is inside a lambda or a local function")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { var result = Verify(order.Total == 40); result.Because(\"why\"); } }",
        "The call is not rewritten, because its result is used")]
    [Row("public static partial class Helpers { [Verify] public static VerifyResult M(Order order) => Verify(order.Total == 40); }",
        "The call is not rewritten, because the method returns its result")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40, expression: \"total\"); } }",
        "The call is not rewritten, because it passes its own expression argument")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40, line: 3); } }",
        "The call is not rewritten, because it passes its own file or line")]
    public void VG0013_names_why_tier_3_does_not_rewrite_the_call(string source, string reason)
    {
        var diagnostic = Assert.Single(Analyze(Header + source));

        Assert.Equal("VG0013", diagnostic.Id);
        Assert.Equal(Prefix + reason + ".", diagnostic.GetMessage());
    }

    [VerifyTest]
    public void VG0013_reports_that_tier_3_is_turned_off()
    {
        var source = Header + "public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40); } }";

        var diagnostic = Assert.Single(Analyze(source, rewrite: false));

        Assert.Equal(Prefix + "Tier 3 is turned off, because VerificationGlueRewrite is false.", diagnostic.GetMessage());
        Assert.Empty(Analyze(source, rewrite: true));
        Assert.Empty(Analyze(source, rewrite: null));
    }

    [VerifyTest]
    [Row("public async Task M() { var order = new Order(7, 40); Verify(await Task.FromResult(order.Total) == 40); }")]
    [Row("public void M() { int[] values = [1]; Span<int> span = values; Verify(span.Length == 1); }")]
    [Row("public void M(ReadOnlySpan<char> text) { Verify(text.Length == 0); }")]
    [Row("public void M(ref int x) { Verify(x == 1); }")]
    [Row("public void M(Order? order) { Verify(order != null); Console.WriteLine(order.Total); }")]
    [Row("public void M(System.Collections.Generic.Dictionary<int, int> map) { Verify(map.TryGetValue(1, out var value)); Console.WriteLine(value); }")]
    public void VG0013_gives_the_test_framework_reason_for_any_condition_in_a_test_method(string method)
    {
        var diagnostic = Assert.Single(Analyze(Header + "public partial class Tests { [Xunit.Fact] " + method + " }"));

        Assert.Equal(Prefix + "The test framework of [Fact] runs 'M' itself, not a tier 3 copy.", diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40); Check(order.Id == 7); } }")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40, $\"order {order.Id}\").Because(\"why\"); } }")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) => Verify(order.Total == 40); }")]
    [Row("public static partial class Helpers { [Verify] public static async Task M(Task<int> total) { Verify(await total == 40); } }")]
    [Row("public static partial class Helpers { [Verify] public static void M(int[] values) { Verify(values.AsSpan().Length == 0); } }")]
    [Row("public partial class Tests { [Runner.RunTest] public void M() { var order = new Order(7, 40); Verify(order.Total == 40); } }")]
    public void VG0013_does_not_report_a_call_that_lists_values(string source)
    {
        Assert.Empty(Analyze(Header + source));
    }

    [VerifyTest]
    [Row("Throws<InvalidOperationException>(() => throw new InvalidOperationException());")]
    [Row("Is<Order>((object)order);")]
    [Row("IsExactly<Order>((object)order);")]
    [Row("NotNull(order.Customer);")]
    [Row("Single(new[] { order });")]
    [Row("Single(new[] { order }, item => item.Id == 7);")]
    [Row("VerifyEquivalent(order, new Order(7, 40));")]
    [Row("CheckEquivalent(order, new Order(7, 40));")]
    [Row("if (order.Id == 0) { throw Fail(\"no order\"); }")]
    public void VG0013_does_not_report_other_calls(string call)
    {
        Assert.Empty(Analyze(Method("[Xunit.Fact]", "var order = new Order(7, 40); " + call)));
    }

    [VerifyTest]
    [Row(null)]
    [Row("")]
    [Row("none")]
    [Row("None")]
    [Row("loud")]
    public void VG0013_is_not_reported_unless_VerificationGlueTierSeverity_turns_it_on(string? severity)
    {
        var diagnostics = Analyze(Method("[Xunit.Fact]", "var order = new Order(7, 40); Verify(order.Total == 40); Check(order.Id == 7);"), tier: severity);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "VG0013");
    }

    [VerifyTest]
    [Row("info", DiagnosticSeverity.Info)]
    [Row("warning", DiagnosticSeverity.Warning)]
    [Row(" Warning ", DiagnosticSeverity.Warning)]
    [Row("error", DiagnosticSeverity.Error)]
    public void VG0013_uses_the_severity_that_VerificationGlueTierSeverity_sets(string severity, DiagnosticSeverity expected)
    {
        var diagnostic = Assert.Single(Analyze(Method("[Xunit.Fact]", "var order = new Order(7, 40); Verify(order.Total == 40);"), tier: severity));

        Assert.Equal(expected, diagnostic.Severity);
    }

    [VerifyTest]
    public void VG0013_as_a_warning_is_an_error_with_warnings_as_errors()
    {
        var source = Method("[Xunit.Fact]", "var order = new Order(7, 40); Verify(order.Total == 40);");
        var options = Compilation(source).Options.WithGeneralDiagnosticOption(ReportDiagnostic.Error);

        var diagnostic = Assert.Single(Analyze(source, options: options));

        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    [VerifyTest]
    [Row(ReportDiagnostic.Suppress, null)]
    [Row(ReportDiagnostic.Error, DiagnosticSeverity.Error)]
    public void An_editorconfig_severity_wins_over_VerificationGlueTierSeverity(ReportDiagnostic configured, DiagnosticSeverity? expected)
    {
        var source = Method("[Xunit.Fact]", "var order = new Order(7, 40); Verify(order.Total == 40);");
        var options = Compilation(source).Options.WithSyntaxTreeOptionsProvider(new TreeOptions(configured));

        var diagnostics = Analyze(source, options: options);

        Assert.Equal(expected, diagnostics.SingleOrDefault()?.Severity);
    }

    [VerifyTest]
    public void A_pragma_suppresses_VG0013_for_a_call()
    {
        var source = Header + """
            public partial class Tests
            {
                [Xunit.Fact]
                public async Task M()
                {
            #pragma warning disable VG0013
                    Verify(await Task.FromResult(3) == 3);
            #pragma warning restore VG0013
                }
            }
            """;

        Assert.Empty(Analyze(source));
    }

    [VerifyTest]
    public void The_VG0013_descriptor_is_a_warning_so_that_a_command_line_build_runs_the_analyzer()
    {
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(new TierAnalyzer().SupportedDiagnostics).DefaultSeverity);
    }

    private static string Method(string attribute, string body) =>
        Header + "public partial class Tests\n{\n    " + attribute + "\n    public void M()\n    {\n        " + body + "\n    }\n}\n";

    private static CSharpCompilation Compilation(string source) => GeneratorHarness.Compilation(("/repo/Project/Input.cs", source));

    /// <summary>
    /// Runs TierAnalyzer. <paramref name="rewrite"/> null leaves <c>VerificationGlueRewrite</c>
    /// unset, which means on. <paramref name="tier"/> sets <c>VerificationGlueTierSeverity</c>.
    /// </summary>
    private static ImmutableArray<Diagnostic> Analyze(string source, bool? rewrite = true, string? tier = "warning", CompilationOptions? options = null)
    {
        var compilation = Compilation(source);
        if (options is not null)
        {
            compilation = compilation.WithOptions((CSharpCompilationOptions)options);
        }

        Assert.Empty(compilation.GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error || (diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Id != "CS8321"))
            .Select(diagnostic => diagnostic.ToString()));
        return compilation
            .WithAnalyzers([new TierAnalyzer()], new AnalyzerOptions([], new Options(rewrite, tier)))
            .GetAnalyzerDiagnosticsAsync().Result;
    }

    private static string Text(Diagnostic diagnostic) =>
        diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);

    private sealed class Options(bool? rewrite, string? tier) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Values(rewrite, tier);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Values(null, null);

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Values(null, null);

        private sealed class Values(bool? rewrite, string? tier) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
            {
                value = key switch
                {
                    "build_property.VerificationGlueRewrite" when rewrite is { } on => on ? "true" : "false",
                    TierAnalyzer.SeverityProperty => tier,
                    _ => null,
                };
                return value is not null;
            }
        }
    }

    /// <summary>The severity that a <c>dotnet_diagnostic.VG0013.severity</c> line in .editorconfig sets.</summary>
    private sealed class TreeOptions(ReportDiagnostic configured) : SyntaxTreeOptionsProvider
    {
        public override GeneratedKind IsGenerated(SyntaxTree tree, CancellationToken cancellationToken) => GeneratedKind.NotGenerated;

        public override bool TryGetDiagnosticValue(SyntaxTree tree, string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
        {
            severity = configured;
            return diagnosticId == "VG0013";
        }

        public override bool TryGetGlobalDiagnosticValue(string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
        {
            severity = ReportDiagnostic.Default;
            return false;
        }
    }
}
