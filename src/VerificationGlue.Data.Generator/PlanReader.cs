using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reads the type that a <c>Generate</c> call or <c>[GenerateType]</c> names, and each type its plan reaches, into
/// <see cref="PlanType"/> models. Each type is read as if every type it reaches gets a plan. <see cref="PlanMerger"/>
/// then removes the plans that cannot make a value.
/// </summary>
internal sealed class PlanReader
{
    private const string DoNotGenerateAttribute = "VerificationGlue.Data.DoNotGenerateAttribute";
    private const string DoNotGenerateOfTAttribute = "VerificationGlue.Data.DoNotGenerateAttribute<T>";
    private const string GenerateAsAttribute = "VerificationGlue.Data.GenerateAsAttribute<TService, TImplementation>";
    private const string JsonDerivedTypeAttribute = "System.Text.Json.Serialization.JsonDerivedTypeAttribute";
    private const string DataAnnotations = "System.ComponentModel.DataAnnotations.";
    private const string JsonPropertyNameAttribute = "System.Text.Json.Serialization.JsonPropertyNameAttribute";

    /// <summary>The concrete types of each assembly that are not generic, so the implementations of a type are looked up once.</summary>
    private static readonly ConditionalWeakTable<IAssemblySymbol, INamedTypeSymbol[]> s_concreteTypes = new();

    private readonly Compilation _compilation;
    private readonly Dictionary<string, PlanType> _types = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PlanEnum> _enums = new(StringComparer.Ordinal);
    private readonly Queue<INamedTypeSymbol> _queue = new();
    private readonly Dictionary<ITypeSymbol, List<INamedTypeSymbol>> _generateAs = new(SymbolEqualityComparer.Default);
    private readonly List<(ITypeSymbol Type, string Member)> _doNotGenerate = [];

    private PlanReader(Compilation compilation)
    {
        _compilation = compilation;
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            switch (attribute.AttributeClass?.OriginalDefinition.ToDisplayString())
            {
                case GenerateAsAttribute when attribute.AttributeClass.TypeArguments[1] is INamedTypeSymbol implementation &&
                                              !SymbolEqualityComparer.Default.Equals(attribute.AttributeClass.TypeArguments[0], implementation):
                    var service = attribute.AttributeClass.TypeArguments[0];
                    if (!_generateAs.TryGetValue(service, out var implementations))
                    {
                        _generateAs[service] = implementations = [];
                    }

                    implementations.Add(implementation);
                    break;
                case DoNotGenerateOfTAttribute when attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is string member:
                    _doNotGenerate.Add((attribute.AttributeClass.TypeArguments[0], member));
                    break;
            }
        }
    }

    /// <summary>The plans that <paramref name="root"/> reaches, or null when no plan can make a value of <paramref name="root"/>.</summary>
    public static PlanSet? Read(ITypeSymbol root, Compilation compilation)
    {
        var reader = new PlanReader(compilation);
        var key = TypeNames.Name(root);
        if (root is INamedTypeSymbol named && (reader.Plannable(named) || reader.Choosable(named)))
        {
            reader.Enqueue(named);
        }
        else if (reader.Shape(root, ImmutableArray<AttributeData>.Empty, naming: null) is { } value)
        {
            // Plans<T> of a reference type is the same for T and T?, so the value is never null.
            if (!root.IsValueType)
            {
                value = value with { IsNullable = false, DeclaredTypeName = value.TypeName };
            }

            reader._types[key] = new PlanType(key, PlanKind.Value, root.IsValueType, Buildable: true, EquatableArray<PlanMember>.Empty, Value: value);
        }
        else
        {
            return null;
        }

        while (reader._queue.Count > 0)
        {
            var type = reader._queue.Dequeue();
            reader._types[TypeNames.Name(type)] = reader.ReadType(type);
        }

        return new PlanSet(
            key,
            reader._types.Values.OrderBy(type => type.Key, StringComparer.Ordinal).ToEquatable(),
            reader._enums.Values.OrderBy(type => type.Key, StringComparer.Ordinal).ToEquatable());
    }

    /// <summary>
    /// True for a class or struct that the generated file can name and construct: not abstract, static, generic in
    /// an open way, a ref struct, a type of a <c>System</c> or <c>Microsoft</c> namespace, or a type that
    /// <c>GenerateAs</c> makes from another plan.
    /// </summary>
    private bool Plannable(ITypeSymbol type) =>
        Constructible(type) && !_generateAs.ContainsKey(type);

    private bool Constructible(ITypeSymbol type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct, IsAbstract: false, IsStatic: false, IsRefLikeType: false, IsAnonymousType: false, IsTupleType: false } named &&
        named.OriginalDefinition.SpecialType == SpecialType.None &&
        !named.IsUnboundGenericType &&
        !InFrameworkNamespace(named) &&
        TypeNames.CanName(named, _compilation);

    /// <summary>
    /// True for a type whose plan picks among other plans: a type that <c>GenerateAs</c> names, or an interface or
    /// abstract class that the generated file can name and that is not of a <c>System</c> or <c>Microsoft</c> namespace.
    /// </summary>
    private bool Choosable(ITypeSymbol type) =>
        type is INamedTypeSymbol { IsUnboundGenericType: false, IsStatic: false } named &&
        TypeNames.CanName(named, _compilation) &&
        (_generateAs.ContainsKey(named) ||
            (named.TypeKind is TypeKind.Interface || named is { TypeKind: TypeKind.Class, IsAbstract: true }) && !InFrameworkNamespace(named));

    private static bool InFrameworkNamespace(INamedTypeSymbol type)
    {
        var ns = type.ContainingNamespace;
        if (ns is null || ns.IsGlobalNamespace)
        {
            return false;
        }

        while (!ns.ContainingNamespace.IsGlobalNamespace)
        {
            ns = ns.ContainingNamespace;
        }

        return ns.Name is "System" or "Microsoft";
    }

    private void Enqueue(INamedTypeSymbol type)
    {
        var key = TypeNames.Name(type);
        if (_types.ContainsKey(key) || _queue.Any(queued => TypeNames.Name(queued) == key))
        {
            return;
        }

        _queue.Enqueue(type);
    }

    private PlanType ReadType(INamedTypeSymbol type)
    {
        if (Choosable(type))
        {
            return ReadChoice(type);
        }

        var key = TypeNames.Name(type);
        if (Constructor(type) is not { } constructor)
        {
            return new PlanType(key, PlanKind.Object, type.IsValueType, Buildable: false, EquatableArray<PlanMember>.Empty, HasConstructor: false);
        }

        var buildable = true;
        var members = new List<ShapeMember>();
        var gaps = new List<PlanGap>();
        foreach (var parameter in constructor.Parameters)
        {
            var naming = new Naming(parameter.Name, JsonName(parameter, type), type.Name, null);
            var member = Member(parameter.Name, MemberKind.ConstructorParameter, parameter.Type, isRequired: false, Placement.Constructor, needed: true, parameter.GetAttributes(), LeftAlone(parameter, type), gaps, naming);
            buildable &= member is not null;
            if (member is not null)
            {
                var read = Members(type, settableOnly: false).FirstOrDefault(symbol => string.Equals(symbol.Name, parameter.Name, StringComparison.OrdinalIgnoreCase) && Readable(symbol));
                members.Add(new ShapeMember(member, parameter.Type, PlainOf(parameter.Type), read?.Name ?? ""));
            }
        }

        var setsRequired = constructor.GetAttributes().Any(attribute =>
            attribute.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute");
        var parameterNames = new HashSet<string>(constructor.Parameters.Select(parameter => parameter.Name), StringComparer.OrdinalIgnoreCase);

        foreach (var symbol in Members(type))
        {
            var (memberType, kind, isRequired, isInit) = symbol switch
            {
                IPropertySymbol property => (property.Type, MemberKind.Property, property.IsRequired, property.SetMethod!.IsInitOnly),
                IFieldSymbol field => (field.Type, MemberKind.Field, field.IsRequired, false),
                _ => throw new InvalidOperationException(),
            };

            var mustSet = isRequired && !setsRequired;
            if (!mustSet && parameterNames.Contains(symbol.Name))
            {
                continue;
            }

            var placement = mustSet || isInit ? Placement.Initializer : Placement.Settable;
            var inherited = SymbolEqualityComparer.Default.Equals(symbol.ContainingType, type) ? null : symbol.ContainingType.Name;
            var naming = new Naming(symbol.Name, JsonName(symbol, type), type.Name, inherited);
            var member = Member(symbol.Name, kind, memberType, isRequired, placement, needed: mustSet, symbol.GetAttributes(), LeftAlone(symbol, type), gaps, naming);
            if (member is not null && !SymbolEqualityComparer.Default.Equals(symbol.ContainingType, type) && TypeNames.CanName(symbol.ContainingType, _compilation))
            {
                member = member with { DeclaringTypeName = TypeNames.Name(symbol.ContainingType) };
            }

            if (member is not null)
            {
                members.Add(new ShapeMember(member, memberType, PlainOf(memberType), Readable(symbol) ? symbol.Name : ""));
            }
            else if (mustSet)
            {
                buildable = false;
            }
        }

        var (shaped, rules) = TypeShapes.Apply(type, members);
        return new PlanType(key, PlanKind.Object, type.IsValueType, buildable, shaped.ToEquatable(), Gaps: gaps.ToEquatable(), Rules: rules.ToEquatable());
    }

    private static string PlainOf(ITypeSymbol type) => PlainValues.MethodOf(TypeNames.Underlying(type)) ?? "";

    private static bool Readable(ISymbol symbol) => symbol switch
    {
        IPropertySymbol property => property is { DeclaredAccessibility: Accessibility.Public, IsIndexer: false, GetMethod.DeclaredAccessibility: Accessibility.Public },
        IFieldSymbol field => field.DeclaredAccessibility == Accessibility.Public,
        _ => false,
    };

    /// <summary>
    /// The plan of a type that picks among others: the types of its <c>GenerateAs</c> attributes, else the types its
    /// <c>[JsonDerivedType]</c> attributes list, else the concrete types that derive from it or implement it in the
    /// assembly that declares it and in the compilation, in the order of their names.
    /// </summary>
    private PlanType ReadChoice(INamedTypeSymbol type)
    {
        List<INamedTypeSymbol> choices;
        if (_generateAs.TryGetValue(type, out var pinned))
        {
            choices = pinned.Where(Plannable).ToList();
        }
        else
        {
            choices = type.GetAttributes()
                .Where(attribute => attribute.AttributeClass?.ToDisplayString() == JsonDerivedTypeAttribute)
                .Select(attribute => attribute.ConstructorArguments.FirstOrDefault().Value as INamedTypeSymbol)
                .Where(derived => derived is not null && Plannable(derived) && Derives(derived, type))
                .Select(derived => derived!)
                .ToList();

            if (choices.Count == 0)
            {
                choices = new[] { type.ContainingAssembly, _compilation.Assembly }
                    .Where(assembly => assembly is not null)
                    .Distinct<IAssemblySymbol>(SymbolEqualityComparer.Default)
                    .SelectMany(ConcreteTypes)
                    .Where(derived => Plannable(derived) && Derives(derived, type))
                    .OrderBy(TypeNames.Name, StringComparer.Ordinal)
                    .ToList();
            }
        }

        var keys = new List<string>();
        foreach (var choice in choices)
        {
            var key = TypeNames.Name(choice);
            if (!keys.Contains(key))
            {
                keys.Add(key);
                Enqueue(choice);
            }
        }

        return new PlanType(TypeNames.Name(type), PlanKind.Choice, type.IsValueType, keys.Count > 0, EquatableArray<PlanMember>.Empty, keys.ToEquatable());
    }

    private static bool Derives(INamedTypeSymbol derived, INamedTypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Interface)
        {
            return derived.AllInterfaces.Contains(type, SymbolEqualityComparer.Default);
        }

        for (var current = derived.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, type))
            {
                return true;
            }
        }

        return false;
    }

    private static INamedTypeSymbol[] ConcreteTypes(IAssemblySymbol assembly) =>
        s_concreteTypes.GetValue(assembly, static assembly =>
        {
            var found = new List<INamedTypeSymbol>();
            var pending = new Stack<INamespaceOrTypeSymbol>();
            pending.Push(assembly.GlobalNamespace);
            while (pending.Count > 0)
            {
                foreach (var member in pending.Pop().GetMembers())
                {
                    if (member is INamespaceSymbol ns)
                    {
                        pending.Push(ns);
                    }
                    else if (member is INamedTypeSymbol { Arity: 0 } type)
                    {
                        pending.Push(type);
                        if (type is { TypeKind: TypeKind.Class or TypeKind.Struct, IsAbstract: false, IsStatic: false } &&
                            (type.ContainingType is null || !type.ContainingType.IsGenericType))
                        {
                            found.Add(type);
                        }
                    }
                }
            }

            return found.ToArray();
        });

    /// <summary>
    /// True when <c>[DoNotGenerate]</c> or <c>[assembly: DoNotGenerate&lt;T&gt;]</c> leaves the member alone. A
    /// constructor parameter is left alone when it or the property or field of its name, ignoring case, is.
    /// </summary>
    private bool LeftAlone(ISymbol symbol, INamedTypeSymbol type)
    {
        if (HasDoNotGenerate(symbol))
        {
            return true;
        }

        if (symbol is IParameterSymbol parameter)
        {
            return _doNotGenerate.Any(entry => string.Equals(entry.Member, parameter.Name, StringComparison.OrdinalIgnoreCase) && Declares(entry.Type, type)) ||
                Members(type, settableOnly: false).Any(member => string.Equals(member.Name, parameter.Name, StringComparison.OrdinalIgnoreCase) && LeftAlone(member, type));
        }

        return _doNotGenerate.Any(entry => entry.Member == symbol.Name &&
            (SymbolEqualityComparer.Default.Equals(entry.Type, symbol.ContainingType) || SymbolEqualityComparer.Default.Equals(entry.Type, type)));
    }

    private static bool Declares(ITypeSymbol declaring, INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, declaring))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasDoNotGenerate(ISymbol symbol) =>
        symbol.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == DoNotGenerateAttribute);

    /// <summary>
    /// The accessible constructor with the most parameters. A tie goes to the one with more parameters that are not
    /// plain values, then to the first declared. A copy constructor and a constructor with a <c>ref</c> or
    /// <c>out</c> parameter are not counted. A copy constructor takes one parameter of the type that is not nullable,
    /// so <c>Employee(Employee? manager)</c> counts.
    /// </summary>
    private IMethodSymbol? Constructor(INamedTypeSymbol type)
    {
        IMethodSymbol? best = null;
        var bestScore = (-1, -1);
        foreach (var constructor in type.InstanceConstructors)
        {
            if (!_compilation.IsSymbolAccessibleWithin(constructor, _compilation.Assembly) ||
                constructor.Parameters.Any(parameter => parameter.RefKind is RefKind.Ref or RefKind.Out) ||
                IsCopy(constructor, type))
            {
                continue;
            }

            var score = (constructor.Parameters.Length,
                constructor.Parameters.Count(parameter => PlainValues.MethodOf(TypeNames.Underlying(parameter.Type)) is null));
            if (score.CompareTo(bestScore) > 0)
            {
                best = constructor;
                bestScore = score;
            }
        }

        return best;
    }

    private static bool IsCopy(IMethodSymbol constructor, INamedTypeSymbol type) =>
        constructor.Parameters.Length == 1 &&
        SymbolEqualityComparer.Default.Equals(constructor.Parameters[0].Type, type) &&
        !TypeNames.IsNullable(constructor.Parameters[0].Type);

    /// <summary>
    /// The public instance properties with a public <c>set</c> or <c>init</c>, and the public instance fields that
    /// are not read-only, of the type and its base types. A member that hides or overrides another is read once,
    /// from the most derived type. Base members come first. With <paramref name="settableOnly"/> false, every
    /// property and field.
    /// </summary>
    private static List<ISymbol> Members(INamedTypeSymbol type, bool settableOnly = true)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var levels = new List<List<ISymbol>>();
        for (var current = type; current is not null && current.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType); current = current.BaseType)
        {
            var level = new List<ISymbol>();
            foreach (var member in current.GetMembers())
            {
                if (member.IsStatic || member.IsImplicitlyDeclared || !seen.Add(member.Name))
                {
                    continue;
                }

                if (!settableOnly && member is IPropertySymbol or IFieldSymbol ||
                    member is IPropertySymbol { DeclaredAccessibility: Accessibility.Public, IsIndexer: false, ReturnsByRef: false, ReturnsByRefReadonly: false, SetMethod.DeclaredAccessibility: Accessibility.Public } or
                        IFieldSymbol { DeclaredAccessibility: Accessibility.Public, IsConst: false, IsReadOnly: false, IsFixedSizeBuffer: false })
                {
                    level.Add(member);
                }
            }

            levels.Add(level);
        }

        levels.Reverse();
        return levels.SelectMany(level => level).ToList();
    }

    /// <summary>
    /// The model of a member, or null when the plan does not fill it: an optional member whose value no plan can
    /// make or that <paramref name="leftAlone"/> marks, a <paramref name="needed"/> member whose value no plan can
    /// make and that is neither nullable nor a value type, or a member whose type the generated file cannot name. A
    /// needed member that is left alone gets <c>default</c>. Each member whose value no plan can make is added to
    /// <paramref name="gaps"/>, unless it is left alone and the plan can pass <c>default</c> or skip it.
    /// </summary>
    private PlanMember? Member(string name, MemberKind kind, ITypeSymbol type, bool isRequired, Placement placement, bool needed, ImmutableArray<AttributeData> attributes, bool leftAlone, List<PlanGap> gaps, Naming naming)
    {
        if (type.TypeKind == TypeKind.Dynamic || !TypeNames.CanName(type, _compilation))
        {
            if (needed || !leftAlone)
            {
                var reason = type.TypeKind == TypeKind.Dynamic ? "" : ", because the generated file cannot name it";
                gaps.Add(new PlanGap(name, type.ToDisplayString(), needed, GetsDefault: false, reason));
            }

            return null;
        }

        var shape = leftAlone ? null : Shape(type, attributes, naming);
        if (shape is null)
        {
            var getsDefault = needed && (leftAlone || TypeNames.IsNullable(type) || type.IsValueType);
            if (!leftAlone)
            {
                gaps.Add(new PlanGap(name, TypeNames.Name(type), needed, getsDefault, ""));
            }

            if (!getsDefault)
            {
                return null;
            }

            var typeName = TypeNames.Name(type);
            var isNullable = TypeNames.IsNullable(type);
            shape = new ValueShape(Fill.Default, typeName, isNullable && !type.IsValueType ? typeName + "?" : typeName, isNullable, type.IsValueType);
        }

        return new PlanMember(name, kind, isRequired, placement, needed, shape, AttributeWriter.Write(attributes, _compilation));
    }

    /// <summary>
    /// How a plan makes a value of <paramref name="type"/>, or null when no plan can: a plain draw, an enum, a
    /// planned type, or an array, list, set or dictionary of those. <paramref name="attributes"/> give the count of a
    /// collection, or the length of a string and the pattern of a plain value. <see cref="PatternGuesser"/> picks the
    /// pattern of a plain value from <paramref name="naming"/>, and an item or a dictionary value has the naming of
    /// the member that holds the collection.
    /// </summary>
    private ValueShape? Shape(ITypeSymbol type, ImmutableArray<AttributeData> attributes, Naming? naming)
    {
        if (type.TypeKind == TypeKind.Dynamic || !TypeNames.CanName(type, _compilation))
        {
            return null;
        }

        var underlying = TypeNames.Underlying(type);
        var isNullable = TypeNames.IsNullable(type);
        var typeName = TypeNames.Name(type);
        var shape = new ValueShape(Fill.Plain, typeName, isNullable && !type.IsValueType ? typeName + "?" : typeName, isNullable, type.IsValueType);

        if (PlainValues.MethodOf(underlying) is { } method)
        {
            var input = new GuessInput(
                naming?.Name ?? "",
                naming?.JsonName,
                naming?.TypeName ?? "",
                naming?.DeclaringTypeName,
                method,
                attributes.Select(attribute => attribute.AttributeClass?.ToDisplayString() ?? "").ToArray(),
                method == "String" ? Length(attributes) : null,
                Range(attributes));
            return PatternGuesser.Guess(shape with { Target = method }, input);
        }

        if (underlying is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
        {
            return shape with { Fill = Fill.Enum, Target = ReadEnum(enumType) };
        }

        if (Plannable(underlying) || Choosable(underlying))
        {
            Enqueue((INamedTypeSymbol)underlying);
            return shape with { Fill = Fill.Plan, Target = TypeNames.Name(underlying) };
        }

        if (Collection(underlying) is not { } collection)
        {
            return null;
        }

        var item = Shape(collection.Item, ImmutableArray<AttributeData>.Empty, naming);
        var key = collection.Key is null ? null : Shape(collection.Key, ImmutableArray<AttributeData>.Empty, naming: null);
        if (item is null || (collection.Key is not null && key is null))
        {
            return null;
        }

        var (min, max) = Count(attributes);
        return shape with
        {
            Fill = Fill.Collection,
            Collection = collection.Kind,
            Item = item,
            Key = key is null ? null : key with { IsNullable = false, DeclaredTypeName = key.TypeName },
            MinCount = min,
            MaxCount = max,
        };
    }

    private static (CollectionKind Kind, ITypeSymbol Item, ITypeSymbol? Key)? Collection(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol { IsSZArray: true } array)
        {
            return (CollectionKind.Array, array.ElementType, null);
        }

        if (type is not INamedTypeSymbol { IsGenericType: true } named)
        {
            return null;
        }

        return named.OriginalDefinition.ToDisplayString() switch
        {
            "System.Collections.Generic.List<T>" or
            "System.Collections.Generic.IList<T>" or
            "System.Collections.Generic.ICollection<T>" or
            "System.Collections.Generic.IEnumerable<T>" or
            "System.Collections.Generic.IReadOnlyList<T>" or
            "System.Collections.Generic.IReadOnlyCollection<T>" => (CollectionKind.List, named.TypeArguments[0], null),
            "System.Collections.Generic.HashSet<T>" or
            "System.Collections.Generic.ISet<T>" or
            "System.Collections.Generic.IReadOnlySet<T>" => (CollectionKind.Set, named.TypeArguments[0], null),
            "System.Collections.Generic.Dictionary<TKey, TValue>" or
            "System.Collections.Generic.IDictionary<TKey, TValue>" or
            "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>" => (CollectionKind.Dictionary, named.TypeArguments[1], named.TypeArguments[0]),
            _ => null,
        };
    }

    /// <summary>
    /// The count of a collection: 1 to 5 items, or what <c>[Length]</c>, <c>[MinLength]</c> and <c>[MaxLength]</c>
    /// give. A minimum alone keeps a maximum of 5 or the minimum, and a maximum alone a minimum of 1 or the maximum.
    /// </summary>
    private static (int Min, int Max) Count(ImmutableArray<AttributeData> attributes)
    {
        int? min = null;
        int? max = null;
        foreach (var attribute in attributes)
        {
            var arguments = attribute.ConstructorArguments.Select(argument => argument.Kind == TypedConstantKind.Array ? null : argument.Value).ToArray();
            switch (attribute.AttributeClass?.ToDisplayString())
            {
                case DataAnnotations + "LengthAttribute" when arguments.Length == 2 && arguments[0] is int least && arguments[1] is int most:
                    (min, max) = (least, most);
                    break;
                case DataAnnotations + "MinLengthAttribute" when arguments.Length == 1 && arguments[0] is int least:
                    min ??= least;
                    break;
                case DataAnnotations + "MaxLengthAttribute" when arguments.Length == 1 && arguments[0] is int most && most >= 0:
                    max ??= most;
                    break;
            }
        }

        var low = Math.Max(0, min ?? Math.Min(1, max ?? 1));
        return (low, Math.Max(low, max ?? Math.Max(5, low)));
    }

    /// <summary>
    /// The length of a string that <c>[StringLength]</c>, <c>[Length]</c>, <c>[MinLength]</c> and <c>[MaxLength]</c>
    /// give, or null when none does. A minimum alone has no maximum, and a maximum alone a minimum of 1 or the maximum.
    /// </summary>
    private static (int Min, int Max)? Length(ImmutableArray<AttributeData> attributes)
    {
        int? min = null;
        int? max = null;
        foreach (var attribute in attributes)
        {
            var arguments = attribute.ConstructorArguments.Select(argument => argument.Kind == TypedConstantKind.Array ? null : argument.Value).ToArray();
            switch (attribute.AttributeClass?.ToDisplayString())
            {
                case DataAnnotations + "StringLengthAttribute" when arguments.Length == 1 && arguments[0] is int most:
                    max = most;
                    foreach (var named in attribute.NamedArguments)
                    {
                        if (named is { Key: "MinimumLength", Value.Value: int least })
                        {
                            min = least;
                        }
                    }

                    break;
                case DataAnnotations + "LengthAttribute" when arguments.Length == 2 && arguments[0] is int least && arguments[1] is int most:
                    (min, max) = (least, most);
                    break;
                case DataAnnotations + "MinLengthAttribute" when arguments.Length == 1 && arguments[0] is int least:
                    min ??= least;
                    break;
                case DataAnnotations + "MaxLengthAttribute" when arguments.Length == 1 && arguments[0] is int most && most >= 0:
                    max ??= most;
                    break;
            }
        }

        if (min is null && max is null)
        {
            return null;
        }

        var high = Math.Max(0, max ?? int.MaxValue);
        return (Math.Min(Math.Max(0, min ?? 1), high), high);
    }

    /// <summary>The bounds of a <c>[Range]</c> of two whole or real numbers, or null.</summary>
    private static (decimal Min, decimal Max)? Range(ImmutableArray<AttributeData> attributes)
    {
        foreach (var attribute in attributes)
        {
            if (attribute.AttributeClass?.ToDisplayString() == DataAnnotations + "RangeAttribute" &&
                attribute.ConstructorArguments.Length == 2 &&
                Bound(attribute.ConstructorArguments[0].Value) is { } min &&
                Bound(attribute.ConstructorArguments[1].Value) is { } max &&
                min <= max)
            {
                return (min, max);
            }
        }

        return null;

        static decimal? Bound(object? value) => value switch
        {
            int number => number,
            double number when number is >= -7.9e28 and <= 7.9e28 => (decimal)number,
            _ => null,
        };
    }

    /// <summary>
    /// The name in the <c>[JsonPropertyName]</c> of <paramref name="symbol"/>, or for a constructor parameter of the
    /// property or field of its name, ignoring case. Null when there is none.
    /// </summary>
    private static string? JsonName(ISymbol symbol, INamedTypeSymbol type)
    {
        var symbols = symbol is IParameterSymbol
            ? new[] { symbol }.Concat(Members(type, settableOnly: false).Where(member => string.Equals(member.Name, symbol.Name, StringComparison.OrdinalIgnoreCase)))
            : new[] { symbol };
        return symbols.SelectMany(each => each.GetAttributes())
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == JsonPropertyNameAttribute)
            .Select(attribute => attribute.ConstructorArguments.FirstOrDefault().Value as string)
            .FirstOrDefault(name => !string.IsNullOrEmpty(name));
    }

    /// <summary>The key of the enum, after reading its distinct declared values and whether it has <c>[Flags]</c>.</summary>
    private string ReadEnum(INamedTypeSymbol type)
    {
        var key = TypeNames.Name(type);
        if (_enums.ContainsKey(key))
        {
            return key;
        }

        var values = new List<string>();
        var seen = new HashSet<object>();
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field is { HasConstantValue: true, ConstantValue: { } value } && seen.Add(value))
            {
                values.Add($"({key})({Literal(value)})");
            }
        }

        var isFlags = type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "System.FlagsAttribute");
        _enums[key] = new PlanEnum(key, isFlags, values.ToEquatable());
        return key;
    }

    private static string Literal(object value) => value switch
    {
        ulong number => SymbolDisplay.FormatPrimitive(number, quoteStrings: false, useHexadecimalNumbers: false) + "UL",
        long number => number.ToString(CultureInfo.InvariantCulture) + "L",
        uint number => number.ToString(CultureInfo.InvariantCulture) + "U",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };
}

/// <summary>The names that guessing reads for a member.</summary>
/// <param name="TypeName">The name of the planned type that holds the member.</param>
/// <param name="DeclaringTypeName">The name of the base type that declares an inherited member, or null.</param>
internal sealed record Naming(string Name, string? JsonName, string TypeName, string? DeclaringTypeName);
