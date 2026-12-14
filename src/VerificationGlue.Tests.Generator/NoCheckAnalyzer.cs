using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// Reports a test method, such as a <c>[VerifyTest]</c> method, that makes no check (VGT0021). It reads the body of each method of the
/// compilation once, records whether the body calls a check that <see cref="CheckLibraries.IsCheck"/> knows and which
/// methods of the compilation it calls, and decides each test at the end of the compilation. A call through a
/// delegate, an interface, or an abstract, virtual or override member is not followed. A test that never passes,
/// because <c>[Skip]</c> is on it or its class or its body calls <c>Skip.Test</c>, is not reported. An
/// <c>[AllocationTest]</c> is not reported, because the runner counts its measurement as a check. A project that sets
/// VGT0021 to <c>none</c> does not run it.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NoCheckAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.NoCheck];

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

            var assembly = start.Compilation.Assembly;
            var bodies = new ConcurrentDictionary<IMethodSymbol, Body>(SymbolEqualityComparer.Default);
            var tests = new ConcurrentBag<IMethodSymbol>();

            start.RegisterOperationBlockStartAction(block =>
            {
                if (block.OwningSymbol is not IMethodSymbol owner)
                {
                    return;
                }

                var body = new Body();
                block.RegisterOperationAction(operation =>
                {
                    var target = ((IInvocationOperation)operation.Operation).TargetMethod;
                    if (CheckLibraries.IsCheck(target))
                    {
                        body.Checks = true;
                    }
                    else if (target is { Name: "Test", ContainingType: { Name: "Skip" } skip } && skip.ToDisplayString() == KnownTypes.Skip)
                    {
                        body.SkipsAlways = true;
                    }
                    else if (Followed(target, assembly))
                    {
                        lock (body)
                        {
                            body.Calls.Add(target.OriginalDefinition);
                        }
                    }
                }, OperationKind.Invocation);
                block.RegisterOperationBlockEndAction(_ =>
                {
                    bodies[owner.OriginalDefinition] = body;
                    if (!owner.IsAbstract && TestDiscovery.IsTest(owner))
                    {
                        tests.Add(owner);
                    }
                });
            });

            start.RegisterCompilationEndAction(end =>
            {
                var decided = new Dictionary<IMethodSymbol, bool>(SymbolEqualityComparer.Default);
                foreach (var test in tests)
                {
                    if (TestDiscovery.WhyNotRunnable(test) is not null ||
                        TestDiscovery.AllowNoChecks(test, test.ContainingType, end.Compilation) == true ||
                        IsAllocationTest(test) ||
                        SkipsAlways(test, bodies) ||
                        Checks(test.OriginalDefinition, bodies, decided))
                    {
                        continue;
                    }

                    end.ReportDiagnostic(Diagnostic.Create(Diagnostics.NoCheck, test.Locations.FirstOrDefault() ?? Location.None, test.Name));
                }
            });
        });
    }

    /// <summary>
    /// True when <paramref name="test"/> never passes: <c>[Skip]</c> is on it or its class, or its body calls <c>Skip.Test</c>.
    /// </summary>
    private static bool SkipsAlways(IMethodSymbol test, ConcurrentDictionary<IMethodSymbol, Body> bodies) =>
        (bodies.TryGetValue(test.OriginalDefinition, out var body) && body.SkipsAlways) ||
        test.GetAttributes().Concat(TestDiscovery.ClassAttributes(test.ContainingType))
            .Any(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.SkipAttribute);

    /// <summary>True when <paramref name="test"/> has <c>[AllocationTest]</c> or <c>[AllocationTest&lt;TPolicy&gt;]</c>.</summary>
    private static bool IsAllocationTest(IMethodSymbol test) =>
        test.GetAttributes().Any(attribute => attribute.AttributeClass?.OriginalDefinition.ToDisplayString() is
            KnownTypes.AllocationTestAttribute or KnownTypes.AllocationTestOfPolicyAttribute);

    /// <summary>True when a call to <paramref name="target"/> goes to one body of this compilation that the analyzer can read.</summary>
    private static bool Followed(IMethodSymbol target, IAssemblySymbol assembly) =>
        SymbolEqualityComparer.Default.Equals(target.ContainingAssembly, assembly) &&
        !target.IsAbstract && !target.IsVirtual && !target.IsOverride &&
        target.ContainingType?.TypeKind != TypeKind.Interface;

    /// <summary>True when the body of <paramref name="method"/>, or of a method it calls at any depth, makes a check.</summary>
    private static bool Checks(IMethodSymbol method, ConcurrentDictionary<IMethodSymbol, Body> bodies, Dictionary<IMethodSymbol, bool> decided)
    {
        if (decided.TryGetValue(method, out var known))
        {
            return known;
        }

        // A method on the current path counts as no check, so recursion ends.
        decided[method] = false;
        var result = false;
        if (bodies.TryGetValue(method, out var body))
        {
            result = body.Checks;
            IMethodSymbol[] calls;
            lock (body)
            {
                calls = body.Calls.ToArray();
            }

            foreach (var call in calls)
            {
                if (result)
                {
                    break;
                }

                result = Checks(call, bodies, decided);
            }
        }

        decided[method] = result;
        return result;
    }

    /// <summary>What one method body does: whether it calls a check, and which methods of the compilation it calls.</summary>
    private sealed class Body
    {
        public volatile bool Checks;

        public volatile bool SkipsAlways;

        public HashSet<IMethodSymbol> Calls { get; } = new(SymbolEqualityComparer.Default);
    }
}
