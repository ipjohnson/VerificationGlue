using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Reads the type that a <c>Generate</c> call or <c>[GenerateType]</c> names, and each type its plan reaches, into
/// <see cref="PlanType"/> models. Each type is read as if every type it reaches gets a plan. <see cref="PlanMerger"/>
/// then removes the plans that cannot make a value.
/// </summary>
internal sealed class PlanReader
{
    private readonly Compilation _compilation;
    private readonly Dictionary<string, PlanType> _types = new(StringComparer.Ordinal);
    private readonly Queue<INamedTypeSymbol> _queue = new();

    private PlanReader(Compilation compilation) => _compilation = compilation;

    /// <summary>The plans that <paramref name="root"/> reaches, or null when <paramref name="root"/> is not a type that gets a plan.</summary>
    public static PlanSet? Read(ITypeSymbol root, Compilation compilation)
    {
        var reader = new PlanReader(compilation);
        if (!reader.Plannable(root))
        {
            return null;
        }

        var key = TypeNames.Name(root);
        reader.Enqueue((INamedTypeSymbol)root);
        while (reader._queue.Count > 0)
        {
            var type = reader._queue.Dequeue();
            reader._types[TypeNames.Name(type)] = reader.ReadType(type);
        }

        return new PlanSet(key, reader._types.Values.OrderBy(type => type.Key, StringComparer.Ordinal).ToEquatable());
    }

    /// <summary>
    /// True for a class or struct that the generated file can name and construct: not abstract, static, generic in
    /// an open way, a ref struct, or a type of a <c>System</c> or <c>Microsoft</c> namespace.
    /// </summary>
    public bool Plannable(ITypeSymbol type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct, IsAbstract: false, IsStatic: false, IsRefLikeType: false, IsAnonymousType: false, IsTupleType: false } named &&
        named.OriginalDefinition.SpecialType == SpecialType.None &&
        !named.IsUnboundGenericType &&
        !InFrameworkNamespace(named) &&
        TypeNames.CanName(named, _compilation);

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
        var key = TypeNames.Name(type);
        if (Constructor(type) is not { } constructor)
        {
            return new PlanType(key, type.IsValueType, Buildable: false, EquatableArray<PlanMember>.Empty);
        }

        var buildable = true;
        var members = new List<PlanMember>();
        foreach (var parameter in constructor.Parameters)
        {
            var member = Member(parameter.Name, MemberKind.ConstructorParameter, parameter.Type, isRequired: false, Placement.Constructor, needed: true, parameter.GetAttributes());
            buildable &= member is not null;
            if (member is not null)
            {
                members.Add(member);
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
            var member = Member(symbol.Name, kind, memberType, isRequired, placement, needed: mustSet, symbol.GetAttributes());
            if (member is not null && !SymbolEqualityComparer.Default.Equals(symbol.ContainingType, type) && TypeNames.CanName(symbol.ContainingType, _compilation))
            {
                member = member with { DeclaringTypeName = TypeNames.Name(symbol.ContainingType) };
            }

            if (member is not null)
            {
                members.Add(member);
            }
            else if (mustSet)
            {
                buildable = false;
            }
        }

        return new PlanType(key, type.IsValueType, buildable, members.ToEquatable());
    }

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
    /// from the most derived type. Base members come first.
    /// </summary>
    private static List<ISymbol> Members(INamedTypeSymbol type)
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

                if (member is IPropertySymbol { DeclaredAccessibility: Accessibility.Public, IsIndexer: false, ReturnsByRef: false, ReturnsByRefReadonly: false, SetMethod.DeclaredAccessibility: Accessibility.Public } or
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
    /// The model of a member, or null when the plan cannot fill it: a <paramref name="needed"/> member whose type has
    /// no plain draw, no plan, and is neither nullable nor a value type, or an optional member whose type has no plain
    /// draw and no plan, or a member whose type the generated file cannot name.
    /// </summary>
    private PlanMember? Member(string name, MemberKind kind, ITypeSymbol type, bool isRequired, Placement placement, bool needed, System.Collections.Immutable.ImmutableArray<AttributeData> attributes)
    {
        if (type.TypeKind == TypeKind.Dynamic || !TypeNames.CanName(type, _compilation))
        {
            return null;
        }

        var underlying = TypeNames.Underlying(type);
        var isNullable = TypeNames.IsNullable(type);
        Fill fill;
        string target;
        if (PlainValues.MethodOf(underlying) is { } method)
        {
            (fill, target) = (Fill.Plain, method);
        }
        else if (Plannable(underlying))
        {
            (fill, target) = (Fill.Plan, TypeNames.Name(underlying));
            Enqueue((INamedTypeSymbol)underlying);
        }
        else if (needed && (isNullable || type.IsValueType))
        {
            (fill, target) = (Fill.Default, "");
        }
        else
        {
            return null;
        }

        var typeName = TypeNames.Name(type);
        return new PlanMember(
            name,
            kind,
            typeName,
            isNullable && !type.IsValueType ? typeName + "?" : typeName,
            isNullable,
            isRequired,
            type.IsValueType,
            placement,
            needed,
            fill,
            target,
            AttributeWriter.Write(attributes, _compilation));
    }
}
