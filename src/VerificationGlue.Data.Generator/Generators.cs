using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Data.Generator;

/// <summary>A generator that a plan calls for a member or a type.</summary>
/// <param name="TypeName">The type of the field that holds the generator: the generator, or the attribute that is one.</param>
/// <param name="Create">The expression that makes the generator, such as <c>new global::Shop.SkuGenerator()</c>.</param>
/// <param name="Attribute">The attribute that attaches it, as the source writes it, such as <c>[CustomerEmail]</c>.</param>
/// <param name="Generator">The name of the generator class when <see cref="Attribute"/> does not show it, such as <c>CustomerEmailGenerator</c>, or empty.</param>
/// <param name="HasDefault">False when the plan makes no value without the generator, so <c>Default&lt;T&gt;()</c> throws in it.</param>
internal sealed record GeneratorUse(string TypeName, string Create, string Attribute, string Generator, bool HasDefault = true)
{
    /// <summary>What attaches the generator, as the table above a plan says it.</summary>
    public string Reason => Generator.Length == 0 ? $"attribute {Attribute}" : $"attribute {Attribute}, {Generator}";
}

/// <summary>A generator attribute of a member, a parameter or a type, and why the plan cannot call it, if it cannot.</summary>
/// <param name="Name">The attribute as the source writes it, such as <c>[CustomerEmail]</c> or <c>[GenerateWith&lt;SkuGenerator&gt;]</c>.</param>
/// <param name="Problem">Why the plan does not call the generator, as a clause, or null when it does.</param>
internal sealed record FoundGenerator(AttributeData Attribute, string Name, string? Problem, GeneratorUse? Use);

/// <summary>
/// Finds the generator attributes of "Generators" in docs/design/generated-data.md: <c>[GenerateWith&lt;TGenerator&gt;]</c>
/// or an attribute derived from it, and an attribute that implements <c>IGenerator&lt;T&gt;</c> itself. A generator
/// fills its target when it implements <c>IGenerator&lt;T&gt;</c> for the target's type, ignoring nullable reference
/// annotations, and the generated file can name and make it. The first such attribute wins.
/// </summary>
internal static class Generators
{
    public const string GenerateWithAttribute = "VerificationGlue.Data.GenerateWithAttribute<TGenerator>";
    public const string GeneratorInterface = "VerificationGlue.Data.IGenerator<T>";

    /// <summary>The generator that fills a value of <paramref name="target"/>, from the first of <paramref name="attributes"/> that can, or null.</summary>
    public static GeneratorUse? Use(IEnumerable<AttributeData> attributes, ITypeSymbol target, Compilation compilation) =>
        Read(attributes, target, compilation).Select(found => found.Use).FirstOrDefault(use => use is not null);

    /// <summary>Each generator attribute of <paramref name="attributes"/>, in order, checked against <paramref name="target"/>.</summary>
    public static List<FoundGenerator> Read(IEnumerable<AttributeData> attributes, ITypeSymbol target, Compilation compilation)
    {
        var found = new List<FoundGenerator>();
        string? first = null;
        foreach (var attribute in attributes)
        {
            if (attribute.AttributeClass is not { TypeKind: not TypeKind.Error } type)
            {
                continue;
            }

            var generator = GenerateWithArgument(type);
            var isAttribute = generator is null;
            generator ??= Makes(type).Count > 0 ? type : null;
            if (generator is null)
            {
                continue;
            }

            var name = AttributeName(type);
            var made = Makes(generator);
            var create = isAttribute ? AttributeWriter.Write(attribute, compilation) : $"new {TypeNames.Name(generator)}()";
            string? problem;
            if (!made.Any(each => SymbolEqualityComparer.Default.Equals(each, target)))
            {
                problem = made.Count == 0
                    ? $"'{Display(generator)}' does not implement IGenerator<T>"
                    : $"'{Display(generator)}' implements {string.Join(" and ", made.Select(each => $"IGenerator<{Display(each)}>"))} and not IGenerator<{Display(target)}>";
            }
            else if (!TypeNames.CanName(generator, compilation))
            {
                problem = $"the generated plans cannot name '{Display(generator)}'";
            }
            else if (create is null)
            {
                problem = "the generated plans cannot make the attribute, because its class, its constructor or a named argument is not accessible, or an argument is not a constant they can write";
            }
            else if (first is not null)
            {
                problem = $"{first} fills it first";
            }
            else
            {
                problem = null;
                first = name;
            }

            var shown = isAttribute || type.OriginalDefinition.ToDisplayString() == GenerateWithAttribute ? "" : generator.Name;
            found.Add(new FoundGenerator(attribute, name, problem, problem is null ? new GeneratorUse(TypeNames.Name(generator), create!, name, shown) : null));
        }

        return found;
    }

    /// <summary>The type argument of the <c>GenerateWithAttribute&lt;TGenerator&gt;</c> that the attribute is or derives from, or null.</summary>
    private static ITypeSymbol? GenerateWithArgument(INamedTypeSymbol attribute)
    {
        for (INamedTypeSymbol? current = attribute; current is not null; current = current.BaseType)
        {
            if (current.OriginalDefinition.ToDisplayString() == GenerateWithAttribute)
            {
                return current.TypeArguments[0];
            }
        }

        return null;
    }

    /// <summary>The <c>T</c> of each <c>IGenerator&lt;T&gt;</c> that <paramref name="generator"/> implements.</summary>
    public static List<ITypeSymbol> Makes(ITypeSymbol generator) =>
        generator.AllInterfaces
            .Where(each => each.OriginalDefinition.ToDisplayString() == GeneratorInterface)
            .Select(each => each.TypeArguments[0])
            .ToList();

    /// <summary>The attribute as the source writes it: its name without <c>Attribute</c>, with its type arguments.</summary>
    private static string AttributeName(INamedTypeSymbol type)
    {
        var name = type.Name.EndsWith("Attribute", StringComparison.Ordinal) && type.Name.Length > "Attribute".Length
            ? type.Name.Substring(0, type.Name.Length - "Attribute".Length)
            : type.Name;
        return type.TypeArguments.Length == 0
            ? $"[{name}]"
            : $"[{name}<{string.Join(", ", type.TypeArguments.Select(argument => argument.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)))}>]";
    }

    private static string Display(ITypeSymbol type) =>
        type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString();
}
