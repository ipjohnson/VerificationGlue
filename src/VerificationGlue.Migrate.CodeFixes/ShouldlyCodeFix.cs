using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Migrate.CodeFixes;

/// <summary>
/// Fixes VGX0001 by writing a Shouldly call as the check that the diagnostic names, such as
/// <c>total.ShouldBe(40)</c> as <c>total.Should().Be(40)</c> and <c>Should.Throw&lt;T&gt;(action)</c> as
/// <c>Throws&lt;T&gt;(action)</c>. It adds <c>using VerificationGlue.Fluent;</c> or
/// <c>using static VerificationGlue.VerifySyntax;</c> when the file needs it.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ShouldlyCodeFix))]
[Shared]
public sealed class ShouldlyCodeFix : CodeFixProvider
{
    public const string Title = "Write the Shouldly call as a VerificationGlue check";

    private const string FluentNamespace = "VerificationGlue.Fluent";

    private const string SyntaxType = "VerificationGlue.VerifySyntax";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("VGX0001");

    public override FixAllProvider GetFixAllProvider() =>
        FixAllProvider.Create(async (context, document, diagnostics) => await Rewrite(document, diagnostics, context.CancellationToken).ConfigureAwait(false));

    public override Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        foreach (var diagnostic in context.Diagnostics)
        {
            context.RegisterCodeFix(
                CodeAction.Create(Title, token => Rewrite(context.Document, ImmutableArray.Create(diagnostic), token), equivalenceKey: Title),
                diagnostic);
        }

        return Task.CompletedTask;
    }

    private static async Task<Document> Rewrite(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken token)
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
        root = root.ReplaceNodes(calls.Keys, (original, rewritten) =>
        {
            var properties = calls[original].Properties;
            forms.Add(properties["Form"]!);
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

        if (forms.Any(form => form != "Fluent") && !Imports(imports, SyntaxType, isStatic: true))
        {
            root = AddUsing(root, "using static " + SyntaxType + ";");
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

        var form = properties["Form"]!;
        if (form != "Fluent")
        {
            var action = properties["Wrap"] == "true" ? "() => " + subject : subject;
            return SyntaxFactory.ParseExpression(form + typeArguments + "(" + action + ")");
        }

        var written = new List<string>();
        foreach (var index in properties["Arguments"]!.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            written.Add(arguments[Index(index)].Expression.ToString());
        }

        if (properties["Because"] is { Length: > 0 } because)
        {
            written.Add(arguments[Index(because)].Expression.ToString());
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
