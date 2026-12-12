using Microsoft.CodeAnalysis;

namespace VerificationGlue.Migrate.Analyzers;

internal static class Diagnostics
{
    private const string Category = "VerificationGlue.Migrate";

    private const string HelpLinkBase = "https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/";

    public static readonly DiagnosticDescriptor ShouldlyCall = new(
        id: "VGX0001",
        title: "A Shouldly call has a fluent check",
        messageFormat: "'{0}' can be written as '{1}', which fails wherever the Shouldly call fails",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGX0001.md");
}
