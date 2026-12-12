using Microsoft.CodeAnalysis;

namespace VerificationGlue.Data.Generator;

internal static class Diagnostics
{
    private const string Category = "VerificationGlue.Data";

    private const string HelpLinkBase = "https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/";

    public static readonly DiagnosticDescriptor NoConstructor = new(
        id: "VGD0003",
        title: "A type that a plan must make has no accessible constructor",
        messageFormat: "'{0}' has no constructor that this assembly can call{1}. The generator writes no plan for '{2}', so a Generate call for it throws InvalidOperationException.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0003.md");

    public static readonly DiagnosticDescriptor NotCovered = new(
        id: "VGD0004",
        title: "No plan, generator or pattern makes the value of a member",
        messageFormat: "No plan, generator or pattern makes a value of '{0}'{1}, so the plan of '{2}' {3}. Put [DoNotGenerate] on the member if that is intended.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0004.md");

    // VGD0004 has two severities, and release tracking records one per ID. The release file lists the warning.
#pragma warning disable RS2001
    public static readonly DiagnosticDescriptor NotCoveredNeeded = new(
        id: "VGD0004",
        title: "No plan, generator or pattern makes a value that a plan must pass",
        messageFormat: "No plan, generator or pattern makes a value of '{0}'{1}{2}. The generator writes no plan for '{3}', so a Generate call for it throws InvalidOperationException.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0004.md");
#pragma warning restore RS2001

    public static readonly DiagnosticDescriptor OpenCycle = new(
        id: "VGD0005",
        title: "A cycle of members that no member can stop",
        messageFormat: "'{0}' reaches a cycle that no member can stop: {1}. Each member of it must have a value and is neither nullable nor a collection, so a Generate call for '{0}' throws InvalidOperationException.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0005.md");

    public static readonly DiagnosticDescriptor PatternNotDrawn = new(
        id: "VGD0006",
        title: "A regular expression that the generator cannot draw",
        messageFormat: "The pattern '{0}' of '{1}' {2}, so the plan of '{3}' gives the member a value that may not match it. Use the syntax that the page of VGD0006 lists, or set the member in the test.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0006.md");

    public static readonly DiagnosticDescriptor SelectorNotAPath = new(
        id: "VGD0007",
        title: "A Where selector that is not a member path",
        messageFormat: "The selector '{0}' of Where is not a member path: {1}. Overrides read the path from the selector's text and never call it, so the call throws ArgumentException. Select a property or field of the parameter, its members and the items of an array or list at a whole-number index, such as 't => t.Lines[0].Price'.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0007.md");

    public static readonly DiagnosticDescriptor GeneratorNotUsed = new(
        id: "VGD0008",
        title: "A generator attribute whose generator cannot fill what it is on",
        messageFormat: "{0} on {1} cannot fill it: {2}. The generated plan does not call this generator.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0008.md");

    public static readonly DiagnosticDescriptor RandomInGenerator = new(
        id: "VGD0009",
        title: "A generator that draws from System.Random",
        messageFormat: "'{0}' in '{1}', which implements IGenerator<T>, draws from System.Random. A seed does not replay its values, and a failing value cannot be reduced. Draw from context.Source.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0009.md");

    public static readonly DiagnosticDescriptor ProviderNotUsed = new(
        id: "VGD0010",
        title: "A [GenerateFor] provider that the plans cannot use",
        messageFormat: "{0} on '{1}' is not a provider the plans can use: {2}. The generated plans do not call it.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0010.md");

    public static readonly DiagnosticDescriptor ProvidersTie = new(
        id: "VGD0011",
        title: "Two providers that match one value at the same rank",
        messageFormat: "{0} match {1} at the same rank, so the generator cannot pick one. Remove one, or give one a name that matches fewer members.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0011.md");

    public static readonly DiagnosticDescriptor GenerateAsNotUsed = new(
        id: "VGD0012",
        title: "A [Generate(As)] whose pattern does not fill the parameter",
        messageFormat: "[Generate(As = \"{0}\")] on the parameter '{1}' does not fill it: no pattern named '{2}' fits {3}, or another rule of the parameter fills it first. The plan fills the parameter as if As were not set.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0012.md");

    public static readonly DiagnosticDescriptor NothingToBreak = new(
        id: "VGD0013",
        title: "Validity.Invalid on a type with no rule the generator can read",
        messageFormat: "{0} asks for an invalid '{1}', and '{1}' and the types its plan reaches have no validation rule the generator can read and break: {2}. It cannot make an invalid value, so the call throws InvalidOperationException. Add a validation attribute or a validator rule to a member, or remove Validity.Invalid.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0013.md");

    public static readonly DiagnosticDescriptor MarkMissed = new(
        id: "VGD0014",
        title: "Invalid() or Breaks(rule) on a member that has no such rule",
        messageFormat: "{0} on '{1}' of '{2}' asks for a {3} that the generator can break, and '{1}' has none: {4}. The call throws InvalidOperationException.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0014.md");

    public static readonly DiagnosticDescriptor ConstantBreaksRule = new(
        id: "VGD0015",
        title: "An override on a valid call whose constant breaks a declared rule",
        messageFormat: "Is({0}) on '{1}' of '{2}' breaks the rule {3}: {4}. The call asks for a valid value, so the value is not valid and the test does not test the valid path. Set a value that passes the rule, or use Breaks(Rule.{5}) to test the invalid path.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0015.md");

    public static readonly DiagnosticDescriptor RuleNotReached = new(
        id: "VGD0016",
        title: "A rule that construction cannot reach",
        messageFormat: "The rule {0} of '{1}' of '{2}', {3}, is left out: a guard clause of '{4}' reads the member, so construction throws on a value that breaks it. Validity.Invalid and EachInvalid break the other rules.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0016.md");

    public static readonly DiagnosticDescriptor PackNotRegistered = new(
        id: "VGD0017",
        title: "A [LanguagePack] class that the registration cannot make",
        messageFormat: "[LanguagePack] on '{0}' is not a pack the registration can make: {1}. The generator does not register it, so its culture gets English data.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0017.md");

    public static readonly DiagnosticDescriptor UnknownProfile = new(
        id: "VGD0018",
        title: "A profile that does not exist",
        messageFormat: "'{0}' is not a profile of generated data. The profiles are typical, boundary, realistic and hostile. {1}.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGD0018.md");
}
