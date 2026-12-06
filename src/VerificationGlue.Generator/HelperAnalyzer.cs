using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Generator;

/// <summary>
/// Reports a call of a <c>[VerifyHelper]</c> method that no generated code reaches, so a failure
/// inside it does not name the line, and a helper passed as a delegate.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HelperAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Diagnostics.HelperLineLost);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
        context.RegisterOperationAction(AnalyzeReference, OperationKind.MethodReference);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (invocation.Syntax is not InvocationExpressionSyntax syntax ||
            !VerifyHelpers.IsHelper(invocation.TargetMethod) ||
            invocation.SemanticModel is not { } model)
        {
            return;
        }

        var reason = VerifyHelpers.WhyNotIntercepted(invocation.TargetMethod, syntax, context.Compilation, out _);
        if (reason is null && model.GetInterceptableLocation(syntax, context.CancellationToken) is null)
        {
            reason = "the call cannot be intercepted";
        }

        if (reason is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(Diagnostics.HelperLineLost, syntax.GetLocation(), invocation.TargetMethod.Name, reason));
        }
    }

    private static void AnalyzeReference(OperationAnalysisContext context)
    {
        var reference = (IMethodReferenceOperation)context.Operation;
        if (reference.Parent is IInvocationOperation || !VerifyHelpers.IsHelper(reference.Method))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Diagnostics.HelperLineLost,
            reference.Syntax.GetLocation(),
            reference.Method.Name,
            "it is passed as a delegate, and a call through a delegate adds no line. Call it from a lambda instead"));
    }
}
