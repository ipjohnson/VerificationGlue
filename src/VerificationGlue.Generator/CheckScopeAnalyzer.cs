using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Generator;

/// <summary>Reports a <c>CheckEquivalent</c> call that runs where no <c>VerifyScope</c> can be open.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CheckScopeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Diagnostics.CheckWithoutScope);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (VerifyCalls.KindOf(invocation.TargetMethod) is { } kind && VerifyCalls.IsCheck(kind) && ScopelessMember(context.ContainingSymbol) is { } member)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.CheckWithoutScope,
                invocation.Syntax.GetLocation(),
                invocation.TargetMethod.Name,
                member,
                "VerifyEquivalent"));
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
}
