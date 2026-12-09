using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Data.Generator;

/// <summary>How the generated file names a type, and whether it can.</summary>
internal static class TypeNames
{
    /// <summary>The fully qualified name, such as <c>global::Shop.Order</c>, with no nullable reference annotation.</summary>
    public static string Name(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>The name inside <c>typeof</c>, which for an unbound generic type is written <c>List&lt;&gt;</c>.</summary>
    public static string TypeOfName(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol { IsUnboundGenericType: true } unbound)
        {
            return Name(type);
        }

        var text = new StringBuilder();
        text.Append(unbound.ContainingType is { } outer ? TypeOfName(outer) + "."
            : unbound.ContainingNamespace.IsGlobalNamespace ? "global::"
            : "global::" + unbound.ContainingNamespace.ToDisplayString() + ".");
        return text.Append(unbound.Name).Append('<').Append(',', unbound.Arity - 1).Append('>').ToString();
    }

    /// <summary>
    /// True when the generated file can name <paramref name="type"/>: it and each type in it are accessible from the
    /// compilation, none is file-local or a type parameter, and none comes from a reference with an extern alias.
    /// </summary>
    public static bool CanName(ITypeSymbol type, Compilation compilation)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return CanName(array.ElementType, compilation);
            case INamedTypeSymbol named:
                if (named.TypeKind == TypeKind.Error)
                {
                    return false;
                }

                for (INamedTypeSymbol? containing = named; containing is not null; containing = containing.ContainingType)
                {
                    if (containing.IsFileLocal)
                    {
                        return false;
                    }
                }

                if (named.ContainingAssembly is { } assembly &&
                    compilation.GetMetadataReference(assembly) is { Properties.Aliases: { IsDefaultOrEmpty: false } aliases } &&
                    !aliases.Contains("global"))
                {
                    return false;
                }

                return compilation.IsSymbolAccessibleWithin(named.IsUnboundGenericType ? named.OriginalDefinition : named, compilation.Assembly) &&
                    (named.IsUnboundGenericType || named.TypeArguments.All(argument => CanName(argument, compilation)));
            default:
                return false;
        }
    }

    /// <summary>The type a nullable value type holds, or the type itself.</summary>
    public static ITypeSymbol Underlying(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;

    /// <summary>True for a nullable value type, or a reference type annotated with <c>?</c>.</summary>
    public static bool IsNullable(ITypeSymbol type) =>
        type.IsValueType
            ? type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T }
            : type.NullableAnnotation == NullableAnnotation.Annotated;
}
