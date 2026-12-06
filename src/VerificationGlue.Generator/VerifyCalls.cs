using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Generator;

/// <summary>Finds calls to the methods of <c>VerificationGlue.VerifySyntax</c>.</summary>
internal static class VerifyCalls
{
    public const string ActionParameter = "action";
    public const string ExpressionParameter = "expression";
    public const string ItemsParameter = "items";
    public const string PredicateParameter = "predicate";
    public const string PredicateExpressionParameter = "predicateExpression";
    public const string ValueParameter = "value";
    public const string ActualParameter = "actual";
    public const string ExpectedParameter = "expected";
    public const string ActualExpressionParameter = "actualExpression";
    public const string ExpectedExpressionParameter = "expectedExpression";
    public const string OptionsParameter = "options";
    public const string FileParameter = "file";
    public const string LineParameter = "line";

    /// <summary>The options argument of a <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> call, or null for the overload without options.</summary>
    public static ExpressionSyntax? Options(InvocationExpressionSyntax invocation, IMethodSymbol method) =>
        method.Parameters.Length > 2 && method.Parameters[2].Name == OptionsParameter ? Argument(invocation, OptionsParameter, 2) : null;

    /// <summary>A cheap syntax test: an invocation named <c>VerifyEquivalent</c> or <c>CheckEquivalent</c>.</summary>
    public static bool IsEquivalentCandidate(SyntaxNode node) =>
        node is InvocationExpressionSyntax invocation && MethodName(invocation.Expression) is "VerifyEquivalent" or "CheckEquivalent";

    public static CallKind? KindOf(IMethodSymbol method)
    {
        var type = method.ContainingType;
        if (type is not { Name: "VerifySyntax", ContainingType: null } ||
            type.ContainingNamespace is not { Name: "VerificationGlue", ContainingNamespace.IsGlobalNamespace: true })
        {
            return null;
        }

        return method.Name switch
        {
            "Throws" => CallKind.Throws,
            "ThrowsAsync" => CallKind.ThrowsAsync,
            "ThrowsExactly" => CallKind.ThrowsExactly,
            "ThrowsExactlyAsync" => CallKind.ThrowsExactlyAsync,
            "Single" => method.Parameters[1].Name == PredicateParameter ? CallKind.SingleWhere : CallKind.Single,
            "Is" => CallKind.Is,
            "IsExactly" => CallKind.IsExactly,
            "NotNull" => method.OriginalDefinition.TypeParameters[0].HasValueTypeConstraint ? CallKind.NotNullValue : CallKind.NotNull,
            "VerifyEquivalent" => CallKind.VerifyEquivalent,
            "CheckEquivalent" => CallKind.CheckEquivalent,
            "Fail" => CallKind.Fail,
            _ => null,
        };
    }

    /// <summary>
    /// Whether a call passes its file or line itself, so the compiler does not fill them in. Such a
    /// call gets no interceptor, so its failure names the location it passed.
    /// </summary>
    public static bool PassesLocation(InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        for (var index = 0; index < method.Parameters.Length; index++)
        {
            if (method.Parameters[index].Name == FileParameter)
            {
                return PassesLocation(invocation, index);
            }
        }

        return false;
    }

    /// <summary>Whether a call passes its file at <paramref name="filePosition"/>, or its line after it.</summary>
    public static bool PassesLocation(InvocationExpressionSyntax invocation, int filePosition) =>
        Argument(invocation, FileParameter, filePosition) is not null || Argument(invocation, LineParameter, filePosition + 1) is not null;

    /// <summary>Whether the kind records its failure in the current scope.</summary>
    public static bool IsCheck(CallKind kind) => kind is CallKind.CheckEquivalent;

    /// <summary>Whether the kind compares two values with a generated comparer.</summary>
    public static bool IsEquivalent(CallKind kind) => kind is CallKind.VerifyEquivalent or CallKind.CheckEquivalent;

    /// <summary>The argument passed to the parameter named <paramref name="parameter"/>, which is first.</summary>
    public static ExpressionSyntax? Argument(InvocationExpressionSyntax invocation, string parameter) =>
        Argument(invocation, parameter, 0);

    /// <summary>The argument passed to the parameter named <paramref name="parameter"/> at <paramref name="position"/>.</summary>
    public static ExpressionSyntax? Argument(InvocationExpressionSyntax invocation, string parameter, int position)
    {
        var arguments = invocation.ArgumentList.Arguments;
        foreach (var argument in arguments)
        {
            if (argument.NameColon?.Name.Identifier.ValueText == parameter)
            {
                return argument.Expression;
            }
        }

        for (var index = 0; index < arguments.Count && index <= position; index++)
        {
            if (arguments[index].NameColon is not null)
            {
                return null;
            }
        }

        return arguments.Count > position ? arguments[position].Expression : null;
    }

    private static string? MethodName(ExpressionSyntax expression) => expression switch
    {
        SimpleNameSyntax name => name.Identifier.ValueText,
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        _ => null,
    };
}
