using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Tests.Generator;

/// <summary>The kind of check that a call makes, by whether the runner counts it.</summary>
internal enum CheckKind
{
    /// <summary>The call is not a check.</summary>
    None,

    /// <summary>A check that reports to <c>CheckReports</c> or <c>CallCheckReports</c>, so the runner counts it.</summary>
    Counted,

    /// <summary>A check that the runner cannot count, such as a call to a <c>[CountsAsCheck]</c> method or to CsCheck's <c>Sample</c>.</summary>
    NotCounted,
}

/// <summary>
/// The calls that VGT0021 counts as a check, which of them the runner cannot count, and the check libraries whose
/// checks the runner cannot count. docs/design/empty-and-flaky-tests.md lists them.
/// </summary>
internal static class CheckLibraries
{
    /// <summary>
    /// The assemblies of check libraries that do not report to <c>CheckReports</c> or <c>CallCheckReports</c>. Playwright's
    /// <c>Expect</c> is one of them.
    /// </summary>
    private static readonly string[] OtherAssemblies =
    [
        "xunit.assert", "xunit.v3.assert", "nunit.framework", "nunit.framework.legacy",
        "Microsoft.VisualStudio.TestPlatform.TestFramework", "MSTest.TestFramework",
        "FluentAssertions", "Shouldly", "NSubstitute", "Moq", "Microsoft.Playwright",
    ];

    private static readonly string[] Prefixes = ["Assert", "Verify", "Check", "Expect", "Should"];

    private static readonly ConditionalWeakTable<Compilation, object> s_referenced = new();

    private static readonly ConditionalWeakTable<Compilation, Bodies> s_bodies = new();

    /// <summary>
    /// True when <paramref name="compilation"/> references a check library whose checks the runner cannot count, so
    /// the runner does not mark its tests.
    /// </summary>
    public static bool Referenced(Compilation compilation) =>
        (bool)s_referenced.GetValue(compilation, static compilation =>
        {
            foreach (var identity in compilation.ReferencedAssemblyNames)
            {
                if (Array.IndexOf(OtherAssemblies, identity.Name) >= 0)
                {
                    return true;
                }
            }

            return false;
        });

    /// <summary>True when a call to <paramref name="method"/> is a check by its type, its namespace, its name or <c>[CountsAsCheck]</c>.</summary>
    public static bool IsCheck(IMethodSymbol method) => Kind(method) != CheckKind.None;

    /// <summary>The kind of check that a call to <paramref name="method"/> makes.</summary>
    public static CheckKind Kind(IMethodSymbol method)
    {
        method = method.ReducedFrom ?? method;
        var name = method.Name;
        var type = method.ContainingType;
        var space = type?.ContainingNamespace?.ToDisplayString() ?? "";
        var typeName = type?.Name ?? "";

        switch (space)
        {
            case "VerificationGlue.Fluent" when typeName == "ShouldExtensions":
            case "VerificationGlue" when typeName is "VerifySyntax" or "VerifyFailure":
                return name is "Allocated" or "AllocatedAsync" ? CheckKind.None : CheckKind.Counted;
            case "VerificationGlue.Mocks" when typeName == "MockSyntax":
                return name is "Received" or "DidNotReceive" or "ReceivedWithAnyArgs" or "DidNotReceiveWithAnyArgs" ? CheckKind.Counted : CheckKind.None;
            case "NSubstitute" when typeName == "SubstituteExtensions":
                return name is "Received" or "DidNotReceive" or "ReceivedWithAnyArgs" or "DidNotReceiveWithAnyArgs" ? CheckKind.NotCounted : CheckKind.None;
            case "VerificationGlue.Mocks" when typeName == "Received":
                return name == "InOrder" ? CheckKind.Counted : CheckKind.None;
            case "NSubstitute" when typeName == "Received":
                return name == "InOrder" ? CheckKind.NotCounted : CheckKind.None;
            case "Xunit" or "NUnit.Framework" or "NUnit.Framework.Legacy" or "Microsoft.VisualStudio.TestTools.UnitTesting"
                when typeName is "Assert" or "ClassicAssert" or "CollectionAssert" or "StringAssert":
                return CheckKind.NotCounted;
            case "Moq" when name.StartsWith("Verify", StringComparison.Ordinal):
                return CheckKind.NotCounted;
            case "CsCheck" when typeName == "Check" && name is "Sample" or "SampleOne" && ReturnsBool(method, 1):
                return CheckKind.NotCounted;
        }

        if (space == "FluentAssertions" || space.StartsWith("FluentAssertions.", StringComparison.Ordinal) ||
            space == "Shouldly" || space.StartsWith("Shouldly.", StringComparison.Ordinal))
        {
            return CheckKind.NotCounted;
        }

        foreach (var prefix in Prefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return CheckKind.NotCounted;
            }
        }

        return CountsAsCheck(method) ? CheckKind.NotCounted : CheckKind.None;
    }

    /// <summary>True when a call to <paramref name="target"/> goes to one body of <paramref name="assembly"/> that the analyzer can read.</summary>
    public static bool Followed(IMethodSymbol target, IAssemblySymbol assembly) =>
        SymbolEqualityComparer.Default.Equals(target.ContainingAssembly, assembly) &&
        !target.IsAbstract && !target.IsVirtual && !target.IsOverride &&
        target.ContainingType?.TypeKind != TypeKind.Interface;

    /// <summary>
    /// True when the body of <paramref name="method"/>, or of a method of <paramref name="compilation"/> that it calls at
    /// any depth, calls a check that the runner cannot count, and none of them makes a check that the runner counts.
    /// Calls are followed as VGT0021 follows them, and a call that is a check is not followed.
    /// </summary>
    public static bool ChecksOnlyWhereNotCounted(IMethodSymbol method, Compilation compilation)
    {
        var bodies = s_bodies.GetValue(compilation, static compilation => new Bodies(compilation));
        var seen = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        var pending = new Stack<IMethodSymbol>();
        pending.Push(method.OriginalDefinition);
        var notCounted = false;
        while (pending.Count > 0)
        {
            var next = pending.Pop();
            if (!seen.Add(next))
            {
                continue;
            }

            var body = bodies.Read(next);
            if (body.Counted)
            {
                return false;
            }

            notCounted |= body.NotCounted;
            foreach (var call in body.Calls)
            {
                pending.Push(call);
            }
        }

        return notCounted;
    }

    /// <summary>True when <c>[CountsAsCheck]</c> is on <paramref name="method"/> or on a method it overrides.</summary>
    private static bool CountsAsCheck(IMethodSymbol method)
    {
        for (var current = method.OriginalDefinition; current is not null; current = current.OverriddenMethod)
        {
            if (current.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.CountsAsCheckAttribute))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when parameter <paramref name="index"/> of <paramref name="method"/> is a delegate that returns <c>bool</c>.</summary>
    private static bool ReturnsBool(IMethodSymbol method, int index) =>
        method.Parameters.Length > index &&
        method.Parameters[index].Type is INamedTypeSymbol { TypeKind: TypeKind.Delegate, DelegateInvokeMethod.ReturnType.SpecialType: SpecialType.System_Boolean };

    /// <summary>The checks and the followed calls of each method body of one compilation, read once.</summary>
    private sealed class Bodies(Compilation compilation)
    {
        private readonly ConcurrentDictionary<IMethodSymbol, Body> _read = new(SymbolEqualityComparer.Default);

        public Body Read(IMethodSymbol method) => _read.GetOrAdd(method, Scan);

        private Body Scan(IMethodSymbol method)
        {
            var counted = false;
            var notCounted = false;
            var calls = new List<IMethodSymbol>();
            foreach (var reference in method.DeclaringSyntaxReferences)
            {
                var syntax = reference.GetSyntax();
                if (!compilation.ContainsSyntaxTree(syntax.SyntaxTree) ||
                    compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax) is not { } operation)
                {
                    continue;
                }

                foreach (var invocation in operation.DescendantsAndSelf().OfType<IInvocationOperation>())
                {
                    var target = invocation.TargetMethod;
                    switch (Kind(target))
                    {
                        case CheckKind.Counted:
                            counted = true;
                            break;
                        case CheckKind.NotCounted:
                            notCounted = true;
                            break;
                        default:
                            if (Followed(target, compilation.Assembly))
                            {
                                calls.Add(target.OriginalDefinition);
                            }

                            break;
                    }
                }
            }

            return new Body(counted, notCounted, calls.ToArray());
        }
    }

    /// <summary>Whether one method body makes a check that the runner counts, one that it cannot count, and the methods of the compilation it calls.</summary>
    private sealed record Body(bool Counted, bool NotCounted, IMethodSymbol[] Calls);
}
