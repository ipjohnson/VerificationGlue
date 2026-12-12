using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace VerificationGlue.Migrate.CodeFixes;

/// <summary>
/// Fixes VGX0002 by writing an xunit <c>Assert</c> call as the check that the diagnostic names, such as
/// <c>Assert.Equal(40, total)</c> as <c>total.Should().Be(40)</c> and <c>Assert.Throws&lt;T&gt;(action)</c> as
/// <c>ThrowsExactly&lt;T&gt;(action)</c>. It adds <c>using VerificationGlue.Fluent;</c>,
/// <c>using static VerificationGlue.VerifySyntax;</c> or <c>using VerificationGlue.Tests;</c> when the file needs it.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(XunitAssertCodeFix))]
[Shared]
public sealed class XunitAssertCodeFix : CodeFixProvider
{
    public const string Title = "Write the Assert call as a VerificationGlue check";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("VGX0002");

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
