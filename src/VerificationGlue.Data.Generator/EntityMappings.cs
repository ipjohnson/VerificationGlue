using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Data.Generator;

/// <summary>A key or a unique index of an entity.</summary>
/// <param name="Rule"><c>Key</c> for a primary key, or <c>Unique</c> for a unique index or an alternate key.</param>
/// <param name="From">What gives it, such as <c>[Index]</c> or <c>CustomerConfiguration.HasIndex</c>.</param>
/// <param name="Members">Its members, in the order the mapping names them.</param>
internal sealed record EntityKey(string Rule, string From, IReadOnlyList<string> Members);

/// <summary>A foreign key of a dependent entity.</summary>
/// <param name="Members">The foreign key members that the mapping names, or none when the convention of EF Core gives the member.</param>
/// <param name="Navigation">The navigation of the dependent to the principal, or null.</param>
/// <param name="PrincipalKey">The member of the principal that the key points at, or null for the principal's key.</param>
/// <param name="Required">True when the mapping says the relationship is required.</param>
internal sealed record EntityForeignKey(IReadOnlyList<string> Members, string? Navigation, INamedTypeSymbol Principal, string? PrincipalKey, bool Required, string From);

/// <summary>
/// Reads the EF Core mappings of an entity, by name with no package reference: <c>[Key]</c>, <c>[ForeignKey]</c>,
/// <c>[PrimaryKey]</c> and <c>[Index(IsUnique = true)]</c> on the type and its base types, and the calls of the
/// <c>Configure</c> method of each <c>IEntityTypeConfiguration&lt;T&gt;</c> of the compilation whose receiver is its
/// builder, such as <c>builder.Property(x => x.Name).HasMaxLength(50)</c> or
/// <c>builder.HasIndex(x => x.Email).IsUnique()</c>. <see cref="Apply"/> makes the members of a key or a unique
/// index unique in a test, and a foreign key the key of its navigation or of the principal above it. A configuration
/// of a referenced assembly has no body to read.
/// </summary>
internal static class EntityMappings
{
    private const string EntityFramework = "Microsoft.EntityFrameworkCore";
    private const string DataAnnotations = "System.ComponentModel.DataAnnotations";
    private const string Schema = "System.ComponentModel.DataAnnotations.Schema";

    private static readonly ConditionalWeakTable<Compilation, Mappings> s_mappings = new();

    private sealed class Mappings
    {
        public Dictionary<ITypeSymbol, List<(string Member, RuleCall Call)>> Calls { get; } = new(SymbolEqualityComparer.Default);

        public Dictionary<ITypeSymbol, List<EntityKey>> Keys { get; } = new(SymbolEqualityComparer.Default);

        public Dictionary<ITypeSymbol, List<EntityForeignKey>> ForeignKeys { get; } = new(SymbolEqualityComparer.Default);
    }

    /// <summary>The <c>Property</c> calls that the configurations of the compilation make for the member <paramref name="member"/> of <paramref name="type"/> or a base type of it, matched ignoring case.</summary>
    public static IEnumerable<RuleCall> For(INamedTypeSymbol type, string member, Compilation compilation)
    {
        var mappings = s_mappings.GetValue(compilation, Read);
        for (var current = type; current is not null && mappings.Calls.Count > 0; current = current.BaseType)
        {
            if (mappings.Calls.TryGetValue(current, out var calls))
            {
                foreach (var (name, call) in calls)
                {
                    if (string.Equals(name, member, StringComparison.OrdinalIgnoreCase))
                    {
                        yield return call;
                    }
                }
            }
        }
    }

    /// <summary>
    /// The members of <paramref name="type"/> with its foreign keys related and the member of each key and unique
    /// index marked unique, the declared rules that gives, and the mappings the plan cannot keep, each with the reason.
    /// A key or an index of several members marks its first member in the mapping's order that no foreign key sets,
    /// so the combination does not repeat either.
    /// </summary>
    public static (List<ShapeMember> Members, List<PlanRule> Rules, List<PlanRule> Unread) Apply(INamedTypeSymbol type, IReadOnlyList<ShapeMember> facts, Compilation compilation)
    {
        var members = facts.ToList();
        var rules = new List<PlanRule>();
        var unread = new List<PlanRule>();
        var foreignKeys = ForeignKeys(type, compilation);
        var keys = Keys(type, compilation);
        if (foreignKeys.Count == 0 && keys.Count == 0)
        {
            return (members, rules, unread);
        }

        int Find(string? name) => name is null ? -1 : members.FindIndex(member => string.Equals(member.Member.Name, name, StringComparison.OrdinalIgnoreCase));

        foreach (var foreignKey in foreignKeys)
        {
            if ((foreignKey.PrincipalKey ?? KeyOf(foreignKey.Principal, compilation)) is not { } keyName ||
                Readable(foreignKey.Principal).FirstOrDefault(each => string.Equals(each.Name, keyName, StringComparison.OrdinalIgnoreCase)) is not { Name: not null } key)
            {
                continue;
            }

            if (foreignKey.Members.Count > 1)
            {
                unread.Add(new PlanRule("ForeignKey", foreignKey.From, $"{And(foreignKey.Members)}: a foreign key of more than one member is not read", foreignKey.Members.ToEquatable(), Inferred: false));
                continue;
            }

            var target = Find(foreignKey.Members.Count == 1 ? foreignKey.Members[0] : Convention(foreignKey, key.Name, Find));
            if (target < 0 || members[target].Member is { Relation: not null } or { Value.Fill: Fill.Collection or Fill.Default } || !foreignKey.Principal.IsReferenceType)
            {
                continue;
            }

            var name = members[target].Member.Name;
            var principal = foreignKey.Principal.Name;
            if (!SymbolEqualityComparer.Default.Equals(TypeNames.Underlying(members[target].Type), TypeNames.Underlying(key.Type)))
            {
                unread.Add(new PlanRule("ForeignKey", foreignKey.From, $"{name}: {members[target].Type.ToDisplayString()} is not the type of {principal}.{key.Name}, {key.Type.ToDisplayString()}", new[] { name }.ToEquatable(), Inferred: false));
                continue;
            }

            var navigation = Find(foreignKey.Navigation);
            if (navigation >= 0 && members[navigation].Member.Value.Fill is not (Fill.Plan or Fill.HandPlan))
            {
                continue;
            }

            if (navigation >= 0)
            {
                var source = members[navigation].Member;
                if (!CanRead(members, target, navigation))
                {
                    unread.Add(new PlanRule("ForeignKey", foreignKey.From, $"{name}: the plan makes it before it can read {source.Name}", new[] { name, source.Name }.ToEquatable(), Inferred: false));
                    continue;
                }

                var required = foreignKey.Required || !TypeNames.IsNullable(members[target].Type);
                Relate(members, target, new Relation(RelationKind.ForeignKey, source.Name, members[navigation].Read, Selector: key.Name, TypeName: TypeNames.Name(foreignKey.Principal)), $", foreign key, the {key.Name} of {source.Name}");
                if (required && source.Value.IsNullable)
                {
                    members[navigation] = members[navigation] with { Member = source with { NotNull = true } };
                }

                var text = $"{name} is the {key.Name} of {source.Name}" + (required ? $", and {source.Name} is never null" : "");
                rules.Add(new PlanRule("ForeignKey", foreignKey.From, text, new[] { name, source.Name }.ToEquatable(), Inferred: false, new[] { principal, key.Name }.ToEquatable()));
            }
            else
            {
                Relate(members, target, new Relation(RelationKind.ForeignKey, "", "", Selector: key.Name, TypeName: TypeNames.Name(foreignKey.Principal)), $", foreign key, the {key.Name} of the {principal} above it");
                var text = $"{name} is the {key.Name} of the {principal} above it, or its own draw when there is none";
                rules.Add(new PlanRule("ForeignKey", foreignKey.From, text, new[] { name }.ToEquatable(), Inferred: false, new[] { principal, key.Name }.ToEquatable()));
            }
        }

        foreach (var entityKey in keys)
        {
            var indexes = entityKey.Members.Select(Find).ToList();
            if (indexes.Count == 0 || indexes.Any(index => index < 0))
            {
                continue;
            }

            var names = indexes.Select(index => members[index].Member.Name).ToList();
            var pick = indexes.Where(index => members[index].Member is { Relation: null, Value.Fill: not (Fill.Collection or Fill.Default) }).DefaultIfEmpty(-1).First();
            if (pick < 0)
            {
                var reason = names.Count == 1 ? "a foreign key sets it, so the plan does not keep it from repeating" : "a foreign key sets each member, so the plan does not keep the combination from repeating";
                unread.Add(new PlanRule(entityKey.Rule, entityKey.From, $"{And(names)}: {reason}", names.ToEquatable(), Inferred: false));
                continue;
            }

            members[pick] = members[pick] with { Member = members[pick].Member with { Unique = true } };
            var text = names.Count == 1 ? $"{names[0]} does not repeat in a test" : $"{And(names)} together do not repeat in a test, because {members[pick].Member.Name} does not";
            var rule = new PlanRule(entityKey.Rule, entityKey.From, text, names.ToEquatable(), Inferred: false);
            rules.Add(names.Count == 1 ? rule with { Break = new RuleBreak(BreakKind.Repeat) } : rule);
        }

        return (members, rules, unread);
    }

    private static void Relate(List<ShapeMember> members, int target, Relation relation, string note)
    {
        var member = members[target].Member;
        members[target] = members[target] with
        {
            Member = member with { Relation = relation, Value = member.Value with { Reason = member.Value.Reason + note } },
            Fixed = true,
        };
    }

    /// <summary>True when the plan can read the source when it makes the target, as <see cref="TypeShapes"/> decides it.</summary>
    private static bool CanRead(List<ShapeMember> members, int target, int source) =>
        members[target].Member.Placement == Placement.Settable ? members[source].Read.Length > 0 : members[source].Member.Placement != Placement.Settable;

    /// <summary>
    /// The foreign key member that the convention of EF Core gives: the navigation's name and the principal key's
    /// name, the navigation's name and <c>Id</c>, the principal's name and its key's name, or the principal's name and <c>Id</c>.
    /// </summary>
    private static string? Convention(EntityForeignKey foreignKey, string key, Func<string?, int> find)
    {
        var names = new List<string>();
        foreach (var stem in new[] { foreignKey.Navigation, foreignKey.Principal.Name }.OfType<string>())
        {
            names.Add(key.StartsWith(stem, StringComparison.OrdinalIgnoreCase) ? key : stem + key);
            names.Add(stem + "Id");
        }

        return names.FirstOrDefault(name => find(name) >= 0);
    }

    /// <summary>True when <paramref name="type"/> has a key: a declared key, or by the convention of EF Core a member named <c>Id</c> or the type's name and <c>Id</c>.</summary>
    public static bool HasKey(INamedTypeSymbol type, Compilation compilation) =>
        Keys(type, compilation).Any(key => key.Rule == "Key") || KeyOf(type, compilation) is not null;

    /// <summary>The key of <paramref name="type"/> when it has one member: a declared key, or by the convention of EF Core a member named <c>Id</c> or the type's name and <c>Id</c>.</summary>
    private static string? KeyOf(INamedTypeSymbol type, Compilation compilation)
    {
        var declared = Keys(type, compilation).FirstOrDefault(key => key.Rule == "Key");
        if (declared is not null)
        {
            return declared.Members.Count == 1 ? declared.Members[0] : null;
        }

        return Readable(type).Select(each => each.Name)
            .FirstOrDefault(name => string.Equals(name, "Id", StringComparison.OrdinalIgnoreCase) || string.Equals(name, type.Name + "Id", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The keys and unique indexes of <paramref name="type"/>: those of the configurations of it and its base types,
    /// then the <c>[Key]</c> members as one key, <c>[PrimaryKey]</c>, and <c>[Index]</c> with <c>IsUnique = true</c>.
    /// A key of the same kind and members as one before it is left out.
    /// </summary>
    private static List<EntityKey> Keys(INamedTypeSymbol type, Compilation compilation)
    {
        var mappings = s_mappings.GetValue(compilation, Read);
        var keys = new List<EntityKey>();
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (mappings.Keys.TryGetValue(current, out var configured))
            {
                keys.AddRange(configured);
            }
        }

        var keyed = Members(type).Where(member => member.GetAttributes().Any(attribute => Name(attribute) == (DataAnnotations, "KeyAttribute"))).Select(member => member.Name).ToList();
        if (keyed.Count > 0)
        {
            keys.Add(new EntityKey("Key", "[Key]", keyed));
        }

        var indexes = new List<EntityKey>();
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var attribute in current.GetAttributes())
            {
                var (ns, name) = Name(attribute);
                if (ns != EntityFramework || name is not ("PrimaryKeyAttribute" or "IndexAttribute"))
                {
                    continue;
                }

                var names = attribute.ConstructorArguments
                    .SelectMany(argument => argument.Kind == TypedConstantKind.Array ? argument.Values : [argument])
                    .Select(argument => argument.Value as string)
                    .ToList();
                if (names.Count == 0 || names.Any(each => each is null))
                {
                    continue;
                }

                if (name == "PrimaryKeyAttribute")
                {
                    keys.Add(new EntityKey("Key", "[PrimaryKey]", names.OfType<string>().ToList()));
                }
                else if (attribute.NamedArguments.Any(pair => pair.Key == "IsUnique" && pair.Value.Value is true))
                {
                    indexes.Add(new EntityKey("Unique", "[Index]", names.OfType<string>().ToList()));
                }
            }
        }

        keys.AddRange(indexes);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return keys.Where(key => seen.Add(key.Rule + ":" + string.Join(",", key.Members))).ToList();
    }

    /// <summary>
    /// The foreign keys of <paramref name="type"/> as a dependent: those that the configurations of it, of its base types
    /// and of its principals give, then each <c>[ForeignKey]</c> on a member of it. On a foreign key it names the
    /// navigation, and on a navigation the foreign key.
    /// </summary>
    private static List<EntityForeignKey> ForeignKeys(INamedTypeSymbol type, Compilation compilation)
    {
        var mappings = s_mappings.GetValue(compilation, Read);
        var foreignKeys = new List<EntityForeignKey>();
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (mappings.ForeignKeys.TryGetValue(current, out var configured))
            {
                foreignKeys.AddRange(configured);
            }
        }

        var members = Members(type).ToList();
        foreach (var member in members)
        {
            var attribute = member.GetAttributes().FirstOrDefault(each => Name(each) == (Schema, "ForeignKeyAttribute"));
            if (attribute?.ConstructorArguments.FirstOrDefault().Value is not string named)
            {
                continue;
            }

            var memberType = TypeNames.Underlying(TypeOf(member));
            if (PlainValues.MethodOf(memberType) is not null || memberType.TypeKind == TypeKind.Enum)
            {
                var navigation = members.FirstOrDefault(each => each.Name == named);
                if (navigation is not null && TypeNames.Underlying(TypeOf(navigation)) is INamedTypeSymbol { TypeKind: TypeKind.Class } principal)
                {
                    foreignKeys.Add(new EntityForeignKey([member.Name], navigation.Name, principal, null, false, "[ForeignKey]"));
                }
            }
            else if (memberType is INamedTypeSymbol { TypeKind: TypeKind.Class } principal && ItemType(memberType) is null)
            {
                var names = named.Split(',').Select(each => each.Trim()).Where(each => each.Length > 0).ToList();
                foreignKeys.Add(new EntityForeignKey(names, member.Name, principal, null, false, "[ForeignKey]"));
            }
        }

        return foreignKeys;
    }

    private static Mappings Read(Compilation compilation)
    {
        var mappings = new Mappings();
        if (compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.IEntityTypeConfiguration`1") is null)
        {
            return mappings;
        }

        foreach (var type in PlanReader.ConcreteTypes(compilation.Assembly))
        {
            foreach (var configuration in type.AllInterfaces.Where(each => each is { Name: "IEntityTypeConfiguration", Arity: 1 } && each.ContainingNamespace?.ToDisplayString() == EntityFramework))
            {
                if (configuration.TypeArguments[0] is not INamedTypeSymbol entity)
                {
                    continue;
                }

                foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
                {
                    if (method is not { IsStatic: false, Parameters.Length: 1 } ||
                        !(method.Name == "Configure" || method.Name.EndsWith(".Configure", StringComparison.Ordinal)) ||
                        method.Parameters[0].Type is not INamedTypeSymbol { Name: "EntityTypeBuilder", Arity: 1 } builder ||
                        !SymbolEqualityComparer.Default.Equals(builder.TypeArguments[0], entity))
                    {
                        continue;
                    }

                    foreach (var reference in method.DeclaringSyntaxReferences)
                    {
                        if (reference.GetSyntax() is MethodDeclarationSyntax syntax && ((SyntaxNode?)syntax.Body ?? syntax.ExpressionBody) is { } body)
                        {
                            ReadBody(body, method.Parameters[0].Name, entity, type.Name, compilation.GetSemanticModel(syntax.SyntaxTree), mappings);
                        }
                    }
                }
            }
        }

        return mappings;
    }

    /// <summary>Reads each chain of calls in <paramref name="body"/> whose receiver is the builder parameter.</summary>
    private static void ReadBody(SyntaxNode body, string builder, INamedTypeSymbol entity, string className, SemanticModel model, Mappings mappings)
    {
        foreach (var invocation in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax } outer && outer.Expression == invocation)
            {
                continue;
            }

            var chain = new List<(string Name, InvocationExpressionSyntax Call)>();
            ExpressionSyntax current = invocation;
            while (current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call)
            {
                chain.Add((access.Name.Identifier.ValueText, call));
                current = access.Expression;
            }

            if (current is not IdentifierNameSyntax receiver || receiver.Identifier.ValueText != builder || chain.Count == 0)
            {
                continue;
            }

            chain.Reverse();
            ReadChain(chain, entity, className, model, mappings);
        }
    }

    private static void ReadChain(List<(string Name, InvocationExpressionSyntax Call)> chain, INamedTypeSymbol entity, string className, SemanticModel model, Mappings mappings)
    {
        var (start, first) = chain[0];
        switch (start)
        {
            case "Property" when One(MemberNames(first, model)) is { } member:
                foreach (var (name, call) in chain.Skip(1))
                {
                    if (name is "HasMaxLength" or "IsRequired")
                    {
                        var arguments = call.ArgumentList.Arguments.Select(argument => argument.Expression).ToList();
                        var constants = arguments.SelectMany(argument => RulesClasses.Constants(argument, model)).ToArray();
                        Add(mappings.Calls, entity, (member, new RuleCall(name, $"{className}.{name}", constants, arguments.Select(argument => argument.ToString()).ToArray(), Entity: true)));
                    }
                }

                break;
            case "HasKey" when MemberNames(first, model) is { Count: > 0 } names:
                Add(mappings.Keys, entity, new EntityKey("Key", $"{className}.HasKey", names));
                break;
            case "HasAlternateKey" when MemberNames(first, model) is { Count: > 0 } names:
                Add(mappings.Keys, entity, new EntityKey("Unique", $"{className}.HasAlternateKey", names));
                break;
            case "HasIndex" when MemberNames(first, model) is { Count: > 0 } names && chain.Skip(1).Any(each => each.Name == "IsUnique" && IsTrue(each.Call, model)):
                Add(mappings.Keys, entity, new EntityKey("Unique", $"{className}.HasIndex", names));
                break;
            case "HasOne" or "HasMany":
                Relationship(chain, entity, className, model, mappings);
                break;
        }
    }

    /// <summary>
    /// A relationship: <c>HasOne</c> or <c>HasMany</c>, then <c>WithOne</c> or <c>WithMany</c>, then
    /// <c>HasForeignKey</c>, <c>HasPrincipalKey</c> and <c>IsRequired</c>. The foreign key belongs to the side
    /// that <c>HasOne(...).WithMany</c> starts from, the other side of <c>HasMany(...).WithOne</c>, or the type
    /// that <c>HasForeignKey</c> names for <c>HasOne(...).WithOne</c>. A relationship of many to many has none.
    /// </summary>
    private static void Relationship(List<(string Name, InvocationExpressionSyntax Call)> chain, INamedTypeSymbol entity, string className, SemanticModel model, Mappings mappings)
    {
        var (start, first) = chain[0];
        string? navigation = null;
        INamedTypeSymbol? other = null;
        var names = MemberNames(first, model);
        if (names is null || names.Count > 1)
        {
            return;
        }

        if (One(names) is { } named)
        {
            navigation = named;
            var navigationType = Members(entity).FirstOrDefault(member => member.Name == named) is { } symbol ? TypeOf(symbol) : null;
            other = (start == "HasMany" ? ItemType(navigationType) : navigationType is null ? null : TypeNames.Underlying(navigationType)) as INamedTypeSymbol;
        }

        if (other is null && model.GetSymbolInfo(first).Symbol is IMethodSymbol { TypeArguments.Length: 1 } generic)
        {
            other = generic.TypeArguments[0] as INamedTypeSymbol;
        }

        var withIndex = chain.FindIndex(each => each.Name is "WithOne" or "WithMany");
        if (other is null || withIndex < 0 || (start == "HasMany" && chain[withIndex].Name == "WithMany"))
        {
            return;
        }

        var inverse = One(MemberNames(chain[withIndex].Call, model));
        IReadOnlyList<string> foreignKey = [];
        INamedTypeSymbol? dependent = null;
        string? principalKey = null;
        var required = false;
        var from = $"{className}.{start}";
        foreach (var (name, call) in chain.Skip(withIndex + 1))
        {
            switch (name)
            {
                case "HasForeignKey":
                    foreignKey = MemberNames(call, model) ?? [];
                    dependent = Dependent(call, model);
                    from = $"{className}.HasForeignKey";
                    break;
                case "HasPrincipalKey" when One(MemberNames(call, model)) is { } key:
                    principalKey = key;
                    break;
                case "IsRequired":
                    required = IsTrue(call, model);
                    break;
            }
        }

        var (dependentType, dependentNavigation, principal) = (start, chain[withIndex].Name) switch
        {
            ("HasOne", "WithMany") => (entity, navigation, other),
            ("HasMany", "WithOne") => (other, inverse, entity),
            _ when SymbolEqualityComparer.Default.Equals(dependent, entity) => (entity, navigation, other),
            _ when SymbolEqualityComparer.Default.Equals(dependent, other) => (other, inverse, entity),
            _ => ((INamedTypeSymbol?)null, (string?)null, (INamedTypeSymbol?)null),
        };

        if (dependentType is not null && principal is not null)
        {
            Add(mappings.ForeignKeys, dependentType, new EntityForeignKey(foreignKey, dependentNavigation, principal, principalKey, required, from));
        }
    }

    /// <summary>The type that <c>HasForeignKey&lt;T&gt;</c> names, or the type of the parameter of its lambda.</summary>
    private static INamedTypeSymbol? Dependent(InvocationExpressionSyntax call, SemanticModel model)
    {
        if (model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsGenericMethod: true, TypeArguments.Length: 1 } method)
        {
            return method.TypeArguments[0] as INamedTypeSymbol;
        }

        var parameter = call.ArgumentList.Arguments.FirstOrDefault()?.Expression switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Parameter,
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 1 } lambda => lambda.ParameterList.Parameters[0],
            _ => null,
        };
        return parameter is null ? null : (model.GetDeclaredSymbol(parameter) as IParameterSymbol)?.Type as INamedTypeSymbol;
    }

    /// <summary>True for a call with no argument, or whose first argument is the constant <c>true</c>, such as <c>IsUnique()</c>.</summary>
    private static bool IsTrue(InvocationExpressionSyntax call, SemanticModel model) =>
        call.ArgumentList.Arguments.Count == 0 || model.GetConstantValue(call.ArgumentList.Arguments[0].Expression) is { HasValue: true, Value: true };

    /// <summary>
    /// The members that the first argument of a call names: the member a lambda reads, such as <c>x => x.Email</c>,
    /// the members of an anonymous object, such as <c>x => new { x.OrderId, x.Line }</c>, or the constant strings of
    /// the arguments or of an array, such as <c>"Email"</c> or <c>nameof(Customer.Email)</c>. Null when an argument
    /// names something else.
    /// </summary>
    private static List<string>? MemberNames(InvocationExpressionSyntax call, SemanticModel model)
    {
        var arguments = call.ArgumentList.Arguments.Select(argument => argument.Expression).ToList();
        if (arguments.Count == 0)
        {
            return [];
        }

        if (arguments[0] is LambdaExpressionSyntax lambda)
        {
            return LambdaMembers(lambda);
        }

        var named = arguments[0] is ImplicitArrayCreationExpressionSyntax or ArrayCreationExpressionSyntax or CollectionExpressionSyntax ? [arguments[0]] : arguments;
        var names = named.SelectMany(argument => RulesClasses.Constants(argument, model)).Select(constant => constant?.Value as string).ToList();
        return names.Count > 0 && names.All(name => name is not null) ? names.OfType<string>().ToList() : null;
    }

    private static List<string>? LambdaMembers(LambdaExpressionSyntax lambda)
    {
        var (parameter, body) = lambda switch
        {
            SimpleLambdaExpressionSyntax simple => (simple.Parameter.Identifier.ValueText, simple.ExpressionBody),
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 1 } parenthesized => (parenthesized.ParameterList.Parameters[0].Identifier.ValueText, parenthesized.ExpressionBody),
            _ => ("", null),
        };

        while (body is CastExpressionSyntax or ParenthesizedExpressionSyntax)
        {
            body = body is CastExpressionSyntax cast ? cast.Expression : ((ParenthesizedExpressionSyntax)body).Expression;
        }

        string? Read(ExpressionSyntax? expression) =>
            expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax subject } access && subject.Identifier.ValueText == parameter
                ? access.Name.Identifier.ValueText
                : null;

        if (body is AnonymousObjectCreationExpressionSyntax anonymous)
        {
            var names = anonymous.Initializers.Select(initializer => Read(initializer.Expression)).ToList();
            return names.Count > 0 && names.All(name => name is not null) ? names.OfType<string>().ToList() : null;
        }

        return Read(body) is { } member ? [member] : null;
    }

    /// <summary>The instance properties and fields of <paramref name="type"/> and its base types, a member of a derived type first.</summary>
    private static IEnumerable<ISymbol> Members(INamedTypeSymbol type)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol { IsStatic: false, IsIndexer: false } or IFieldSymbol { IsStatic: false, IsImplicitlyDeclared: false } && seen.Add(member.Name))
                {
                    yield return member;
                }
            }
        }
    }

    /// <summary>The members of <paramref name="type"/> that a plan can read: public properties with a public getter and public fields.</summary>
    private static IEnumerable<(string Name, ITypeSymbol Type)> Readable(INamedTypeSymbol type) =>
        Members(type)
            .Where(member => member switch
            {
                IPropertySymbol property => property is { DeclaredAccessibility: Accessibility.Public, GetMethod.DeclaredAccessibility: Accessibility.Public },
                _ => member.DeclaredAccessibility == Accessibility.Public,
            })
            .Select(member => (member.Name, TypeOf(member)));

    private static ITypeSymbol TypeOf(ISymbol member) => member is IPropertySymbol property ? property.Type : ((IFieldSymbol)member).Type;

    /// <summary>The item type of a collection other than a string, or null.</summary>
    private static ITypeSymbol? ItemType(ITypeSymbol? type) => type switch
    {
        null or { SpecialType: SpecialType.System_String } => null,
        IArrayTypeSymbol array => array.ElementType,
        INamedTypeSymbol named when named.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T => named.TypeArguments[0],
        _ => type.AllInterfaces.FirstOrDefault(each => each.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)?.TypeArguments[0],
    };

    private static (string? Namespace, string Name) Name(AttributeData attribute) =>
        (attribute.AttributeClass?.ContainingNamespace?.ToDisplayString(), attribute.AttributeClass?.Name ?? "");

    private static string? One(List<string>? names) => names is { Count: 1 } ? names[0] : null;

    private static string And(IReadOnlyList<string> names) =>
        names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];

    private static void Add<T>(Dictionary<ITypeSymbol, List<T>> lists, ITypeSymbol key, T item)
    {
        if (!lists.TryGetValue(key, out var list))
        {
            lists[key] = list = [];
        }

        list.Add(item);
    }
}
