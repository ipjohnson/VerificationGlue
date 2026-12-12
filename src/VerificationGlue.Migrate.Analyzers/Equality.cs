using Microsoft.CodeAnalysis;

namespace VerificationGlue.Migrate.Analyzers;

internal static class Equality
{
    /// <summary>
    /// Whether <see cref="System.Collections.Generic.EqualityComparer{T}.Default"/> agrees, on every pair
    /// of values of the type, with a comparison that can use <c>CompareTo</c> or compare sequences item by
    /// item. Shouldly and xunit's <c>Assert.Equal</c> compare that way, so a type that is a sequence or
    /// comparable is left alone, apart from the types whose comparison agrees with their equality.
    /// </summary>
    internal static bool ComparesTheSame(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            type = nullable.TypeArguments[0];
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_Boolean:
            case SpecialType.System_Char:
            case SpecialType.System_SByte:
            case SpecialType.System_Byte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Single:
            case SpecialType.System_Double:
            case SpecialType.System_Decimal:
            case SpecialType.System_String:
            case SpecialType.System_DateTime:
                return true;
            case SpecialType.None:
                break;
            default:
                return false;
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return true;
        }

        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct))
        {
            return false;
        }

        if (type.ContainingNamespace?.ToDisplayString() == "System" &&
            type.Name is "DateTimeOffset" or "TimeSpan" or "Guid" or "DateOnly" or "TimeOnly")
        {
            return true;
        }

        if (type.ContainingNamespace?.ToDisplayString() == "System" && type.Name is "Memory" or "ReadOnlyMemory")
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            var name = contract.OriginalDefinition.ToDisplayString();
            if (name is "System.Collections.IEnumerable" or "System.IComparable" or "System.IComparable<T>" ||
                (name == "System.IEquatable<T>" && contract.TypeArguments[0].SpecialType == SpecialType.System_Object))
            {
                return false;
            }
        }

        return true;
    }
}
