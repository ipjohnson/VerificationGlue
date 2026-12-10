using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reports VGD0007 at the selector of each <c>Overrides&lt;T&gt;.Where</c> call that is not a member path. The runtime
/// reads the path from the selector's text and throws <c>ArgumentException</c> for such a selector, so the build
/// reports it first. A member path starts at the lambda's parameter and reads properties and fields, with <c>!</c>
/// after any of them, and items of an array or list at a whole-number literal index.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OverrideAnalyzer : DiagnosticAnalyzer
{
    private const string OverridesClass = "VerificationGlue.Data.Overrides`1";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.SelectorNotAPath];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (start.Compilation.GetTypeByMetadataName(OverridesClass) is not { } overrides)
            {
                return;
            }

            start.RegisterOperationAction(operation =>
            {
                if (operation.Operation is not IInvocationOperation { TargetMethod: { Name: "Where" } method } invocation ||
                    !SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, overrides))
                {
                    return;
                }

                var member = invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == "member");
                var text = invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == "text");
                if (member is null || text is { ArgumentKind: ArgumentKind.Explicit })
                {
                    return;
                }

                var syntax = member.Value.Syntax;
                var reason = Reason(syntax, operation.Operation.SemanticModel!, operation.CancellationToken);
                if (reason is not null)
                {
                    operation.ReportDiagnostic(Diagnostic.Create(Diagnostics.SelectorNotAPath, syntax.GetLocation(), syntax.ToString(), reason));
                }
            }, OperationKind.Invocation);
        });
    }

    /// <summary>Why <paramref name="selector"/> is not a member path, or null when it is one.</summary>
    private static string? Reason(SyntaxNode selector, SemanticModel model, System.Threading.CancellationToken token)
    {
        ParameterSyntax parameter;
        CSharpSyntaxNode body;
        switch (selector)
        {
            case SimpleLambdaExpressionSyntax simple:
                parameter = simple.Parameter;
                body = simple.Body;
                break;
            case ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 1 } parenthesized:
                parameter = parenthesized.ParameterList.Parameters[0];
                body = parenthesized.Body;
                break;
            default:
                return "it is not a lambda";
        }

        if (body is not ExpressionSyntax expression)
        {
            return "it has a block body";
        }

        if (expression is IdentifierNameSyntax)
        {
            return Path(expression, parameter, model, token) ?? "it selects the value itself";
        }

        return Path(expression, parameter, model, token);
    }

    private static string? Path(ExpressionSyntax expression, ParameterSyntax parameter, SemanticModel model, System.Threading.CancellationToken token)
    {
        switch (expression)
        {
            case IdentifierNameSyntax identifier:
                return identifier.Identifier.ValueText == parameter.Identifier.ValueText
                    ? null
                    : $"it does not start at the parameter '{parameter.Identifier.ValueText}'";
            case PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression):
                return Path(postfix.Operand, parameter, model, token);
            case MemberAccessExpressionSyntax access when access.IsKind(SyntaxKind.SimpleMemberAccessExpression):
                var receiver = Path(access.Expression, parameter, model, token);
                if (receiver is not null)
                {
                    return receiver;
                }

                return model.GetSymbolInfo(access, token).Symbol is IPropertySymbol { IsStatic: false, Parameters.Length: 0 } or IFieldSymbol { IsStatic: false }
                    ? null
                    : $"'{access.Name.Identifier.ValueText}' is not a property or field";
            case ElementAccessExpressionSyntax element:
                var list = Path(element.Expression, parameter, model, token);
                if (list is not null)
                {
                    return list;
                }

                var arguments = element.ArgumentList.Arguments;
                if (arguments.Count != 1 ||
                    arguments[0] is not { NameColon: null, RefKindKeyword.RawKind: 0, Expression: LiteralExpressionSyntax literal } ||
                    !literal.IsKind(SyntaxKind.NumericLiteralExpression) ||
                    !literal.Token.Text.All(char.IsDigit) ||
                    literal.Token.Value is not int)
                {
                    return "an index is not a whole-number literal";
                }

                var type = model.GetTypeInfo(element.Expression, token).Type;
                return IsList(type) ? null : $"it indexes '{type?.ToDisplayString() ?? element.Expression.ToString()}', which is not an array or list";
            case ConditionalAccessExpressionSyntax:
                return "it uses '?.' or '?['";
            case InvocationExpressionSyntax:
                return "it calls a method";
            case CastExpressionSyntax or ParenthesizedExpressionSyntax:
                return "it casts or groups an expression";
            default:
                return "it is not a chain of members";
        }
    }

    private static bool IsList(ITypeSymbol? type)
    {
        if (type is IArrayTypeSymbol { Rank: 1 })
        {
            return true;
        }

        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        return named.AllInterfaces.Add(named).Any(candidate =>
            candidate.OriginalDefinition.SpecialType is SpecialType.System_Collections_Generic_IList_T or SpecialType.System_Collections_Generic_IReadOnlyList_T);
    }
}
