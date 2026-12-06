using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Generator;

/// <summary>
/// Reports a <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> option that the generated comparer
/// does not apply, a type that the comparer reaches but cannot walk, and a call whose type
/// arguments contain a type parameter.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EquivalenceAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Diagnostics.EquivalenceOption, Diagnostics.EquivalenceUnwalked, Diagnostics.EquivalenceTypeParameter);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (VerifyCalls.KindOf(invocation.TargetMethod) is not { } kind ||
            !VerifyCalls.IsEquivalent(kind) ||
            invocation.Syntax is not InvocationExpressionSyntax syntax ||
            invocation.SemanticModel is not { } model)
        {
            return;
        }

        var name = invocation.TargetMethod.Name;
        var options = VerifyCalls.Options(syntax, invocation.TargetMethod);
        if (options is not null)
        {
            foreach (var problem in EquivalenceBuilder.Problems(invocation.TargetMethod, context.Compilation, options, model))
            {
                context.ReportDiagnostic(Diagnostic.Create(Diagnostics.EquivalenceOption, problem.Syntax.GetLocation(), name, problem.Syntax.ToString(), problem.Reason));
            }
        }

        // The generator walks no open type, so an open call compares with Equals as a whole and gets no VG0011.
        var open = false;
        foreach (var type in invocation.TargetMethod.TypeArguments.Distinct<ITypeSymbol>(SymbolEqualityComparer.Default))
        {
            var parameters = new List<ITypeParameterSymbol>();
            AddTypeParameters(type, parameters);
            if (parameters.Count == 0)
            {
                continue;
            }

            open = true;
            var names = parameters.Select(parameter => "'" + parameter.Name + "'").ToList();
            var named = names.Count == 1
                ? "the type parameter " + names[0]
                : "the type parameters " + string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
            context.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.EquivalenceTypeParameter,
                syntax.GetLocation(),
                name,
                type.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat),
                named));
        }

        if (open)
        {
            return;
        }

        foreach (var type in EquivalenceBuilder.Unwalked(invocation.TargetMethod, context.Compilation, options, model))
        {
            context.ReportDiagnostic(Diagnostic.Create(Diagnostics.EquivalenceUnwalked, syntax.GetLocation(), name, type.Type, type.Fallback, type.Reason));
        }
    }

    /// <summary>Adds each type parameter that the type is or contains, once, in the order they appear.</summary>
    private static void AddTypeParameters(ITypeSymbol type, List<ITypeParameterSymbol> parameters)
    {
        switch (type)
        {
            case ITypeParameterSymbol parameter:
                if (!parameters.Contains(parameter, SymbolEqualityComparer.Default))
                {
                    parameters.Add(parameter);
                }

                break;
            case IArrayTypeSymbol array:
                AddTypeParameters(array.ElementType, parameters);
                break;
            case INamedTypeSymbol named:
                if (named.ContainingType is { } outer)
                {
                    AddTypeParameters(outer, parameters);
                }

                foreach (var argument in named.TypeArguments)
                {
                    AddTypeParameters(argument, parameters);
                }

                break;
        }
    }
}
