using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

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

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("VGX0001");

    public override FixAllProvider GetFixAllProvider() =>
        FixAllProvider.Create(async (context, document, diagnostics) => await CheckRewrite.Rewrite(document, diagnostics, context.CancellationToken).ConfigureAwait(false));

    public override Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        foreach (var diagnostic in context.Diagnostics)
        {
            context.RegisterCodeFix(
                CodeAction.Create(Title, token => CheckRewrite.Rewrite(context.Document, ImmutableArray.Create(diagnostic), token), equivalenceKey: Title),
                diagnostic);
        }

        return Task.CompletedTask;
    }
}
