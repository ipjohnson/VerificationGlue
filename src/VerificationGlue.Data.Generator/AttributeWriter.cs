using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Writes the attributes of a member as <c>new XAttribute(args) { Name = value }</c> expressions, as
/// <c>AttributeMaterializer</c> in VerificationGlue.Tests.Generator does for tests. An attribute the generated file
/// cannot write is left out: its class, its constructor or a named member is not accessible, or an argument is not a
/// constant C# can write.
/// </summary>
internal static class AttributeWriter
{
    public static EquatableArray<string> Write(ImmutableArray<AttributeData> attributes, Compilation compilation)
    {
        var written = new List<string>();
        foreach (var attribute in attributes)
        {
            if (Write(attribute, compilation) is { } text)
            {
                written.Add(text);
            }
        }

        return written.ToEquatable();
    }

    /// <summary>The attribute as a <c>new XAttribute(args)</c> expression, or null when the generated file cannot write it.</summary>
    public static string? Write(AttributeData attribute, Compilation compilation)
    {
        if (attribute.AttributeClass is not { TypeKind: not TypeKind.Error } type ||
            !TypeNames.CanName(type, compilation) ||
            attribute.AttributeConstructor is not { } constructor ||
            !compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly))
        {
            return null;
        }

        var arguments = new List<string>();
        foreach (var argument in attribute.ConstructorArguments)
        {
            if (Write(argument, compilation) is not { } text)
            {
                return null;
            }

            arguments.Add(text);
        }

        var named = new List<string>();
        foreach (var pair in attribute.NamedArguments)
        {
            if (!CanSet(type, pair.Key, compilation) || Write(pair.Value, compilation) is not { } text)
            {
                return null;
            }

            named.Add($"{pair.Key} = {text}");
        }

        var expression = new StringBuilder("new ").Append(TypeNames.Name(type)).Append('(').Append(string.Join(", ", arguments)).Append(')');
        if (named.Count > 0)
        {
            expression.Append(" { ").Append(string.Join(", ", named)).Append(" }");
        }

        return expression.ToString();
    }

    /// <summary>True when <c>{ name = ... }</c> in the generated file binds to a settable member, as C# member lookup finds it.</summary>
    private static bool CanSet(INamedTypeSymbol type, string name, Compilation compilation)
    {
        for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers(name))
            {
                if (!compilation.IsSymbolAccessibleWithin(member, compilation.Assembly))
                {
                    continue;
                }

                return member switch
                {
                    IPropertySymbol { SetMethod: { } setter } => compilation.IsSymbolAccessibleWithin(setter, compilation.Assembly),
                    IFieldSymbol { IsReadOnly: false, IsConst: false } => true,
                    _ => false,
                };
            }
        }

        return false;
    }

    private static string? Write(TypedConstant constant, Compilation compilation)
    {
        if (constant.Kind == TypedConstantKind.Error || constant.Type is not { } type)
        {
            return null;
        }

        if (constant.IsNull)
        {
            if (type.SpecialType == SpecialType.None && !TypeNames.CanName(type, compilation))
            {
                return null;
            }

            return type.IsReferenceType ? $"({TypeNames.Name(type)}?)null" : $"({TypeNames.Name(type)})null";
        }

        switch (constant.Kind)
        {
            case TypedConstantKind.Array:
                var element = ((IArrayTypeSymbol)type).ElementType;
                if (element.SpecialType == SpecialType.None && !TypeNames.CanName(element, compilation))
                {
                    return null;
                }

                var items = new List<string>();
                foreach (var item in constant.Values)
                {
                    if (Write(item, compilation) is not { } text)
                    {
                        return null;
                    }

                    items.Add(text);
                }

                return items.Count == 0
                    ? $"new {TypeNames.Name(element)}[0]"
                    : $"new {TypeNames.Name(element)}[] {{ {string.Join(", ", items)} }}";

            case TypedConstantKind.Type:
                return constant.Value is ITypeSymbol target && TypeNames.CanName(target, compilation) ? $"typeof({TypeNames.TypeOfName(target)})" : null;

            case TypedConstantKind.Enum:
                return TypeNames.CanName(type, compilation)
                    ? $"({TypeNames.Name(type)})({Convert.ToString(constant.Value, CultureInfo.InvariantCulture)})"
                    : null;

            case TypedConstantKind.Primitive:
                return Primitive(constant.Value!, type.SpecialType);

            default:
                return null;
        }
    }

    private static string? Primitive(object value, SpecialType type) => type switch
    {
        SpecialType.System_Boolean => (bool)value ? "true" : "false",
        SpecialType.System_Char => SymbolDisplay.FormatLiteral((char)value, quote: true),
        SpecialType.System_String => SymbolDisplay.FormatLiteral((string)value, quote: true),
        SpecialType.System_SByte => $"(sbyte)({Invariant(value)})",
        SpecialType.System_Byte => $"(byte){Invariant(value)}",
        SpecialType.System_Int16 => $"(short)({Invariant(value)})",
        SpecialType.System_UInt16 => $"(ushort){Invariant(value)}",
        SpecialType.System_Int32 => Invariant(value),
        SpecialType.System_UInt32 => Invariant(value) + "U",
        SpecialType.System_Int64 => Invariant(value) + "L",
        SpecialType.System_UInt64 => Invariant(value) + "UL",
        SpecialType.System_Single => Floating((float)value, "float", "F"),
        SpecialType.System_Double => Floating((double)value, "double", "D"),
        _ => null,
    };

    private static string Floating(double value, string keyword, string suffix) =>
        double.IsNaN(value) ? keyword + ".NaN" :
        double.IsPositiveInfinity(value) ? keyword + ".PositiveInfinity" :
        double.IsNegativeInfinity(value) ? keyword + ".NegativeInfinity" :
        (suffix == "F" ? ((float)value).ToString("R", CultureInfo.InvariantCulture) : value.ToString("R", CultureInfo.InvariantCulture)) + suffix;

    private static string Invariant(object value) => Convert.ToString(value, CultureInfo.InvariantCulture)!;
}
