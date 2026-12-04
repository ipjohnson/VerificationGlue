using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Tests.Generator;

/// <summary>One <c>[RowSource]</c> attribute: the source to register, or why its member cannot supply rows (VGT0005).</summary>
internal sealed record RowSourceResult(AttributeData Attribute, RowSourceModel? Source, string? Error);

/// <summary>
/// A <c>[RowSource]</c> member that matches the method. <see cref="Name"/> is the attribute as runtime
/// messages show it, <see cref="Read"/> the C# expression that reads the member, <see cref="ElementType"/>
/// the type of one row, and <see cref="Values"/> a lambda that turns a row into the values of the method's
/// first parameters, each converted to its parameter type.
/// </summary>
internal sealed record RowSourceModel(string Name, string Read, string ElementType, string Values, bool IsAsync, bool DeterministicReplay);

/// <summary>
/// Reads the <c>[RowSource]</c> attributes of a test method. The generator and <see cref="TestAnalyzer"/>
/// share it, so the sources the build accepts are the sources that are registered.
/// </summary>
internal static class RowSourceReader
{
    private const string Enumerable = "System.Collections.Generic.IEnumerable<T>";
    private const string AsyncEnumerable = "System.Collections.Generic.IAsyncEnumerable<T>";

    public static bool IsRowSource(AttributeData attribute) => attribute.AttributeClass?.ToDisplayString() == KnownTypes.RowSourceAttribute;

    /// <summary>True for an attribute whose class implements <c>ITestDataSource</c>.</summary>
    public static bool IsDataSource(AttributeData attribute) =>
        attribute.AttributeClass is { } type && type.AllInterfaces.Any(candidate => candidate.ToDisplayString() == KnownTypes.ITestDataSource);

    /// <summary>Each <c>[RowSource]</c> of <paramref name="method"/>, in source order.</summary>
    public static IReadOnlyList<RowSourceResult> Read(IMethodSymbol method, Compilation compilation, TypeNames names)
    {
        var results = new List<RowSourceResult>();
        foreach (var attribute in method.GetAttributes())
        {
            if (!IsRowSource(attribute))
            {
                continue;
            }

            var constructor = attribute.ConstructorArguments;
            var name = constructor.Length > 0 ? constructor[0].Value as string : null;
            IReadOnlyList<TypedConstant?> arguments = constructor.Length == 2 && constructor[1].Kind == TypedConstantKind.Array
                ? constructor[1].IsNull ? [null] : constructor[1].Values.Select(value => (TypedConstant?)value).ToArray()
                : [];
            var memberType = attribute.NamedArguments.FirstOrDefault(pair => pair.Key == "MemberType").Value.Value as ITypeSymbol;
            var deterministic = attribute.NamedArguments.FirstOrDefault(pair => pair.Key == "DeterministicReplay").Value.Value is true;
            var error = Check(method, memberType, name, arguments, deterministic, compilation, names, out var source);
            results.Add(new RowSourceResult(attribute, source, error));
        }

        return results;
    }

    private static string? Check(
        IMethodSymbol method,
        ITypeSymbol? memberType,
        string? name,
        IReadOnlyList<TypedConstant?> arguments,
        bool deterministic,
        Compilation compilation,
        TypeNames names,
        out RowSourceModel? source)
    {
        source = null;
        if (string.IsNullOrEmpty(name))
        {
            return "names no member";
        }

        if (memberType is not null && memberType is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct or TypeKind.Interface })
        {
            return $"names a member of {memberType.ToDisplayString()}, which is not a class, struct or interface";
        }

        if (memberType is INamedTypeSymbol { IsUnboundGenericType: true })
        {
            return $"names a member of {memberType.ToDisplayString()}, which is an open generic type";
        }

        var type = (INamedTypeSymbol?)memberType ?? method.ContainingType;
        var members = new List<ISymbol>();
        for (var current = type; current is not null && members.Count == 0; current = current.BaseType)
        {
            members.AddRange(current.GetMembers(name!).Where(member => member is IMethodSymbol { MethodKind: MethodKind.Ordinary } or IPropertySymbol { IsIndexer: false } or IFieldSymbol));
        }

        if (members.Count == 0)
        {
            return $"names '{name}', which is not a method, property or field of {type.ToDisplayString()}";
        }

        var cSharp = (CSharpCompilation)compilation;
        ISymbol? member = null;
        string? call = null;
        string? mismatch = null;
        foreach (var candidate in members)
        {
            if (candidate is not IMethodSymbol candidateMethod)
            {
                if (arguments.Count == 0)
                {
                    member = candidate;
                    break;
                }

                continue;
            }

            var reason = Call(candidateMethod, arguments, compilation, names, out var written);
            if (reason is null)
            {
                member = candidate;
                call = written;
                break;
            }

            mismatch ??= reason;
        }

        if (member is null)
        {
            var methods = members.OfType<IMethodSymbol>().Count();
            return methods switch
            {
                0 => $"names the {(members[0] is IPropertySymbol ? "property" : "field")} '{name}' and gives it arguments, which only a method takes",
                1 => $"names the method '{name}', {mismatch}",
                _ => $"names the method '{name}', which has no overload that takes {Describe(arguments)}",
            };
        }

        if (!member.IsStatic)
        {
            return $"names '{name}', which is not static";
        }

        if (member is IPropertySymbol { GetMethod: null })
        {
            return $"names the property '{name}', which has no getter";
        }

        if (!compilation.IsSymbolAccessibleWithin(type, compilation.Assembly))
        {
            return $"names a member of {type.ToDisplayString()}, which the generated registration cannot reach";
        }

        if (!compilation.IsSymbolAccessibleWithin(member, compilation.Assembly) ||
            (member is IPropertySymbol { GetMethod: { } getter } && !compilation.IsSymbolAccessibleWithin(getter, compilation.Assembly)))
        {
            return $"names '{name}', which is {Access(member, getter: (member as IPropertySymbol)?.GetMethod)}, so the generated registration cannot read it";
        }

        var returnType = member switch
        {
            IMethodSymbol candidate => candidate.ReturnType,
            IPropertySymbol candidate => candidate.Type,
            _ => ((IFieldSymbol)member).Type,
        };

        var isAsync = false;
        var element = ElementType(returnType, Enumerable);
        if (element is null)
        {
            element = ElementType(returnType, AsyncEnumerable);
            isAsync = element is not null;
        }

        if (element is null)
        {
            return $"names '{name}', which returns {returnType.ToDisplayString()}, not IEnumerable<T> or IAsyncEnumerable<T> of the row values";
        }

        var parameters = method.Parameters;
        IReadOnlyList<ITypeSymbol> values = element is INamedTypeSymbol { IsTupleType: true } tuple &&
            !(parameters.Length > 0 && cSharp.ClassifyConversion(element, parameters[0].Type) is { Exists: true, IsImplicit: true, IsUserDefined: false })
                ? tuple.TupleElements.Select(field => field.Type).ToArray()
                : [element];

        if (values.Count > parameters.Length)
        {
            return $"names '{name}', whose rows have {values.Count} values, but the method has {parameters.Length} parameter{(parameters.Length == 1 ? "" : "s")}";
        }

        var converted = new List<string>();
        for (var i = 0; i < values.Count; i++)
        {
            var conversion = cSharp.ClassifyConversion(values[i], parameters[i].Type);
            if (!conversion.Exists || !conversion.IsImplicit || conversion.IsUserDefined)
            {
                return $"names '{name}', whose rows give {values[i].ToDisplayString()} for the parameter '{parameters[i].Name}' of type {parameters[i].Type.ToDisplayString()}";
            }

            var item = values.Count == 1 && !ReferenceEquals(values[0], element) ? "row.Item1" : values.Count == 1 ? "row" : "row.Item" + (i + 1);
            converted.Add("(object?)(" + names.Write(parameters[i].Type) + ")" + item);
        }

        var read = names.Write(member.ContainingType) + "." + member.Name + (call ?? "");
        source = new RowSourceModel(
            Name(memberType, name!, arguments),
            read,
            names.Write(element),
            "static row => new object?[] { " + string.Join(", ", converted) + " }",
            isAsync,
            deterministic);
        return null;
    }

    /// <summary>
    /// The argument list of a call to <paramref name="method"/> with <paramref name="arguments"/>, each
    /// cast to its parameter type, or why the method does not take them.
    /// </summary>
    private static string? Call(IMethodSymbol method, IReadOnlyList<TypedConstant?> arguments, Compilation compilation, TypeNames names, out string call)
    {
        call = "";
        if (method.IsGenericMethod)
        {
            return "which has type parameters";
        }

        if (method.Parameters.Any(parameter => parameter.RefKind != RefKind.None))
        {
            return "which has a ref, out or in parameter";
        }

        var required = method.Parameters.Count(parameter => !parameter.IsOptional && !parameter.IsParams);
        if (arguments.Count < required)
        {
            return $"which needs {Count(required)}, but the [RowSource] gives {arguments.Count}";
        }

        if (arguments.Count > method.Parameters.Length)
        {
            return $"which takes {Count(method.Parameters.Length)}, but the [RowSource] gives {arguments.Count}";
        }

        var texts = new List<string>();
        var reason = RowReader.WriteValues(method.Parameters, arguments, compilation, [], texts);
        if (reason is not null)
        {
            return "but the [RowSource] " + reason;
        }

        call = "(" + string.Join(", ", texts.Select((text, i) => "(" + names.Write(method.Parameters[i].Type) + ")(" + text + ")")) + ")";
        return null;
    }

    /// <summary>The attribute as runtime messages show it, such as <c>[RowSource("Above", 100, MemberType = typeof(Shop.OrderCases))]</c>.</summary>
    private static string Name(ITypeSymbol? memberType, string name, IReadOnlyList<TypedConstant?> arguments) =>
        "[RowSource(\"" + name + "\"" +
        string.Concat(arguments.Select(argument => ", " + (argument is { } value ? RowReader.Shown(value) : "null"))) +
        (memberType is null ? "" : ", MemberType = typeof(" + memberType.ToDisplayString() + ")") + ")]";

    private static string Describe(IReadOnlyList<TypedConstant?> arguments) =>
        arguments.Count == 0 ? "no arguments" : "(" + string.Join(", ", arguments.Select(argument => argument is { } value ? RowReader.Shown(value) : "null")) + ")";

    private static string Count(int arguments) => arguments switch
    {
        0 => "no arguments",
        1 => "1 argument",
        _ => arguments + " arguments",
    };

    private static string Access(ISymbol member, IMethodSymbol? getter)
    {
        var accessibility = getter is not null && getter.DeclaredAccessibility < member.DeclaredAccessibility ? getter.DeclaredAccessibility : member.DeclaredAccessibility;
        return accessibility switch
        {
            Accessibility.Private => "private",
            Accessibility.ProtectedAndInternal => "private protected",
            Accessibility.Protected => "protected",
            _ => "not accessible",
        };
    }

    /// <summary>The <c>T</c> of <paramref name="type"/> when it is, or implements, <paramref name="generic"/>.</summary>
    private static ITypeSymbol? ElementType(ITypeSymbol type, string generic)
    {
        foreach (var candidate in new[] { type }.Concat(type.AllInterfaces))
        {
            if (candidate is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named && named.ConstructedFrom.ToDisplayString() == generic)
            {
                return named.TypeArguments[0];
            }
        }

        return null;
    }
}
