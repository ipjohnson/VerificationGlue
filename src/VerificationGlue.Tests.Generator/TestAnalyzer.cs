using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Shared;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// Reports the <c>[VerifyTest]</c> methods the runner cannot call (VGT0004), the attributes the
/// registration leaves out (VGT0006), test IDs that two tests share (VGT0001), <c>[Row]</c> values of a method
/// or a class that do not match their parameters (VGT0002), <c>[RunAfter]</c> cycles between schedule groups,
/// including a group that runs after an exclusive group (VGT0003), <c>[RowSource]</c> members that are missing or return the wrong shape (VGT0005)
/// or whose rows cannot get a test ID (VGT0026),
/// <c>[InvalidData]</c> tests whose first parameter cannot take a case (VGT0022), tests with <c>[Mock]</c>
/// or <c>[Fake&lt;TService&gt;]</c> parameters under a shared container that cannot take
/// overrides (VGT0008), containers that cannot be wired (VGT0009) or can be wired more than one way (VGT0010), and
/// DependencyModules.Testing attributes that the test's container does not apply (VGT0011), VerificationGlue
/// <c>[Mock]</c> attributes on parameters that the runner does not supply (VGT0012), and skip condition types
/// that do not fit the shape the generated code calls (VGT0013), negative <c>[TimeLimit]</c> values (VGT0014), and
/// <c>[Retry]</c> and <c>[Repeat]</c> attributes that are not valid (VGT0015), <c>[Fake&lt;TService&gt;]</c> parameters whose
/// fake the runner cannot create (VGT0016), <c>[Lease&lt;T&gt;]</c> attributes whose <c>T</c> has no pool (VGT0017), and
/// leases and pools whose counts no pool can grant (VGT0018), and <c>[EnvVar]</c> and other
/// <c>IOwnProcessMiddleware</c> attributes on a method or class none of whose tests has <c>[OwnProcess]</c> (VGT0020).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [Diagnostics.DuplicateUid, Diagnostics.RowMismatch, Diagnostics.RunAfterCycle, Diagnostics.RowSourceMismatch, Diagnostics.NotRunnable, Diagnostics.AttributeNotMaterialized,
            Diagnostics.SharedContainerWithoutChildOverrides, Diagnostics.ContainerNotWired, Diagnostics.ContainerWiredTwice, Diagnostics.TestingAttributeNotApplied, Diagnostics.UnreadMock,
            Diagnostics.SkipConditionMismatch, Diagnostics.NegativeTimeLimit, Diagnostics.InvalidAttempts, Diagnostics.FakeNotCreated,
            Diagnostics.LeaseWithoutPool, Diagnostics.InvalidPoolSize, Diagnostics.ManyCombinations, Diagnostics.OwnProcessMiddlewareNeverRuns,
            Diagnostics.InvalidDataMismatch, Diagnostics.RowSourceWithoutId];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (start.Compilation.GetTypeByMetadataName(KnownTypes.VerifyTestAttribute) is null)
            {
                return;
            }

            var uids = new ConcurrentBag<(string Uid, Location Location)>();
            var waits = new ConcurrentDictionary<(string From, string To, Location Location), byte>();
            var groups = new ConcurrentDictionary<string, bool>(System.StringComparer.Ordinal);
            var reported = new ConcurrentDictionary<SyntaxReference, byte>();
            var unappliedTesting = new ConcurrentDictionary<SyntaxReference, byte>();
            var reportedSkips = new ConcurrentDictionary<SyntaxReference, byte>();
            var reportedLeases = new ConcurrentDictionary<SyntaxReference, byte>();
            var pools = TestDiscovery.Pools(start.Compilation).ToList();
            var assemblyChecked = 0;
            var sent = new ConcurrentDictionary<(string Id, Location Location, string Message), byte>();
            var inherited = new System.Lazy<HashSet<IMethodSymbol>>(() => InheritedTests(start.Compilation), LazyThreadSafetyMode.ExecutionAndPublication);
            var ownProcessMiddleware = start.Compilation.GetTypeByMetadataName(KnownTypes.IOwnProcessMiddleware);
            var middlewareUses = new ConcurrentDictionary<Location, (string Name, string Target, bool Runs)>();

            start.RegisterSymbolAction(symbol =>
            {
                var method = (IMethodSymbol)symbol.Symbol;
                if (!TestDiscovery.IsTest(method))
                {
                    return;
                }

                var location = method.Locations.FirstOrDefault() ?? Location.None;
                if (TestDiscovery.WhyNotRunnable(method) is { } reason)
                {
                    symbol.ReportDiagnostic(Diagnostic.Create(Diagnostics.NotRunnable, location, method.Name, reason));
                    return;
                }

                if (TestDiscovery.OpenGenericType(method.ContainingType) is { } generic)
                {
                    if (method.IsStatic)
                    {
                        symbol.ReportDiagnostic(Diagnostic.Create(
                            Diagnostics.NotRunnable, location, method.Name,
                            $"is in the generic type {generic.Name}, and a static test is not inherited, so no closed class runs it"));
                    }
                    else if (!inherited.Value.Contains(method.OriginalDefinition))
                    {
                        symbol.ReportDiagnostic(Diagnostic.Create(
                            Diagnostics.NotRunnable, location, method.Name,
                            $"is in the generic type {generic.Name}, and no closed test class derives from it"));
                    }

                    return;
                }

                if (!TestDiscovery.RunsOnDeclaringClass(method))
                {
                    // Another assembly can derive from a public abstract class, so only a class that this
                    // compilation alone can derive from reports a test that no class runs.
                    if (!IsVisibleOutside(method.ContainingType) && !inherited.Value.Contains(method.OriginalDefinition))
                    {
                        symbol.ReportDiagnostic(Diagnostic.Create(
                            Diagnostics.NotRunnable, location, method.Name,
                            $"is in the abstract class {method.ContainingType.Name}, and no concrete test class derives from it"));
                    }

                    return;
                }

                AnalyzeTest(method, method.ContainingType, symbol);
            }, SymbolKind.Method);

            start.RegisterSymbolAction(symbol =>
            {
                var type = (INamedTypeSymbol)symbol.Symbol;
                foreach (var method in TestDiscovery.Inherited(type, symbol.Compilation))
                {
                    AnalyzeTest(method, type, symbol);
                }
            }, SymbolKind.NamedType);

            // Checks one test: method runs on testClass, which declares or inherits it. A method that several
            // classes run is checked once for each, so a diagnostic that does not depend on the class is sent once.
            void AnalyzeTest(IMethodSymbol method, INamedTypeSymbol testClass, SymbolAnalysisContext symbol)
            {
                void Report(Diagnostic diagnostic)
                {
                    if (sent.TryAdd((diagnostic.Id, diagnostic.Location, diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)), 0))
                    {
                        symbol.ReportDiagnostic(diagnostic);
                    }
                }

                var location = method.Locations.FirstOrDefault(candidate => candidate.IsInSource) ?? testClass.Locations.FirstOrDefault() ?? Location.None;
                uids.Add((TestDiscovery.Uid(method, testClass), location));
                var compilation = symbol.Compilation;
                var combinations = 0;
                var forms = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                foreach (var row in RowReader.Read(method, testClass, compilation))
                {
                    var rowLocation = row.Attribute.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation() ?? location;
                    if (row.Closed is { } closed && forms.Add(closed))
                    {
                        uids.Add((TestDiscovery.Uid(closed, testClass), location));
                    }

                    var fromValues = RowReader.IsValues(row.Attribute);
                    if (row.Error is not null)
                    {
                        Report(Diagnostic.Create(
                            Diagnostics.RowMismatch, rowLocation, fromValues ? "[Values]" : "[Row]", method.Name, row.Error,
                            fromValues ? "no combination is registered" : "the row is not registered"));
                        continue;
                    }

                    if (fromValues)
                    {
                        combinations++;
                    }

                    if (row.SharedUid is { } sharedUid)
                    {
                        uids.Add((sharedUid, rowLocation));
                    }
                }

                foreach (var row in RowReader.ReadClass(testClass, compilation))
                {
                    if (row.Attribute.ApplicationSyntaxReference is not { } rowSyntax || !reported.TryAdd(rowSyntax, 0))
                    {
                        continue;
                    }

                    var rowLocation = rowSyntax.GetSyntax(symbol.CancellationToken).GetLocation();
                    if (row.Error is not null)
                    {
                        symbol.ReportDiagnostic(Diagnostic.Create(
                            Diagnostics.RowMismatch, rowLocation, "[Row]", testClass.Name, row.Error, "no test of the class row is registered"));
                    }
                    else if (row.SharedUid is { } sharedUid)
                    {
                        uids.Add((sharedUid, rowLocation));
                    }
                }

                if (combinations > 1000)
                {
                    Report(Diagnostic.Create(
                        Diagnostics.ManyCombinations, location, method.Name, combinations.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)));
                }

                foreach (var source in RowSourceReader.Read(method, compilation, new TypeNames(compilation)))
                {
                    var sourceLocation = source.Attribute.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation() ?? location;
                    if (source.Error is not null)
                    {
                        Report(Diagnostic.Create(Diagnostics.RowSourceMismatch, sourceLocation, method.Name, source.Error));
                    }
                    else if (RowSourceReader.ValueWithoutId(source, compilation) is { } value)
                    {
                        Report(Diagnostic.Create(Diagnostics.RowSourceWithoutId, sourceLocation, method.Name, source.Member, value.ToDisplayString()));
                    }
                }

                if (InvalidDataReader.Read(method, compilation, new TypeNames(compilation)) is { Error: { } invalidError } invalidData)
                {
                    var invalidLocation = invalidData.Attribute.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation() ?? location;
                    Report(Diagnostic.Create(Diagnostics.InvalidDataMismatch, invalidLocation, method.Name, invalidError));
                }

                foreach (var skip in SkipConditionReader.Read(method, testClass, compilation))
                {
                    if (skip.Error is not null && !skip.Unresolved && skip.Attribute.ApplicationSyntaxReference is { } skipSyntax && reportedSkips.TryAdd(skipSyntax, 0))
                    {
                        symbol.ReportDiagnostic(Diagnostic.Create(
                            Diagnostics.SkipConditionMismatch, skipSyntax.GetSyntax(symbol.CancellationToken).GetLocation(), skip.ConditionName, skip.Error));
                    }
                }

                var schedule = TestDiscovery.Schedule(method, testClass, compilation);
                var group = schedule.Group;
                groups.AddOrUpdate(group, schedule.Exclusive, (_, exclusive) => exclusive || schedule.Exclusive);
                foreach (var (attribute, waitsOn) in TestDiscovery.RunAfter(testClass))
                {
                    var attributeLocation = attribute.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation() ?? location;
                    waits.TryAdd((group, waitsOn, attributeLocation), 0);
                }

                if (TestDiscovery.SharedContainerWithoutChildOverrides(method, testClass, compilation) is { } shared)
                {
                    Report(Diagnostic.Create(
                        Diagnostics.SharedContainerWithoutChildOverrides, location, method.Name, shared.Bootstrap, shared.Scope, shared.Parameters, shared.Instances));
                }

                if (TestDiscovery.Container(method, testClass, compilation) is { Problem: { } problem, Reason: { } why })
                {
                    Report(Diagnostic.Create(problem, location, method.Name, why));
                }

                foreach (var unapplied in TestDiscovery.UnappliedTestingAttributes(method, testClass, compilation, out var unappliedReason))
                {
                    if (unapplied.ApplicationSyntaxReference is { } syntax && unappliedTesting.TryAdd(syntax, 0))
                    {
                        symbol.ReportDiagnostic(Diagnostic.Create(
                            Diagnostics.TestingAttributeNotApplied, syntax.GetSyntax(symbol.CancellationToken).GetLocation(),
                            unapplied.AttributeClass!.ToDisplayString(), method.Name, unappliedReason));
                    }
                }

                Check(method.GetAttributes(), compilation, reported, symbol.ReportDiagnostic, symbol.CancellationToken, TestDiscovery.ConstructsUnresolved(method, testClass, compilation));
                foreach (var parameter in method.Parameters)
                {
                    Check(parameter.GetAttributes(), compilation, reported, symbol.ReportDiagnostic, symbol.CancellationToken);
                    ReportFake(parameter, compilation, reported, symbol);
                }

                if (TestDiscovery.Constructor(method, testClass, compilation) is { } constructor)
                {
                    foreach (var parameter in constructor.Parameters)
                    {
                        Check(parameter.GetAttributes(), compilation, reported, symbol.ReportDiagnostic, symbol.CancellationToken);
                        ReportFake(parameter, compilation, reported, symbol);
                    }
                }

                Check(TestDiscovery.ClassAttributes(testClass), compilation, reported, symbol.ReportDiagnostic, symbol.CancellationToken, TestDiscovery.ConstructsUnresolved(testClass, compilation));
                var methodName = method.ContainingType.ToDisplayString() + "." + method.Name;
                ReportNegativeTimeLimits(method.GetAttributes(), methodName, reported, symbol);
                ReportInvalidAttempts(method.GetAttributes(), methodName, reported, symbol);
                ReportLeases(method.GetAttributes(), methodName, pools, reportedLeases, symbol);
                for (var type = testClass; type is not null && type.SpecialType != SpecialType.System_Object; type = type.BaseType)
                {
                    ReportNegativeTimeLimits(type.GetAttributes(), type.ToDisplayString(), reported, symbol);
                    ReportInvalidAttempts(type.GetAttributes(), type.ToDisplayString(), reported, symbol);
                    ReportLeases(type.GetAttributes(), type.ToDisplayString(), pools, reportedLeases, symbol);
                }

                if (ownProcessMiddleware is not null)
                {
                    RecordOwnProcessMiddleware(method, testClass, ownProcessMiddleware, middlewareUses, symbol.CancellationToken);
                }

                if (Interlocked.Exchange(ref assemblyChecked, 1) == 0)
                {
                    Check(compilation.Assembly.GetAttributes(), compilation, reported, symbol.ReportDiagnostic, symbol.CancellationToken, TestDiscovery.ConstructsUnresolved(compilation));
                    ReportNegativeTimeLimits(compilation.Assembly.GetAttributes(), "the assembly " + compilation.AssemblyName, reported, symbol);
                    ReportInvalidAttempts(compilation.Assembly.GetAttributes(), "the assembly " + compilation.AssemblyName, reported, symbol);
                    ReportPoolSizes(pools, symbol);
                }
            }

            if (start.Compilation.GetTypeByMetadataName(MockAttributeNames.VerificationGlue) is { } mock)
            {
                var hint = start.Compilation.GetTypeByMetadataName(MockAttributeNames.DependencyModules) is null
                    ? ". Remove the [Mock], or take the mock as a parameter of the test"
                    : ". DependencyModules.Testing.Attributes.MockAttribute is the likely intent. The global alias binds the bare [Mock], so add 'using DependencyModulesMock = DependencyModules.Testing.Attributes.MockAttribute;' and write [DependencyModulesMock]";
                start.RegisterSyntaxNodeAction(node => ReportUnreadMocks(node, mock, hint), SyntaxKind.Parameter);
            }

            start.RegisterCompilationEndAction(end =>
            {
                foreach (var group in uids.GroupBy(entry => entry.Uid, System.StringComparer.Ordinal).Where(group => group.Count() > 1))
                {
                    foreach (var (uid, location) in group.OrderBy(entry => entry.Location.SourceTree?.FilePath, System.StringComparer.Ordinal).ThenBy(entry => entry.Location.SourceSpan.Start))
                    {
                        end.ReportDiagnostic(Diagnostic.Create(Diagnostics.DuplicateUid, location, uid));
                    }
                }

                ReportCycles(waits.Keys, groups, end.ReportDiagnostic);
                foreach (var use in middlewareUses.Where(use => !use.Value.Runs)
                    .OrderBy(use => use.Key.SourceTree?.FilePath, System.StringComparer.Ordinal).ThenBy(use => use.Key.SourceSpan.Start))
                {
                    end.ReportDiagnostic(Diagnostic.Create(Diagnostics.OwnProcessMiddlewareNeverRuns, use.Key, use.Value.Name, use.Value.Target));
                }
            });
        });
    }

    /// <summary>
    /// Records each <c>IOwnProcessMiddleware</c> attribute on <paramref name="method"/> and on the classes that
    /// <paramref name="testClass"/> takes its class attributes from, and whether this test runs it. An attribute
    /// runs when at least one test it applies to has <c>[OwnProcess]</c>. An assembly attribute is not recorded,
    /// because it applies only to the tests with <c>[OwnProcess]</c> and a project may have none yet.
    /// </summary>
    private static void RecordOwnProcessMiddleware(
        IMethodSymbol method,
        INamedTypeSymbol testClass,
        INamedTypeSymbol middleware,
        ConcurrentDictionary<Location, (string Name, string Target, bool Runs)> uses,
        CancellationToken cancellationToken)
    {
        var runs = TestDiscovery.OwnProcess(method, testClass);
        foreach (var attribute in method.GetAttributes())
        {
            Record(attribute, method.ContainingType.ToDisplayString() + "." + method.Name);
        }

        var chain = new List<INamedTypeSymbol>();
        for (var type = testClass; type is not null && type.SpecialType != SpecialType.System_Object; type = type.BaseType)
        {
            chain.Add(type);
        }

        foreach (var attribute in TestDiscovery.ClassAttributes(testClass))
        {
            if (attribute.ApplicationSyntaxReference is { } syntax)
            {
                var owner = chain.FirstOrDefault(type => type.GetAttributes().Any(candidate =>
                    candidate.ApplicationSyntaxReference is { } reference && reference.SyntaxTree == syntax.SyntaxTree && reference.Span == syntax.Span)) ?? testClass;
                Record(attribute, owner.ToDisplayString());
            }
        }

        void Record(AttributeData attribute, string target)
        {
            if (attribute.AttributeClass is { } attributeClass &&
                attributeClass.AllInterfaces.Contains(middleware, SymbolEqualityComparer.Default) &&
                attribute.ApplicationSyntaxReference is { } syntax)
            {
                var name = attributeClass.Name.EndsWith("Attribute", System.StringComparison.Ordinal) ? attributeClass.Name.Substring(0, attributeClass.Name.Length - "Attribute".Length) : attributeClass.Name;
                uses.AddOrUpdate(syntax.GetSyntax(cancellationToken).GetLocation(), (name, target, runs), (_, old) => old.Runs || !runs ? old : (old.Name, old.Target, true));
            }
        }
    }

    /// <summary>The original definitions of the methods that a class of <paramref name="compilation"/> inherits as tests.</summary>
    private static HashSet<IMethodSymbol> InheritedTests(Compilation compilation)
    {
        var methods = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        var types = new Stack<INamespaceOrTypeSymbol>();
        types.Push(compilation.Assembly.GlobalNamespace);
        while (types.Count > 0)
        {
            foreach (var member in types.Pop().GetMembers().OfType<INamespaceOrTypeSymbol>())
            {
                types.Push(member);
                if (member is INamedTypeSymbol type)
                {
                    methods.UnionWith(TestDiscovery.Inherited(type, compilation).Select(method => method.OriginalDefinition));
                }
            }
        }

        return methods;
    }

    /// <summary>True when <paramref name="type"/> and each type around it are public, so another assembly can derive from it.</summary>
    private static bool IsVisibleOutside(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility != Accessibility.Public)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reports a <c>[Fake&lt;TService&gt;]</c> on <paramref name="parameter"/> whose fake the runner cannot create, once (VGT0016).</summary>
    private static void ReportFake(IParameterSymbol parameter, Compilation compilation, ConcurrentDictionary<SyntaxReference, byte> reported, SymbolAnalysisContext symbol)
    {
        if (TestDiscovery.FakeAttribute(parameter) is { ApplicationSyntaxReference: { } syntax } &&
            TestDiscovery.FakeService(parameter) is { } service &&
            TestDiscovery.WhyNotFake(parameter, service, compilation) is { } why &&
            reported.TryAdd(syntax, 0))
        {
            symbol.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.FakeNotCreated, syntax.GetSyntax(symbol.CancellationToken).GetLocation(),
                service.Name, parameter.Name, parameter.ContainingSymbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat), why));
        }
    }

    /// <summary>Reports each negative <c>[TimeLimit]</c> in <paramref name="attributes"/> once (VGT0014).</summary>
    private static void ReportNegativeTimeLimits(
        IEnumerable<AttributeData> attributes,
        string target,
        ConcurrentDictionary<SyntaxReference, byte> reported,
        SymbolAnalysisContext symbol)
    {
        foreach (var attribute in TestDiscovery.NegativeTimeLimits(attributes))
        {
            if (attribute.ApplicationSyntaxReference is { } syntax && reported.TryAdd(syntax, 0))
            {
                symbol.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.NegativeTimeLimit, syntax.GetSyntax(symbol.CancellationToken).GetLocation(), target, attribute.ConstructorArguments[0].Value));
            }
        }
    }

    /// <summary>
    /// Reports each <c>[Lease&lt;T&gt;]</c> in <paramref name="attributes"/> whose <c>T</c> has no pool (VGT0017), or
    /// whose <c>Count</c> is below 1 or above its pool's <c>Size</c> (VGT0018), once.
    /// </summary>
    private static void ReportLeases(
        IEnumerable<AttributeData> attributes,
        string target,
        List<(AttributeData Attribute, ITypeSymbol Type, int Size)> pools,
        ConcurrentDictionary<SyntaxReference, byte> reported,
        SymbolAnalysisContext symbol)
    {
        var seen = new List<ITypeSymbol>();
        foreach (var (attribute, type, count) in TestDiscovery.LeaseAttributes(attributes))
        {
            if (type.TypeKind == TypeKind.Error || attribute.ApplicationSyntaxReference is not { } syntax)
            {
                continue;
            }

            var name = type.Name;
            var twice = seen.Any(earlier => SymbolEqualityComparer.Default.Equals(earlier, type));
            seen.Add(type);
            var pool = pools.FirstOrDefault(candidate => SymbolEqualityComparer.Default.Equals(candidate.Type, type));
            var diagnostic =
                twice ? Diagnostic.Create(
                    Diagnostics.InvalidPoolSize, syntax.GetSyntax(symbol.CancellationToken).GetLocation(),
                    $"{target} has more than one [Lease<{name}>]. Keep one, with the Count of instances that each test holds.")
                : pool.Attribute is null ? Diagnostic.Create(Diagnostics.LeaseWithoutPool, syntax.GetSyntax(symbol.CancellationToken).GetLocation(), name, target)
                : count < 1 ? Diagnostic.Create(
                    Diagnostics.InvalidPoolSize, syntax.GetSyntax(symbol.CancellationToken).GetLocation(),
                    $"The [Lease<{name}>] on {target} has Count = {count}. A lease takes at least 1 instance.")
                : pool.Size >= 1 && count > pool.Size ? Diagnostic.Create(
                    Diagnostics.InvalidPoolSize, syntax.GetSyntax(symbol.CancellationToken).GetLocation(),
                    $"The [Lease<{name}>] on {target} has Count = {count}, but the [Pool<{name}>] of the assembly holds {pool.Size}, so the test could never start. Lower the Count or raise the pool's Size.")
                : null;
            if (diagnostic is not null && reported.TryAdd(syntax, 0))
            {
                symbol.ReportDiagnostic(diagnostic);
            }
        }
    }

    /// <summary>Reports each <c>[assembly: Pool&lt;T&gt;]</c> whose <c>Size</c> is below 1, and each after the first of one <c>T</c> (VGT0018).</summary>
    private static void ReportPoolSizes(List<(AttributeData Attribute, ITypeSymbol Type, int Size)> pools, SymbolAnalysisContext symbol)
    {
        for (var i = 0; i < pools.Count; i++)
        {
            var (attribute, type, size) = pools[i];
            var message =
                pools.Take(i).Any(earlier => SymbolEqualityComparer.Default.Equals(earlier.Type, type))
                    ? $"The assembly declares more than one [Pool<{type.Name}>]. Declare one pool for each type."
                : size < 1 ? $"The [Pool<{type.Name}>] of the assembly has Size = {size}. A pool holds at least 1 instance."
                : null;
            if (message is not null && attribute.ApplicationSyntaxReference is { } syntax)
            {
                symbol.ReportDiagnostic(Diagnostic.Create(Diagnostics.InvalidPoolSize, syntax.GetSyntax(symbol.CancellationToken).GetLocation(), message));
            }
        }
    }

    /// <summary>
    /// Reports each <c>[Retry]</c> with a negative count or <c>Delay</c>, each <c>[Repeat]</c> below 1, and the
    /// second of a <c>[Retry]</c> and a <c>[Repeat]</c> on the same target, once each (VGT0015).
    /// </summary>
    private static void ReportInvalidAttempts(
        IEnumerable<AttributeData> attributes,
        string target,
        ConcurrentDictionary<SyntaxReference, byte> reported,
        SymbolAnalysisContext symbol)
    {
        var first = true;
        foreach (var attribute in TestDiscovery.AttemptAttributes(attributes))
        {
            var isRetry = attribute.AttributeClass!.ToDisplayString() == KnownTypes.RetryAttribute;
            var count = TestDiscovery.AttemptCount(attribute);
            var delay = isRetry ? TestDiscovery.RetryDelay(attribute) : 0;
            var message =
                isRetry && count < 0 ? $"The [Retry] on {target} is {count}. A retry count is 0 or more."
                : !isRetry && count < 1 ? $"The [Repeat] on {target} is {count}. A repeat count is 1 or more."
                : delay < 0 ? $"The Delay of the [Retry] on {target} is {delay} ms. A delay is 0 or more milliseconds."
                : !first ? $"{target} has both [Retry] and [Repeat]. Keep one of them, because the runner reads one attempt setting for each method, class and assembly."
                : null;
            first = false;
            if (message is not null && attribute.ApplicationSyntaxReference is { } syntax && reported.TryAdd(syntax, 0))
            {
                symbol.ReportDiagnostic(Diagnostic.Create(Diagnostics.InvalidAttempts, syntax.GetSyntax(symbol.CancellationToken).GetLocation(), message));
            }
        }
    }

    /// <summary>
    /// Reports each VerificationGlue <c>[Mock]</c> written on <paramref name="node"/> when the runner does
    /// not supply the parameter (VGT0012). The runner supplies the parameters of a test method and of an instance constructor of a type that declares or inherits one.
    /// </summary>
    private static void ReportUnreadMocks(SyntaxNodeAnalysisContext node, INamedTypeSymbol mock, string hint)
    {
        var syntax = (ParameterSyntax)node.Node;
        if (syntax.AttributeLists.Count == 0 ||
            node.SemanticModel.GetDeclaredSymbol(syntax, node.CancellationToken) is not { } parameter ||
            IsSuppliedByRunner(parameter.ContainingSymbol, node.SemanticModel.Compilation))
        {
            return;
        }

        foreach (var attribute in parameter.GetAttributes())
        {
            // A partial method merges the attributes of both parts, so report only the ones on this syntax.
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, mock) &&
                attribute.ApplicationSyntaxReference is { } reference &&
                reference.SyntaxTree == syntax.SyntaxTree &&
                syntax.Span.Contains(reference.Span))
            {
                node.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.UnreadMock, reference.GetSyntax(node.CancellationToken).GetLocation(),
                    parameter.Name, parameter.ContainingSymbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat), hint));
            }
        }
    }

    private static bool IsSuppliedByRunner(ISymbol owner, Compilation compilation)
    {
        if (owner is not IMethodSymbol method)
        {
            return false;
        }

        return TestDiscovery.IsTest(method) ||
            (method is { MethodKind: MethodKind.Constructor, IsStatic: false } &&
             (method.ContainingType.GetMembers().OfType<IMethodSymbol>().Any(TestDiscovery.IsTest) || TestDiscovery.Inherited(method.ContainingType, compilation).Count > 0));
    }

    /// <summary>
    /// Reports each <c>[RunAfter]</c> whose group can be reached again from the group it waits on, with
    /// the shortest path back. An exclusive group in <paramref name="groups"/> waits on every group of
    /// tests that is not exclusive, so a group that runs after an exclusive group closes a loop.
    /// </summary>
    private static void ReportCycles(
        IEnumerable<(string From, string To, Location Location)> waits,
        IReadOnlyDictionary<string, bool> groups,
        System.Action<Diagnostic> report)
    {
        var edges = waits
            .OrderBy(wait => wait.Location.SourceTree?.FilePath, System.StringComparer.Ordinal)
            .ThenBy(wait => wait.Location.SourceSpan.Start)
            .ToList();
        var next = edges
            .GroupBy(edge => edge.From, System.StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(edge => edge.To).Distinct(System.StringComparer.Ordinal).ToList(), System.StringComparer.Ordinal);
        var shared = groups.Where(group => !group.Value).Select(group => group.Key).OrderBy(name => name, System.StringComparer.Ordinal).ToList();
        foreach (var exclusive in groups.Where(group => group.Value).Select(group => group.Key))
        {
            if (!next.TryGetValue(exclusive, out var following))
            {
                following = [];
                next.Add(exclusive, following);
            }

            following.AddRange(shared.Where(name => !following.Contains(name, System.StringComparer.Ordinal)));
        }

        foreach (var (from, to, location) in edges)
        {
            if (Path(next, to, from) is { } path)
            {
                var cycle = new[] { from }.Concat(path).ToList();
                var alone = cycle.Zip(cycle.Skip(1), (first, second) => (first, second))
                    .Where(step => IsExclusive(step.first) && !IsExclusive(step.second))
                    .Select(step => step.first)
                    .FirstOrDefault();
                var because = alone is null ? "" : $", because the exclusive group '{alone}' starts only after every group that is not exclusive has finished";
                report(Diagnostic.Create(Diagnostics.RunAfterCycle, location, from, to, string.Join(" -> ", cycle), because));
            }
        }

        bool IsExclusive(string group) => groups.TryGetValue(group, out var exclusive) && exclusive;
    }

    /// <summary>The shortest list of groups from <paramref name="start"/> to <paramref name="target"/>, both included, or null.</summary>
    private static List<string>? Path(Dictionary<string, List<string>> next, string start, string target)
    {
        var previous = new Dictionary<string, string?>(System.StringComparer.Ordinal) { [start] = null };
        var queue = new Queue<string>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var group = queue.Dequeue();
            if (group == target)
            {
                var path = new List<string>();
                for (string? step = group; step is not null; step = previous[step])
                {
                    path.Add(step);
                }

                path.Reverse();
                return path;
            }

            foreach (var following in next.TryGetValue(group, out var list) ? list : [])
            {
                if (!previous.ContainsKey(following))
                {
                    previous.Add(following, group);
                    queue.Enqueue(following);
                }
            }
        }

        return null;
    }

    private static void Check(
        ImmutableArray<AttributeData> attributes,
        Compilation compilation,
        ConcurrentDictionary<SyntaxReference, byte> reported,
        System.Action<Diagnostic> report,
        CancellationToken cancellationToken,
        UnresolvedAttributes fromSyntax = UnresolvedAttributes.None)
    {
        foreach (var attribute in attributes)
        {
            if (AttributeMaterializer.IsSkipped(attribute) ||
                RowReader.IsRow(attribute) ||
                RowReader.IsValues(attribute) ||
                attribute.ApplicationSyntaxReference is not { } syntax ||
                AttributeMaterializer.WhyNotMaterialized(attribute, compilation, fromSyntax) is not { } reason ||
                !reported.TryAdd(syntax, 0))
            {
                continue;
            }

            var name = attribute.AttributeClass is { TypeKind: not TypeKind.Error } type
                ? type.ToDisplayString()
                : syntax.GetSyntax(cancellationToken).ToString();
            report(Diagnostic.Create(Diagnostics.AttributeNotMaterialized, syntax.GetSyntax(cancellationToken).GetLocation(), name, reason));
        }
    }
}
