using Microsoft.CodeAnalysis;

namespace VerificationGlue.Tests.Generator;

internal static class Diagnostics
{
    private const string Category = "VerificationGlue.Tests";

    private const string HelpLinkBase = "https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/";

    public static readonly DiagnosticDescriptor DuplicateUid = new(
        id: "VGT0001",
        title: "Two tests have the same ID",
        messageFormat: "The test ID '{0}' is also the ID of another test. Each test ID must be unique.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0001.md",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor RowMismatch = new(
        id: "VGT0002",
        title: "A [Row] or a [Values] does not match the parameters it gives values to",
        messageFormat: "The {0} on '{1}' {2}, so {3}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0002.md");

    public static readonly DiagnosticDescriptor RunAfterCycle = new(
        id: "VGT0003",
        title: "[RunAfter] makes schedule groups wait on each other",
        messageFormat: "[RunAfter(\"{1}\")] makes the schedule group '{0}' wait on itself through {2}, so none of these groups can start{3}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0003.md",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor NotRunnable = new(
        id: "VGT0004",
        title: "A [VerifyTest] method cannot run",
        messageFormat: "The [VerifyTest] method '{0}' {1}, so the runner does not register it",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0004.md");

    public static readonly DiagnosticDescriptor RowSourceMismatch = new(
        id: "VGT0005",
        title: "A [RowSource] member is missing or returns the wrong shape",
        messageFormat: "The [RowSource] on '{0}' {1}, so its rows are not registered",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0005.md");

    public static readonly DiagnosticDescriptor RowSourceWithoutId = new(
        id: "VGT0026",
        title: "The rows of a [RowSource] cannot get a test ID",
        messageFormat: "The [RowSource] on '{0}' names '{1}', whose rows hold a value of type {2}. Such a value gives its row no test ID, so the row fails discovery. Set DeterministicReplay = true on the [RowSource] when the member returns the same rows in the same order in every process. Otherwise replace it with an ITestDataSource attribute that sets TestRow.Key on each row.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0026.md");

    public static readonly DiagnosticDescriptor InvalidDataMismatch = new(
        id: "VGT0022",
        title: "An [InvalidData] test cannot take the cases of its first parameter",
        messageFormat: "The [InvalidData] on '{0}' {1}, so its rows are not registered",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0022.md");

    public static readonly DiagnosticDescriptor AttributeNotMaterialized = new(
        id: "VGT0006",
        title: "An attribute is not passed to extension points",
        messageFormat: "The attribute '{0}' is not passed to extension points, because {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0006.md");

    public static readonly DiagnosticDescriptor SharedContainerWithoutChildOverrides = new(
        id: "VGT0008",
        title: "A test with [Mock] or [Fake<TService>] parameters uses a shared container that cannot take overrides",
        messageFormat: "The test '{0}' has {3} parameters, but its container {1} is shared with Scope = {2} and {1} does not implement ISupportsChildOverrides, so the system under test would not receive the {4}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0008.md");

    public static readonly DiagnosticDescriptor ContainerNotWired = new(
        id: "VGT0009",
        title: "The container of a test cannot be wired",
        messageFormat: "The container of the test '{0}' cannot be wired, because {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0009.md");

    public static readonly DiagnosticDescriptor ContainerWiredTwice = new(
        id: "VGT0010",
        title: "A test's container can be wired more than one way",
        messageFormat: "The container of the test '{0}' can be wired more than one way, because {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0010.md");

    public static readonly DiagnosticDescriptor TestingAttributeNotApplied = new(
        id: "VGT0011",
        title: "A DependencyModules.Testing attribute is not applied",
        messageFormat: "The attribute '{0}' of the test '{1}' is not applied, because {2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0011.md");

    public static readonly DiagnosticDescriptor UnreadMock = new(
        id: "VGT0012",
        title: "VerificationGlue.Tests does not read a [Mock] on this parameter",
        messageFormat: "The [Mock] on the parameter '{0}' of '{1}' is VerificationGlue.Mocks.MockAttribute, and the runner supplies only the parameters of a [VerifyTest] method and of its class's constructor, so VerificationGlue.Tests does not read it{2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0012.md");

    public static readonly DiagnosticDescriptor SkipConditionMismatch = new(
        id: "VGT0013",
        title: "A skip condition does not fit the shape the generated code calls",
        messageFormat: "The skip condition '{0}' {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0013.md");

    public static readonly DiagnosticDescriptor NegativeTimeLimit = new(
        id: "VGT0014",
        title: "A time limit is negative",
        messageFormat: "The [TimeLimit] on {0} is {1} ms. A time limit is 0 for no limit or a positive number of milliseconds.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0014.md");

    public static readonly DiagnosticDescriptor InvalidAttempts = new(
        id: "VGT0015",
        title: "A [Retry] or [Repeat] is not valid",
        messageFormat: "{0}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0015.md");

    public static readonly DiagnosticDescriptor FakeNotCreated = new(
        id: "VGT0016",
        title: "The runner cannot create the fake of a [Fake<TService>] parameter",
        messageFormat: "The runner cannot create the [Fake<{0}>] parameter '{1}' of '{2}', because {3}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0016.md");

    public static readonly DiagnosticDescriptor LeaseWithoutPool = new(
        id: "VGT0017",
        title: "A [Lease<T>] names a type that has no [Pool<T>]",
        messageFormat: "The [Lease<{0}>] on {1} names no pool, because the assembly declares no [assembly: Pool<{0}>]. Add [assembly: Pool<{0}>(Size = n)].",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0017.md");

    public static readonly DiagnosticDescriptor InvalidPoolSize = new(
        id: "VGT0018",
        title: "A pool holds fewer instances than a lease asks for",
        messageFormat: "{0}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0018.md");

    public static readonly DiagnosticDescriptor ManyCombinations = new(
        id: "VGT0019",
        title: "The [Values] of a test give more than 1,000 combinations",
        messageFormat: "The [Values] on '{0}' give {1} combinations, which is more than 1,000. Each one is registered as a test.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0019.md");

    public static readonly DiagnosticDescriptor OwnProcessMiddlewareNeverRuns = new(
        id: "VGT0020",
        title: "An [EnvVar] or IOwnProcessMiddleware attribute is on tests without [OwnProcess]",
        messageFormat: "The [{0}] on {1} never runs, because no test it applies to has [OwnProcess]. It runs in the runner's process around the child process of a test with [OwnProcess].",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0020.md",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor NoCheck = new(
        id: "VGT0021",
        title: "A test makes no check",
        messageFormat: "{0} makes no check. A test that makes no check passes when the code returns a wrong value. Add a check, or add [AllowNoChecks] when the test checks only that the code does not throw.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0021.md",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor OtherFrameworkTest = new(
        id: "VGT0023",
        title: "A test of another framework does not run",
        messageFormat: "'{0}' has the {1} attribute [{2}] and no [VerifyTest]. VerificationGlue.Tests does not run it. Write the test with [VerifyTest].",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0023.md");

    public static readonly DiagnosticDescriptor TestAttributeName = new(
        id: "VGT0024",
        title: "A test attribute's name does not end in Test",
        messageFormat: "'{0}' has [{1}], whose class implements ITestAttribute, but the generator does not discover '{0}' as a test, because the name of a test attribute must end in Test. Name the attribute class so that it ends in Test, and write the attribute with that name.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0024.md");

    public static readonly DiagnosticDescriptor UnknownBenchmarkMethod = new(
        id: "VGT0025",
        title: "A benchmark test names a method that does not run",
        messageFormat: "{0}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0025.md");

    public static readonly DiagnosticDescriptor VersionMismatch = new(
        id: "VGT0007",
        title: "VerificationGlue version does not match VerificationGlue.Tests",
        messageFormat: "The project references VerificationGlue {0}, but VerificationGlue.Tests {1} requires VerificationGlue {1}. Reference the same version of both packages.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkBase + "VGT0007.md");
}
