using System;
using System.Globalization;
using System.Linq;

namespace VerificationGlue.Data;

/// <summary>Writes a type's name as C# writes it, such as <c>System.Collections.Generic.List&lt;Shop.Order&gt;</c>.</summary>
internal static class TypeNames
{
    public static string CSharp(Type type, bool qualified = true)
    {
        if (type.IsArray)
        {
            return $"{CSharp(type.GetElementType()!, qualified)}[{new string(',', type.GetArrayRank() - 1)}]";
        }

        if (type.IsGenericParameter || !type.IsGenericType)
        {
            return Named(type, [], qualified);
        }

        return Named(type.IsGenericTypeDefinition ? type : type.GetGenericTypeDefinition(), type.GetGenericArguments(), qualified);
    }

    // A nested type's arguments start with those of the types that hold it, so each level takes its own from the end.
    private static string Named(Type type, Type[] arguments, bool qualified)
    {
        var name = type.Name;
        var own = 0;
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        if (tick >= 0)
        {
            own = int.Parse(name.AsSpan(tick + 1), NumberStyles.None, CultureInfo.InvariantCulture);
            name = name[..tick];
        }

        var outer = arguments[..^own];
        var prefix = type.IsNested && !type.IsGenericParameter ? $"{Named(type.DeclaringType!, outer, qualified)}."
            : qualified && !string.IsNullOrEmpty(type.Namespace) && !type.IsGenericParameter ? $"{type.Namespace}."
            : "";

        return own == 0
            ? prefix + name
            : $"{prefix}{name}<{string.Join(", ", arguments[^own..].Select(argument => CSharp(argument, qualified)))}>";
    }
}

/// <summary>What <see cref="Generate"/> reads about <typeparamref name="T"/> on each call, made once.</summary>
internal static class TypeOf<T>
{
    /// <summary>The key of <see cref="GenerateScope.NextSource"/>: the type's C# name, which holds no assembly version.</summary>
    public static readonly string Key = TypeNames.CSharp(typeof(T));

    public static readonly GenerateMember Root = new(TypeNames.CSharp(typeof(T), qualified: false), typeof(T), GenerateMemberKind.Root);
}
