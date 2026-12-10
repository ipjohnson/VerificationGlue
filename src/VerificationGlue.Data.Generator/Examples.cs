using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// The values the user wrote for members, which a plan mixes into its draws as a fuzzer mixes in its corpus. The
/// literals of the compilation are read once for each compilation:
/// <list type="bullet">
/// <item>a literal assigned to a property or field, in an object initializer, a <c>with</c> expression or an
/// assignment, such as <c>new Order { Total = 30m }</c>;</item>
/// <item>a literal argument of a constructor, as a value of its parameter, such as <c>new Money(30m, "EUR")</c>;</item>
/// <item>a value of a <c>[Row]</c> of VerificationGlue.Tests, as a value of each member whose name is the name of its
/// parameter, ignoring case, of a type that a <c>Generate.A</c>, <c>Many</c> or <c>Populate</c> call in the method,
/// or in the class for a <c>[Row]</c> on a class, names.</item>
/// </list>
/// The <c>[DefaultValue]</c> and the <c>&lt;example&gt;</c> of the XML documentation of the member are read with it.
/// </summary>
internal sealed class Examples
{
    private const string RowAttribute = "VerificationGlue.Tests.RowAttribute";
    private const string DefaultValueAttribute = "System.ComponentModel.DefaultValueAttribute";
    private const string GenerateClass = "VerificationGlue.Data.Generate";

    private static readonly ConditionalWeakTable<Compilation, Examples> s_examples = new();

    private static readonly Regex s_example = new("<example>(.*?)</example>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private readonly Dictionary<ISymbol, List<object>> _assigned = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<string, List<object>> _rows = new(StringComparer.OrdinalIgnoreCase);

    private Examples(Compilation compilation)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            SemanticModel? model = null;
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                switch (node)
                {
                    case AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) && IsLiteral(assignment.Right):
                        model ??= compilation.GetSemanticModel(tree);
                        if (model.GetSymbolInfo(assignment.Left).Symbol is { IsStatic: false } symbol and (IPropertySymbol or IFieldSymbol) &&
                            Constant(assignment.Right, model) is { } value)
                        {
                            Add(_assigned, symbol.OriginalDefinition, value);
                        }

                        break;
                    case BaseObjectCreationExpressionSyntax { ArgumentList: { } list } creation when list.Arguments.Any(argument => IsLiteral(argument.Expression)):
                        model ??= compilation.GetSemanticModel(tree);
                        if (model.GetSymbolInfo(creation).Symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor)
                        {
                            for (var index = 0; index < list.Arguments.Count; index++)
                            {
                                var argument = list.Arguments[index];
                                var parameter = argument.NameColon is { } named
                                    ? constructor.Parameters.FirstOrDefault(each => each.Name == named.Name.Identifier.ValueText)
                                    : index < constructor.Parameters.Length ? constructor.Parameters[index] : null;
                                if (parameter is { IsParams: false } && IsLiteral(argument.Expression) && Constant(argument.Expression, model) is { } argumentValue)
                                {
                                    Add(_assigned, parameter.OriginalDefinition, argumentValue);
                                }
                            }
                        }

                        break;
                    case AttributeSyntax { ArgumentList: { } rowArguments } attribute when LastName(attribute.Name) is "Row" or "RowAttribute":
                        model ??= compilation.GetSemanticModel(tree);
                        Row(attribute, rowArguments, model);
                        break;
                }
            }
        }
    }

    /// <summary>
    /// The examples of the member <paramref name="name"/> of <paramref name="holder"/>, each as a C# expression of its
    /// type that passes its declared rules, and the sources they came from, such as <c>[Row]</c>. Null when there is
    /// none. <paramref name="symbols"/> are the member and, for a constructor parameter, the property or field of its name.
    /// </summary>
    public static (List<string> Values, List<string> Sources)? For(Compilation compilation, INamedTypeSymbol holder, string name, ITypeSymbol type, IEnumerable<ISymbol> symbols, IEnumerable<AttributeData> attributes, MemberFacts facts)
    {
        var examples = s_examples.GetValue(compilation, static each => new Examples(each));
        var symbolList = symbols.ToList();
        var raw = new List<(object Value, string Source)>();
        foreach (var symbol in symbolList)
        {
            if (examples._assigned.TryGetValue(symbol.OriginalDefinition, out var assigned))
            {
                raw.AddRange(assigned.Select(value => (value, "assignments")));
            }
        }

        if (examples._rows.TryGetValue(RowKey(holder, name), out var rows))
        {
            raw.AddRange(rows.Select(value => (value, "[Row]")));
        }

        foreach (var attribute in attributes)
        {
            if (attribute.AttributeClass?.ToDisplayString() != DefaultValueAttribute)
            {
                continue;
            }

            var arguments = attribute.ConstructorArguments;
            if (arguments.Length == 1 && arguments[0] is { Kind: TypedConstantKind.Primitive, Value: { } value })
            {
                raw.Add((value, "[DefaultValue]"));
            }
            else if (arguments.Length == 2 && arguments[1].Value is string text)
            {
                raw.Add((new Text(text), "[DefaultValue]"));
            }
        }

        foreach (var symbol in symbolList)
        {
            raw.AddRange(DocumentedExamples(symbol).Select(text => ((object)new Text(text), "<example>")));
        }

        var values = new List<string>();
        var sources = new List<string>();
        foreach (var (value, source) in raw)
        {
            if (Expression(value, type, facts) is { } expression && !values.Contains(expression))
            {
                values.Add(expression);
                if (!sources.Contains(source))
                {
                    sources.Add(source);
                }
            }
        }

        return values.Count == 0 ? null : (values, sources);
    }

    private void Row(AttributeSyntax attribute, AttributeArgumentListSyntax arguments, SemanticModel model)
    {
        if (model.GetSymbolInfo(attribute).Symbol is not IMethodSymbol { ContainingType: { } rowType } || rowType.ToDisplayString() != RowAttribute)
        {
            return;
        }

        var target = attribute.Parent?.Parent;
        var generated = (target?.DescendantNodes() ?? Enumerable.Empty<SyntaxNode>())
            .OfType<InvocationExpressionSyntax>()
            .Select(call => model.GetSymbolInfo(call).Symbol as IMethodSymbol)
            .Where(method => method is { Name: "A" or "Many" or "Populate", TypeArguments.Length: 1 } && method.ContainingType.ToDisplayString() == GenerateClass)
            .Select(method => method!.TypeArguments[0])
            .ToList();
        if (generated.Count == 0)
        {
            return;
        }

        var parameters = target switch
        {
            MethodDeclarationSyntax method => (model.GetDeclaredSymbol(method) as IMethodSymbol)?.Parameters,
            TypeDeclarationSyntax type => (model.GetDeclaredSymbol(type) as INamedTypeSymbol)?.InstanceConstructors.OrderByDescending(each => each.Parameters.Length).FirstOrDefault()?.Parameters,
            _ => null,
        };
        if (parameters is not { } list)
        {
            return;
        }

        var values = arguments.Arguments.Where(argument => argument.NameEquals is null && argument.NameColon is null).ToList();
        for (var index = 0; index < values.Count && index < list.Length; index++)
        {
            if (Constant(values[index].Expression, model) is { } value)
            {
                foreach (var type in generated)
                {
                    Add(_rows, RowKey(type, list[index].Name), value);
                }
            }
        }
    }

    private static string RowKey(ITypeSymbol type, string name) => TypeNames.Name(type) + " " + name;

    private static void Add<TKey>(Dictionary<TKey, List<object>> map, TKey key, object value)
        where TKey : notnull
    {
        if (!map.TryGetValue(key, out var list))
        {
            map[key] = list = [];
        }

        if (!list.Contains(value))
        {
            list.Add(value);
        }
    }

    private static bool IsLiteral(ExpressionSyntax expression) =>
        expression is LiteralExpressionSyntax ||
        expression is PrefixUnaryExpressionSyntax { Operand: LiteralExpressionSyntax } unary && unary.Kind() is SyntaxKind.UnaryMinusExpression or SyntaxKind.UnaryPlusExpression;

    private static object? Constant(ExpressionSyntax expression, SemanticModel model) =>
        model.GetConstantValue(expression) is { HasValue: true, Value: { } value } && model.GetTypeInfo(expression).Type?.TypeKind != TypeKind.Enum ? value : null;

    private static string LastName(NameSyntax name) => name switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => "",
    };

    /// <summary>The text of each <c>&lt;example&gt;</c> of the XML documentation of the symbol, read from the comment in the source when the compilation does not parse documentation.</summary>
    private static IEnumerable<string> DocumentedExamples(ISymbol symbol)
    {
        var xml = symbol.GetDocumentationCommentXml(expandIncludes: false);
        if (string.IsNullOrEmpty(xml))
        {
            var text = new StringBuilder();
            foreach (var reference in symbol.DeclaringSyntaxReferences)
            {
                var node = reference.GetSyntax() is VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax field } ? field : reference.GetSyntax();
                foreach (var trivia in node.GetLeadingTrivia())
                {
                    if (trivia.Kind() is SyntaxKind.SingleLineCommentTrivia or SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia)
                    {
                        foreach (var line in trivia.ToFullString().Split('\n'))
                        {
                            var trimmed = line.Trim();
                            text.Append(trimmed.StartsWith("///", StringComparison.Ordinal) ? trimmed.Substring(3) : trimmed).Append('\n');
                        }
                    }
                }
            }

            xml = text.ToString();
        }

        foreach (Match match in s_example.Matches(xml))
        {
            var value = match.Groups[1].Value.Trim()
                .Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
            if (value.Length > 0)
            {
                yield return value;
            }
        }
    }

    /// <summary>The value as a C# expression of the member's type, or null when it is not a value of that type or breaks a declared rule of the member.</summary>
    private static string? Expression(object value, ITypeSymbol type, MemberFacts facts)
    {
        var plain = PlainValues.MethodOf(TypeNames.Underlying(type));
        var text = value is Text written ? written.Value : value as string;
        switch (plain)
        {
            case "String":
                return text is not null && Fits(text, facts) ? facts.Literal(new RuleConstant(text, null)) : null;
            case "Char":
                var character = value is char single ? single : text is { Length: 1 } ? text[0] : (char?)null;
                return character is { } c && facts.Literal(new RuleConstant(c, null)) is { } charLiteral && !facts.Denied().Contains(charLiteral) ? charLiteral : null;
            case "Guid":
                return text is not null && Guid.TryParse(text, out var guid) ? $"new global::System.Guid(\"{guid:D}\")" : null;
            case "DateTime" or "DateTimeOffset" or "DateOnly" or "TimeOnly" or "TimeSpan":
                return text is null ? null : Time(text, plain, facts);
            case { } number when MemberFacts.IsNumber(number):
                var parsed = value switch
                {
                    Text or string => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var fromText) ? fromText : (decimal?)null,
                    double real => real is >= -7.9e28 and <= 7.9e28 ? (decimal)real : null,
                    float real => real is >= -7.9e28f and <= 7.9e28f ? (decimal)real : null,
                    decimal exact => exact,
                    char or bool => null,
                    _ => value is byte or sbyte or short or ushort or int or uint or long or ulong ? Convert.ToDecimal(value, CultureInfo.InvariantCulture) : null,
                };
                if (parsed is not { } amount || !InRange(amount, number) ||
                    facts.Range() is { } range && (amount < range.Min || amount > range.Max) ||
                    facts.Multiple is { } divisor && amount % divisor != 0)
                {
                    return null;
                }

                return facts.Literal(new RuleConstant(amount, null)) is { } literal && !facts.Denied().Contains(literal) ? literal : null;
            default:
                return null;
        }
    }

    /// <summary>
    /// True when a string passes the declared rules of the member that the generator can check at build time: its
    /// length, <c>[Required]</c>, its regular expressions, <c>[EmailAddress]</c>, <c>[Url]</c>,
    /// <c>[FileExtensions]</c> and <c>[DeniedValues]</c>. A member with another pattern of an attribute, such as
    /// <c>[Phone]</c>, a regular expression the generator cannot read or <c>[AllowedValues]</c> takes no examples.
    /// </summary>
    private static bool Fits(string value, MemberFacts facts)
    {
        if (facts.Allowed() is not null || facts.UnreadPatterns.Count > 0 ||
            facts.Length() is { } length && (value.Length < length.Min || value.Length > length.Max) ||
            facts.Rules.Any(rule => rule.Rule == "Required") && value.Trim().Length == 0 ||
            facts.Denied().Contains(facts.Literal(new RuleConstant(value, null))!) ||
            facts.Extensions is { } extensions && !extensions.Any(extension => value.EndsWith("." + extension, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        foreach (var (pick, _) in facts.Picks)
        {
            var passes = pick switch
            {
                "email" => value.IndexOf('@') > 0 && value.IndexOf('@') == value.LastIndexOf('@') && value.IndexOf('@') < value.Length - 1,
                "url" => new[] { "http://", "https://", "ftp://" }.Any(scheme => value.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)),
                _ => false,
            };
            if (!passes)
            {
                return false;
            }
        }

        foreach (var (pattern, _) in facts.Patterns)
        {
            try
            {
                var match = Regex.Match(value, pattern.Pattern, (RegexOptions)pattern.Options, TimeSpan.FromSeconds(1));
                if (!match.Success || pattern.FirstMatch && (match.Index != 0 || match.Length != value.Length))
                {
                    return false;
                }
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }

        return true;
    }

    private static bool InRange(decimal value, string plain)
    {
        if (!MemberFacts.IsWhole(plain))
        {
            return true;
        }

        (decimal Min, decimal Max) bounds = plain switch
        {
            "Byte" => (byte.MinValue, byte.MaxValue),
            "SByte" => (sbyte.MinValue, sbyte.MaxValue),
            "Int16" => (short.MinValue, short.MaxValue),
            "UInt16" => (ushort.MinValue, ushort.MaxValue),
            "Int32" => (int.MinValue, int.MaxValue),
            "UInt32" => (uint.MinValue, uint.MaxValue),
            "Int64" => (long.MinValue, long.MaxValue),
            _ => (ulong.MinValue, ulong.MaxValue),
        };
        return value == decimal.Truncate(value) && value >= bounds.Min && value <= bounds.Max;
    }

    /// <summary>A date or a time written as text, read in the invariant culture, inside the member's <c>[Range]</c>.</summary>
    private static string? Time(string text, string plain, MemberFacts facts)
    {
        long ticks;
        string expression;
        switch (plain)
        {
            case "TimeSpan" when TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var span):
                ticks = span.Ticks;
                expression = $"new global::System.TimeSpan({Long(ticks)})";
                break;
            case "TimeOnly" when TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var time) && time.Ticks >= 0 && time.Ticks < TimeSpan.TicksPerDay:
                ticks = time.Ticks;
                expression = $"new global::System.TimeOnly({Long(ticks)})";
                break;
            case "DateTimeOffset" when DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var offset):
                ticks = offset.UtcTicks;
                expression = $"new global::System.DateTimeOffset({Long(offset.Ticks)}, new global::System.TimeSpan({Long(offset.Offset.Ticks)}))";
                break;
            case "DateOnly" when DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var day):
                ticks = day.Date.Ticks;
                expression = $"global::System.DateOnly.FromDayNumber({(ticks / TimeSpan.TicksPerDay).ToString(CultureInfo.InvariantCulture)})";
                break;
            case "DateTime" when DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date):
                ticks = date.Ticks;
                expression = $"new global::System.DateTime({Long(ticks)}, global::System.DateTimeKind.{date.Kind})";
                break;
            default:
                return null;
        }

        return facts.Ticks() is { } range && (ticks < range.Min || ticks > range.Max) ? null : expression;
    }

    private static string Long(long value) => value.ToString(CultureInfo.InvariantCulture) + "L";

    /// <summary>A value written as text, such as the text of an <c>&lt;example&gt;</c>, which is read as the member's type.</summary>
    private sealed record Text(string Value);
}
