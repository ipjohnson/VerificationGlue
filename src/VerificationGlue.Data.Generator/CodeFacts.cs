using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// The values that the code of the compilation gives a string member, read once for each compilation:
/// <list type="bullet">
/// <item>the string constants of the arms of a <c>switch</c> statement or expression on the member, such as <c>case "Active":</c>;</item>
/// <item>else the member names of an enum, or the <c>const string</c> fields of a class, whose name is the member's
/// name, or the type's name and the member's, with <c>s</c>, <c>es</c>, <c>Values</c>, <c>Names</c> or <c>Constants</c>
/// after it or nothing, such as <c>EmployeeStatus</c> or <c>Statuses</c> for <c>Employee.Status</c>.</item>
/// </list>
/// </summary>
internal sealed class KnownValues
{
    private static readonly ConditionalWeakTable<Compilation, KnownValues> s_known = new();

    private static readonly string[] s_suffixes = ["", "s", "es", "Values", "Names", "Constants"];

    private readonly Dictionary<ISymbol, List<string>> _switches = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<string, List<(string Reason, List<string> Values)>> _groups = new(StringComparer.Ordinal);

    private KnownValues(Compilation compilation)
    {
        ReadSwitches(compilation);
        ReadGroups(compilation.Assembly.GlobalNamespace);
    }

    /// <summary>
    /// The values the code gives the member of <paramref name="naming"/> that fit <paramref name="length"/> and are
    /// not <paramref name="denied"/>, each as a string literal, and the reason, or null when it gives none.
    /// </summary>
    public static (List<string> Values, string Reason)? For(Compilation compilation, Naming naming, (int Min, int Max)? length, IReadOnlyCollection<string> denied)
    {
        var known = s_known.GetValue(compilation, static each => new KnownValues(each));
        if (naming.Symbol is { } symbol && known._switches.TryGetValue(symbol.OriginalDefinition, out var arms) &&
            Fitting(arms, length, denied) is { Count: > 0 } fromArms)
        {
            return (fromArms, $"switch arms on {symbol.ContainingType.Name}.{symbol.Name}");
        }

        var names = new[] { naming.TypeName + naming.Name, naming.DeclaringTypeName is null ? null : naming.DeclaringTypeName + naming.Name, naming.Name }.OfType<string>().Distinct();
        foreach (var name in names)
        {
            foreach (var suffix in s_suffixes)
            {
                if (known._groups.TryGetValue(name + suffix, out var groups))
                {
                    foreach (var (reason, values) in groups)
                    {
                        if (Fitting(values, length, denied) is { Count: > 0 } fitting)
                        {
                            return (fitting, reason);
                        }
                    }
                }
            }
        }

        return null;
    }

    private static List<string> Fitting(List<string> values, (int Min, int Max)? length, IReadOnlyCollection<string> denied) =>
        values.Where(value => value.Trim().Length > 0 && (length is not { } fit || value.Length >= fit.Min && value.Length <= fit.Max))
            .Select(value => SymbolDisplay.FormatLiteral(value, quote: true))
            .Where(literal => !denied.Contains(literal))
            .ToList();

    private void ReadSwitches(Compilation compilation)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            SemanticModel? model = null;
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                ExpressionSyntax governing;
                List<ExpressionSyntax> list;
                if (node is SwitchStatementSyntax statement)
                {
                    governing = statement.Expression;
                    list = statement.Sections.SelectMany(section => section.Labels).SelectMany(Constants).ToList();
                }
                else if (node is SwitchExpressionSyntax expression)
                {
                    governing = expression.GoverningExpression;
                    list = expression.Arms.SelectMany(arm => Constants(arm.Pattern)).ToList();
                }
                else
                {
                    continue;
                }

                if (governing is not (MemberAccessExpressionSyntax or IdentifierNameSyntax))
                {
                    continue;
                }

                if (list.Count == 0)
                {
                    continue;
                }

                model ??= compilation.GetSemanticModel(tree);
                if (model.GetSymbolInfo(governing).Symbol is not ({ } symbol and (IPropertySymbol { Type.SpecialType: SpecialType.System_String } or IFieldSymbol { Type.SpecialType: SpecialType.System_String })))
                {
                    continue;
                }

                if (!_switches.TryGetValue(symbol.OriginalDefinition, out var values))
                {
                    _switches[symbol.OriginalDefinition] = values = [];
                }

                foreach (var constant in list)
                {
                    if (model.GetConstantValue(constant) is { HasValue: true, Value: string value } && !values.Contains(value))
                    {
                        values.Add(value);
                    }
                }
            }
        }
    }

    private static IEnumerable<ExpressionSyntax> Constants(SwitchLabelSyntax label) => label switch
    {
        CaseSwitchLabelSyntax constant => [constant.Value],
        CasePatternSwitchLabelSyntax { WhenClause: null } pattern => Constants(pattern.Pattern),
        _ => [],
    };

    private static IEnumerable<ExpressionSyntax> Constants(PatternSyntax pattern) => pattern switch
    {
        ConstantPatternSyntax constant => [constant.Expression],
        BinaryPatternSyntax binary when binary.OperatorToken.IsKind(SyntaxKind.OrKeyword) => Constants(binary.Left).Concat(Constants(binary.Right)),
        ParenthesizedPatternSyntax parenthesized => Constants(parenthesized.Pattern),
        _ => [],
    };

    private void ReadGroups(INamespaceOrTypeSymbol container)
    {
        foreach (var member in container.GetMembers())
        {
            switch (member)
            {
                case INamespaceSymbol ns:
                    ReadGroups(ns);
                    break;
                case INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType:
                    Add(enumType.Name, $"enum {enumType.Name}", enumType.GetMembers().OfType<IFieldSymbol>().Where(field => field.HasConstantValue).Select(field => field.Name));
                    break;
                case INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } type:
                    var constants = type.GetMembers().OfType<IFieldSymbol>()
                        .Where(field => field is { IsConst: true, Type.SpecialType: SpecialType.System_String, ConstantValue: string })
                        .Select(field => (string)field.ConstantValue!);
                    Add(type.Name, $"const fields of {type.Name}", constants);
                    ReadGroups(type);
                    break;
            }
        }
    }

    private void Add(string name, string reason, IEnumerable<string> values)
    {
        var list = values.Distinct().ToList();
        if (list.Count == 0)
        {
            return;
        }

        if (!_groups.TryGetValue(name, out var groups))
        {
            _groups[name] = groups = [];
        }

        groups.Add((reason, list));
    }
}

/// <summary>What the <c>System.Text.Json</c> contracts of the compilation say about the values of a type.</summary>
internal static class JsonContracts
{
    public const string SerializableAttribute = "System.Text.Json.Serialization.JsonSerializableAttribute";

    private static readonly ConditionalWeakTable<Compilation, object> s_stringEnums = new();

    /// <summary>True for <c>JsonStringEnumConverter</c> and <c>JsonStringEnumConverter&lt;TEnum&gt;</c>.</summary>
    public static bool IsStringEnumConverter(INamedTypeSymbol? type) =>
        type?.OriginalDefinition.ToDisplayString() is "System.Text.Json.Serialization.JsonStringEnumConverter" or "System.Text.Json.Serialization.JsonStringEnumConverter<TEnum>";

    /// <summary>
    /// True when a <c>JsonSerializerContext</c> of the compilation writes every enum by its name, with
    /// <c>[JsonSourceGenerationOptions(UseStringEnumConverter = true)]</c> or <c>JsonStringEnumConverter</c> in its
    /// <c>Converters</c>.
    /// </summary>
    public static bool UsesStringEnums(Compilation compilation) =>
        (bool)s_stringEnums.GetValue(compilation, static each => PlanReader.ConcreteTypes(each.Assembly).Any(type => type.GetAttributes().Any(attribute =>
            attribute.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonSourceGenerationOptionsAttribute" &&
            attribute.NamedArguments.Any(named => named switch
            {
                { Key: "UseStringEnumConverter", Value.Value: true } => true,
                { Key: "Converters", Value.Kind: TypedConstantKind.Array } => named.Value.Values.Any(converter => IsStringEnumConverter(converter.Value as INamedTypeSymbol)),
                _ => false,
            }))));
}
