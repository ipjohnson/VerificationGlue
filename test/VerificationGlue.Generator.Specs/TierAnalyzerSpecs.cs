using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.CodeFixes;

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
        Assert.True(diagnostic.Properties.ContainsKey(TierAnalyzer.LambdaFixProperty));
    }

    [VerifyTest]
    public void VG0013_names_Check()
    {
        var diagnostic = Assert.Single(Analyze(Method("[Xunit.Fact]", "var order = new Order(7, 40); Check(order.Total == 40);")));

        Assert.Equal("'Check' does not list the value of each part on failure. The test framework of [Fact] runs 'M' itself, not a tier 3 copy.", diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("public static partial class Helpers { public static void M(Order order) { Verify(order.Total == 40); } }",
        "'M' is not rewritten, because it has no [Verify] attribute", true)]
    [Row("public static class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40); } }",
        "'M' is not rewritten, because 'Helpers' is not partial", true)]
    [Row("file sealed class Hidden { } public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40); } }",
        "'M' is not rewritten, because its file declares the file type 'Hidden'", true)]
    [Row("public partial class Helpers { [Verify] public virtual void M(Order order) { Verify(order.Total == 40); } }",
        "'M' is not rewritten, because it is not eligible for a tier 3 copy", true)]
    [Row("public partial class Helpers { public Helpers(Order order) { Verify(order.Total == 40); } }",
        "Tier 3 rewrites only methods, and this call is not in one", true)]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Action check = () => Verify(order.Total == 40); check(); } }",
        "The statement is not rewritten, because it is inside a lambda or a local function", false)]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Local(); void Local() => Verify(order.Total == 40); } }",
        "The statement is not rewritten, because it is inside a lambda or a local function", false)]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { var result = Verify(order.Total == 40); result.Because(\"why\"); } }",
        "The call is not rewritten, because its result is used", false)]
    [Row("public static partial class Helpers { [Verify] public static VerifyResult M(Order order) => Verify(order.Total == 40); }",
        "The call is not rewritten, because the method returns its result", false)]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40, expression: \"total\"); } }",
        "The call is not rewritten, because it passes its own expression argument", false)]
    public void VG0013_names_why_tier_3_does_not_rewrite_the_call(string source, string reason, bool lambdaFix)
    {
        var diagnostic = Assert.Single(Analyze(Header + source));

        Assert.Equal("VG0013", diagnostic.Id);
        Assert.Equal(Prefix + reason + ".", diagnostic.GetMessage());
        Assert.Equal(lambdaFix, diagnostic.Properties.ContainsKey(TierAnalyzer.LambdaFixProperty));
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
    [Row("public async Task M() { var order = new Order(7, 40); Verify(await Task.FromResult(order.Total) == 40); }",
        "the condition awaits, which a lambda cannot do")]
    [Row("public void M() { int[] values = [1]; Span<int> span = values; Verify(span.Length == 1); }",
        "the condition reads 'span', a ref struct, which a lambda cannot capture")]
    [Row("public void M(ReadOnlySpan<char> text) { Verify(text.Length == 0); }",
        "the condition reads 'text', a ref struct, which a lambda cannot capture")]
    [Row("public void M(ref int x) { Verify(x == 1); }",
        "the condition reads 'x', a ref, in or out parameter, which a lambda cannot capture")]
    [Row("public void M(Order? order) { Verify(order != null); Console.WriteLine(order.Total); }",
        "a later line relies on the condition to show that 'order' is not null")]
    [Row("public void M(System.Collections.Generic.Dictionary<int, int> map) { Verify(map.TryGetValue(1, out var value)); Console.WriteLine(value); }",
        "a later line reads 'value', which the condition declares")]
    public void VG0013_reports_a_call_that_cannot_get_values(string method, string cause)
    {
        var diagnostic = Assert.Single(Analyze(Header + "public partial class Tests { [Xunit.Fact] " + method + " }"));

        Assert.Equal(Prefix + "The call cannot get values, because " + cause + ".", diagnostic.GetMessage());
        Assert.False(diagnostic.Properties.ContainsKey(TierAnalyzer.LambdaFixProperty));
    }

    [VerifyTest]
    [Row("Verify(() => Local()); bool Local() => order.Total == 40;", "the body calls the local function 'Local'")]
    [Row("Verify(() => { return order.Total == 40; });", "its argument is not a lambda with no parameters and an expression body")]
    [Row("var total = 0; Verify(() => (total = order.Total) == 40);", "the body writes to the captured variable 'total'")]
    [Row("Verify(() => order.Total == 40, expression: \"total\");", "the call passes its own expression argument")]
    public void VG0013_reports_a_lambda_whose_check_falls_back_to_tier_2(string body, string why)
    {
        var diagnostic = Assert.Single(Analyze(Method("[Xunit.Fact]", "var order = new Order(7, 40); " + body), allowWarnings: true), diagnostic => diagnostic.Id == "VG0013");

        Assert.Equal(Prefix + "The lambda check falls back to tier 2, because " + why + ".", diagnostic.GetMessage());
        Assert.False(diagnostic.Properties.ContainsKey(TierAnalyzer.LambdaFixProperty));
    }

    [VerifyTest]
    public void VG0013_reports_a_lambda_that_the_copy_keeps_at_tier_2()
    {
        var source = Header + "public static partial class Helpers { [Verify] public static void M(object value) { Verify(() => value is Order order && order.Total == 40); } }";

        var diagnostic = Assert.Single(Analyze(source));

        Assert.Equal(Prefix + "The call is not rewritten, because its lambda declares a variable or uses a query, which the copy cannot move into the method.", diagnostic.GetMessage());
    }

    [VerifyTest]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40); Check(order.Id == 7); } }")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Verify(order.Total == 40, $\"order {order.Id}\").Because(\"why\"); } }")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) => Verify(order.Total == 40); }")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Verify(() => order.Total == 40); } }")]
    [Row("public static partial class Helpers { [Verify] public static async Task M(Task<int> total) { Verify(await total == 40); } }")]
    [Row("public static partial class Helpers { [Verify] public static void M(int[] values) { Verify(values.AsSpan().Length == 0); } }")]
    [Row("public partial class Tests { [Runner.RunTest] public void M() { var order = new Order(7, 40); Verify(order.Total == 40); } }")]
    [Row("public partial class Tests { [Xunit.Fact] public void M() { var order = new Order(7, 40); Verify(() => order.Total == 40); Check(() => order.Id == 7); } }")]
    [Row("public static class Helpers { public static void M(Order order) { Verify(() => order.Total == 40); } }")]
    [Row("public partial class Tests { [Xunit.Fact] public void M() { var order = new Order(7, 40); Action check = () => Verify(() => order.Total == 40); check(); } }")]
    public void VG0013_does_not_report_a_call_that_lists_values(string source)
    {
        Assert.Empty(Analyze(Header + source));
    }

    [VerifyTest]
    public void VG0013_does_not_report_a_lambda_check_with_tier_3_turned_off()
    {
        Assert.Empty(Analyze(Method("[Xunit.Fact]", "var order = new Order(7, 40); Verify(() => order.Total == 40);"), rewrite: false));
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
    public void A_pragma_suppresses_VG0013_for_a_call_that_cannot_get_values()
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

    [VerifyTest]
    [Row("info")]
    [Row("warning")]
    public void VG0009_does_not_report_a_call_that_VG0013_reports(string lambdaSeverity)
    {
        var source = Method("[Xunit.Fact]", "var order = new Order(7, 40); Verify(order.Total == 40);");

        Assert.Equal("VG0013", Assert.Single(Analyze(source, lambda: lambdaSeverity)).Id);
        Assert.Equal("VG0009", Assert.Single(Analyze(source, tier: "none", lambda: lambdaSeverity)).Id);
    }

    [VerifyTest]
    [Row("[Xunit.Fact]", "Verify(order.Total == 40);", "Verify(() => order.Total == 40);")]
    [Row("[Xunit.Fact]", "Check(order.Total == 40);", "Check(() => order.Total == 40);")]
    [Row("", "Verify(order.Total == 40);", "Verify(() => order.Total == 40);")]
    public async Task The_fix_for_VG0013_writes_the_condition_as_a_lambda(string attribute, string call, string expected, CancellationToken cancellationToken)
    {
        var source = Method(attribute, "var order = new Order(7, 40);\n        " + call);

        var fixedSource = await Fix(source, cancellationToken);

        Assert.Equal(source.Replace(call, expected), fixedSource);
        Assert.Empty(Analyze(fixedSource!));
    }

    [VerifyTest]
    [Row("public partial class Tests { [Xunit.Fact] public async Task M() { var order = new Order(7, 40); Verify(await Task.FromResult(order.Total) == 40); } }")]
    [Row("public static partial class Helpers { [Verify] public static void M(Order order) { Action check = () => Verify(order.Total == 40); check(); } }")]
    public async Task VG0013_offers_no_fix_where_the_lambda_would_not_list_values(string source, CancellationToken cancellationToken)
    {
        Assert.Null(await Fix(Header + source, cancellationToken, expectFix: false));
    }

    private static string Method(string attribute, string body) =>
        Header + "public partial class Tests\n{\n    " + attribute + "\n    public void M()\n    {\n        " + body + "\n    }\n}\n";

    private static CSharpCompilation Compilation(string source) => GeneratorHarness.Compilation(("/repo/Project/Input.cs", source));

    /// <summary>
    /// Runs TierAnalyzer and LambdaAnalyzer. <paramref name="rewrite"/> null leaves <c>VerificationGlueRewrite</c>
    /// unset, which means on. <paramref name="tier"/> and <paramref name="lambda"/> set the severity properties.
    /// </summary>
    private static ImmutableArray<Diagnostic> Analyze(string source, bool? rewrite = true, string? tier = "warning", string? lambda = "none", CompilationOptions? options = null, bool allowWarnings = false)
    {
        var compilation = Compilation(source);
        if (options is not null)
        {
            compilation = compilation.WithOptions((CSharpCompilationOptions)options);
        }

        Assert.Empty(compilation.GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error || (!allowWarnings && diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Id != "CS8321"))
            .Select(diagnostic => diagnostic.ToString()));
        return compilation
            .WithAnalyzers([new TierAnalyzer(), new LambdaAnalyzer()], new AnalyzerOptions([], new Options(rewrite, tier, lambda)))
            .GetAnalyzerDiagnosticsAsync().Result;
    }

    private static string Text(Diagnostic diagnostic) =>
        diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);

    /// <summary>The source after the fix for its one VG0013 diagnostic, or null when no fix is offered.</summary>
    private static async Task<string?> Fix(string source, CancellationToken cancellationToken, bool expectFix = true)
    {
        var workspace = new AdhocWorkspace();
        var project = workspace.AddProject(ProjectInfo.Create(
            ProjectId.CreateNewId(),
            VersionStamp.Default,
            "Fix",
            "Fix",
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
            parseOptions: GeneratorHarness.ParseOptions,
            metadataReferences: GeneratorHarness.References));
        var document = workspace.AddDocument(project.Id, "Tests.cs", Microsoft.CodeAnalysis.Text.SourceText.From(source));
        var compilation = (await document.Project.GetCompilationAsync(cancellationToken))!;
        var diagnostics = await compilation
            .WithAnalyzers([new TierAnalyzer(), new LambdaAnalyzer()], new AnalyzerOptions([], new Options(true, "warning", "info")))
            .GetAnalyzerDiagnosticsAsync(cancellationToken);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("VG0013", diagnostic.Id);
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);

        await new LambdaCodeFix().RegisterCodeFixesAsync(context);

        if (!expectFix)
        {
            Assert.Empty(actions);
            return null;
        }

        var operations = await Assert.Single(actions).GetOperationsAsync(cancellationToken);
        var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return (await solution.GetDocument(document.Id)!.GetTextAsync(cancellationToken)).ToString();
    }

    private sealed class Options(bool? rewrite, string? tier, string? lambda) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Values(rewrite, tier, lambda);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Values(null, null, null);

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Values(null, null, null);

        private sealed class Values(bool? rewrite, string? tier, string? lambda) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
            {
                value = key switch
                {
                    "build_property.VerificationGlueRewrite" when rewrite is { } on => on ? "true" : "false",
                    TierAnalyzer.SeverityProperty => tier,
                    LambdaAnalyzer.SeverityProperty => lambda,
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
