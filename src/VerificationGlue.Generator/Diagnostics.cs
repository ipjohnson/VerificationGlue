using Microsoft.CodeAnalysis;

namespace VerificationGlue.Generator;

internal static class Diagnostics
{
    private const string Category = "VerificationGlue";

    private const string HelpLinkBase = "https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/";

    public static readonly DiagnosticDescriptor CheckWithoutScope = new(
        id: "VG0007",
        title: "Check where no VerifyScope can report it",
        messageFormat: "{0} in {1} runs where no VerifyScope can be open, so a failure throws at once. Use {2} instead.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VG0007.md");

    public static readonly DiagnosticDescriptor EquivalenceOption = new(
        id: "VG0010",
        title: "A VerifyEquivalent option does not name a member the comparer reads",
        messageFormat: "The {0} option '{1}' is not applied, because {2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VG0010.md");

    public static readonly DiagnosticDescriptor EquivalenceUnwalked = new(
        id: "VG0011",
        title: "VerifyEquivalent compares a type it cannot walk with Equals",
        messageFormat: "{0} compares '{1}' {2}, because {3}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VG0011.md");

    public static readonly DiagnosticDescriptor HelperLineLost = new(
        id: "VG0012",
        title: "A [VerifyHelper] method does not get the line that calls it here",
        messageFormat: "A failure in '{0}' does not name this line, because {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VG0012.md");

    public static readonly DiagnosticDescriptor ShouldlyCall = new(
        id: "VG0015",
        title: "A Shouldly call has a fluent check",
        messageFormat: "'{0}' can be written as '{1}', which fails wherever the Shouldly call fails",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VG0015.md");

    public static readonly DiagnosticDescriptor EquivalenceTypeParameter = new(
        id: "VG0016",
        title: "VerifyEquivalent is called with a type parameter",
        messageFormat: "{0} compares '{1}' with Equals unless another call compares the closed type, because the generator cannot write a comparer for {2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VG0016.md");
}
