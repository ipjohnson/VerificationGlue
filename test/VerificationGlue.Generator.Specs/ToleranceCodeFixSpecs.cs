using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.CodeFixes;

namespace VerificationGlue.Generator.Specs;

public class ToleranceCodeFixSpecs
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using static VerificationGlue.VerifySyntax;

        """;

    [VerifyTest]
    [Row("double total = 0.1 + 0.2; Verify(total == 0.3);", "double total = 0.1 + 0.2; Verify(Math.Abs(total - 0.3) <= 0.000001);")]
    [Row("double total = 0.1 + 0.2; Verify(total != 0.3);", "double total = 0.1 + 0.2; Verify(Math.Abs(total - 0.3) > 0.000001);")]
    [Row("float f = 1f; Verify(f == 2);", "float f = 1f; Verify(Math.Abs(f - 2) <= 0.0001f);")]
    [Row("float f = 1f; Verify(f != 0.5);", "float f = 1f; Verify(Math.Abs(f - 0.5) > 0.000001);")]
    [Row("double a = 1, b = 2, c = 3; Verify(a == b + c);", "double a = 1, b = 2, c = 3; Verify(Math.Abs(a - (b + c)) <= 0.000001);")]
    [Row("double a = 1, b = 2, c = 3; Verify(a == b * c);", "double a = 1, b = 2, c = 3; Verify(Math.Abs(a - b * c) <= 0.000001);")]
    [Row("double a = 1, b = 2, c = 3; Verify(a + b == c);", "double a = 1, b = 2, c = 3; Verify(Math.Abs(a + b - c) <= 0.000001);")]
    [Row("double a = 1; Verify(-a == 1);", "double a = 1; Verify(Math.Abs(-a - 1) <= 0.000001);")]
    [Row(
        "var items = new List<double> { 1 }; Verify(items[0] == 1 && items.Count == 1);",
        "var items = new List<double> { 1 }; Verify(Math.Abs(items[0] - 1) <= 0.000001 && items.Count == 1);")]
    [Row(
        "double total = 3; Verify(total == 3, $\"total {total}\");",
        "double total = 3; Verify(Math.Abs(total - 3) <= 0.000001, $\"total {total}\");")]
    public async Task The_fix_for_VG0004_compares_the_difference_with_a_tolerance(string body, string expected, CancellationToken cancellationToken)
    {
        var source = Method(Header, body);

        var fixedSource = await Fix(source, cancellationToken);

        Assert.Equal(Method(Header, expected), fixedSource);
        Assert.Empty(await Diagnostics(Document(fixedSource), cancellationToken));
    }

    [VerifyTest]
    public async Task The_fix_qualifies_Math_when_the_file_has_no_using_System(CancellationToken cancellationToken)
    {
        const string header = "using static VerificationGlue.VerifySyntax;\n\n";

        var fixedSource = await Fix(Method(header, "double total = 0.3; Verify(total == 0.3);"), cancellationToken);

        Assert.Equal(Method(header, "double total = 0.3; Verify(System.Math.Abs(total - 0.3) <= 0.000001);"), fixedSource);
    }

    [VerifyTest]
    public async Task Fix_all_rewrites_each_comparison_in_the_document(CancellationToken cancellationToken)
    {
        var source = Method(Header, "double a = 1, b = 2; Verify(a == 1); Verify(b != 2.5);");
        var document = Document(source);
        var diagnostics = await Diagnostics(document, cancellationToken);
        var fix = new ToleranceCodeFix();
        var context = new FixAllContext(
            document,
            fix,
            FixAllScope.Document,
            ToleranceCodeFix.Title,
            ["VG0004"],
            new DiagnosticProvider(diagnostics),
            cancellationToken);

        var action = await fix.GetFixAllProvider().GetFixAsync(context);
        var operations = await action!.GetOperationsAsync(cancellationToken);
        var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        var fixedSource = (await solution.GetDocument(document.Id)!.GetTextAsync(cancellationToken)).ToString();

        Assert.Equal(Method(Header, "double a = 1, b = 2; Verify(Math.Abs(a - 1) <= 0.000001); Verify(Math.Abs(b - 2.5) > 0.000001);"), fixedSource);
    }

    private static string Method(string header, string body) =>
        header + "static class Tests\n{\n    static void M()\n    {\n        " + body + "\n    }\n}\n";

    private static async Task<string> Fix(string source, CancellationToken cancellationToken)
    {
        var document = Document(source);
        var diagnostic = Assert.Single(await Diagnostics(document, cancellationToken));
        Assert.Equal("VG0004", diagnostic.Id);
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);

        await new ToleranceCodeFix().RegisterCodeFixesAsync(context);

        var operations = await Assert.Single(actions).GetOperationsAsync(cancellationToken);
        var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return (await solution.GetDocument(document.Id)!.GetTextAsync(cancellationToken)).ToString();
    }

    private static async Task<ImmutableArray<Diagnostic>> Diagnostics(Document document, CancellationToken cancellationToken)
    {
        var compilation = (await document.Project.GetCompilationAsync(cancellationToken))!;
        Assert.Empty(compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()));
        return await compilation.WithAnalyzers([new VerifyAnalyzer()]).GetAnalyzerDiagnosticsAsync(cancellationToken);
    }

    private static Document Document(string source)
    {
        var workspace = new AdhocWorkspace();
        var project = workspace.AddProject(ProjectInfo.Create(
            ProjectId.CreateNewId(),
            VersionStamp.Default,
            "Fix",
            "Fix",
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
            parseOptions: GeneratorHarness.ParseOptions,
            metadataReferences: GeneratorHarness.References));
        return workspace.AddDocument(project.Id, "Tests.cs", Microsoft.CodeAnalysis.Text.SourceText.From(source));
    }

    private sealed class DiagnosticProvider(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>([]);
    }
}
