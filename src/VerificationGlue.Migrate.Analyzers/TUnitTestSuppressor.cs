using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace VerificationGlue.Migrate.Analyzers;

/// <summary>
/// Suppresses TUnit0014 on a method with an attribute whose class implements
/// <c>VerificationGlue.Tests.ITestAttribute</c>, such as <c>[VerifyTest]</c>. TUnit.Core's analyzer
/// reports a public method without <c>[Test]</c> in a class that has TUnit tests, so each method that
/// the fix for VGT0023 writes as <c>[VerifyTest]</c> gets it while the project references TUnit.Core.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TUnitTestSuppressor : DiagnosticSuppressor
{
    private const string TestAttributeInterface = "VerificationGlue.Tests.ITestAttribute";

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions { get; } = ImmutableArray.Create(Diagnostics.TUnitPublicMethodWithoutTest);

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        if (context.Compilation.GetTypeByMetadataName(TestAttributeInterface) is not { } testAttribute)
        {
            return;
        }

        foreach (var diagnostic in context.ReportedDiagnostics)
        {
            if (IsOnTestMethod(context, diagnostic, testAttribute))
            {
                context.ReportSuppression(Suppression.Create(Diagnostics.TUnitPublicMethodWithoutTest, diagnostic));
            }
        }
    }

    private static bool IsOnTestMethod(SuppressionAnalysisContext context, Diagnostic diagnostic, INamedTypeSymbol testAttribute)
    {
        if (diagnostic.Location.SourceTree is not { } tree ||
            tree.GetRoot(context.CancellationToken).FindNode(diagnostic.Location.SourceSpan) is not { } node ||
            node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { } declaration ||
            context.GetSemanticModel(tree).GetDeclaredSymbol(declaration, context.CancellationToken) is not { } method)
        {
            return false;
        }

        foreach (var attribute in method.GetAttributes())
        {
            if (attribute.AttributeClass is { } attributeClass &&
                attributeClass.AllInterfaces.Contains(testAttribute, SymbolEqualityComparer.Default))
            {
                return true;
            }
        }

        return false;
    }
}
