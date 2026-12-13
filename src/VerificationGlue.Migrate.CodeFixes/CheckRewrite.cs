using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Migrate.CodeFixes;

/// <summary>
/// Writes each reported call as the check that the properties of its diagnostic name, and adds
/// <c>using VerificationGlue.Fluent;</c>, <c>using static VerificationGlue.VerifySyntax;</c> or
/// <c>using VerificationGlue.Tests;</c> when the file needs it. <c>ShouldlyAnalyzer</c> and
/// <c>XunitAssertAnalyzer</c> write the properties.
/// </summary>
internal static class CheckRewrite
{
    private const string FluentNamespace = "VerificationGlue.Fluent";

    private const string SyntaxType = "VerificationGlue.VerifySyntax";

    private const string SkipForm = "Skip";

    private const string SkipNamespace = "VerificationGlue.Tests";

    public static async Task<Document> Rewrite(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken token)
    {
        var root = (CompilationUnitSyntax)(await document.GetSyntaxRootAsync(token).ConfigureAwait(false))!;
        var calls = new Dictionary<InvocationExpressionSyntax, Diagnostic>();
        foreach (var diagnostic in diagnostics)
        {
            if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true).FirstAncestorOrSelf<InvocationExpressionSyntax>() is { } call &&
                call.Span == diagnostic.Location.SourceSpan)
            {
                calls[call] = diagnostic;
            }
        }

        if (calls.Count == 0)
        {
            return document;
        }

        var forms = new HashSet<string>();
        var importSkip = false;
        root = root.ReplaceNodes(calls.Keys, (original, rewritten) =>
        {
            var properties = calls[original].Properties;
            forms.Add(properties["Form"]!);
            importSkip |= properties.TryGetValue("Import", out var import) && import == "true";
            return Replacement(rewritten, properties).WithTriviaFrom(rewritten);
        });

        var model = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
        var globals = model!.Compilation.SyntaxTrees
            .SelectMany(tree => tree.GetCompilationUnitRoot(token).Usings)
            .Where(directive => directive.GlobalKeyword.RawKind != 0)
            .ToList();
        var local = root.Usings.Concat(root.Members.OfType<BaseNamespaceDeclarationSyntax>().SelectMany(space => space.Usings));
        var imports = globals.Concat(local).ToList();

        if (forms.Contains("Fluent") && !Imports(imports, FluentNamespace, isStatic: false))
        {
            root = AddUsing(root, "using " + FluentNamespace + ";");
        }

        if (forms.Any(form => form is not ("Fluent" or SkipForm)) && !Imports(imports, SyntaxType, isStatic: true))
        {
            root = AddUsing(root, "using static " + SyntaxType + ";");
        }

        if (importSkip && !Imports(imports, SkipNamespace, isStatic: false))
        {
            root = AddUsing(root, "using " + SkipNamespace + ";");
        }

        return document.WithSyntaxRoot(root);
    }

    private static ExpressionSyntax Replacement(InvocationExpressionSyntax call, ImmutableDictionary<string, string?> properties)
    {
        var arguments = call.ArgumentList.Arguments;
        var subjectKey = properties["Subject"]!;
        var subject = subjectKey == "Receiver"
            ? ((MemberAccessExpressionSyntax)call.Expression).Expression.ToString()
            : arguments[Index(subjectKey)].Expression.ToString();
        var typeArguments = properties["TypeArguments"] == "true" && call.Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax generic }
            ? generic.TypeArgumentList.ToString()
            : "";

        var written = new List<string>();
        foreach (var index in properties["Arguments"]!.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            written.Add(arguments[Index(index)].Expression.ToString());
        }

        var form = properties["Form"]!;
        if (form != "Fluent")
        {
            var action = properties["Wrap"] == "true" ? "() => " + subject : subject;
            var name = form == SkipForm ? "Skip." + properties["Check"] : form + typeArguments;
            return SyntaxFactory.ParseExpression(name + "(" + string.Join(", ", new[] { action }.Concat(written)) + ")");
        }

        if (properties["Because"] is { Length: > 0 } because)
        {
            written.Add(arguments[Index(because)].Expression.ToString());
        }

        if (properties.TryGetValue("Parenthesize", out var parenthesize) && parenthesize == "true")
        {
            subject = "(" + subject + ")";
        }

        var text = subject + ".Should()." + properties["Check"] + typeArguments + "(" + string.Join(", ", written) + ")";
        if (properties["Which"] == "true")
        {
            text += ".Which";
        }

        return SyntaxFactory.ParseExpression(text);
    }

    private static int Index(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    private static bool Imports(IEnumerable<UsingDirectiveSyntax> usings, string name, bool isStatic) =>
        usings.Any(directive =>
            directive.Alias is null &&
            directive.StaticKeyword.RawKind != 0 == isStatic &&
            directive.Name?.ToString().Replace("global::", "") == name);

    private static CompilationUnitSyntax AddUsing(CompilationUnitSyntax root, string text)
    {
        var directive = SyntaxFactory.ParseCompilationUnit(text + "\n").Usings[0];
        if (root.Usings.Count == 0)
        {
            return root.WithUsings(root.Usings.Add(directive.WithTrailingTrivia(SyntaxFactory.EndOfLine("\n"), SyntaxFactory.EndOfLine("\n"))));
        }

        return root.AddUsings(directive);
    }
}
