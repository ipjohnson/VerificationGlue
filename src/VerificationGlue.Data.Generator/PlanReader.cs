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
    private const string JsonConverterAttribute = "System.Text.Json.Serialization.JsonConverterAttribute";
    private const string JsonPropertyNameAttribute = "System.Text.Json.Serialization.JsonPropertyNameAttribute";

    /// <summary>The concrete types of each assembly that are not generic, so the implementations of a type are looked up once.</summary>
    private static readonly ConditionalWeakTable<IAssemblySymbol, INamedTypeSymbol[]> s_concreteTypes = new();

    private readonly Compilation _compilation;
    private readonly Dictionary<string, PlanType> _types = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PlanEnum> _enums = new(StringComparer.Ordinal);
    private readonly Queue<INamedTypeSymbol> _queue = new();
    private readonly Dictionary<ITypeSymbol, List<INamedTypeSymbol>> _generateAs = new(SymbolEqualityComparer.Default);
    private readonly List<(ITypeSymbol Type, string Member)> _doNotGenerate = [];
    private readonly ProviderSet _providers;

    private PlanReader(Compilation compilation)
    {
        _compilation = compilation;
        _providers = ProviderSet.For(compilation);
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

    /// <summary>
    /// The plans that <paramref name="root"/> reaches, or null when no plan can make a value of <paramref name="root"/>.
    /// With <paramref name="objectsOnly"/>, null also when <paramref name="root"/> would get a plan that makes a value
    /// of a collection, an enum or a plain type. A provider by type of <paramref name="root"/> gives a plan that calls it.
    /// </summary>
    public static PlanSet? Read(ITypeSymbol root, Compilation compilation, bool objectsOnly = false)
    {
        var reader = new PlanReader(compilation);
        var key = TypeNames.Name(root);
        var isObject = root is INamedTypeSymbol named && (reader.Plannable(named) || reader.Choosable(named));
        if ((isObject || !objectsOnly) && reader.Provided(root, name: null, Plain(root)) is { } provided)
        {
            reader.ValuePlan(key, root, provided);
        }
        else if (isObject)
        {
            reader.Enqueue((INamedTypeSymbol)root);
        }
        else if (!objectsOnly && reader.Shape(root, MemberFacts.None(root), naming: null) is { } value)
        {
            reader.ValuePlan(key, root, value);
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
    /// The plan of a <c>[Generate]</c> parameter and the plans it reaches, or null when no plan can make its value. The
    /// value is made as a member of the parameter's type and name would be, with the rules of its attributes. A
    /// non-empty <paramref name="as"/> picks the pattern of that name, such as <c>Email</c> or <c>PostalCode</c>, as an
    /// attribute that names a pattern does.
    /// </summary>
    public static PlanSet? ReadParameter(IParameterSymbol parameter, string key, string? @as, Compilation compilation)
    {
        var reader = new PlanReader(compilation);
        var type = parameter.Type;
        if (type.TypeKind == TypeKind.Dynamic || !TypeNames.CanName(type, compilation))
        {
            return null;
        }

        var attributes = parameter.GetAttributes();
        var facts = MemberFacts.Read(parameter.Name, type, attributes, []);
        var pattern = string.IsNullOrWhiteSpace(@as) ? null : PatternName(@as!);
        if (pattern is not null)
        {
            facts.Picks.Insert(0, (pattern, $"[Generate(As = \"{@as}\")]"));
        }

        if (reader.Shape(type, facts, new Naming(parameter.Name, null, "", null, parameter)) is not { } shape)
        {
            return null;
        }

        while (reader._queue.Count > 0)
        {
            var reached = reader._queue.Dequeue();
            reader._types[TypeNames.Name(reached)] = reader.ReadType(reached);
        }

        var missed = pattern is not null && shape.Pattern != pattern ? @as : null;
        var plan = new PlanParameter(key, parameter.Name, shape, AttributeWriter.Write(attributes, compilation), missed, Rules: facts.RulesWithBreaks().ToEquatable());
        return new PlanSet(
            "",
            reader._types.Values.OrderBy(each => each.Key, StringComparer.Ordinal).ToEquatable(),
            reader._enums.Values.OrderBy(each => each.Key, StringComparer.Ordinal).ToEquatable(),
            new[] { plan }.ToEquatable());
    }

    /// <summary>The key of a <c>[Generate]</c> parameter: the documentation ID of its method, <c>#</c> and its name.</summary>
    public static string ParameterKey(IParameterSymbol parameter) =>
        (parameter.ContainingSymbol.GetDocumentationCommentId() ?? parameter.ContainingSymbol.ToDisplayString()) + "#" + parameter.Name;

    /// <summary>The name of a pattern as <see cref="PatternGuesser"/> knows it, such as <c>postal-code</c> for <c>PostalCode</c>.</summary>
    internal static string PatternName(string name)
    {
        var text = new System.Text.StringBuilder();
        var trimmed = name.Trim();
        for (var i = 0; i < trimmed.Length; i++)
        {
            var character = trimmed[i];
            if (character is '_' or ' ')
            {
                character = '-';
            }

            if (char.IsUpper(character) && i > 0 && (char.IsLower(trimmed[i - 1]) || char.IsDigit(trimmed[i - 1])) && text[text.Length - 1] != '-')
            {
                text.Append('-');
            }

            text.Append(char.ToLowerInvariant(character));
        }

        return text.ToString();
    }

    private void ValuePlan(string key, ITypeSymbol root, ValueShape value)
    {
        // Plans<T> of a reference type is the same for T and T?, so the value is never null.
        if (!root.IsValueType)
        {
            value = value with { IsNullable = false, DeclaredTypeName = value.TypeName };
        }

        _types[key] = new PlanType(key, PlanKind.Value, root.IsValueType, Buildable: true, EquatableArray<PlanMember>.Empty, Value: value);
    }

    /// <summary>
    /// The value of a provider of <see cref="ProviderSet"/> that fills a value of <paramref name="type"/> named
    /// <paramref name="name"/>, or null when none does or a generator attribute on the type makes its values.
    /// </summary>
    private ValueShape? Provided(ITypeSymbol type, string? name, ValueShape shape)
    {
        if (_providers.Providers.Count == 0 ||
            type is INamedTypeSymbol named && Generators.Use(named.GetAttributes(), named, _compilation) is not null)
        {
            return null;
        }

        var (provider, tie) = _providers.Find(name, TypeNames.Name(type));
        return provider is null ? null
            : shape with { Fill = Fill.Provider, Target = provider.Expression, Pattern = "provider", Reason = $"{provider.Display}, {provider.Attribute}", Tie = tie };
    }

    private static ValueShape Plain(ITypeSymbol type)
    {
        var typeName = TypeNames.Name(type);
        var isNullable = TypeNames.IsNullable(type);
        return new ValueShape(Fill.Plain, typeName, isNullable && !type.IsValueType ? typeName + "?" : typeName, isNullable, type.IsValueType);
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

    /// <summary>
    /// The plan of a type. A generator attribute on the type makes each value, and the rest of the plan is what
    /// <c>Default&lt;T&gt;()</c> gives in it. A type with a generator gets a plan even when it has no default.
    /// </summary>
    private PlanType ReadType(INamedTypeSymbol type)
    {
        var plan = ReadDefault(type);
        if (Generators.Use(type.GetAttributes(), type, _compilation) is not { } generator)
        {
            return plan;
        }

        return plan.Buildable ? plan with { Generator = generator } : plan.WithoutDefault(generator);
    }

    private PlanType ReadDefault(INamedTypeSymbol type)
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
        var declared = new List<PlanRule>();
        var unread = new List<PlanRule>();
        var patternGaps = new List<PatternGap>();
        var guards = GuardClauses.Read(type, constructor, _compilation);
        var unreadCalls = new List<RuleCall>();
        var sources = new Dictionary<string, ExampleSource>(StringComparer.Ordinal);
        foreach (var parameter in constructor.Parameters)
        {
            // A positional record puts [property: Range] on the property, so the property of the same name adds its rules.
            var property = Members(type, settableOnly: false).FirstOrDefault(symbol => string.Equals(symbol.Name, parameter.Name, StringComparison.OrdinalIgnoreCase));
            var attributes = parameter.GetAttributes().Concat(property?.GetAttributes() ?? ImmutableArray<AttributeData>.Empty).ToList();
            var facts = MemberFacts.Read(parameter.Name, parameter.Type, attributes, Calls(type, parameter.Name, guards));
            unreadCalls.AddRange(facts.UnreadCalls);
            var naming = new Naming(parameter.Name, JsonName(parameter, type), type.Name, null, property);
            var generator = Generators.Use(attributes, parameter.Type, _compilation);
            var member = Member(parameter.Name, MemberKind.ConstructorParameter, parameter.Type, isRequired: false, Placement.Constructor, needed: true, parameter.GetAttributes(), LeftAlone(parameter, type), gaps, naming, facts, declared, unread, patternGaps, generator);
            buildable &= member is not null;
            if (member is not null)
            {
                var read = property is not null && Readable(property) ? property : null;
                member = read is null ? member : member with { PropertyName = read.Name };
                members.Add(new ShapeMember(member, parameter.Type, PlainOf(parameter.Type), read?.Name ?? "", facts.Fixed || Made(member)));
                sources[member.Name] = new ExampleSource(parameter.Type, property is null ? [parameter] : [parameter, property], attributes, facts);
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
            var naming = new Naming(symbol.Name, JsonName(symbol, type), type.Name, inherited, symbol);
            var facts = MemberFacts.Read(symbol.Name, memberType, symbol.GetAttributes(), Calls(type, symbol.Name, guards));
            unreadCalls.AddRange(facts.UnreadCalls);
            var generator = Generators.Use(symbol.GetAttributes(), memberType, _compilation);
            var member = Member(symbol.Name, kind, memberType, isRequired, placement, needed: mustSet, symbol.GetAttributes(), LeftAlone(symbol, type), gaps, naming, facts, declared, unread, patternGaps, generator);
            if (member is not null && !SymbolEqualityComparer.Default.Equals(symbol.ContainingType, type) && TypeNames.CanName(symbol.ContainingType, _compilation))
            {
                member = member with { DeclaringTypeName = TypeNames.Name(symbol.ContainingType) };
            }

            if (member is not null)
            {
                members.Add(new ShapeMember(member, memberType, PlainOf(memberType), Readable(symbol) ? symbol.Name : "", facts.Fixed || Made(member)));
                sources[member.Name] = new ExampleSource(memberType, [symbol], symbol.GetAttributes(), facts);
            }
            else if (mustSet)
            {
                buildable = false;
            }
        }

        var (mapped, mappedRules, mappedUnread) = EntityMappings.Apply(type, members, _compilation);
        var (shaped, inferred) = TypeShapes.Apply(type, mapped);
        unread.AddRange(FluentValidators.Unread(type, _compilation));
        unread.AddRange(mappedUnread);

        // An example could break an inferred rule, so a member that a shape draws, relates or names in a rule takes none.
        var shapedNames = new HashSet<string>(inferred.SelectMany(rule => rule.Members), StringComparer.Ordinal);
        var withExamples = shaped.Select((member, index) =>
            member.Generator is not null ? member with { Relation = null, Unique = false, MostlyNull = false }
            : member.Value.Fill == Fill.Provider ? member with { Value = members[index].Member.Value, Relation = null, Unique = false, MostlyNull = false }
            : member.Relation is null && (member.Value with { Reason = "" }) == (mapped[index].Member.Value with { Reason = "" }) && !shapedNames.Contains(member.Name) && sources.TryGetValue(member.Name, out var source)
                ? WithExamples(type, member, source)
                : member);
        // A generator or a provider makes its member's value, so a shape keeps no rule that names it.
        var generated = new HashSet<string>(shaped.Where(Made).Select(member => member.Name), StringComparer.Ordinal);
        inferred = inferred.Where(rule => !rule.Members.Any(generated.Contains)).ToList();
        // A guard that GuardClauses marks unread, or that MemberFacts cannot read, such as a comparison with another parameter, holds no rule.
        var guardCalls = guards.Select(guard => guard.Call).ToList();
        var drawsAgain = shaped.Count > 0 &&
            (!SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, _compilation.Assembly) ||
                guards.Any(guard => guard.Call.Unread is not null) ||
                unreadCalls.Any(call => guardCalls.Any(guard => ReferenceEquals(guard, call))));
        return new PlanType(key, PlanKind.Object, type.IsValueType, buildable, withExamples.ToEquatable(), Gaps: gaps.ToEquatable(), Rules: declared.Concat(mappedRules).Concat(inferred).ToEquatable(), Unread: unread.ToEquatable(), PatternGaps: patternGaps.ToEquatable(), DrawsAgain: drawsAgain, HasKey: EntityMappings.HasKey(type, _compilation));
    }

    /// <summary>
    /// The rules that the rules classes, the validators and the EF Core configurations of the compilation declare for a
    /// member of <paramref name="type"/>, and the rules of the guard clauses of the type that check it.
    /// </summary>
    private IEnumerable<RuleCall> Calls(INamedTypeSymbol type, string member, List<(string Member, RuleCall Call)> guards) =>
        RulesClasses.For(type, member, _compilation)
            .Concat(FluentValidators.For(type, member, _compilation))
            .Concat(EntityMappings.For(type, member, _compilation))
            .Concat(guards.Where(guard => string.Equals(guard.Member, member, StringComparison.OrdinalIgnoreCase)).Select(guard => guard.Call));

    /// <summary>
    /// The member with the examples the user wrote for it, from <see cref="Examples"/>, when the plan draws a plain
    /// value, a regular expression or a value the code gives it. A member of <c>[AllowedValues]</c> picks among those
    /// values already, and an enum or a <c>bool</c> takes no examples.
    /// </summary>
    private PlanMember WithExamples(INamedTypeSymbol type, PlanMember member, ExampleSource source)
    {
        var shape = member.Value;
        if (shape.Fill is not (Fill.Plain or Fill.OneOf or Fill.Regex) || shape.Pattern == "allowed-values" ||
            Examples.For(_compilation, type, member.Name, source.Type, source.Symbols, source.Attributes, source.Facts) is not { } found)
        {
            return member;
        }

        var count = found.Values.Count;
        var from = found.Sources.Count == 1 ? found.Sources[0] : string.Join(", ", found.Sources.Take(found.Sources.Count - 1)) + " and " + found.Sources[found.Sources.Count - 1];
        var mixed = $"mixed with {count.ToString(CultureInfo.InvariantCulture)} example{(count == 1 ? "" : "s")} from {from}";
        return member with { Value = shape with { Examples = found.Values.ToEquatable(), Reason = shape.Reason.Length == 0 ? mixed : $"{shape.Reason}, {mixed}" } };
    }

    /// <summary>True when a generator or a provider makes the member's value, so no shape draws or relates it.</summary>
    private static bool Made(PlanMember member) => member.Generator is not null || member.Value.Fill == Fill.Provider;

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

    /// <summary>The concrete types of <paramref name="assembly"/> that are not generic, and the types nested in them.</summary>
    internal static INamedTypeSymbol[] ConcreteTypes(IAssemblySymbol assembly) =>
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
    /// <paramref name="gaps"/>, unless it is left alone and the plan can pass <c>default</c> or skip it. The declared
    /// rules of a member the plan fills are added to <paramref name="rules"/>: those of <paramref name="facts"/>, and
    /// those of the JSON contract of its type. The rules of its validators that the generator does not read are added to
    /// <paramref name="unread"/>, and the regular expressions of a string member that the generator cannot draw to
    /// <paramref name="patternGaps"/>. A <paramref name="generator"/> makes the value of a member that no plan can
    /// make too, and a member that is left alone does not call it.
    /// </summary>
    private PlanMember? Member(string name, MemberKind kind, ITypeSymbol type, bool isRequired, Placement placement, bool needed, ImmutableArray<AttributeData> attributes, bool leftAlone, List<PlanGap> gaps, Naming naming, MemberFacts facts, List<PlanRule> rules, List<PlanRule> unread, List<PatternGap> patternGaps, GeneratorUse? generator)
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

        var shape = leftAlone ? null : Shape(type, facts, naming);
        if (shape is null && generator is not null && !leftAlone)
        {
            generator = generator with { HasDefault = false };
            shape = DefaultOf(type);
        }
        else if (shape is null)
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

            shape = DefaultOf(type);
        }

        if (shape.Fill != Fill.Default)
        {
            rules.AddRange(facts.RulesWithBreaks());
            rules.AddRange(JsonRules(name, type, naming.Symbol));
            unread.AddRange(facts.Unread);
            if (TypeNames.Underlying(type).SpecialType == SpecialType.System_String && shape.Fill != Fill.Provider)
            {
                patternGaps.AddRange(facts.UnreadPatterns.Select(pattern => new PatternGap(name, pattern, "names no [GeneratedRegex] member or constant pattern that the generator can read")));
                patternGaps.AddRange((facts.Automaton()?.Unsupported ?? []).Select(each => new PatternGap(name, each.Pattern.Pattern, each.Reason)));
            }
        }

        return new PlanMember(name, kind, isRequired, placement, needed, shape, AttributeWriter.Write(attributes, _compilation), NotNull: facts.NotNull && shape.IsNullable, Generator: leftAlone ? null : generator);
    }

    private static ValueShape DefaultOf(ITypeSymbol type)
    {
        var typeName = TypeNames.Name(type);
        var isNullable = TypeNames.IsNullable(type);
        return new ValueShape(Fill.Default, typeName, isNullable && !type.IsValueType ? typeName + "?" : typeName, isNullable, type.IsValueType);
    }

    /// <summary>
    /// The rules that the JSON contract of the member's type declares: a type whose <c>[JsonDerivedType]</c> attributes
    /// list the types it can be, and an enum that <c>JsonStringEnumConverter</c> writes by name, on the enum, on the
    /// member or in the options of a <c>JsonSerializerContext</c> of the compilation.
    /// </summary>
    private IEnumerable<PlanRule> JsonRules(string name, ITypeSymbol type, ISymbol? symbol)
    {
        if (TypeNames.Underlying(type) is not INamedTypeSymbol underlying)
        {
            yield break;
        }

        if (underlying.TypeKind == TypeKind.Enum)
        {
            var converters = (symbol?.GetAttributes() ?? ImmutableArray<AttributeData>.Empty).Concat(underlying.GetAttributes())
                .Where(attribute => attribute.AttributeClass?.ToDisplayString() == JsonConverterAttribute)
                .Select(attribute => attribute.ConstructorArguments.FirstOrDefault().Value as INamedTypeSymbol);
            if (converters.Any(JsonContracts.IsStringEnumConverter) || JsonContracts.UsesStringEnums(_compilation))
            {
                var rule = PlanRule.Declared("JsonStringEnum", "JsonStringEnumConverter", $"{name} is a declared member of {underlying.Name}, written by its name", name);
                yield return MemberFacts.Undefined(underlying) is { } undefined ? rule with { Break = RuleBreak.Value(undefined) } : rule;
            }

            yield break;
        }

        if (!_generateAs.ContainsKey(underlying) && Choosable(underlying))
        {
            var derived = underlying.GetAttributes()
                .Where(attribute => attribute.AttributeClass?.ToDisplayString() == JsonDerivedTypeAttribute)
                .Select(attribute => attribute.ConstructorArguments.FirstOrDefault().Value as INamedTypeSymbol)
                .Where(each => each is not null && Plannable(each) && Derives(each, underlying))
                .Select(each => each!.Name)
                .Distinct()
                .ToList();
            if (derived.Count > 0)
            {
                var list = derived.Count == 1 ? derived[0] : string.Join(", ", derived.Take(derived.Count - 1)) + " or " + derived[derived.Count - 1];
                yield return PlanRule.Declared("JsonDerivedType", "[JsonDerivedType]", $"{name} is {(derived.Count == 1 ? "" : "one of ")}{list}", name, derived.ToArray());
            }
        }
    }

    /// <summary>
    /// How a plan makes a value of <paramref name="type"/>, or null when no plan can: a plain draw, an enum, a
    /// planned type, or an array, list, set or dictionary of those. <paramref name="facts"/> give the count of a
    /// collection, or the draw of a plain value. An item or a dictionary value has the naming of the member that holds
    /// the collection and no facts.
    /// </summary>
    private ValueShape? Shape(ITypeSymbol type, MemberFacts facts, Naming? naming)
    {
        if (type.TypeKind == TypeKind.Dynamic || !TypeNames.CanName(type, _compilation))
        {
            return null;
        }

        var underlying = TypeNames.Underlying(type);
        var shape = Plain(type);
        if (Provided(type, naming?.Name, shape) is { } provided)
        {
            return provided;
        }

        if (PlainValues.MethodOf(underlying) is { } method)
        {
            return Plain(shape with { Target = method }, method, facts, naming);
        }

        if (underlying is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
        {
            return facts.Allowed() is { Count: > 0 } allowed
                ? shape with { Fill = Fill.OneOf, Choices = allowed.ToEquatable(), Pattern = "allowed-values", Reason = Source(facts, "AllowedValues") }
                : shape with { Fill = Fill.Enum, Target = ReadEnum(enumType), Denied = facts.Denied().ToEquatable() };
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

        var item = Shape(collection.Item, MemberFacts.None(collection.Item), naming);
        var key = collection.Key is null ? null : Shape(collection.Key, MemberFacts.None(collection.Key), naming: null);
        if (item is null || (collection.Key is not null && key is null))
        {
            return null;
        }

        var (min, max) = facts.Count();
        return shape with
        {
            Fill = Fill.Collection,
            Collection = collection.Kind,
            Item = item,
            Key = key is null ? null : key with { IsNullable = false, DeclaredTypeName = key.TypeName },
            MinCount = min,
            MaxCount = max,
            LeastCount = facts.LeastCount(),
            Unique = facts.Unique && collection.Kind is CollectionKind.List or CollectionKind.Array,
        };
    }

    /// <summary>
    /// The draw of a plain value: one of the values of <c>[AllowedValues]</c>; a date or time inside its
    /// <c>[Range]</c>; one of the values that the code of the compilation gives a string member, from
    /// <see cref="KnownValues"/>; or else the pattern that <see cref="PatternGuesser"/> picks. A string whose draw does not
    /// fit its length by itself gets <see cref="ValueShape.Fit"/>, and the values of <c>[DeniedValues]</c> are drawn again.
    /// </summary>
    private ValueShape Plain(ValueShape shape, string method, MemberFacts facts, Naming? naming)
    {
        if (facts.Allowed() is { Count: > 0 } allowed)
        {
            return shape with { Fill = Fill.OneOf, Choices = allowed.ToEquatable(), Pattern = "allowed-values", Reason = Source(facts, "AllowedValues") };
        }

        var length = method == "String" ? facts.Length() : null;
        var denied = facts.Denied();
        ValueShape drawn;
        if (facts.Ticks() is { } ticks)
        {
            var rule = facts.Rules.Last(each => each.Rule == "Range");
            drawn = shape with
            {
                Target = "Between_" + method,
                Arguments = $", {ticks.Min.ToString(CultureInfo.InvariantCulture)}L, {ticks.Max.ToString(CultureInfo.InvariantCulture)}L",
                Pattern = "range",
                Reason = $"{Source(rule)} {rule.Text.Substring(rule.Text.IndexOf(" is ", StringComparison.Ordinal) + 4)}",
            };
        }
        else if (method == "String" && facts.Automaton() is { Code: { } automaton })
        {
            var least = Math.Max(length?.Min ?? 0, facts.Rules.Any(rule => rule.Rule == "Required") ? 1 : 0);
            var most = Math.Max(least, length?.Max ?? int.MaxValue);
            drawn = shape with
            {
                Fill = Fill.Regex,
                Target = "",
                Automaton = automaton,
                Arguments = $", {least.ToString(CultureInfo.InvariantCulture)}, {most.ToString(CultureInfo.InvariantCulture)}",
                Pattern = "regex",
                Reason = string.Join(" and ", facts.Patterns.Select(pattern => pattern.From).Distinct().Select(from => from.StartsWith("[", StringComparison.Ordinal) ? "attribute " + from : from)),
            };
            return denied.Count == 0 ? drawn : drawn with { Denied = denied.ToEquatable() };
        }
        else if (method == "String" && facts.Picks.Count == 0 && facts.Patterns.Count == 0 && facts.UnreadPatterns.Count == 0 && naming is not null &&
                 KnownValues.For(_compilation, naming, length, denied) is { } known)
        {
            return shape with { Fill = Fill.OneOf, Choices = known.Values.ToEquatable(), Pattern = "known-values", Reason = known.Reason };
        }
        else
        {
            var input = new GuessInput(
                naming?.Name ?? "",
                naming?.JsonName,
                naming?.TypeName ?? "",
                naming?.DeclaringTypeName,
                method,
                facts.Picks,
                length,
                facts.Range(),
                facts.RangeSource() ?? "attribute [Range]",
                facts.Multiple,
                facts.Extensions);
            drawn = PatternGuesser.Guess(shape with { Target = method }, input);
        }

        if (length is { } fit && drawn.Target is not ("Words" or "Title" or "Sentences" or "Base64"))
        {
            drawn = drawn with { Fit = fit };
        }

        if (method == "String" && drawn.Fill == Fill.Plain)
        {
            drawn = drawn with { Text = (Math.Max(length?.Min ?? 0, facts.NotBlank ? 1 : 0), length?.Max ?? int.MaxValue) };
        }

        return denied.Count == 0 ? drawn : drawn with { Denied = denied.ToEquatable() };
    }

    /// <summary>What gives the last rule named <paramref name="rule"/> of <paramref name="facts"/>, as a reason says it.</summary>
    private static string Source(MemberFacts facts, string rule) => Source(facts.Rules.Last(each => each.Rule == rule));

    private static string Source(PlanRule rule) => rule.From.StartsWith("[", StringComparison.Ordinal) ? "attribute " + rule.From : rule.From;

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

/// <summary>What <see cref="Examples"/> reads for a member: its type, its symbols, its attributes and its declared rules.</summary>
internal sealed record ExampleSource(ITypeSymbol Type, ISymbol[] Symbols, IReadOnlyList<AttributeData> Attributes, MemberFacts Facts);

/// <summary>The names that guessing reads for a member.</summary>
/// <param name="TypeName">The name of the planned type that holds the member.</param>
/// <param name="DeclaringTypeName">The name of the base type that declares an inherited member, or null.</param>
/// <param name="Symbol">The property or field of the member, or of a constructor parameter's name, or null.</param>
internal sealed record Naming(string Name, string? JsonName, string TypeName, string? DeclaringTypeName, ISymbol? Symbol = null);
