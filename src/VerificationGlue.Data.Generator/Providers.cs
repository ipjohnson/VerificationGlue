using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Data.Generator;

/// <summary>How a plan calls a provider.</summary>
internal enum ProviderKind
{
    /// <summary>A static method <c>T M(GenerateContext)</c>.</summary>
    Method,

    /// <summary>A static field or property that is an <c>IReadOnlyList&lt;T&gt;</c>, which <c>Source.Pick</c> draws from.</summary>
    List,

    /// <summary>A static field or property of type <c>Dataset</c>, which draws by its weights.</summary>
    Dataset,
}

/// <summary>A <c>[GenerateFor]</c> provider that fills values of <see cref="TypeName"/>.</summary>
/// <param name="Name">The member name, where <c>*</c> stands for any characters, or null for a provider by type.</param>
/// <param name="TypeName">The type the provider makes, as <see cref="TypeNames.Name"/> writes it.</param>
/// <param name="Call">The method or the list, such as <c>global::Shop.ShopData.Sku</c>.</param>
/// <param name="Display">The provider as a message names it, such as <c>ShopData.Sku</c>.</param>
/// <param name="Attribute">The attribute as the source writes it, such as <c>[GenerateFor("*Sku")]</c>.</param>
internal sealed record Provider(string? Name, string TypeName, string Call, ProviderKind Kind, string Display, string Attribute)
{
    /// <summary>The rank of a provider with a name that has no <c>*</c>, the most specific.</summary>
    public const int ExactName = 0;

    /// <summary>The rank of a provider with a name that has a <c>*</c>.</summary>
    public const int Wildcard = 1;

    /// <summary>The rank of a provider without a name.</summary>
    public const int ByType = 2;

    /// <summary>What a plan writes to make a value, with <c>{context}</c> where the context goes.</summary>
    public string Expression => Kind switch
    {
        ProviderKind.Method => $"{Call}({{context}})",
        ProviderKind.Dataset => $"{Call}.Pick({{context}}.Source)",
        _ => $"{{context}}.Source.Pick({Call})",
    };

    /// <summary>
    /// The rank at which the provider matches a value of <paramref name="typeName"/> named <paramref name="name"/>,
    /// or null when it does not.
    /// </summary>
    public int? Rank(string? name, string typeName)
    {
        if (TypeName != typeName)
        {
            return null;
        }

        if (Name is null)
        {
            return ByType;
        }

        if (name is null)
        {
            return null;
        }

        if (Name.IndexOf('*') < 0)
        {
            return string.Equals(Name, name, StringComparison.OrdinalIgnoreCase) ? ExactName : null;
        }

        return Matches(Name, 0, name, 0) ? Wildcard : null;
    }

    private static bool Matches(string pattern, int p, string text, int t)
    {
        while (p < pattern.Length)
        {
            if (pattern[p] == '*')
            {
                for (var start = t; start <= text.Length; start++)
                {
                    if (Matches(pattern, p + 1, text, start))
                    {
                        return true;
                    }
                }

                return false;
            }

            if (t >= text.Length || char.ToUpperInvariant(pattern[p]) != char.ToUpperInvariant(text[t]))
            {
                return false;
            }

            p++;
            t++;
        }

        return t == text.Length;
    }
}

/// <summary>A list that replaces the built-in list <see cref="Property"/> of <c>EnglishData</c>.</summary>
/// <param name="Property">The property of <c>EnglishData</c>, such as <c>FirstNames</c>.</param>
/// <param name="Culture">The culture it replaces the list for, or null for every culture.</param>
/// <param name="Expression">The <c>Dataset</c> the plans use, such as <c>new global::VerificationGlue.Data.Dataset(global::Shop.ShopData.Names)</c>.</param>
/// <param name="Display">The provider as a message names it, such as <c>ShopData.Names</c>.</param>
/// <param name="Attribute">The attribute as the source writes it.</param>
internal sealed record DatasetUse(string Property, string? Culture, string Expression, string Display, string Attribute);

/// <summary>A <c>[GenerateFor]</c> attribute of a member, and why the plans cannot use it, if they cannot.</summary>
/// <param name="Problem">Why the plans do not use the provider, as a clause, or null when they do.</param>
internal sealed record FoundProvider(AttributeData Attribute, string Name, string? Problem, Provider? Provider, DatasetUse? Dataset);

/// <summary>
/// The providers of "Providers in code" in docs/design/generated-data.md that the plans of a compilation use: each
/// <c>[GenerateFor]</c> member of the compilation, and each of the types that a reference lists in its
/// <c>[assembly: GenerateProviders]</c>. A provider that the plans cannot call, as <see cref="Read"/> checks it, is left out.
/// </summary>
internal sealed class ProviderSet
{
    private static readonly ConditionalWeakTable<Compilation, ProviderSet> s_sets = new();

    private ProviderSet(List<Provider> providers, List<DatasetUse> datasets)
    {
        Providers = providers;
        Datasets = datasets.ToEquatable();
    }

    public IReadOnlyList<Provider> Providers { get; }

    public EquatableArray<DatasetUse> Datasets { get; }

    /// <summary>The providers of <paramref name="compilation"/>, read once for each compilation.</summary>
    public static ProviderSet For(Compilation compilation) => s_sets.GetValue(compilation, Build);

    /// <summary>
    /// The provider that fills a value of <paramref name="typeName"/> named <paramref name="name"/>, or null, and the
    /// providers that match it at the same rank as a text such as <c>ShopData.Sku and OtherData.Sku</c>, or empty.
    /// </summary>
    public (Provider? Provider, string Tie) Find(string? name, string typeName)
    {
        if (Providers.Count == 0)
        {
            return (null, "");
        }

        var best = int.MaxValue;
        var found = new List<Provider>();
        foreach (var provider in Providers)
        {
            if (provider.Rank(name, typeName) is not { } rank || rank > best)
            {
                continue;
            }

            if (rank < best)
            {
                best = rank;
                found.Clear();
            }

            if (!found.Any(each => each.Call == provider.Call))
            {
                found.Add(provider);
            }
        }

        return found.Count switch
        {
            0 => (null, ""),
            1 => (found[0], ""),
            _ => (found[0], Ties.And(found.Select(provider => $"{provider.Display} with {provider.Attribute}").ToList())),
        };
    }

    /// <summary>
    /// The replacements of each built-in list that two providers make for the same culture, ignoring case, each with
    /// the providers that make them.
    /// </summary>
    public IEnumerable<(DatasetUse First, IReadOnlyList<DatasetUse> All)> DatasetTies() =>
        Datasets.GroupBy(use => (use.Property, Culture: use.Culture?.ToUpperInvariant()))
            .Where(group => group.Select(use => use.Expression).Distinct().Count() > 1)
            .Select(group => (group.First(), (IReadOnlyList<DatasetUse>)group.ToList()));

    private static ProviderSet Build(Compilation compilation)
    {
        var found = new List<FoundProvider>();
        var pending = new Stack<INamespaceOrTypeSymbol>();
        pending.Push(compilation.Assembly.GlobalNamespace);
        while (pending.Count > 0)
        {
            foreach (var member in pending.Pop().GetMembers())
            {
                switch (member)
                {
                    case INamespaceOrTypeSymbol container:
                        pending.Push(container);
                        break;
                    case IMethodSymbol { IsStatic: true, MethodKind: MethodKind.Ordinary } or IFieldSymbol { IsStatic: true } or IPropertySymbol { IsStatic: true }:
                        found.AddRange(ProviderReader.Read(member, compilation));
                        break;
                }
            }
        }

        foreach (var type in ProviderReader.Shared(compilation))
        {
            foreach (var member in type.GetMembers())
            {
                found.AddRange(ProviderReader.Read(member, compilation));
            }
        }

        var providers = found.Where(each => each.Problem is null && each.Provider is not null).Select(each => each.Provider!)
            .OrderBy(provider => provider.Display, StringComparer.Ordinal)
            .ThenBy(provider => provider.Attribute, StringComparer.Ordinal)
            .ToList();
        var datasets = found.Where(each => each.Problem is null && each.Dataset is not null).Select(each => each.Dataset!)
            .OrderBy(use => use.Property, StringComparer.Ordinal)
            .ThenBy(use => use.Culture ?? "", StringComparer.OrdinalIgnoreCase)
            .ThenBy(use => use.Display, StringComparer.Ordinal)
            .ToList();
        return new ProviderSet(providers, datasets);
    }
}

/// <summary>Reads and checks the <c>[GenerateFor]</c> attributes of a member, as "Providers in code" says.</summary>
internal static class ProviderReader
{
    public const string GenerateForAttribute = "VerificationGlue.Data.GenerateForAttribute";
    public const string GenerateProvidersAttribute = "VerificationGlue.Data.GenerateProvidersAttribute";
    public const string DatasetPrefix = "dataset:";

    private const string ContextClass = "VerificationGlue.Data.GenerateContext";
    private const string DatasetClass = "VerificationGlue.Data.Dataset";

    /// <summary>The lists that plans read at run time: the property of <c>EnglishData</c>, the constant of <c>Dataset</c> and the number of fields of an entry.</summary>
    private static readonly Dictionary<string, (string Constant, int Fields)> s_datasets = new(StringComparer.Ordinal)
    {
        ["FemaleFirstNames"] = ("FemaleFirstName", 1),
        ["MaleFirstNames"] = ("MaleFirstName", 1),
        ["FirstNames"] = ("FirstName", 1),
        ["LastNames"] = ("LastName", 1),
        ["PlaceWords"] = ("PlaceWord", 1),
        ["PlaceSuffixes"] = ("PlaceSuffix", 1),
        ["PlacePrefixes"] = ("PlacePrefix", 1),
        ["PlaceSecondWords"] = ("PlaceSecondWord", 1),
        ["RealCities"] = ("RealCity", 4),
        ["StreetTypes"] = ("StreetType", 2),
        ["UsStates"] = ("UsState", 4),
        ["Countries"] = ("Country", 3),
        ["Currencies"] = ("Currency", 4),
        ["CompanyEndings"] = ("CompanyEnding", 1),
        ["Industries"] = ("Industry", 1),
        ["Departments"] = ("Department", 1),
        ["JobSeniorities"] = ("JobSeniority", 1),
        ["JobRoles"] = ("JobRole", 1),
        ["ProductAdjectives"] = ("ProductAdjective", 1),
        ["ProductMaterials"] = ("ProductMaterial", 1),
        ["ProductNouns"] = ("ProductNoun", 1),
        ["LoremWords"] = ("LoremWord", 1),
        ["PhoneFormats"] = ("PhoneFormat", 1),
        ["PostalCodeFormats"] = ("PostalCodeFormat", 1),
        ["StreetAddressFormats"] = ("StreetAddressFormat", 1),
        ["SecondaryAddressFormats"] = ("SecondaryAddressFormat", 1),
        ["EmailFormats"] = ("EmailFormat", 1),
        ["EmailDomains"] = ("EmailDomain", 1),
        ["RealisticEmailDomains"] = ("RealisticEmailDomain", 1),
        ["RealisticPhoneFormats"] = ("RealisticPhoneFormat", 1),
    };

    /// <summary>The name of the <c>Dataset</c> constant of the <c>EnglishData</c> property <paramref name="property"/>, such as <c>LastName</c> for <c>LastNames</c>.</summary>
    public static string ConstantOf(string property) => s_datasets[property].Constant;

    /// <summary>The types that the references of <paramref name="compilation"/> list in <c>[assembly: GenerateProviders]</c>.</summary>
    public static IEnumerable<INamedTypeSymbol> Shared(Compilation compilation) =>
        compilation.SourceModule.ReferencedAssemblySymbols
            .SelectMany(assembly => assembly.GetAttributes())
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == GenerateProvidersAttribute)
            .SelectMany(attribute => attribute.ConstructorArguments.SelectMany(argument => argument.Kind == TypedConstantKind.Array ? argument.Values : [argument]))
            .Select(argument => argument.Value as INamedTypeSymbol)
            .OfType<INamedTypeSymbol>()
            .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default);

    /// <summary>Each <c>[GenerateFor]</c> of <paramref name="member"/>, checked as the plans of <paramref name="compilation"/> would call it.</summary>
    public static List<FoundProvider> Read(ISymbol member, Compilation compilation)
    {
        var found = new List<FoundProvider>();
        foreach (var attribute in member.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != GenerateForAttribute)
            {
                continue;
            }

            var name = attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as string : null;
            var culture = attribute.NamedArguments.FirstOrDefault(argument => argument.Key == "Culture").Value.Value as string;
            var text = Text(name, culture);
            var problem = Check(member, name, culture, compilation, out var kind, out var type);
            if (problem is not null)
            {
                found.Add(new FoundProvider(attribute, text, problem, null, null));
                continue;
            }

            var call = $"{TypeNames.Name(member.ContainingType)}.{Identifier(member.Name)}";
            var display = $"{member.ContainingType.Name}.{member.Name}";
            if (name is not null && name.StartsWith(DatasetPrefix, StringComparison.Ordinal))
            {
                var expression = kind == ProviderKind.Dataset ? call : $"new global::{DatasetClass}({call})";
                found.Add(new FoundProvider(attribute, text, null, null, new DatasetUse(name.Substring(DatasetPrefix.Length), culture, expression, display, text)));
            }
            else
            {
                found.Add(new FoundProvider(attribute, text, null, new Provider(name, TypeNames.Name(type!), call, kind, display, text), null));
            }
        }

        return found;
    }

    /// <summary>Why the plans cannot use the provider, as a clause, or null when they can.</summary>
    private static string? Check(ISymbol member, string? name, string? culture, Compilation compilation, out ProviderKind kind, out ITypeSymbol? type)
    {
        kind = ProviderKind.Method;
        type = null;
        var dataset = name is not null && name.StartsWith(DatasetPrefix, StringComparison.Ordinal);
        if (name is not null && name.Trim().Length == 0)
        {
            return "its name is empty";
        }

        if (culture is not null && !dataset)
        {
            return "Culture applies only to a list that replaces a built-in list, named by a Dataset constant";
        }

        if (culture is not null && culture.Trim().Length == 0)
        {
            return "its Culture is empty";
        }

        if (!member.IsStatic)
        {
            return "it is not static";
        }

        switch (member)
        {
            case IMethodSymbol method:
                if (dataset)
                {
                    return "a method cannot replace a built-in list. Use a static list of strings";
                }

                if (method.IsGenericMethod)
                {
                    return "it is generic";
                }

                if (method.Parameters.Length != 1 || method.Parameters[0].RefKind != RefKind.None ||
                    method.Parameters[0].Type.ToDisplayString() != ContextClass)
                {
                    return "it does not take exactly one parameter, a GenerateContext";
                }

                if (method.ReturnsVoid)
                {
                    return "it returns void";
                }

                if (method.ReturnsByRef || method.ReturnsByRefReadonly)
                {
                    return "it returns a reference";
                }

                type = method.ReturnType;
                break;
            case IFieldSymbol field:
                (kind, type) = ListOf(field.Type, compilation);
                break;
            case IPropertySymbol property:
                if (property.GetMethod is null || property.IsIndexer)
                {
                    return "it has no getter";
                }

                (kind, type) = ListOf(property.Type, compilation);
                break;
            default:
                return "it is not a method, a field or a property";
        }

        if (type is null)
        {
            var listType = member is IFieldSymbol f ? f.Type : ((IPropertySymbol)member).Type;
            return $"its type '{Display(listType)}' is not a list: it implements IReadOnlyList<T> for no single T";
        }

        if (!TypeNames.CanName(type, compilation))
        {
            return $"the generated plans cannot name its type '{Display(type)}'";
        }

        var accessor = member is IPropertySymbol { GetMethod: { } getter } ? getter : member;
        if (!TypeNames.CanName(member.ContainingType, compilation) || !compilation.IsSymbolAccessibleWithin(accessor, compilation.Assembly))
        {
            return "the generated plans cannot call it, because it or the type that holds it is not accessible";
        }

        if (!dataset)
        {
            return null;
        }

        if (!s_datasets.TryGetValue(name!.Substring(DatasetPrefix.Length), out var list))
        {
            return $"'{name}' names no built-in list that plans read. Use a constant of Dataset";
        }

        if (type.SpecialType != SpecialType.System_String)
        {
            return $"a built-in list holds strings, and it holds '{Display(type)}'";
        }

        if (list.Fields > 1 && kind != ProviderKind.Dataset)
        {
            return $"each entry of Dataset.{list.Constant} has {list.Fields} fields, so it needs a Dataset whose entries have them, such as one from Dataset.Parse";
        }

        return null;
    }

    /// <summary>The kind of a list provider of <paramref name="type"/> and the type of its items, or a null item type when it is not a list.</summary>
    private static (ProviderKind Kind, ITypeSymbol? Item) ListOf(ITypeSymbol type, Compilation compilation)
    {
        if (type.ToDisplayString() == DatasetClass)
        {
            return (ProviderKind.Dataset, compilation.GetSpecialType(SpecialType.System_String));
        }

        var lists = (type is INamedTypeSymbol { TypeKind: TypeKind.Interface } self ? new[] { self }.Concat(type.AllInterfaces) : type.AllInterfaces)
            .Where(each => each.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IReadOnlyList_T)
            .Select(each => each.TypeArguments[0])
            .Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)
            .ToList();
        return (ProviderKind.List, lists.Count == 1 ? lists[0] : null);
    }

    /// <summary>The attribute as the source writes it, with a <c>Dataset</c> constant by its name.</summary>
    private static string Text(string? name, string? culture)
    {
        var argument = name is null ? ""
            : name.StartsWith(DatasetPrefix, StringComparison.Ordinal) && s_datasets.TryGetValue(name.Substring(DatasetPrefix.Length), out var list) ? "Dataset." + list.Constant
            : SymbolDisplay.FormatLiteral(name, quote: true);
        if (culture is not null)
        {
            argument += $", Culture = {SymbolDisplay.FormatLiteral(culture, quote: true)}";
        }

        return argument.Length == 0 ? "[GenerateFor]" : $"[GenerateFor({argument})]";
    }

    private static string Display(ITypeSymbol type) => type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString();

    private static string Identifier(string name) =>
        SyntaxFacts.IsReservedKeyword(SyntaxFacts.GetKeywordKind(name)) ? "@" + name : name;
}

internal static class Ties
{
    /// <summary>The items joined as a sentence, such as <c>a, b and c</c>.</summary>
    public static string And(IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[items.Count - 1];
}
