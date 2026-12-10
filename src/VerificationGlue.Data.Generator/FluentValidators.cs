using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reads the FluentValidation validators of the compilation, by name with no package reference: each class that derives
/// from <c>FluentValidation.AbstractValidator&lt;T&gt;</c>, and the <c>RuleFor</c> statements in the constructors of it
/// and of its base classes, such as <c>RuleFor(x => x.Email).NotEmpty().EmailAddress()</c>. Each call of a chain is a
/// <see cref="RuleCall"/> for the member of <c>T</c> that the lambda names, and <see cref="MemberFacts"/> reads it. A
/// call that the generator cannot read carries the reason. A validator of a referenced assembly has no body to read.
/// </summary>
internal static class FluentValidators
{
    private const string Validator = "FluentValidation.AbstractValidator<T>";
    private const int DisplayLength = 60;

    private static readonly ConditionalWeakTable<Compilation, Rules> s_rules = new();

    private static readonly HashSet<string> s_starts = new(StringComparer.Ordinal) { "RuleFor", "RuleForEach", "Transform", "TransformForEach", "Include" };

    /// <summary>The calls of a chain that change no rule: its message, name, error code, severity, state, cascade and dependent rules.</summary>
    private static readonly HashSet<string> s_modifiers = new(StringComparer.Ordinal)
    {
        "WithMessage", "WithName", "WithErrorCode", "WithSeverity", "WithState", "WithLocalizedMessage", "WithLocalizedName",
        "OverridePropertyName", "Cascade", "DependentRules",
    };

    private static readonly HashSet<string> s_conditions = new(StringComparer.Ordinal) { "When", "Unless", "WhenAsync", "UnlessAsync" };

    private static readonly Regex s_space = new(@"\s+", RegexOptions.CultureInvariant);

    private sealed class Rules
    {
        public Dictionary<ITypeSymbol, List<(string Member, RuleCall Call)>> Calls { get; } = new(SymbolEqualityComparer.Default);

        public Dictionary<ITypeSymbol, List<PlanRule>> Unread { get; } = new(SymbolEqualityComparer.Default);
    }

    /// <summary>The calls that the validators of the compilation make for the member <paramref name="member"/> of <paramref name="type"/> or a base type of it, matched ignoring case.</summary>
    public static IEnumerable<RuleCall> For(INamedTypeSymbol type, string member, Compilation compilation)
    {
        var rules = s_rules.GetValue(compilation, Read);
        if (rules.Calls.Count == 0)
        {
            yield break;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (rules.Calls.TryGetValue(current, out var calls))
            {
                foreach (var (name, call) in calls)
                {
                    if (string.Equals(name, member, StringComparison.OrdinalIgnoreCase))
                    {
                        yield return call;
                    }
                }
            }
        }
    }

    /// <summary>
    /// The statements of the validators of <paramref name="type"/> or a base type of it that name no member, such as
    /// <c>Include(new AddressValidator())</c> or <c>RuleFor(x => x.Address.City)</c>, each with the reason the
    /// generator does not read it.
    /// </summary>
    public static IEnumerable<PlanRule> Unread(INamedTypeSymbol type, Compilation compilation)
    {
        var rules = s_rules.GetValue(compilation, Read);
        for (var current = type; current is not null && rules.Unread.Count > 0; current = current.BaseType)
        {
            if (rules.Unread.TryGetValue(current, out var unread))
            {
                foreach (var rule in unread)
                {
                    yield return rule;
                }
            }
        }
    }

    private static Rules Read(Compilation compilation)
    {
        var rules = new Rules();
        if (compilation.GetTypeByMetadataName("FluentValidation.AbstractValidator`1") is null)
        {
            return rules;
        }

        var read = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var type in PlanReader.ConcreteTypes(compilation.Assembly))
        {
            if (Target(type) is not { } target)
            {
                continue;
            }

            for (var current = type; current is not null && current.OriginalDefinition.ToDisplayString() != Validator; current = current.BaseType)
            {
                if (!read.Add(current))
                {
                    break;
                }

                foreach (var reference in current.DeclaringSyntaxReferences)
                {
                    if (reference.GetSyntax() is TypeDeclarationSyntax declaration)
                    {
                        ReadClass(declaration, current.Name, target, compilation.GetSemanticModel(declaration.SyntaxTree), rules);
                    }
                }
            }
        }

        return rules;
    }

    /// <summary>The <c>T</c> of the <c>AbstractValidator&lt;T&gt;</c> that <paramref name="type"/> derives from, or null.</summary>
    private static INamedTypeSymbol? Target(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.OriginalDefinition.ToDisplayString() == Validator)
            {
                return current.TypeArguments[0] as INamedTypeSymbol;
            }
        }

        return null;
    }

    private static void ReadClass(TypeDeclarationSyntax declaration, string className, INamedTypeSymbol target, SemanticModel model, Rules rules)
    {
        var invocations = declaration.DescendantNodes(node => node == declaration || node is not BaseTypeDeclarationSyntax)
            .OfType<InvocationExpressionSyntax>();
        foreach (var invocation in invocations)
        {
            if (Start(invocation) is not { } start ||
                model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ContainingType: { } owner } && owner.OriginalDefinition.ToDisplayString() != Validator)
            {
                continue;
            }

            var chain = new List<(string Name, InvocationExpressionSyntax Call)>();
            ExpressionSyntax outer = invocation;
            while (outer.Parent is MemberAccessExpressionSyntax access && access.Expression == outer &&
                   access.Parent is InvocationExpressionSyntax call && call.Expression == access)
            {
                chain.Add((access.Name.Identifier.ValueText, call));
                outer = call;
            }

            var from = $"{className}.{start}";
            var member = start is "RuleFor" or "RuleForEach" ? Member(invocation) : null;
            if (member is null)
            {
                var reason = start switch
                {
                    "Include" => "uses another validator",
                    "Transform" or "TransformForEach" => "changes the value before its rules run",
                    _ => $"does not name a member of {target.Name}",
                };
                Add(rules.Unread, target, new PlanRule(start, from, $"{Display(invocation)} {reason}", EquatableArray<string>.Empty, Inferred: false));
                continue;
            }

            var placement = Placement(outer) ?? (start == "RuleForEach" ? "applies to each item" : null);
            var conditions = Conditions(chain);
            for (var index = 0; index < chain.Count; index++)
            {
                var (name, call) = chain[index];
                var fluent = model.GetSymbolInfo(call).Symbol is not IMethodSymbol method || IsFluent(method);
                if (fluent && (s_modifiers.Contains(name) || s_conditions.Contains(name)))
                {
                    continue;
                }

                var arguments = call.ArgumentList.Arguments.Select(argument => argument.Expression).ToList();
                var display = Display(((MemberAccessExpressionSyntax)call.Expression).Name.ToString() + call.ArgumentList);
                var unread = placement ?? conditions[index] ?? (fluent ? null : "is not a rule of FluentValidation");
                var constants = arguments.SelectMany(argument => RulesClasses.Constants(argument, model)).ToArray();
                var regex = !fluent || arguments.Count == 0 ? null
                    : name == "Must" ? RegexSources.Predicate(arguments[0], model)
                    : name == "Matches" && constants.FirstOrDefault()?.Value is not string ? RegexSources.Regex(arguments[0], model)
                    : null;
                Add(rules.Calls, target, (member, new RuleCall(name, $"{className}.{name}", constants, arguments.Select(argument => argument.ToString()).ToArray(), Fluent: true, display, unread, Regex: regex)));
            }
        }
    }

    private static string? Start(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        SimpleNameSyntax name => name.Identifier.ValueText,
        MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax } access => access.Name.Identifier.ValueText,
        _ => null,
    } is { } text && s_starts.Contains(text) ? text : null;

    /// <summary>The member of the lambda of <c>RuleFor(x => x.Email)</c>, or null when the lambda does not read a member of its parameter.</summary>
    private static string? Member(InvocationExpressionSyntax invocation)
    {
        var (parameter, body) = invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression switch
        {
            SimpleLambdaExpressionSyntax simple => (simple.Parameter.Identifier.ValueText, simple.ExpressionBody),
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 1 } lambda => (lambda.ParameterList.Parameters[0].Identifier.ValueText, lambda.ExpressionBody),
            _ => ("", null),
        };
        return body is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax subject } access && subject.Identifier.ValueText == parameter
            ? access.Name.Identifier.ValueText
            : null;
    }

    /// <summary>
    /// Null when the chain is a statement of an instance constructor, outside any lambda or condition. Otherwise why the
    /// generator does not read it, such as <c>is inside When</c>, because a rule that holds only sometimes is not
    /// a rule of every value.
    /// </summary>
    private static string? Placement(ExpressionSyntax chain)
    {
        for (var node = chain.Parent; node is not null; node = node.Parent)
        {
            switch (node)
            {
                case ExpressionStatementSyntax or BlockSyntax or ArrowExpressionClauseSyntax:
                    continue;
                case ConstructorDeclarationSyntax constructor:
                    return constructor.Modifiers.Any(SyntaxKind.StaticKeyword) ? "is in a static constructor" : null;
                case LambdaExpressionSyntax { Parent: ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call } }:
                    var name = call.Expression switch
                    {
                        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
                        SimpleNameSyntax simple => simple.Identifier.ValueText,
                        _ => "a lambda",
                    };
                    return name == "RuleSet" ? "is in a rule set" : $"is inside {name}";
                case IfStatementSyntax or ElseClauseSyntax or SwitchSectionSyntax:
                    return "is under a condition";
                case MethodDeclarationSyntax method:
                    return $"is in {method.Identifier.ValueText}, not in a constructor";
                default:
                    return "is not a statement of a constructor";
            }
        }

        return "is not a statement of a constructor";
    }

    /// <summary>
    /// For each call of the chain, the condition it holds under, or null. <c>When</c> and <c>Unless</c> apply to every
    /// call before them, or to the one before them with <c>ApplyConditionTo.CurrentValidator</c>.
    /// </summary>
    private static string?[] Conditions(List<(string Name, InvocationExpressionSyntax Call)> chain)
    {
        var conditions = new string?[chain.Count];
        for (var index = 0; index < chain.Count; index++)
        {
            var (name, call) = chain[index];
            if (!s_conditions.Contains(name))
            {
                continue;
            }

            var current = call.ArgumentList.Arguments.Skip(1).Any(argument => argument.Expression.ToString().EndsWith("CurrentValidator", StringComparison.Ordinal));
            for (var before = index - 1; before >= 0; before--)
            {
                if (s_modifiers.Contains(chain[before].Name) || s_conditions.Contains(chain[before].Name))
                {
                    continue;
                }

                conditions[before] ??= $"has {(name.StartsWith("U", StringComparison.Ordinal) ? "an" : "a")} {name} condition";
                if (current)
                {
                    break;
                }
            }
        }

        return conditions;
    }

    private static bool IsFluent(IMethodSymbol method)
    {
        var ns = (method.ReducedFrom ?? method).ContainingNamespace?.ToDisplayString() ?? "";
        return ns == "FluentValidation" || ns.StartsWith("FluentValidation.", StringComparison.Ordinal);
    }

    /// <summary>The source on one line, cut to <see cref="DisplayLength"/> characters, as the rule table writes it.</summary>
    private static string Display(object syntax)
    {
        var text = s_space.Replace(syntax.ToString() ?? "", " ").Trim();
        return text.Length <= DisplayLength ? text : text.Substring(0, DisplayLength - 3) + "...";
    }

    private static void Add<T>(Dictionary<ITypeSymbol, List<T>> lists, ITypeSymbol key, T item)
    {
        if (!lists.TryGetValue(key, out var list))
        {
            lists[key] = list = [];
        }

        list.Add(item);
    }
}
