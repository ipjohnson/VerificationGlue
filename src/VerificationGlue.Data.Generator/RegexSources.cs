using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reads the regular expression that a rule names: a <c>[GeneratedRegex]</c> method or property, a call or a method
/// group of one, <c>new Regex(pattern)</c> with constant arguments, and a predicate whose body only calls
/// <c>IsMatch</c> on its value, such as <c>sku => Regex.IsMatch(sku, "^[A-Z]{3}$")</c> or <c>sku => Sku().IsMatch(sku)</c>.
/// </summary>
internal static class RegexSources
{
    private const string GeneratedRegexAttribute = "System.Text.RegularExpressions.GeneratedRegexAttribute";
    private const string RegexType = "System.Text.RegularExpressions.Regex";

    /// <summary>The pattern and options of the <c>[GeneratedRegex]</c> on a method or property, or null.</summary>
    public static RegexPattern? Generated(ISymbol? symbol)
    {
        if (symbol is not (IMethodSymbol or IPropertySymbol))
        {
            return null;
        }

        foreach (var attribute in symbol.GetAttributes())
        {
            var arguments = attribute.ConstructorArguments;
            if (attribute.AttributeClass?.ToDisplayString() == GeneratedRegexAttribute && arguments.Length >= 1 && arguments[0].Value is string pattern)
            {
                return new RegexPattern(pattern, arguments.Length >= 2 && arguments[1].Value is int options ? options : 0, FirstMatch: false);
            }
        }

        return null;
    }

    /// <summary>The pattern of an expression whose value is a <c>Regex</c>, or null when the generator cannot read it.</summary>
    public static RegexPattern? Regex(ExpressionSyntax expression, SemanticModel model)
    {
        expression = Strip(expression);
        if (expression is BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: { Count: >= 1 } arguments } creation &&
            model.GetTypeInfo(creation).Type?.ToDisplayString() == RegexType)
        {
            return Constant(arguments[0].Expression, arguments.Count >= 2 ? arguments[1].Expression : null, model);
        }

        if (expression is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } call)
        {
            return Generated(model.GetSymbolInfo(call).Symbol);
        }

        var info = model.GetSymbolInfo(expression);
        return Generated(info.Symbol ?? info.CandidateSymbols.FirstOrDefault());
    }

    /// <summary>
    /// The pattern of a predicate on a member's value, a lambda or a method group, whose body only calls
    /// <c>IsMatch</c> on the value. The value is the only parameter, or the second of a FluentValidation
    /// <c>Must((order, sku) => ...)</c>.
    /// </summary>
    public static RegexPattern? Predicate(ExpressionSyntax expression, SemanticModel model)
    {
        expression = Strip(expression);
        switch (expression)
        {
            case SimpleLambdaExpressionSyntax simple:
                return IsMatch(Body(simple.Body), simple.Parameter.Identifier.ValueText, model);
            case ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: { Count: >= 1 and <= 3 } parameters } lambda:
                return IsMatch(Body(lambda.Body), parameters[parameters.Count == 1 ? 0 : 1].Identifier.ValueText, model);
        }

        var info = model.GetSymbolInfo(expression);
        if ((info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is not IMethodSymbol { Parameters: { Length: >= 1 and <= 3 } methodParameters } method)
        {
            return null;
        }

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is MethodDeclarationSyntax declaration &&
                Body((SyntaxNode?)declaration.ExpressionBody?.Expression ?? declaration.Body) is { } body &&
                model.Compilation.ContainsSyntaxTree(declaration.SyntaxTree))
            {
                return IsMatch(body, methodParameters[methodParameters.Length == 1 ? 0 : 1].Name, model.Compilation.GetSemanticModel(declaration.SyntaxTree));
            }
        }

        return null;
    }

    /// <summary>The expression of a lambda or method body that is one expression or one <c>return</c>, or null.</summary>
    private static ExpressionSyntax? Body(SyntaxNode? body) => body switch
    {
        ExpressionSyntax expression => expression,
        BlockSyntax { Statements.Count: 1 } block when block.Statements[0] is ReturnStatementSyntax { Expression: { } returned } => returned,
        _ => null,
    };

    /// <summary>The pattern of a call of <c>IsMatch</c> on <paramref name="parameter"/>, or null when <paramref name="body"/> is not one the generator can read.</summary>
    internal static RegexPattern? IsMatch(ExpressionSyntax? body, string parameter, SemanticModel model)
    {
        if (body is null ||
            Strip(body) is not InvocationExpressionSyntax call ||
            model.GetSymbolInfo(call).Symbol is not IMethodSymbol { Name: "IsMatch" } method ||
            method.ContainingType.ToDisplayString() != RegexType)
        {
            return null;
        }

        var arguments = call.ArgumentList.Arguments;
        if (arguments.Count == 0 || !IsParameter(arguments[0].Expression, parameter))
        {
            return null;
        }

        if (method.IsStatic)
        {
            return arguments.Count >= 2 ? Constant(arguments[1].Expression, arguments.Count >= 3 ? arguments[2].Expression : null, model) : null;
        }

        return arguments.Count == 1 && call.Expression is MemberAccessExpressionSyntax access ? Regex(access.Expression, model) : null;
    }

    private static bool IsParameter(ExpressionSyntax expression, string parameter) =>
        Strip(expression) is IdentifierNameSyntax name && name.Identifier.ValueText == parameter;

    private static RegexPattern? Constant(ExpressionSyntax pattern, ExpressionSyntax? options, SemanticModel model)
    {
        if (model.GetConstantValue(pattern).Value is not string text)
        {
            return null;
        }

        if (options is null)
        {
            return new RegexPattern(text, 0, FirstMatch: false);
        }

        return model.GetConstantValue(options).Value is int flags ? new RegexPattern(text, flags, FirstMatch: false) : null;
    }

    /// <summary>The expression without parentheses and <c>!</c>.</summary>
    private static ExpressionSyntax Strip(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    break;
                case PostfixUnaryExpressionSyntax { RawKind: (int)Microsoft.CodeAnalysis.CSharp.SyntaxKind.SuppressNullableWarningExpression } suppressed:
                    expression = suppressed.Operand;
                    break;
                default:
                    return expression;
            }
        }
    }
}
