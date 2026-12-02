using Microsoft.CodeAnalysis;

namespace VerificationGlue.Mocks.Generator;

internal static class MockDiagnostics
{
    private const string Category = "VerificationGlue.Mocks";

    private const string HelpLinkBase = "https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/";

    public static readonly DiagnosticDescriptor TypeCannotBeMocked = new(
        id: "VGM0001",
        title: "Type cannot be mocked",
        messageFormat: "'{0}' cannot be mocked: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0001.md");

    public static readonly DiagnosticDescriptor MatcherWithoutPosition = new(
        id: "VGM0002",
        title: "Arg matcher is not an argument of a mock call",
        messageFormat: "'{0}' is not passed directly as an argument of a mock member, so its argument position is unknown and it waits for the next mock call",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0002.md");

    // VGM0002 has two severities, and release tracking records one per ID. The release file lists the warning.
#pragma warning disable RS2001
    public static readonly DiagnosticDescriptor MatcherInTypedSurface = new(
        id: "VGM0002",
        title: "NSubstitute-style Arg matcher passed to a typed Setup() or Calls() member",
        messageFormat: "'{0}' is an NSubstitute-style matcher, so this Arg<T> parameter matches only the default value and the matcher waits for the next mock call. Use '{1}'.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0002.md");
#pragma warning restore RS2001

    public static readonly DiagnosticDescriptor MemberCannotBeMocked = new(
        id: "VGM0003",
        title: "Member cannot be mocked",
        messageFormat: "'{0}.{1}' cannot be mocked: {2}. The generated member throws NotSupportedException.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0003.md");

    public static readonly DiagnosticDescriptor TypeNotDiscovered = new(
        id: "VGM0004",
        title: "Mock.Of<T>() reaches a type with no generated mock",
        messageFormat: "'{0}' calls Mock.Of<{1}>() with {1} = '{2}', but no mock of '{2}' is generated. Add [assembly: GenerateMock(typeof({2}))].",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0004.md",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor SetupWithoutMockCall = new(
        id: "VGM0005",
        title: "Setup or check is not on a mock call",
        messageFormat: "'{0}' is not a call to a mock member, so {1} would apply to whichever mock call came before it",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0005.md");

    public static readonly DiagnosticDescriptor CheckWithoutMockCall = new(
        id: "VGM0005",
        title: "Setup or check is not on a mock call",
        messageFormat: "'{0}' is not followed directly by a call to a mock member, so {1} would check whichever call the mock receives next",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0005.md");

    public static readonly DiagnosticDescriptor SetupOnNonVirtual = new(
        id: "VGM0006",
        title: "Setup or check on a member a class mock cannot override",
        messageFormat: "A class mock does not override '{0}', because it is not virtual or abstract, is sealed, or belongs to object, so {1} would apply to whichever mock call came before it",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0006.md");

    public static readonly DiagnosticDescriptor CheckOnNonVirtual = new(
        id: "VGM0006",
        title: "Setup or check on a member a class mock cannot override",
        messageFormat: "A class mock does not override '{0}', because it is not virtual or abstract, is sealed, or belongs to object, so {1} would check whichever call the mock receives next",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0006.md");

    public static readonly DiagnosticDescriptor NoConstructorFits = new(
        id: "VGM0008",
        title: "Constructor arguments that no constructor takes",
        messageFormat: "No constructor of '{0}' takes the arguments ({1}). Mock.Of<T>() receives each argument as object, so it must be an instance of its parameter's type, or null. The constructors are: {2}.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0008.md");

    public static readonly DiagnosticDescriptor ArgumentsForInterface = new(
        id: "VGM0008",
        title: "Constructor arguments that no constructor takes",
        messageFormat: "'{0}' is an interface, so its mock has no constructor and takes no constructor arguments",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0008.md");

    public static readonly DiagnosticDescriptor BeyondRecursionDepth = new(
        id: "VGM0007",
        title: "Return type is beyond the recursion depth",
        messageFormat: "'{0}.{1}' returns '{2}', which is beyond the recursion depth of {3}, so an unconfigured call returns null. Raise VerificationGlueMocksRecursionDepth to return a mock.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGM0007.md",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static DiagnosticDescriptor Find(string id) =>
        id == TypeCannotBeMocked.Id ? TypeCannotBeMocked : MemberCannotBeMocked;
}
