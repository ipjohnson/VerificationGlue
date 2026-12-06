using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Generator;

/// <summary>
/// Reports a <c>Verify</c> condition that has only literals, changes state, or compares
/// floating-point values exactly, a <c>.Because</c> or <c>.WithMessage</c> call on the result of
/// <c>Verify</c>, and a <c>Check</c> that no scope can collect.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class VerifyAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Diagnostics.BecauseAddsNothing,
        Diagnostics.ConstantCondition,
        Diagnostics.SideEffect,
        Diagnostics.FloatingPointEquality,
        Diagnostics.CheckWithoutScope);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (invocation.TargetMethod is { Name: "Because" or "WithMessage", ContainingType: { Name: "VerifyResult", ContainingNamespace: { Name: "VerificationGlue", ContainingNamespace.IsGlobalNamespace: true } } } &&
            invocation.Syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: InvocationExpressionSyntax } access })
        {
            context.ReportDiagnostic(Diagnostic.Create(Diagnostics.BecauseAddsNothing, access.Name.GetLocation(), invocation.TargetMethod.Name));
            return;
        }

        var kind = VerifyCalls.KindOf(invocation.TargetMethod);
        if (kind is { } found && VerifyCalls.IsCheck(found) && ScopelessMember(context.ContainingSymbol) is { } member)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.CheckWithoutScope,
                invocation.Syntax.GetLocation(),
                invocation.TargetMethod.Name,
                member,
                found == CallKind.CheckEquivalent ? "VerifyEquivalent" : "Verify"));
        }

        if (kind is not (CallKind.Verify or CallKind.VerifyWithMessage))
        {
            return;
        }

        IOperation? condition = null;
        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter?.Name == VerifyCalls.ConditionParameter)
            {
                condition = argument.Value;
            }
        }

        if (condition is null)
        {
            return;
        }

        if (condition.ConstantValue is { HasValue: true, Value: bool constant })
        {
            if (!ReadsNamedConstant(condition))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.ConstantCondition, condition.Syntax.GetLocation(), condition.Syntax.ToString(), constant ? "true" : "false"));
            }

            return;
        }

        foreach (var operation in Evaluated(condition))
        {
            switch (operation)
            {
                case IAssignmentOperation or IIncrementOrDecrementOperation:
                    context.ReportDiagnostic(Diagnostic.Create(Diagnostics.SideEffect, operation.Syntax.GetLocation(), operation.Syntax.ToString()));
                    break;
                case IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals, OperatorMethod: null } binary
                    when (FloatingPointName(binary.LeftOperand.Type) ?? FloatingPointName(binary.RightOperand.Type)) is { } name:
                    context.ReportDiagnostic(Diagnostic.Create(
                        Diagnostics.FloatingPointEquality,
                        binary.Syntax.GetLocation(),
                        binary.Syntax.ToString(),
                        name,
                        binary.OperatorKind == BinaryOperatorKind.Equals ? "==" : "!="));
                    break;
            }
        }
    }

    /// <summary>
    /// Whether a constant condition reads a <c>const</c>, an enum member, <c>nameof</c> or <c>sizeof</c>.
    /// An edit to that declaration can change the result, so the call checks something.
    /// </summary>
    private static bool ReadsNamedConstant(IOperation condition)
    {
        foreach (var operation in Evaluated(condition))
        {
            if (operation is IFieldReferenceOperation or ILocalReferenceOperation or INameOfOperation or ISizeOfOperation)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The operation and its descendants, without the bodies of lambdas and local functions, which run elsewhere.</summary>
    private static IEnumerable<IOperation> Evaluated(IOperation root)
    {
        var pending = new Stack<IOperation>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var operation = pending.Pop();
            yield return operation;
            foreach (var child in operation.ChildOperations)
            {
                if (child is not (IAnonymousFunctionOperation or ILocalFunctionOperation))
                {
                    pending.Push(child);
                }
            }
        }
    }

    /// <summary>A description of the member when no <c>VerifyScope</c> can be open while it runs.</summary>
    private static string? ScopelessMember(ISymbol symbol) => symbol switch
    {
        IMethodSymbol { MethodKind: MethodKind.StaticConstructor } method => $"the static constructor of '{method.ContainingType.Name}'",
        IMethodSymbol { MethodKind: MethodKind.Destructor } method => $"the finalizer of '{method.ContainingType.Name}'",
        IMethodSymbol method when method.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "System.Runtime.CompilerServices.ModuleInitializerAttribute") =>
            $"the module initializer '{method.Name}'",
        _ => null,
    };

    private static string? FloatingPointName(ITypeSymbol? type) => type?.SpecialType switch
    {
        SpecialType.System_Double => "double",
        SpecialType.System_Single => "float",
        _ => null,
    };
}
