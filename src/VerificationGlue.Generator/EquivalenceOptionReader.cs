using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Generator;

internal enum OptionKind
{
    Unordered,
    Ignore,
    Tolerance,
}

/// <summary>One <c>Unordered</c>, <c>Ignore</c>, <c>IgnoreEach</c> or <c>Tolerance</c> option of a <c>VerifyEquivalent</c> call.</summary>
/// <param name="Kind">The kind. <c>IgnoreEach</c> is an <see cref="OptionKind.Ignore"/> whose path holds <see cref="EachItem"/>.</param>
/// <param name="Path">
/// The member names from the compared value down to the member, empty for the value itself.
/// <see cref="EachItem"/> stands for each item of the array or list before it.
/// </param>
/// <param name="Syntax">The lambda that names the member, or for <c>IgnoreEach</c> the array or list.</param>
/// <param name="ItemSyntax">For <c>IgnoreEach</c>, the lambda that names the member of each item; otherwise null.</param>
/// <param name="Method">For <c>Tolerance</c>, the overload that the call binds to; otherwise null.</param>
/// <param name="ToleranceIndex">For <c>Tolerance</c>, its position among the <c>Tolerance</c> calls of the lambda.</param>
internal sealed record EquivalenceOption(OptionKind Kind, string[] Path, SyntaxNode Syntax, SyntaxNode? ItemSyntax = null, IMethodSymbol? Method = null, int ToleranceIndex = -1)
{
    public const string EachItem = "[*]";

    /// <summary>The first <paramref name="count"/> names of a path as text, such as <c>Lines[*].Id</c>.</summary>
    public static string Display(IEnumerable<string> path, int count)
    {
        var text = new StringBuilder();
        foreach (var name in path.Take(count))
        {
            text.Append(name == EachItem || text.Length == 0 ? "" : ".").Append(name);
        }

        return text.ToString();
    }
}

/// <summary>An option that the comparer does not apply, and the reason that VG0010 gives.</summary>
internal sealed record OptionProblem(SyntaxNode Syntax, string Reason);

/// <summary>
/// Reads the options of a <c>VerifyEquivalent</c> call from its source: a lambda such as
/// <c>o =&gt; o.Unordered(x =&gt; x.Lines).Ignore(x =&gt; x.Id).IgnoreEach(x =&gt; x.Lines, line =&gt; line.Id).Tolerance(x =&gt; x.Total, 0.01m)</c>,
/// whose member lambdas are chains of member accesses on their parameter. The value of a tolerance is
/// read at run time, so only its position is read here.
/// </summary>
internal static class EquivalenceOptionReader
{
    private const string NotOptions = "it is not a lambda that calls Unordered, Ignore, IgnoreEach and Tolerance on its parameter";
    private const string NotChain = "it is not a chain of member accesses on the lambda's parameter, such as 'x => x.Lines'";

    public static List<EquivalenceOption> Read(ExpressionSyntax? argument, SemanticModel model, List<OptionProblem> problems)
    {
        var options = new List<EquivalenceOption>();
        if (argument is null)
        {
            return options;
        }

        if (Lambda(argument) is not { } lambda)
        {
            problems.Add(new OptionProblem(argument, NotOptions));
            return options;
        }

        var calls = new List<(string Name, SeparatedSyntaxList<ArgumentSyntax> Arguments, IMethodSymbol Method)>();
        var current = Unwrap(lambda.Body);
        while (current is InvocationExpressionSyntax
               {
                   Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name } access,
                   ArgumentList.Arguments: var arguments,
               } call &&
               (name is "Unordered" or "Ignore" ? arguments.Count == 1 : name is "IgnoreEach" or "Tolerance" && arguments.Count == 2) &&
               model.GetSymbolInfo(call).Symbol is IMethodSymbol method &&
               IsOption(method))
        {
            calls.Add((name, arguments, method));
            current = Unwrap(access.Expression);
        }

        if (current is not IdentifierNameSyntax identifier || identifier.Identifier.ValueText != lambda.Parameter)
        {
            problems.Add(new OptionProblem(argument, NotOptions));
            return options;
        }

        var tolerances = 0;
        for (var index = calls.Count - 1; index >= 0; index--)
        {
            var (name, arguments, method) = calls[index];
            var member = arguments[0].Expression;
            var path = Path(member);
            if (path is null)
            {
                problems.Add(new OptionProblem(member, name == "Ignore" && EachHint(member) is { } hint ? NotChain + ". " + hint : NotChain));
            }

            // Each Tolerance call adds its value at run time, so a call with a problem still takes a position.
            if (name == "Tolerance")
            {
                if (path is not null)
                {
                    options.Add(new EquivalenceOption(OptionKind.Tolerance, path.ToArray(), member, Method: method, ToleranceIndex: tolerances));
                }

                tolerances++;
                continue;
            }

            if (name != "IgnoreEach")
            {
                if (path is not null)
                {
                    options.Add(new EquivalenceOption(name == "Unordered" ? OptionKind.Unordered : OptionKind.Ignore, path.ToArray(), member));
                }

                continue;
            }

            var item = arguments[1].Expression;
            var itemPath = Path(item);
            if (itemPath is null)
            {
                problems.Add(new OptionProblem(item, NotChain));
            }
            else if (itemPath.Count == 0)
            {
                problems.Add(new OptionProblem(item, "IgnoreEach needs a member of each item, and the lambda names the item itself"));
            }
            else if (path is not null)
            {
                path.Add(EquivalenceOption.EachItem);
                path.AddRange(itemPath);
                options.Add(new EquivalenceOption(OptionKind.Ignore, path.ToArray(), member, item));
            }
        }

        return options;
    }

    /// <summary>The member names of a lambda that is a chain of member accesses on its parameter, or null.</summary>
    private static List<string>? Path(ExpressionSyntax member) =>
        Lambda(member) is { } memberLambda ? Names(memberLambda.Body, memberLambda.Parameter) : null;

    /// <summary>
    /// The <c>IgnoreEach</c> call to use instead of an <c>Ignore</c> lambda that reads a member of an
    /// item, such as <c>x =&gt; x.Lines[0].Id</c> or <c>x =&gt; x.Lines.Select(line =&gt; line.Id)</c>, or null.
    /// </summary>
    private static string? EachHint(ExpressionSyntax member)
    {
        if (Lambda(member) is not { } lambda || Split(lambda.Body, lambda.Parameter) is not { Member.Count: > 0 } split)
        {
            return null;
        }

        var collection = string.Join(".", split.Collection.Prepend(lambda.Parameter));
        return $"To skip a member on each item, use IgnoreEach({lambda.Parameter} => {collection}, item => item.{string.Join(".", split.Member)})";
    }

    /// <summary>The names before and after an index or a <c>Select</c> in a chain on the parameter, or null.</summary>
    private static (List<string> Collection, List<string> Member)? Split(ExpressionSyntax expression, string parameter)
    {
        switch (Unwrap(expression))
        {
            case ElementAccessExpressionSyntax element:
                return Names(element.Expression, parameter) is { } items ? (items, new List<string>()) : null;
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Select" } select, ArgumentList.Arguments.Count: 1 } call:
                return Names(select.Expression, parameter) is { } selected && Path(call.ArgumentList.Arguments[0].Expression) is { } names ? (selected, names) : null;
            case MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Name: IdentifierNameSyntax name } access:
                if (Split(access.Expression, parameter) is not { } split)
                {
                    return null;
                }

                split.Member.Add(name.Identifier.ValueText);
                return split;
            default:
                return null;
        }
    }

    private static bool IsOption(IMethodSymbol method) =>
        method is { ContainingType: { Name: "EquivalenceOptions", ContainingType: null, ContainingNamespace: { Name: "VerificationGlue", ContainingNamespace.IsGlobalNamespace: true } } };

    /// <summary>The parameter name and the expression body of a lambda with one parameter, or null.</summary>
    private static (string Parameter, ExpressionSyntax Body)? Lambda(ExpressionSyntax expression) => Unwrap(expression) switch
    {
        SimpleLambdaExpressionSyntax { AsyncKeyword.RawKind: 0, ExpressionBody: { } body } simple => (simple.Parameter.Identifier.ValueText, body),
        ParenthesizedLambdaExpressionSyntax { AsyncKeyword.RawKind: 0, ParameterList.Parameters.Count: 1, ExpressionBody: { } body } parenthesized =>
            (parenthesized.ParameterList.Parameters[0].Identifier.ValueText, body),
        _ => null,
    };

    /// <summary>
    /// The member names of <c>x.A.B</c>, <c>x.A!.B</c> or <c>x.A?.B</c> on the parameter, an empty
    /// list for the parameter itself, or null for any other expression.
    /// </summary>
    private static List<string>? Names(ExpressionSyntax expression, string parameter)
    {
        switch (Unwrap(expression))
        {
            case IdentifierNameSyntax identifier when identifier.Identifier.ValueText == parameter:
                return new List<string>();
            case MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Name: IdentifierNameSyntax name } access:
                return Append(Names(access.Expression, parameter), name.Identifier.ValueText);
            case ConditionalAccessExpressionSyntax conditional:
                return Names(conditional.Expression, parameter) is { } names && Bound(conditional.WhenNotNull) is { } bound ? Concat(names, bound) : null;
            default:
                return null;
        }
    }

    /// <summary>The member names after <c>?</c>, such as <c>.B.C</c> in <c>x.A?.B.C</c>, or null.</summary>
    private static List<string>? Bound(ExpressionSyntax expression)
    {
        switch (Unwrap(expression))
        {
            case MemberBindingExpressionSyntax { Name: IdentifierNameSyntax name }:
                return new List<string> { name.Identifier.ValueText };
            case MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Name: IdentifierNameSyntax name } access:
                return Append(Bound(access.Expression), name.Identifier.ValueText);
            case ConditionalAccessExpressionSyntax conditional:
                return Bound(conditional.Expression) is { } names && Bound(conditional.WhenNotNull) is { } bound ? Concat(names, bound) : null;
            default:
                return null;
        }
    }

    private static List<string>? Append(List<string>? names, string name)
    {
        names?.Add(name);
        return names;
    }

    private static List<string> Concat(List<string> names, List<string> more)
    {
        names.AddRange(more);
        return names;
    }

    /// <summary>The expression inside parentheses and a <c>!</c> suffix.</summary>
    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    break;
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed:
                    expression = suppressed.Operand;
                    break;
                default:
                    return expression;
            }
        }
    }
}
