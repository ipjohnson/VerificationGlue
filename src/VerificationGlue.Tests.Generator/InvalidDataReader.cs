using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Tests.Generator;

/// <summary>The <c>[InvalidData]</c> of a test method: the source to register, or why the method cannot take its cases (VGT0022).</summary>
internal sealed record InvalidDataResult(AttributeData Attribute, InvalidDataModel? Source, string? Error);

/// <summary>
/// An <c>[InvalidData]</c> that matches the method. <see cref="Name"/> is the attribute as runtime messages show it,
/// <see cref="Type"/> the <c>T</c> of <c>Generate.EachInvalid&lt;T&gt;</c> as the generated code writes it, and
/// <see cref="AsValue"/> true when the first parameter is <c>T</c> rather than <c>InvalidCase&lt;T&gt;</c>.
/// <see cref="FilePath"/> and <see cref="Line"/> are where the attribute is, which the failure record shows as the call.
/// </summary>
internal sealed record InvalidDataModel(string Name, string Type, bool Inferred, int MaxRows, bool AsValue, string FilePath, int Line);

/// <summary>
/// Reads the <c>[InvalidData]</c> of a test method and the <c>[assembly: InvalidDataDefaults]</c> of its
/// compilation. The generator and <see cref="TestAnalyzer"/> share it, so the sources the build accepts are the
/// sources that are registered.
/// </summary>
internal static class InvalidDataReader
{
    /// <summary>The <c>MaxRows</c> of a test when neither its attribute nor the assembly gives one.</summary>
    public const int DefaultMaxRows = 50;

    private const string InvalidCase = "VerificationGlue.Data.InvalidCase<T>";
    private const string GenerateAttribute = "VerificationGlue.Data.GenerateAttribute";

    private static readonly HashSet<string> OwnNamespaces = new(System.StringComparer.Ordinal)
    {
        "VerificationGlue",
        "VerificationGlue.Data",
        "VerificationGlue.Mocks",
        "VerificationGlue.Tests",
        "VerificationGlue.Tests.AspNetCore",
        "VerificationGlue.Tests.DependencyInjection",
        "VerificationGlue.Tests.Playwright",
    };

    public static bool IsInvalidData(AttributeData attribute) => attribute.AttributeClass?.ToDisplayString() == KnownTypes.InvalidDataAttribute;

    /// <summary>The <c>[InvalidData]</c> of <paramref name="method"/>, or null when it has none.</summary>
    public static InvalidDataResult? Read(IMethodSymbol method, Compilation compilation, TypeNames names)
    {
        var attribute = method.GetAttributes().FirstOrDefault(IsInvalidData);
        if (attribute is null)
        {
            return null;
        }

        var maxRows = Named(attribute, "MaxRows") as int? ?? 0;
        var inferred = Named(attribute, "Inferred") is true;
        var error = Check(method, maxRows, compilation, out var type, out var asValue, out var defaults);
        if (error is not null)
        {
            return new InvalidDataResult(attribute, null, error);
        }

        var span = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation().GetLineSpan()
            ?? method.Locations.FirstOrDefault(location => location.IsInSource)?.GetLineSpan();
        var source = new InvalidDataModel(
            Name(attribute),
            names.Write(type!),
            inferred,
            maxRows > 0 ? maxRows : defaults > 0 ? defaults : DefaultMaxRows,
            asValue,
            span?.Path ?? "",
            (span?.StartLinePosition.Line ?? -1) + 1);
        return new InvalidDataResult(attribute, source, null);
    }

    /// <summary>
    /// Why <paramref name="method"/> cannot take the cases of <c>[InvalidData]</c>, or null when it can. On success
    /// <paramref name="type"/> is the <c>T</c> of the cases and <paramref name="asValue"/> is true when the first
    /// parameter is <c>T</c>.
    /// </summary>
    private static string? Check(IMethodSymbol method, int maxRows, Compilation compilation, out ITypeSymbol? type, out bool asValue, out int defaults)
    {
        type = null;
        asValue = false;
        defaults = 0;
        if (maxRows < 0)
        {
            return $"sets MaxRows to {maxRows.ToString(CultureInfo.InvariantCulture)}, which is less than 0";
        }

        var assembly = compilation.Assembly.GetAttributes().FirstOrDefault(each => each.AttributeClass?.ToDisplayString() == KnownTypes.InvalidDataDefaultsAttribute);
        defaults = assembly is null ? 0 : Named(assembly, "MaxRows") as int? ?? 0;
        if (maxRows == 0 && defaults < 0)
        {
            return $"takes MaxRows from [assembly: InvalidDataDefaults(MaxRows = {defaults.ToString(CultureInfo.InvariantCulture)})], which is less than 0";
        }

        if (method.Parameters.Length == 0)
        {
            return "has no parameter, and its first parameter must be InvalidCase<T> or T";
        }

        var parameter = method.Parameters[0];
        if (parameter.RefKind != RefKind.None)
        {
            return $"takes its first parameter '{parameter.Name}' as ref, out or in, which a row value cannot be";
        }

        if (TestDiscovery.IsMock(parameter) || TestDiscovery.IsFake(parameter) ||
            parameter.GetAttributes().Any(each => each.AttributeClass?.ToDisplayString() == GenerateAttribute))
        {
            return $"gives its first parameter '{parameter.Name}' a value of its own with [Mock], [Fake<TService>] or [Generate], so it cannot take a case";
        }

        var candidate = parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        asValue = !(candidate is INamedTypeSymbol { IsGenericType: true } generic && generic.ConstructedFrom.ToDisplayString() == InvalidCase);
        if (!asValue)
        {
            candidate = ((INamedTypeSymbol)candidate).TypeArguments[0].WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        }

        if (WhyNotRuled(candidate, compilation) is { } reason)
        {
            return $"has the first parameter '{parameter.Name}' of type {parameter.Type.ToDisplayString()}, which is neither InvalidCase<T> nor T, because {reason}";
        }

        type = candidate;
        return null;
    }

    /// <summary>Why <paramref name="type"/> cannot be the <c>T</c> of the cases, or null when it can.</summary>
    private static string? WhyNotRuled(ITypeSymbol type, Compilation compilation)
    {
        if (type is ITypeParameterSymbol)
        {
            return $"{type.ToDisplayString()} is a type parameter";
        }

        if (type is not INamedTypeSymbol named || named.TypeKind is not (TypeKind.Class or TypeKind.Struct) || named.IsStatic ||
            named.SpecialType != SpecialType.None || named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return $"{type.ToDisplayString()} is not a class or struct whose members have rules";
        }

        if (named.IsAbstract)
        {
            return $"{type.ToDisplayString()} is abstract";
        }

        if (ValueWriterDiscovery.IsFramework(named) || OwnNamespaces.Contains(named.ContainingNamespace?.ToDisplayString() ?? ""))
        {
            return $"{type.ToDisplayString()} is a type of .NET or of VerificationGlue, not of the project";
        }

        if (!compilation.IsSymbolAccessibleWithin(named, compilation.Assembly))
        {
            return $"{type.ToDisplayString()} is a type that the generated registration cannot reach";
        }

        return null;
    }

    private static object? Named(AttributeData attribute, string name) =>
        attribute.NamedArguments.FirstOrDefault(pair => pair.Key == name).Value.Value;

    /// <summary>The attribute as runtime messages show it, such as <c>[InvalidData(MaxRows = 3)]</c>.</summary>
    private static string Name(AttributeData attribute)
    {
        var arguments = attribute.NamedArguments
            .Where(pair => pair.Key is "MaxRows" or "Inferred")
            .Select(pair => pair.Key + " = " + (pair.Value.Value is bool flag ? flag ? "true" : "false" : ((int?)pair.Value.Value)?.ToString(CultureInfo.InvariantCulture)))
            .ToList();
        return arguments.Count == 0 ? "[InvalidData]" : "[InvalidData(" + string.Join(", ", arguments) + ")]";
    }
}
