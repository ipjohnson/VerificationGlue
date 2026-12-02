using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Simplification;

namespace VerificationGlue.CodeFixes;

/// <summary>
/// Fixes VG0004 by writing <c>a == b</c> as <c>Math.Abs(a - b) &lt;= tolerance</c> and
/// <c>a != b</c> as <c>Math.Abs(a - b) &gt; tolerance</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ToleranceCodeFix))]
[Shared]
public sealed class ToleranceCodeFix : CodeFixProvider
{
    public const string Title = "Compare the difference with a tolerance";

    public const string DoubleTolerance = "0.000001";

    public const string FloatTolerance = "0.0001f";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("VG0004");

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        foreach (var diagnostic in context.Diagnostics)
        {
            if (root?.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not BinaryExpressionSyntax comparison ||
                comparison.Kind() is not (SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression))
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(Title, token => CompareWithTolerance(context.Document, comparison, token), equivalenceKey: Title),
                diagnostic);
        }
    }

    private static async Task<Document> CompareWithTolerance(Document document, BinaryExpressionSyntax comparison, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
        var compared = model!.GetTypeInfo(comparison.Left, token).ConvertedType;
        var tolerance = compared?.SpecialType == SpecialType.System_Single ? FloatTolerance : DoubleTolerance;
        var equals = comparison.IsKind(SyntaxKind.EqualsExpression);

        var abs = SyntaxFactory.InvocationExpression(
            SyntaxFactory.ParseExpression("global::System.Math.Abs").WithAdditionalAnnotations(Simplifier.Annotation),
            SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(
                SyntaxFactory.BinaryExpression(
                    SyntaxKind.SubtractExpression,
                    Operand(comparison.Left),
                    SyntaxFactory.Token(SyntaxFactory.TriviaList(SyntaxFactory.Space), SyntaxKind.MinusToken, SyntaxFactory.TriviaList(SyntaxFactory.Space)),
                    Operand(comparison.Right))))));
        var replacement = SyntaxFactory.BinaryExpression(
                equals ? SyntaxKind.LessThanOrEqualExpression : SyntaxKind.GreaterThanExpression,
                abs,
                SyntaxFactory.Token(
                    SyntaxFactory.TriviaList(SyntaxFactory.Space),
                    equals ? SyntaxKind.LessThanEqualsToken : SyntaxKind.GreaterThanToken,
                    SyntaxFactory.TriviaList(SyntaxFactory.Space)),
                SyntaxFactory.ParseExpression(tolerance))
            .WithTriviaFrom(comparison);
        return document.WithSyntaxRoot(root!.ReplaceNode(comparison, replacement));
    }

    /// <summary>The operand in parentheses that the simplifier removes when the subtraction does not need them.</summary>
    private static ExpressionSyntax Operand(ExpressionSyntax operand) =>
        SyntaxFactory.ParenthesizedExpression(operand.WithoutTrivia()).WithAdditionalAnnotations(Simplifier.Annotation);
}
