using System.Collections.Generic;
using System.Linq;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Generator;

/// <summary>
/// Finds the types and members that the comparer of a <c>VerifyEquivalent</c> call walks. A class,
/// a struct or a record walks its public instance fields and properties, its base types' included.
/// An array or a list compares its count and then its items in order. A dictionary compares its
/// entries by key, and a set compares its items without order. Everything else compares with
/// <c>Equals</c>: primitives, strings, enums, a type that implements <c>IEquatable&lt;T&gt;</c> and
/// is not a record, any other collection, an interface, a type in a
/// <c>System</c> or <c>Microsoft</c> namespace, a type with no member to walk, and a type the
/// generated code cannot name. An <c>Ignore</c> option leaves a member out, an <c>IgnoreEach</c>
/// option leaves a member of each item of an array or a list out, and an <c>Unordered</c>
/// option compares the items of an array or a list without order. A type below an option gets its
/// own comparer, keyed by the options that reach it, so calls and paths without the option keep the shared one.
/// <see cref="Unwalked"/> lists the types that fall back to an <c>Equals</c> they do not declare,
/// and the types that contain a type parameter.
/// </summary>
internal sealed class EquivalenceBuilder
{
    private static readonly SymbolDisplayFormat KeyFormat = SymbolDisplayFormat.FullyQualifiedFormat;

    private readonly Compilation _compilation;
    private readonly List<ComparedType?> _types = new();
    private readonly Dictionary<string, int> _indexes = new();
    private readonly List<UnwalkedType> _unwalked = new();
    private readonly HashSet<ITypeSymbol> _reported = new(SymbolEqualityComparer.Default);

    private EquivalenceBuilder(Compilation compilation) => _compilation = compilation;

    /// <summary>
    /// The comparer of a <c>VerifyEquivalent</c> call. <paramref name="options"/> is the options
    /// argument of the overload that takes one, read with <paramref name="model"/>. An option that
    /// <see cref="Problems"/> reports is left out.
    /// </summary>
    public static EquivalenceModel Build(IMethodSymbol method, Compilation compilation, ExpressionSyntax? options = null, SemanticModel? model = null)
    {
        var builder = new EquivalenceBuilder(compilation);
        var applied = model is null ? new List<EquivalenceOption>() : builder.Applied(method.TypeArguments[0], options, model, new List<OptionProblem>());
        var root = builder.Visit(method.TypeArguments[0], applied.Select(option => new PathOption(option.Kind, option.Path)).ToList());
        string? optionsType = null;
        if (method.Parameters.Length > 2 && method.Parameters[2].Name == VerifyCalls.OptionsParameter)
        {
            optionsType = (root is null ? method.OriginalDefinition : method).Parameters[2].Type.ToDisplayString(TypeNames.Format);
        }

        return new EquivalenceModel(
            method.Parameters[0].Type.ToDisplayString(TypeNames.Format),
            root,
            new EquatableArray<ComparedType>(builder._types.Where(type => type is not null).Select(type => type!).ToArray()),
            optionsType);
    }

    /// <summary>The options of a <c>VerifyEquivalent</c> call that the comparer does not apply, each with the reason.</summary>
    public static List<OptionProblem> Problems(IMethodSymbol method, Compilation compilation, ExpressionSyntax? options, SemanticModel model)
    {
        var problems = new List<OptionProblem>();
        new EquivalenceBuilder(compilation).Applied(method.TypeArguments[0], options, model, problems);
        return problems;
    }

    /// <summary>
    /// The types that the comparer of a <c>VerifyEquivalent</c> call reaches and cannot walk, where the
    /// type declares no <c>Equals</c> or is open, each once, in the order it reaches them.
    /// </summary>
    public static List<UnwalkedType> Unwalked(IMethodSymbol method, Compilation compilation, ExpressionSyntax? options, SemanticModel model)
    {
        var builder = new EquivalenceBuilder(compilation);
        var applied = builder.Applied(method.TypeArguments[0], options, model, new List<OptionProblem>());
        builder.Visit(method.TypeArguments[0], applied.Select(option => new PathOption(option.Kind, option.Path)).ToList());
        return builder._unwalked;
    }

    /// <summary>The options that name a member the comparer reads, with a problem added for each other one.</summary>
    private List<EquivalenceOption> Applied(ITypeSymbol root, ExpressionSyntax? options, SemanticModel model, List<OptionProblem> problems)
    {
        var applied = new List<EquivalenceOption>();
        foreach (var option in EquivalenceOptionReader.Read(options, model, problems))
        {
            if (Resolve(root, option) is { } problem)
            {
                problems.Add(new OptionProblem(problem.InItem ? option.ItemSyntax! : option.Syntax, problem.Reason));
            }
            else
            {
                applied.Add(option);
            }
        }

        return applied;
    }

    /// <summary>
    /// Null when the comparer of <paramref name="root"/> reads the member that the option names, or
    /// the reason it does not, and whether the reason is about the member lambda of <c>IgnoreEach</c>.
    /// </summary>
    private (string Reason, bool InItem)? Resolve(ITypeSymbol root, EquivalenceOption option)
    {
        if (option.Kind == OptionKind.Ignore && option.Path.Length == 0)
        {
            return ("Ignore needs a member, and the lambda names the value itself", false);
        }

        var each = System.Array.IndexOf(option.Path, EquivalenceOption.EachItem);
        var type = root;
        for (var depth = 0; depth < option.Path.Length; depth++)
        {
            var holder = depth == 0 ? "the value" : "'" + EquivalenceOption.Display(option.Path, depth) + "'";
            var name = option.Path[depth];
            var inItem = each >= 0 && depth > each;
            if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            {
                type = nullable.TypeArguments[0];
            }

            if (name == EquivalenceOption.EachItem)
            {
                if (Sequence(type) is not { } items)
                {
                    return ($"{holder} is not an array or a list that the comparer walks", false);
                }

                type = items.Item;
                continue;
            }

            if (Sequence(type) is not null || Dictionary(type) is not null || Set(type) is not null)
            {
                return ($"the comparer compares the items of {holder}, so it does not read '{name}'", inItem);
            }

            if (type is not INamedTypeSymbol named || !Walks(named))
            {
                return ($"the comparer compares {holder} with Equals, so it does not read '{name}'", inItem);
            }

            var found = Members(named).Where(member => member.Symbol.Name == name).Select(member => member.Type).FirstOrDefault();
            if (found is null)
            {
                return ($"'{name}' is not a public field or property that the comparer reads", inItem);
            }

            type = found;
        }

        if (option.Kind == OptionKind.Unordered && Sequence(type) is null)
        {
            var name = option.Path.Length == 0 ? "the value" : "'" + EquivalenceOption.Display(option.Path, option.Path.Length) + "'";
            return ($"{name} is not an array or a list that the comparer walks", false);
        }

        return null;
    }

    /// <summary>
    /// The key of the comparer for <paramref name="type"/>, or null when it compares with <c>Equals</c>.
    /// <paramref name="options"/> are the options whose paths start at this type.
    /// </summary>
    private string? Visit(ITypeSymbol type, IReadOnlyList<PathOption> options)
    {
        if (Sequence(type) is { } sequence)
        {
            var unordered = options.Any(option => option.Kind == OptionKind.Unordered && option.Path.Length == 0);
            var itemOptions = options
                .Where(option => option.Path.Length > 0 && option.Path[0] == EquivalenceOption.EachItem)
                .Select(option => new PathOption(option.Kind, option.Path.Skip(1).ToArray()))
                .ToList();
            return VisitItems(sequence.Parameter, sequence.Item, sequence.Count, unordered, itemOptions);
        }

        if (Dictionary(type) is { } dictionary)
        {
            return VisitEntries(dictionary);
        }

        if (Set(type) is { } set)
        {
            return VisitItems(set, set.TypeArguments[0], "Count", unordered: true, [], isSet: true);
        }

        if (type is not INamedTypeSymbol named || !Walks(named))
        {
            if (Open(type))
            {
                Unwalked(type, "with Equals", "it is an open generic type, which the generator cannot walk");
            }
            else if (type is INamedTypeSymbol other && !Nameable(other) && EqualsFallback(other) is { } fallback)
            {
                Unwalked(other, fallback, "the generated code cannot name it");
            }

            return null;
        }

        var below = options.Where(option => option.Path.Length > 0).ToList();
        var signature = Signature(below);
        var name = named.ToDisplayString(KeyFormat);
        var key = signature.Length == 0 ? Key(named.Name, name) : Key(named.Name + "Options", name + "|" + signature);
        if (_indexes.ContainsKey(key))
        {
            return key;
        }

        var index = _types.Count;
        _indexes.Add(key, index);
        _types.Add(null);

        var members = new List<ComparedMember>();
        var walked = 0;
        foreach (var (member, memberType) in Members(named))
        {
            walked++;
            if (below.Any(option => option.Kind == OptionKind.Ignore && option.Path.Length == 1 && option.Path[0] == member.Name))
            {
                continue;
            }

            var access = SyntaxFacts.GetKeywordKind(member.Name) == SyntaxKind.None ? member.Name : "@" + member.Name;
            var memberOptions = below.Where(option => option.Path[0] == member.Name).Select(option => new PathOption(option.Kind, option.Path.Skip(1).ToArray())).ToList();
            var (memberKey, isNullable) = Compared(memberType, memberOptions);
            members.Add(new ComparedMember(member.Name, access, memberKey, isNullable));
        }

        // A type with nothing to walk, such as one that keeps its state in private fields, compares
        // with Equals. Nothing refers to its key yet, because a reference back to it needs a member.
        if (walked == 0)
        {
            _indexes.Remove(key);
            _types.RemoveAt(index);
            if (EqualsFallback(named) is { } fallback)
            {
                Unwalked(named, fallback, $"it has no public field or property and does not implement IEquatable<{named.Name}>");
            }

            return null;
        }

        _types[index] = new ComparedType(key, name, named.IsReferenceType, new EquatableArray<ComparedMember>(members.ToArray()), HasOptions: signature.Length > 0);
        return key;
    }

    /// <summary>The options as text for a comparer key, the same for the same options in any order.</summary>
    private static string Signature(IEnumerable<PathOption> options) =>
        string.Join("|", options.Select(option => (option.Kind == OptionKind.Ignore ? "I:" : "U:") + string.Join(".", option.Path)).Distinct().OrderBy(text => text, System.StringComparer.Ordinal));

    /// <summary>The public instance fields and properties that the comparer reads, its base types' included, each name once.</summary>
    private static IEnumerable<(ISymbol Symbol, ITypeSymbol Type)> Members(INamedTypeSymbol type)
    {
        var seen = new HashSet<string>();
        for (var current = type; current is not null && current.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType); current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member.DeclaredAccessibility == Accessibility.Private || member.IsImplicitlyDeclared || !seen.Add(member.Name) || MemberType(member) is not { } memberType)
                {
                    continue;
                }

                yield return (member, memberType);
            }
        }
    }

    /// <summary>The comparer key of a member or item type, and whether it is a <c>Nullable&lt;T&gt;</c> of a walked struct.</summary>
    private (string? Key, bool Nullable) Compared(ITypeSymbol type, IReadOnlyList<PathOption> options) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable && Visit(nullable.TypeArguments[0], options) is { } inner
            ? (inner, true)
            : (Visit(type, options), false);

    /// <summary>
    /// The key of the comparer that compares the items of an array or a list, in order unless
    /// <paramref name="unordered"/> is true, or of a set, which <paramref name="isSet"/> marks.
    /// <paramref name="itemOptions"/> are the options whose paths start at the item type.
    /// </summary>
    private string VisitItems(ITypeSymbol parameter, ITypeSymbol item, string count, bool unordered, IReadOnlyList<PathOption> itemOptions, bool isSet = false)
    {
        var name = parameter.ToDisplayString(KeyFormat);
        var simpleName = (item.Name.Length == 0 ? "Item" : item.Name) + (isSet ? "Set" : (parameter is IArrayTypeSymbol ? "Array" : "List") + (unordered ? "Unordered" : ""));
        var fullName = unordered && !isSet ? name + "|unordered" : name;
        var signature = Signature(itemOptions);
        var key = signature.Length == 0 ? Key(simpleName, fullName) : Key(simpleName + "Options", fullName + "|" + signature);
        if (_indexes.ContainsKey(key))
        {
            return key;
        }

        var index = _types.Count;
        _indexes.Add(key, index);
        _types.Add(null);

        var (itemKey, isNullable) = Compared(item, itemOptions);
        _types[index] = new ComparedType(
            key,
            name,
            true,
            new EquatableArray<ComparedMember>([]),
            new ComparedItems(count, itemKey, isNullable, unordered, isSet),
            HasOptions: signature.Length > 0);
        return key;
    }

    /// <summary>The key of the comparer that compares the entries of a dictionary by key.</summary>
    private string VisitEntries(INamedTypeSymbol dictionary)
    {
        var name = dictionary.ToDisplayString(KeyFormat);
        var value = dictionary.TypeArguments[1];
        var key = Key((value.Name.Length == 0 ? "Value" : value.Name) + "Dictionary", name);
        if (_indexes.ContainsKey(key))
        {
            return key;
        }

        var index = _types.Count;
        _indexes.Add(key, index);
        _types.Add(null);

        var (valueKey, isNullable) = Compared(value, []);
        _types[index] = new ComparedType(key, name, true, new EquatableArray<ComparedMember>([]), Entries: new ComparedEntries(valueKey, isNullable));
        return key;
    }

    /// <summary>An option whose path starts at the type being visited.</summary>
    private sealed record PathOption(OptionKind Kind, string[] Path);

    /// <summary>A type that the comparer compares with <c>Equals</c>, how <c>Equals</c> compares it, and why the comparer cannot walk it.</summary>
    internal sealed record UnwalkedType(string Type, string Fallback, string Reason);

    /// <summary>
    /// The parameter type and the item type of the comparer for a one-dimensional array, or for a
    /// class or interface that implements <c>IReadOnlyList&lt;T&gt;</c> or <c>IList&lt;T&gt;</c>, or
    /// null. A dictionary or a set is not a sequence here, even one that is also a list.
    /// </summary>
    private (ITypeSymbol Parameter, ITypeSymbol Item, string Count)? Sequence(ITypeSymbol type)
    {
        if (!Nameable(type))
        {
            return null;
        }

        if (type is IArrayTypeSymbol { IsSZArray: true } array)
        {
            return (array, array.ElementType, "Length");
        }

        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Interface } named ||
            named.SpecialType != SpecialType.None ||
            Interfaces(named).Any(face => face is { Name: "IDictionary" or "IReadOnlyDictionary" or "ISet" or "IReadOnlySet" } && InCollections(face)))
        {
            return null;
        }

        var list = List(named, SpecialType.System_Collections_Generic_IReadOnlyList_T) ?? List(named, SpecialType.System_Collections_Generic_IList_T);
        return list is null ? null : (list, list.TypeArguments[0], "Count");
    }

    /// <summary>
    /// The <c>IReadOnlyDictionary&lt;TKey, TValue&gt;</c> or else the <c>IDictionary&lt;TKey, TValue&gt;</c>
    /// that a class or interface is or implements, when it implements just one, or null.
    /// </summary>
    private INamedTypeSymbol? Dictionary(ITypeSymbol type) => Collection(type, "IReadOnlyDictionary", "IDictionary", 2);

    /// <summary>The <c>IReadOnlySet&lt;T&gt;</c> or else the <c>ISet&lt;T&gt;</c> that a class or interface is or implements, when it implements just one, or null.</summary>
    private INamedTypeSymbol? Set(ITypeSymbol type) => Dictionary(type) is null ? Collection(type, "IReadOnlySet", "ISet", 1) : null;

    private INamedTypeSymbol? Collection(ITypeSymbol type, string preferred, string other, int arity)
    {
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Interface } named || named.SpecialType != SpecialType.None || !Nameable(named))
        {
            return null;
        }

        foreach (var name in new[] { preferred, other })
        {
            var found = Interfaces(named)
                .Where(face => face.Name == name && face.Arity == arity && face.ContainingNamespace is { Name: "Generic" } && InCollections(face))
                .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                .ToList();
            if (found.Count > 0)
            {
                return found.Count == 1 && Nameable(found[0]) ? found[0] : null;
            }
        }

        return null;
    }

    /// <summary>The one list interface of <paramref name="special"/> that the type is or implements, or null.</summary>
    private static INamedTypeSymbol? List(INamedTypeSymbol type, SpecialType special)
    {
        var lists = Interfaces(type).Where(face => face.OriginalDefinition.SpecialType == special).Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToList();
        return lists.Count == 1 ? lists[0] : null;
    }

    private static IEnumerable<INamedTypeSymbol> Interfaces(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Interface ? type.AllInterfaces.Prepend(type) : type.AllInterfaces;

    private static bool InCollections(INamedTypeSymbol type) =>
        type.ContainingNamespace is { Name: "Generic", ContainingNamespace: { Name: "Collections", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } } ||
        type.ContainingNamespace is { Name: "Collections", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    /// <summary>The type of a public instance field or property that the comparer can read, or null.</summary>
    private static ITypeSymbol? MemberType(ISymbol member)
    {
        var type = member switch
        {
            IPropertySymbol
            {
                IsStatic: false,
                IsIndexer: false,
                DeclaredAccessibility: Accessibility.Public,
                GetMethod.DeclaredAccessibility: Accessibility.Public,
                RefKind: RefKind.None,
            } property => property.Type,
            IFieldSymbol
            {
                IsStatic: false,
                IsConst: false,
                DeclaredAccessibility: Accessibility.Public,
                RefKind: RefKind.None,
                IsFixedSizeBuffer: false,
            } field => field.Type,
            _ => null,
        };

        if (type is null or IPointerTypeSymbol or IFunctionPointerTypeSymbol || type.IsRefLikeType || IsObsoleteError(member))
        {
            return null;
        }

        return type;
    }

    private static bool IsObsoleteError(ISymbol member) =>
        member.GetAttributes().Any(attribute =>
            attribute.AttributeClass is { Name: "ObsoleteAttribute", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } &&
            attribute.ConstructorArguments.Length == 2 && attribute.ConstructorArguments[1].Value is true);

    private bool Walks(INamedTypeSymbol type)
    {
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct) ||
            type.SpecialType != SpecialType.None ||
            type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
            type.IsTupleType ||
            type.IsRefLikeType ||
            IsFramework(type) ||
            !Nameable(type) ||
            type.AllInterfaces.Any(face => face.SpecialType == SpecialType.System_Collections_IEnumerable))
        {
            return false;
        }

        return type.IsRecord || !Equatable(type);
    }

    private static bool Equatable(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(face =>
            face is { Name: "IEquatable", Arity: 1, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } &&
            SymbolEqualityComparer.Default.Equals(face.TypeArguments[0], type));

    private static bool OverridesEquals(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType); current = current.BaseType)
        {
            if (current.GetMembers("Equals").OfType<IMethodSymbol>().Any(method => method.IsOverride && method.Parameters.Length == 1 && method.Parameters[0].Type.SpecialType == SpecialType.System_Object))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// How <c>Equals</c> compares a class or struct that the comparer does not walk, when it has no
    /// <c>Equals</c> of its own, or null when it has one or is not such a type.
    /// </summary>
    private static string? EqualsFallback(INamedTypeSymbol type) =>
        type.TypeKind is not (TypeKind.Class or TypeKind.Struct) ||
        type.SpecialType != SpecialType.None ||
        type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
        type.IsRecord ||
        type.IsTupleType ||
        type.IsAnonymousType ||
        type.IsRefLikeType ||
        IsFramework(type) ||
        type.AllInterfaces.Any(face => face.SpecialType == SpecialType.System_Collections_IEnumerable) ||
        Equatable(type) ||
        OverridesEquals(type)
            ? null
            : type.IsReferenceType ? "by reference" : "with ValueType.Equals";

    /// <summary>Whether the type is or contains a type parameter.</summary>
    private static bool Open(ITypeSymbol type) => type switch
    {
        ITypeParameterSymbol => true,
        IArrayTypeSymbol array => Open(array.ElementType),
        INamedTypeSymbol named => named.TypeArguments.Any(Open) || (named.ContainingType is { } outer && Open(outer)),
        _ => false,
    };

    private void Unwalked(ITypeSymbol type, string fallback, string reason)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            type = nullable.TypeArguments[0];
        }

        if (_reported.Add(type))
        {
            _unwalked.Add(new UnwalkedType(type.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat), fallback, reason));
        }
    }

    private static bool IsFramework(INamedTypeSymbol type)
    {
        var outer = type.ContainingNamespace;
        while (outer is { ContainingNamespace.IsGlobalNamespace: false })
        {
            outer = outer.ContainingNamespace;
        }

        return outer is { Name: "System" or "Microsoft" };
    }

    /// <summary>Whether code in the generated <c>Equivalence</c> class can name the type.</summary>
    private bool Nameable(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => Nameable(array.ElementType),
        INamedTypeSymbol named =>
            named.TypeKind != TypeKind.Error &&
            !named.IsAnonymousType &&
            !named.IsFileLocal &&
            _compilation.IsSymbolAccessibleWithin(named, _compilation.Assembly) &&
            named.TypeArguments.All(Nameable) &&
            (named.ContainingType is null || Nameable(named.ContainingType)),
        _ => false,
    };

    /// <summary>A method name part that is unique per type: the simple name and a hash of the full name.</summary>
    private static string Key(string simpleName, string fullName)
    {
        unchecked
        {
            var hash = 2166136261u;
            foreach (var character in fullName)
            {
                hash = (hash ^ character) * 16777619u;
            }

            return $"{simpleName}_{hash:x8}";
        }
    }
}
