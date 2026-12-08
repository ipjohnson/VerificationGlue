using System;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// The calls that VGT0021 counts as a check, and the check libraries whose checks the runner cannot count.
/// docs/design/empty-and-flaky-tests.md lists both.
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

    /// <summary>True when a call to <paramref name="method"/> is a check by its type, its namespace or its name.</summary>
    public static bool IsCheck(IMethodSymbol method)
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
                return name is not ("Allocated" or "AllocatedAsync");
            case "VerificationGlue.Mocks" when typeName == "MockSyntax":
            case "NSubstitute" when typeName == "SubstituteExtensions":
                return name is "Received" or "DidNotReceive" or "ReceivedWithAnyArgs" or "DidNotReceiveWithAnyArgs";
            case "VerificationGlue.Mocks" or "NSubstitute" when typeName == "Received":
                return name == "InOrder";
            case "Xunit" or "NUnit.Framework" or "NUnit.Framework.Legacy" or "Microsoft.VisualStudio.TestTools.UnitTesting"
                when typeName is "Assert" or "ClassicAssert" or "CollectionAssert" or "StringAssert":
                return true;
            case "Moq" when name.StartsWith("Verify", StringComparison.Ordinal):
                return true;
        }

        if (space == "FluentAssertions" || space.StartsWith("FluentAssertions.", StringComparison.Ordinal) ||
            space == "Shouldly" || space.StartsWith("Shouldly.", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var prefix in Prefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
