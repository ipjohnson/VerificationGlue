using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reads the guard clauses of a type of the compilation into rules of its members, each as a validator rule of the
/// same meaning: the statements of the body of the constructor that the plan calls, the initializers of the members of
/// a type whose primary constructor the plan calls, and the bodies of the <c>set</c> and <c>init</c> accessors of its
/// properties. A guard clause is a call of a <c>ThrowIf</c> method of <c>ArgumentException</c>,
/// <c>ArgumentNullException</c> or <c>ArgumentOutOfRangeException</c>, an <c>if</c> with no <c>else</c> whose body
/// only throws, or a <c>throw</c> expression after <c>??</c> or in a branch of <c>?:</c>. A clause that names a
/// parameter and that the generator cannot read is kept with the reason.
/// </summary>
internal static class GuardClauses
{
    private const string NotReadCondition = "is a condition the generator does not read";

    private static readonly HashSet<string> s_throwTypes = new(StringComparer.Ordinal)
    {
        "System.ArgumentException", "System.ArgumentNullException", "System.ArgumentOutOfRangeException",
    };

    /// <summary>The rules of the guard clauses of <paramref name="type"/>, each with the name of the member or constructor parameter it checks.</summary>
    public static List<(string Member, RuleCall Call)> Read(INamedTypeSymbol type, IMethodSymbol constructor, Compilation compilation)
    {
        var found = new List<(string, RuleCall)>();
        foreach (var reference in constructor.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax();
            if (!compilation.ContainsSyntaxTree(syntax.SyntaxTree))
            {
                continue;
            }

            var reader = new Reader(type.Name, compilation.GetSemanticModel(syntax.SyntaxTree), found);
            switch (syntax)
            {
                case ConstructorDeclarationSyntax declaration:
                    reader.Body(declaration.Body, declaration.ExpressionBody);
                    break;
                case TypeDeclarationSyntax { ParameterList: not null } primary:
                    foreach (var initializer in Initializers(primary))
                    {
                        reader.Throws(initializer);
                    }

                    break;
            }
        }

        foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
        {
            foreach (var reference in property.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is not PropertyDeclarationSyntax { AccessorList: { } accessors } declaration ||
                    !compilation.ContainsSyntaxTree(declaration.SyntaxTree))
                {
                    continue;
                }

                foreach (var accessor in accessors.Accessors.Where(each => each.Kind() is SyntaxKind.SetAccessorDeclaration or SyntaxKind.InitAccessorDeclaration))
                {
                    var reader = new Reader(type.Name, compilation.GetSemanticModel(declaration.SyntaxTree), found, property.Name);
                    reader.Body(accessor.Body, accessor.ExpressionBody);
                }
            }
        }

        return found;
    }

    private static IEnumerable<ExpressionSyntax> Initializers(TypeDeclarationSyntax type)
    {
        foreach (var member in type.Members)
        {
            switch (member)
            {
                case PropertyDeclarationSyntax { Initializer.Value: { } value }:
                    yield return value;
                    break;
                case FieldDeclarationSyntax field:
                    foreach (var variable in field.Declaration.Variables)
                    {
                        if (variable.Initializer?.Value is { } initial)
                        {
                            yield return initial;
                        }
                    }

                    break;
            }
        }
    }

    /// <summary>What a guard clause checks: the value of a parameter, or the length of a string parameter.</summary>
    private enum Subject
    {
        Value,
        Length,
    }

    private sealed class Reader(string typeName, SemanticModel model, List<(string Member, RuleCall Call)> found, string? accessorOf = null)
    {
        public void Body(BlockSyntax? block, ArrowExpressionClauseSyntax? arrow)
        {
            if (arrow is not null)
            {
                Throws(arrow.Expression);
                Helper(arrow.Expression);
            }

            foreach (var statement in block?.Statements ?? default)
            {
                switch (statement)
                {
                    case ExpressionStatementSyntax { Expression: var expression }:
                        if (!Helper(expression))
                        {
                            Throws(expression);
                        }

                        break;
                    case IfStatementSyntax { Else: null } guard when OnlyThrows(guard.Statement):
                        Condition(guard.Condition, negated: false, $"if ({guard.Condition}) throw");
                        break;
                }
            }
        }

        /// <summary>The <c>throw</c> expressions of <paramref name="expression"/> after <c>??</c> or in a branch of <c>?:</c>.</summary>
        public void Throws(ExpressionSyntax expression)
        {
            foreach (var node in expression.DescendantNodesAndSelf(node => node is not AnonymousFunctionExpressionSyntax).OfType<ThrowExpressionSyntax>())
            {
                switch (node.Parent)
                {
                    case BinaryExpressionSyntax coalesce when coalesce.IsKind(SyntaxKind.CoalesceExpression) && coalesce.Right == node:
                        if (Parameter(coalesce.Left) is { } name)
                        {
                            Add(name, "NotNull", "guard", [], [], $"{coalesce.Left} ?? throw");
                        }

                        break;
                    case ConditionalExpressionSyntax conditional when conditional.WhenFalse == node:
                        Condition(conditional.Condition, negated: true, $"{conditional.Condition} ? {conditional.WhenTrue} : throw");
                        break;
                    case ConditionalExpressionSyntax conditional when conditional.WhenTrue == node:
                        Condition(conditional.Condition, negated: false, $"{conditional.Condition} ? throw : {conditional.WhenFalse}");
                        break;
                }
            }
        }

        /// <summary>A call of a <c>ThrowIf</c> method of the argument exceptions, as the validator rule of the same meaning. False when the expression is no such call.</summary>
        public bool Helper(ExpressionSyntax expression)
        {
            if (expression is not InvocationExpressionSyntax { ArgumentList.Arguments: { Count: >= 1 } arguments } call ||
                model.GetSymbolInfo(call).Symbol is not IMethodSymbol { IsStatic: true } method ||
                !s_throwTypes.Contains(method.ContainingType.ToDisplayString()) ||
                !method.Name.StartsWith("ThrowIf", StringComparison.Ordinal))
            {
                return false;
            }

            var display = $"{method.Name}({string.Join(", ", arguments.Select(argument => argument.Expression.ToString()))})";
            if (Parameter(arguments[0].Expression) is not { } name)
            {
                if (Mentions(arguments[0].Expression) is { } mentioned)
                {
                    Add(mentioned, method.Name, method.Name, [], [], display, "checks a value computed from the parameter, which the generator does not read");
                }

                return true;
            }

            var rest = arguments.Skip(1).Where(argument => argument.NameColon is null || argument.NameColon.Name.Identifier.ValueText == "other").ToList();
            var constants = rest.SelectMany(argument => RulesClasses.Constants(argument.Expression, model)).ToArray();
            var texts = rest.Select(argument => argument.Expression.ToString()).ToArray();
            var zero = new RuleConstant?[] { new RuleConstant(0, null) };
            switch (method.Name)
            {
                case "ThrowIfNull":
                    Add(name, "NotNull", method.Name, [], [], display);
                    break;
                case "ThrowIfNullOrEmpty":
                    Add(name, "NotNull", method.Name, [], [], display);
                    Add(name, "MinimumLength", method.Name, [new RuleConstant(1, null)], ["1"], display);
                    break;
                case "ThrowIfNullOrWhiteSpace":
                    Add(name, "NotEmpty", method.Name, [], [], display);
                    break;
                case "ThrowIfNegative":
                    Add(name, "GreaterThanOrEqualTo", method.Name, zero, ["0"], display);
                    break;
                case "ThrowIfNegativeOrZero":
                    Add(name, "GreaterThan", method.Name, zero, ["0"], display);
                    break;
                case "ThrowIfZero":
                    Add(name, "NotEqual", method.Name, zero, ["0"], display);
                    break;
                case "ThrowIfGreaterThan" when constants.Length == 1:
                    Add(name, "LessThanOrEqualTo", method.Name, constants, texts, display);
                    break;
                case "ThrowIfGreaterThanOrEqual" when constants.Length == 1:
                    Add(name, "LessThan", method.Name, constants, texts, display);
                    break;
                case "ThrowIfLessThan" when constants.Length == 1:
                    Add(name, "GreaterThanOrEqualTo", method.Name, constants, texts, display);
                    break;
                case "ThrowIfLessThanOrEqual" when constants.Length == 1:
                    Add(name, "GreaterThan", method.Name, constants, texts, display);
                    break;
                case "ThrowIfEqual" when constants.Length == 1:
                    Add(name, "NotEqual", method.Name, constants, texts, display);
                    break;
                case "ThrowIfNotEqual" when constants.Length == 1:
                    Add(name, "Equal", method.Name, constants, texts, display);
                    break;
                default:
                    Add(name, method.Name, method.Name, [], [], display, "is not a guard the generator reads");
                    break;
            }

            return true;
        }

        /// <summary>
        /// The rules that a condition gives: the value never makes it true, or never false when
        /// <paramref name="negated"/>. An <c>||</c> that throws, or an <c>&amp;&amp;</c> that must hold, gives a rule for
        /// each side.
        /// </summary>
        public void Condition(ExpressionSyntax condition, bool negated, string display)
        {
            condition = Strip(condition);
            switch (condition)
            {
                case PrefixUnaryExpressionSyntax not when not.IsKind(SyntaxKind.LogicalNotExpression):
                    Condition(not.Operand, !negated, display);
                    return;
                case BinaryExpressionSyntax either when either.IsKind(negated ? SyntaxKind.LogicalAndExpression : SyntaxKind.LogicalOrExpression):
                    Condition(either.Left, negated, display);
                    Condition(either.Right, negated, display);
                    return;
            }

            if (!Atom(condition, negated, display) && Mentions(condition) is { } mentioned)
            {
                Add(mentioned, "Guard", "guard", [], [], display, NotReadCondition);
            }
        }

        /// <summary>One comparison, null check, <c>string.IsNullOrEmpty</c>, <c>string.IsNullOrWhiteSpace</c> or <c>Regex.IsMatch</c> of a parameter. False when the condition is none of them.</summary>
        private bool Atom(ExpressionSyntax condition, bool negated, string display)
        {
            switch (condition)
            {
                case IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax { Expression: LiteralExpressionSyntax literal } } isNull
                    when literal.IsKind(SyntaxKind.NullLiteralExpression) && !negated && Parameter(isNull.Expression) is { } nullName:
                    Add(nullName, "NotNull", "guard", [], [], display);
                    return true;
                case IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression: LiteralExpressionSyntax literal } } } notNull
                    when literal.IsKind(SyntaxKind.NullLiteralExpression) && negated && Parameter(notNull.Expression) is { } notNullName:
                    Add(notNullName, "NotNull", "guard", [], [], display);
                    return true;
                case BinaryExpressionSyntax comparison when Operator(comparison.Kind()) is { } op:
                    return Comparison(comparison, op, negated, display);
                case InvocationExpressionSyntax { ArgumentList.Arguments: { Count: >= 1 } arguments } call
                    when model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: true, ContainingType.SpecialType: SpecialType.System_String } check &&
                         check.Name is "IsNullOrEmpty" or "IsNullOrWhiteSpace" && !negated && Parameter(arguments[0].Expression) is { } stringName:
                    if (check.Name == "IsNullOrEmpty")
                    {
                        Add(stringName, "NotNull", "guard", [], [], display);
                        Add(stringName, "MinimumLength", "guard", [new RuleConstant(1, null)], ["1"], display);
                    }
                    else
                    {
                        Add(stringName, "NotEmpty", "guard", [], [], display);
                    }

                    return true;
                case InvocationExpressionSyntax { ArgumentList.Arguments: { Count: >= 1 } arguments } match
                    when negated && Parameter(arguments[0].Expression) is { } matchName &&
                         RegexSources.IsMatch(match, ((IdentifierNameSyntax)Strip(arguments[0].Expression)).Identifier.ValueText, model) is { } pattern:
                    found.Add((matchName, new RuleCall("Matches", $"{typeName} guard", [], [pattern.Pattern], Fluent: true, display, Regex: pattern, Guard: true)));
                    return true;
            }

            return false;
        }

        /// <summary>
        /// A comparison of a parameter, or of the <c>Length</c> of a string parameter, with a constant, as the bound
        /// it gives. The constant may be on either side.
        /// </summary>
        private bool Comparison(BinaryExpressionSyntax comparison, string op, bool negated, string display)
        {
            var (subject, constant) = (comparison.Left, comparison.Right);
            if (Operand(subject) is null)
            {
                (subject, constant) = (constant, subject);
                op = Swap(op);
            }

            if (Operand(subject) is not { } operand)
            {
                return false;
            }

            if (negated)
            {
                op = Negate(op);
            }

            var (name, of) = operand;
            var constants = RulesClasses.Constants(constant, model).ToArray();
            var text = constant.ToString();
            if (constants.Length == 1 && constants[0] is { Value: null } && op is "==" && of == Subject.Value)
            {
                Add(name, "NotNull", "guard", [], [], display);
                return true;
            }

            if (of == Subject.Length)
            {
                if (constants.Length != 1 || constants[0]?.Value is not int length)
                {
                    Add(name, "Length", "guard", [], [], display, "compares the length with a value that is not a constant");
                    return true;
                }

                var (method, bound) = op switch
                {
                    ">" => ("MaximumLength", length),
                    ">=" => ("MaximumLength", length - 1),
                    "<" => ("MinimumLength", length),
                    "<=" => ("MinimumLength", length + 1),
                    "!=" => ("Length", length),
                    _ when length == 0 => ("MinimumLength", 1),
                    _ => ("", 0),
                };
                if (method.Length == 0 || bound < 0)
                {
                    Add(name, "Length", "guard", [], [], display, "denies one length, which no rule of the generator says");
                    return true;
                }

                Add(name, method, "guard", [new RuleConstant(bound, null)], [bound.ToString(System.Globalization.CultureInfo.InvariantCulture)], display);
                return true;
            }

            var rule = op switch
            {
                ">" => "LessThanOrEqualTo",
                ">=" => "LessThan",
                "<" => "GreaterThanOrEqualTo",
                "<=" => "GreaterThan",
                "==" => "NotEqual",
                _ => "Equal",
            };
            Add(name, rule, "guard", constants, [text], display);
            return true;
        }

        private (string Name, Subject Of)? Operand(ExpressionSyntax expression)
        {
            expression = Strip(expression);
            if (Parameter(expression) is { } name)
            {
                return (name, Subject.Value);
            }

            if (expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Length" } access &&
                Parameter(access.Expression) is { } owner &&
                model.GetTypeInfo(access.Expression).Type?.SpecialType == SpecialType.System_String)
            {
                return (owner, Subject.Length);
            }

            return null;
        }

        /// <summary>The member that a parameter of the constructor or the accessor stands for, or null when the expression is not one.</summary>
        private string? Parameter(ExpressionSyntax expression) =>
            Strip(expression) is IdentifierNameSyntax identifier && model.GetSymbolInfo(identifier).Symbol is IParameterSymbol parameter
                ? accessorOf ?? parameter.Name
                : null;

        /// <summary>The first parameter that <paramref name="condition"/> names, or null.</summary>
        private string? Mentions(ExpressionSyntax condition) =>
            condition.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Select(Parameter).FirstOrDefault(name => name is not null);

        private void Add(string member, string method, string source, RuleConstant?[] arguments, string[] texts, string display, string? unread = null) =>
            found.Add((member, new RuleCall(method, $"{typeName}{(source == "guard" ? " guard" : "." + source)}", arguments, texts, Fluent: true, display, unread, Guard: true)));
    }

    private static bool OnlyThrows(StatementSyntax statement) => statement switch
    {
        ThrowStatementSyntax { Expression: not null } => true,
        BlockSyntax { Statements.Count: 1 } block => OnlyThrows(block.Statements[0]),
        _ => false,
    };

    private static string? Operator(SyntaxKind kind) => kind switch
    {
        SyntaxKind.GreaterThanExpression => ">",
        SyntaxKind.GreaterThanOrEqualExpression => ">=",
        SyntaxKind.LessThanExpression => "<",
        SyntaxKind.LessThanOrEqualExpression => "<=",
        SyntaxKind.EqualsExpression => "==",
        SyntaxKind.NotEqualsExpression => "!=",
        _ => null,
    };

    private static string Swap(string op) => op switch
    {
        ">" => "<",
        ">=" => "<=",
        "<" => ">",
        "<=" => ">=",
        _ => op,
    };

    private static string Negate(string op) => op switch
    {
        ">" => "<=",
        ">=" => "<",
        "<" => ">=",
        "<=" => ">",
        "==" => "!=",
        _ => "==",
    };

    private static ExpressionSyntax Strip(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    break;
                case PostfixUnaryExpressionSyntax suppressed when suppressed.IsKind(SyntaxKind.SuppressNullableWarningExpression):
                    expression = suppressed.Operand;
                    break;
                default:
                    return expression;
            }
        }
    }
}
