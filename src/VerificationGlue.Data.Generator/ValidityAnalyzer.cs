using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reports the diagnostics of <c>Validity</c>, <c>Invalid()</c>, <c>Breaks(rule)</c> and <c>EachInvalid</c>. It reads
/// the plans as <see cref="PlanGenerator"/> does and finds the rules that <c>GeneratePlan&lt;T&gt;.Rules</c> lists with
/// <see cref="PlanRules"/>. It generates nothing.
/// <list type="bullet">
/// <item>VGD0013 at <c>Validity.Invalid</c> of <c>Generate.A&lt;T&gt;</c> or <c>[Generate]</c> when the plan has no declared rule it can break.</item>
/// <item>VGD0014 at <c>Invalid()</c> or <c>Breaks(rule)</c> when the member at the path has no such rule that the plan can break.</item>
/// <item>VGD0015 at the constant of <c>Is</c> on a valid call when the constant breaks a declared rule of the member.</item>
/// <item>VGD0016, an info, at <c>Validity.Invalid</c> and <c>EachInvalid</c> for each rule of a member that a guard clause reads.</item>
/// </list>
/// A type that is or holds a type parameter, a type with a plan written by hand, and a selector that is not a member
/// path get none.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ValidityAnalyzer : DiagnosticAnalyzer
{
    private const string GenerateClass = "VerificationGlue.Data.Generate";
    private const string OverridesClass = "VerificationGlue.Data.Overrides`1";
    private const string MemberClass = "VerificationGlue.Data.Member`2";
    private const string GeneratePlanClass = "VerificationGlue.Data.GeneratePlan`1";
    private const int Valid = 0;
    private const int Invalid = 1;

    private static readonly Regex s_indexes = new(@"\[\d+\]", RegexOptions.CultureInvariant);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [Diagnostics.NothingToBreak, Diagnostics.MarkMissed, Diagnostics.ConstantBreaksRule, Diagnostics.RuleNotReached];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var compilation = start.Compilation;
            if (compilation.GetTypeByMetadataName(GenerateClass) is not { } generate ||
                compilation.GetTypeByMetadataName(OverridesClass) is not { } overrides ||
                compilation.GetTypeByMetadataName(MemberClass) is not { } member)
            {
                return;
            }

            var plan = compilation.GetTypeByMetadataName(GeneratePlanClass);
            var handPlanned = new Lazy<HashSet<string>>(() => PlanAnalyzer.HandPlanned(compilation, plan), LazyThreadSafetyMode.ExecutionAndPublication);
            var indexes = new ConcurrentDictionary<ITypeSymbol, RuleIndex>(SymbolEqualityComparer.Default);

            RuleIndex? Rules(ITypeSymbol type) =>
                PlanAnalyzer.Named(type) ? indexes.GetOrAdd(type, key => RuleIndex.Of(key, compilation, handPlanned.Value)) is { Known: true } index ? index : null : null;

            start.RegisterOperationAction(operation =>
            {
                var invocation = (IInvocationOperation)operation.Operation;
                var method = invocation.TargetMethod;
                if (SymbolEqualityComparer.Default.Equals(method.ContainingType, generate))
                {
                    if (method is { Name: "A" or "EachInvalid", TypeArguments.Length: 1 } && Rules(method.TypeArguments[0]) is { } rules)
                    {
                        Call(invocation, rules, operation.ReportDiagnostic);
                    }

                    return;
                }

                if (!SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, member) ||
                    method.Name is not ("Invalid" or "Breaks" or "Is") ||
                    Path(invocation.Instance, overrides) is not { } path ||
                    Rules(method.ContainingType.TypeArguments[0]) is not { } index)
                {
                    return;
                }

                if (method.Name == "Is")
                {
                    Constant(invocation, path, index, generate, member, operation.ReportDiagnostic);
                }
                else
                {
                    Mark(invocation, path, index, operation.ReportDiagnostic);
                }
            }, OperationKind.Invocation);

            if (compilation.GetTypeByMetadataName(PlanGenerator.GenerateAttribute) is { } generateAttribute)
            {
                start.RegisterSymbolAction(symbol =>
                {
                    foreach (var parameter in ((IMethodSymbol)symbol.Symbol).Parameters)
                    {
                        if (parameter.GetAttributes().FirstOrDefault(each => SymbolEqualityComparer.Default.Equals(each.AttributeClass, generateAttribute)) is not { } generated ||
                            !generated.NamedArguments.Any(argument => argument is { Key: "Validity", Value.Value: Invalid }) ||
                            !PlanAnalyzer.Named(parameter.Type) ||
                            RuleIndex.Of(parameter, generated, compilation, handPlanned.Value) is not { Known: true } rules)
                        {
                            continue;
                        }

                        var location = generated.ApplicationSyntaxReference?.GetSyntax(symbol.CancellationToken).GetLocation() ?? parameter.Locations.FirstOrDefault();
                        if (location is not null)
                        {
                            Invalidity("[Generate(Validity = Validity.Invalid)]", rules, location, symbol.ReportDiagnostic);
                        }
                    }
                }, SymbolKind.Method);
            }
        });
    }

    /// <summary>VGD0013 and VGD0016 at a <c>Generate.A&lt;T&gt;</c> call with <c>Validity.Invalid</c>, and VGD0016 at an <c>EachInvalid</c> call.</summary>
    private static void Call(IInvocationOperation invocation, RuleIndex rules, Action<Diagnostic> report)
    {
        if (invocation.TargetMethod.Name == "EachInvalid")
        {
            NotReached(rules, invocation.Syntax.GetLocation(), report);
            return;
        }

        if (invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == "validity") is { ArgumentKind: ArgumentKind.Explicit, Value.ConstantValue: { HasValue: true, Value: Invalid } } validity)
        {
            Invalidity("Validity.Invalid", rules, validity.Syntax.GetLocation(), report);
        }
    }

    private static void Invalidity(string asked, RuleIndex rules, Location location, Action<Diagnostic> report)
    {
        if (!rules.Rules.Any(rule => rule.Breakable && !rule.Rule.Inferred))
        {
            var reason = rules.Rules.Any(rule => rule.Breakable) ? "its rules are inferred, and only Where(...).Breaks(Rule.Inferred) breaks one"
                : rules.Rules.Any(rule => rule.Rule.Guarded) ? "a guard clause reads each member that has a rule, so construction would throw on a value that breaks one"
                : "a nullable annotation alone is not a rule";
            report(Diagnostic.Create(Diagnostics.NothingToBreak, location, asked, rules.Root, reason));
        }

        NotReached(rules, location, report);
    }

    private static void NotReached(RuleIndex rules, Location location, Action<Diagnostic> report)
    {
        foreach (var rule in rules.Rules.Where(rule => rule.Rule.Guarded))
        {
            report(Diagnostic.Create(Diagnostics.RuleNotReached, location, rule.Rule.From, rule.Path, rules.Root, rule.Rule.Text, rule.Holder));
        }
    }

    /// <summary>VGD0014 at an <c>Invalid()</c> or <c>Breaks(rule)</c> whose path has no such rule that the plan can break.</summary>
    private static void Mark(IInvocationOperation invocation, string path, RuleIndex rules, Action<Diagnostic> report)
    {
        string asked;
        string what;
        Func<RuleAt, bool> wanted;
        if (invocation.TargetMethod.Name == "Invalid")
        {
            (asked, what) = ("Invalid()", "declared rule");
            wanted = rule => !rule.Rule.Inferred;
        }
        else if (invocation.Arguments.FirstOrDefault()?.Value is { ConstantValue: { HasValue: true, Value: int number }, Type: INamedTypeSymbol ruleType } &&
                 ruleType.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(field => field.HasConstantValue && Equals(field.ConstantValue, number)) is { } field)
        {
            var name = field.Name;
            (asked, what) = ($"Breaks(Rule.{name})", name == PlanRule.InferredRule ? "inferred rule" : $"{name} rule");
            wanted = rule => PlanRules.Name(rule.Rule) == name;
        }
        else
        {
            return;
        }

        var at = rules.At(path);
        if (at.Any(rule => rule.Breakable && wanted(rule)))
        {
            return;
        }

        var breakable = at.Where(rule => rule.Breakable && !rule.Rule.Inferred).Select(rule => $"Rule.{rule.Rule.Rule} from {rule.Rule.From}").Distinct().ToList();
        var reason = breakable.Count > 0 ? $"the rules it can break are {string.Join(", ", breakable)}"
            : at.Any(rule => rule.Breakable) ? "it has only inferred rules, which Breaks(Rule.Inferred) breaks"
            : at.FirstOrDefault(rule => rule.Rule.Guarded) is { } guarded ? $"a guard clause of '{guarded.Holder}' reads it, so construction throws on a value that breaks its rules"
            : "it has no rule that the generator can read, and a nullable annotation alone is not a rule";
        report(Diagnostic.Create(Diagnostics.MarkMissed, NameLocation(invocation), asked, path, rules.Root, what, reason));
    }

    /// <summary>VGD0015 at the constant of an <c>Is</c> of a valid <c>Generate.A&lt;T&gt;</c> call when it breaks a declared rule of the member.</summary>
    private static void Constant(IInvocationOperation invocation, string path, RuleIndex rules, INamedTypeSymbol generate, INamedTypeSymbol member, Action<Diagnostic> report)
    {
        if (invocation.Arguments.FirstOrDefault() is not { } argument || !TryConstant(argument.Value, out var value) || !OnValidCall(invocation, generate, member))
        {
            return;
        }

        var type = invocation.TargetMethod.ContainingType.TypeArguments[1];
        if (rules.At(path).FirstOrDefault(rule => !rule.Rule.Inferred && Breaks(rule.Rule, value, type)) is { } broken)
        {
            var written = invocation.Syntax is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 } syntax ? syntax.ArgumentList.Arguments[0].Expression : argument.Value.Syntax;
            report(Diagnostic.Create(
                Diagnostics.ConstantBreaksRule,
                written.GetLocation(),
                written.ToString(),
                path,
                rules.Root,
                broken.Rule.From,
                broken.Rule.Text,
                broken.Rule.Rule));
        }
    }

    /// <summary>
    /// True when the lambda that holds <paramref name="invocation"/> is the overrides of a <c>Generate.A&lt;T&gt;</c>
    /// call whose validity is <c>Valid</c> and that marks no member with <c>Invalid()</c> or <c>Breaks(rule)</c>.
    /// </summary>
    private static bool OnValidCall(IInvocationOperation invocation, INamedTypeSymbol generate, INamedTypeSymbol member)
    {
        var current = invocation.Parent;
        while (current is not null and not IAnonymousFunctionOperation)
        {
            current = current.Parent;
        }

        if (current is not IAnonymousFunctionOperation { Parent: IDelegateCreationOperation { Parent: IArgumentOperation { Parent: IInvocationOperation call } } } lambda ||
            !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, generate) ||
            call.TargetMethod.Name != "A" ||
            call.Arguments.FirstOrDefault(each => each.Parameter?.Name == "validity") is not { Value.ConstantValue: { HasValue: true, Value: Valid } })
        {
            return false;
        }

        return !lambda.Body.Descendants().OfType<IInvocationOperation>().Any(each =>
            each.TargetMethod.Name is "Invalid" or "Breaks" &&
            SymbolEqualityComparer.Default.Equals(each.TargetMethod.ContainingType.OriginalDefinition, member));
    }

    /// <summary>The value of a constant, through an implicit conversion such as <c>int</c> to <c>int?</c>.</summary>
    private static bool TryConstant(IOperation operation, out object? value)
    {
        for (var current = operation; ; current = ((IConversionOperation)current).Operand)
        {
            if (current.ConstantValue.HasValue)
            {
                value = current.ConstantValue.Value;
                return true;
            }

            if (current is not IConversionOperation { OperatorMethod: null })
            {
                value = null;
                return false;
            }
        }
    }

    /// <summary>
    /// True when <paramref name="value"/> breaks <paramref name="rule"/> as the validator of the rule checks it. A rule
    /// this does not read, or a value whose type the rule does not compare, is not broken.
    /// </summary>
    internal static bool Breaks(PlanRule rule, object? value, ITypeSymbol type)
    {
        int? Argument(int index) =>
            index < rule.Arguments.Count && int.TryParse(rule.Arguments[index], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

        switch (rule.Rule)
        {
            case "Required":
                return value is null || value is string blank && string.IsNullOrWhiteSpace(blank);
            case "NotNull":
                return value is null;
            case "NotEmpty":
                return value is null or false or '\0' || Number(value) == 0;
            case "StringLength" or "Length":
                return value is string text && (Argument(0) is { } least && text.Length < least || Argument(1) is { } most && text.Length > most);
            case "MinLength":
                return value is string shorter && Argument(0) is { } minimum && shorter.Length < minimum;
            case "MaxLength":
                return value is string longer && Argument(0) is { } maximum && longer.Length > maximum;
            case "Range":
                return OutOfRange(rule, Number(value));
            case "MultipleOf":
                return Number(value) is { } dividend && Bound(rule, 0) is { } divisor && divisor != 0 && dividend % divisor != 0;
            case "EmailAddress":
                return value is string email && !(email.IndexOf('@') is var at && at > 0 && at != email.Length - 1 && at == email.LastIndexOf('@'));
            case "Url":
                return value is string url && !new[] { "http://", "https://", "ftp://" }.Any(scheme => url.StartsWith(scheme, StringComparison.OrdinalIgnoreCase));
            case "RegularExpression" when rule.Break is not null && value is string matched && rule.Arguments.Count > 0:
                // Ignoring case can only add matches, so a value it rejects is rejected with any options of the pattern.
                try
                {
                    return !Regex.IsMatch(matched, rule.Arguments[0], RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
                }
                catch (Exception exception) when (exception is ArgumentException or RegexMatchTimeoutException)
                {
                    return false;
                }

            case "AllowedValues":
                return Comparable(value) && !rule.Arguments.Any(listed => Same(listed, value));
            case "DeniedValues":
                return Comparable(value) && rule.Arguments.Any(listed => Same(listed, value));
            case "EnumDefined" or "JsonStringEnum":
                return TypeNames.Underlying(type) is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType &&
                    !enumType.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "System.FlagsAttribute") &&
                    Number(value) is { } number &&
                    !enumType.GetMembers().OfType<IFieldSymbol>().Any(field => field.HasConstantValue && Number(field.ConstantValue) == number);
            default:
                return false;
        }
    }

    private static bool OutOfRange(PlanRule rule, decimal? value)
    {
        if (value is not { } number || rule.Arguments.Count < 2)
        {
            return false;
        }

        var (low, high) = (Bound(rule, 0), Bound(rule, 1));
        if (low is null && rule.Arguments[0].Length > 0 || high is null && rule.Arguments[1].Length > 0)
        {
            return false;
        }

        var exclusiveMin = rule.Arguments.Skip(2).Contains("ExclusiveMin");
        var exclusiveMax = rule.Arguments.Skip(2).Contains("ExclusiveMax");
        return low is { } min && (number < min || exclusiveMin && number == min) ||
            high is { } max && (number > max || exclusiveMax && number == max);
    }

    private static decimal? Bound(PlanRule rule, int index) =>
        index < rule.Arguments.Count && decimal.TryParse(rule.Arguments[index], NumberStyles.Float, CultureInfo.InvariantCulture, out var bound) ? bound : null;

    private static decimal? Number(object? value)
    {
        try
        {
            return value switch
            {
                sbyte or byte or short or ushort or int or uint or long or ulong => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
                decimal number => number,
                float number => (decimal)number,
                double number => (decimal)number,
                _ => null,
            };
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private static bool Comparable(object? value) => value is null or string or bool or char || Number(value) is not null;

    /// <summary>True when <paramref name="listed"/>, a value of a rule as the invariant culture writes it, is <paramref name="value"/>. A null value is written empty.</summary>
    private static bool Same(string listed, object? value) => value switch
    {
        null => listed.Length == 0,
        string text => listed == text,
        bool flag => string.Equals(listed, flag ? "True" : "False", StringComparison.OrdinalIgnoreCase),
        char character => listed == character.ToString(),
        _ => Number(value) is { } number && decimal.TryParse(listed, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && parsed == number,
    };

    /// <summary>
    /// The path of the <c>Overrides&lt;T&gt;.Where</c> call that <paramref name="instance"/> is, read from its selector
    /// as the runtime reads it, or null when the selector is not a member path or its text is passed.
    /// </summary>
    private static string? Path(IOperation? instance, INamedTypeSymbol overrides)
    {
        if (instance is not IInvocationOperation { TargetMethod.Name: "Where" } where ||
            !SymbolEqualityComparer.Default.Equals(where.TargetMethod.ContainingType.OriginalDefinition, overrides) ||
            where.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == "member") is not { } member ||
            where.Arguments.Any(argument => argument.Parameter?.Name == "text" && argument.ArgumentKind == ArgumentKind.Explicit))
        {
            return null;
        }

        var (parameter, body) = member.Value.Syntax switch
        {
            SimpleLambdaExpressionSyntax simple => (simple.Parameter.Identifier.ValueText, simple.Body as ExpressionSyntax),
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 1 } parenthesized => (parenthesized.ParameterList.Parameters[0].Identifier.ValueText, parenthesized.Body as ExpressionSyntax),
            _ => ("", null),
        };

        string? Walk(ExpressionSyntax expression) => expression switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText == parameter ? "" : null,
            PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression) => Walk(postfix.Operand),
            MemberAccessExpressionSyntax access when access.IsKind(SyntaxKind.SimpleMemberAccessExpression) =>
                Walk(access.Expression) is { } above ? (above.Length == 0 ? "" : above + ".") + access.Name.Identifier.ValueText : null,
            ElementAccessExpressionSyntax { ArgumentList.Arguments.Count: 1 } element
                when element.ArgumentList.Arguments[0] is { NameColon: null, Expression: LiteralExpressionSyntax { Token.Value: int index } literal } && literal.Token.Text.All(char.IsDigit) =>
                Walk(element.Expression) is { Length: > 0 } list ? list + "[" + index.ToString(CultureInfo.InvariantCulture) + "]" : null,
            _ => null,
        };

        return body is null ? null : Walk(body) is { Length: > 0 } path ? path : null;
    }

    /// <summary>The location from the name of the method of <paramref name="invocation"/> to its end, such as <c>Invalid()</c>.</summary>
    private static Location NameLocation(IInvocationOperation invocation) =>
        invocation.Syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } syntax
            ? Location.Create(syntax.SyntaxTree, Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(access.Name.SpanStart, syntax.Span.End))
            : invocation.Syntax.GetLocation();

    internal static string Shape(string path) => s_indexes.Replace(path, "[0]");

    /// <summary>A rule that a plan keeps at <see cref="Path"/>, the path of its member from the value.</summary>
    /// <param name="Breakable">True when <c>GeneratePlan&lt;T&gt;.Rules</c> lists it with a value that breaks it.</param>
    /// <param name="Holder">The type whose plan has the member, or the name of a <c>[Generate]</c> parameter for a rule of the parameter itself.</param>
    private sealed record RuleAt(string Path, PlanRule Rule, bool Breakable, string Holder);

    /// <summary>The rules of the members of the value that one call makes, at their paths, or none when the call's rules are not known.</summary>
    private sealed class RuleIndex
    {
        private static readonly RuleIndex s_unknown = new("", ImmutableArray<RuleAt>.Empty, known: false);

        private RuleIndex(string root, ImmutableArray<RuleAt> rules, bool known)
        {
            Root = root;
            Rules = rules;
            Known = known;
        }

        public string Root { get; }

        public ImmutableArray<RuleAt> Rules { get; }

        public bool Known { get; }

        /// <summary>The rules at <paramref name="path"/>, at any index of a collection on it.</summary>
        public List<RuleAt> At(string path)
        {
            var shape = Shape(path);
            return Rules.Where(rule => string.Equals(Shape(rule.Path), shape, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>The rules of the plan of <paramref name="type"/> and the plans its <c>Rules</c> joins.</summary>
        public static RuleIndex Of(ITypeSymbol type, Compilation compilation, ISet<string> handPlanned)
        {
            var key = TypeNames.Name(type);
            if (handPlanned.Contains(key) || PlanReader.Read(type, compilation) is not { } set)
            {
                return s_unknown;
            }

            var types = PlanMerger.Merge([set], handPlanned).Types.ToDictionary(each => each.Key, StringComparer.Ordinal);
            if (!types.TryGetValue(key, out var root))
            {
                return s_unknown;
            }

            var rules = ImmutableArray.CreateBuilder<RuleAt>();
            Add(rules, "", root);
            foreach (var (path, reached) in PlanRules.Below(root, types))
            {
                Add(rules, path, reached);
            }

            return new RuleIndex(Display(key), rules.ToImmutable(), known: true);
        }

        /// <summary>The rules of a <c>[Generate]</c> parameter's own attributes, at the empty path, and of the plans its value reaches.</summary>
        public static RuleIndex Of(IParameterSymbol parameter, AttributeData generated, Compilation compilation, ISet<string> handPlanned)
        {
            if (PlanReader.ReadParameter(parameter, PlanReader.ParameterKey(parameter), PlanGenerator.As(generated), compilation) is not { } set ||
                PlanMerger.Merge([set], handPlanned) is not { Parameters.Count: 1 } file)
            {
                return s_unknown;
            }

            var plan = file.Parameters[0];
            var types = file.Types.ToDictionary(each => each.Key, StringComparer.Ordinal);
            var rules = ImmutableArray.CreateBuilder<RuleAt>();
            foreach (var rule in plan.Rules)
            {
                rules.Add(new RuleAt("", rule, PlanRules.Breakable(rule), parameter.Name));
            }

            foreach (var (path, reached) in PlanRules.Reached(plan.Value, "", new HashSet<string>(StringComparer.Ordinal), types))
            {
                Add(rules, path, reached);
            }

            return new RuleIndex(Display(TypeNames.Name(parameter.Type)), rules.ToImmutable(), known: true);
        }

        private static void Add(ImmutableArray<RuleAt>.Builder rules, string path, PlanType type)
        {
            var own = new HashSet<PlanRule>(PlanRules.Own(type).Select(each => each.Rule));
            foreach (var (rule, member) in PlanRules.Filled(type))
            {
                var at = path.Length == 0 ? member.PathName : path + "." + member.PathName;
                rules.Add(new RuleAt(at, rule, own.Contains(rule) && PlanRules.Breakable(rule), Display(type.Key)));
            }
        }

        private static string Display(string key) => key.Replace("global::", "");
    }
}
