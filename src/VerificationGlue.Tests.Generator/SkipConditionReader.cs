using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using VerificationGlue.Shared;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// One <c>[Skip]</c> or <c>[SkipWhen&lt;T&gt;]</c> of a test: the use to register, and for a condition that does
/// not fit the shape, the reason (VGT0013). <see cref="Unresolved"/> is true when <c>T</c> cannot be resolved,
/// which the generator reports, because <see cref="TestAnalyzer"/> sees the output of every generator.
/// </summary>
internal sealed record SkipResult(AttributeData Attribute, string ConditionName, SkipUseModel Use, string? Error, bool Unresolved);

/// <summary>
/// Reads the <c>[Skip]</c>, <c>[SkipWhen&lt;T&gt;]</c> and <c>[RunWhen&lt;T&gt;]</c> attributes of a test method and its class, and matches
/// each condition type to the shape the generated code calls. The generator and <see cref="TestAnalyzer"/>
/// share it, so the conditions the build accepts are the conditions that are registered.
/// </summary>
/// <remarks>
/// The members of <c>T</c> and its base classes named <c>Skip</c>, <c>SkipAsync</c>, <c>Description</c> and
/// <c>DescriptionAsync</c> are collected in one pass. When <c>T</c> has no <c>Skip</c> or <c>SkipAsync</c> of
/// its own and implements <c>ISkipCondition</c> or <c>IAsyncSkipCondition</c>, the interface's member is
/// called through the interface, and the same holds for <c>Description</c>. That reaches a default body,
/// which is not a member of the class. A parameter of the constructor or of a member is a built-in value by its
/// type, <c>TestContext</c>, <c>CancellationToken</c> or <c>ITestOutput</c>, and otherwise a service from the
/// test's container.
/// </remarks>
internal static class SkipConditionReader
{
    public const string SkipName = "Skip";
    public const string SkipAsyncName = "SkipAsync";
    public const string DescriptionName = "Description";
    public const string DescriptionAsyncName = "DescriptionAsync";

    private const string UnresolvedReason = "cannot be resolved. Another source generator may write it, and this generator cannot see that output";

    public static bool IsSkip(AttributeData attribute) => attribute.AttributeClass?.ToDisplayString() == KnownTypes.SkipAttribute;

    /// <summary>The <c>T</c> of a <c>[SkipWhen&lt;T&gt;]</c>, or of an attribute derived from it.</summary>
    public static ITypeSymbol? Condition(AttributeData attribute) => TestDiscovery.TypeArgument(attribute.AttributeClass, KnownTypes.SkipWhenAttribute);

    /// <summary>
    /// Each <c>[Skip]</c> and <c>[SkipWhen&lt;T&gt;]</c> of the class and the method, in the order the runner asks
    /// them: each <c>[Skip]</c>, then the conditions that take nothing, then the ones that take built-in
    /// values, then the ones that take a service. Within each, the class's come before the method's, in source
    /// order. A condition that takes a service on a test the generator knows has no container is VGT0013.
    /// </summary>
    public static IReadOnlyList<SkipResult> Read(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation)
    {
        var results = new List<(int Rank, int Order, SkipResult Result)>();
        var order = 0;
        foreach (var attribute in TestDiscovery.ClassAttributes(testClass).Concat(method.GetAttributes()))
        {
            order++;
            if (IsSkip(attribute))
            {
                var reason = attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is string text ? text : "";
                results.Add((0, order, new SkipResult(attribute, "", new SkipUseModel(SkipKind.Always, SkipLevel.None, reason, null, false, null, null, null, null), null, false)));
                continue;
            }

            if (Condition(attribute) is not { } type)
            {
                continue;
            }

            var runWhen = RunWhenCondition(attribute);
            var name = (runWhen ?? type).ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
            var negate = true;
            SkipConditionModel? condition = null;
            var error = runWhen is not null && IsNot(runWhen, out _)
                ? "is Not<T>, so [RunWhen<Not<T>>] runs only when T answers false. Write [SkipWhen<T>] instead"
                : Check(type, compilation, out negate, out condition);
            if (error is not null)
            {
                var unresolved = error.EndsWith(UnresolvedReason, System.StringComparison.Ordinal);
                var location = unresolved ? LocationModel.Of(attribute) : null;
                results.Add((1, order, new SkipResult(attribute, name, new SkipUseModel(SkipKind.Invalid, SkipLevel.None, null, null, negate, null, name, error, location), error, unresolved)));
                continue;
            }

            var level = condition!.Level(negate);
            if (level == SkipLevel.Services && condition.FirstService(negate) is { } service && TestDiscovery.HasNoContainer(method, testClass, compilation))
            {
                var noContainer = $"takes the parameter '{service.Name}' of type {service.TypeName} from the test's container, and the test has no container. " +
                    "Name one with [Container<T>] on the test, its class or the assembly";
                results.Add((1, order, new SkipResult(attribute, name, new SkipUseModel(SkipKind.Invalid, SkipLevel.None, null, null, negate, null, name, noContainer, null), noContainer, false)));
                continue;
            }

            var (reasonText, reasonFrom) = runWhen is null ? Reason(attribute, compilation) : (RunWhenReason(attribute, name), null);
            var use = new SkipUseModel(SkipKind.Condition, level, reasonText, reasonFrom, negate, condition, null, null, null);
            results.Add(((int)level + 1, order, new SkipResult(attribute, name, use, null, false)));
        }

        return results.OrderBy(entry => entry.Rank).ThenBy(entry => entry.Order).Select(entry => entry.Result).ToList();
    }

    /// <summary>True when a skip condition of the method or its class takes a service from the test's container.</summary>
    public static bool ReadsContainer(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation)
    {
        foreach (var attribute in TestDiscovery.ClassAttributes(testClass).Concat(method.GetAttributes()))
        {
            if (Condition(attribute) is { } type && Check(type, compilation, out var negate, out var condition) is null && condition!.Level(negate) == SkipLevel.Services)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The <c>T</c> of a <c>[RunWhen&lt;T&gt;]</c>, which is <c>[SkipWhen&lt;Not&lt;T&gt;&gt;]</c>, or null for another attribute.</summary>
    private static ITypeSymbol? RunWhenCondition(AttributeData attribute) =>
        attribute.AttributeClass is { IsGenericType: true, TypeArguments.Length: 1 } type && type.ConstructedFrom.ToDisplayString() == KnownTypes.RunWhenAttribute + "<T>"
            ? type.TypeArguments[0]
            : null;

    /// <summary>
    /// The reason of a <c>[RunWhen&lt;T&gt;(reason)]</c>: its argument, or a sentence that says the test runs only when
    /// the condition <paramref name="name"/> answers true.
    /// </summary>
    private static string RunWhenReason(AttributeData attribute, string name) =>
        attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is string reason
            ? reason
            : $"Runs only when {name} is true.";

    /// <summary>
    /// The reason of a <c>[SkipWhen&lt;T&gt;(reason)]</c>: its argument, or for a derived attribute the attribute
    /// itself, whose <c>Reason</c> the registration reads, because its constructor may set it.
    /// </summary>
    private static (string? Text, AttributeModel? From) Reason(AttributeData attribute, Compilation compilation)
    {
        if (attribute.AttributeClass is { IsGenericType: true } type && type.ConstructedFrom.ToDisplayString() == KnownTypes.SkipWhenAttribute + "<T>")
        {
            return (attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as string : null, null);
        }

        var materialized = AttributeMaterializer.Materialize(ImmutableArray.Create(attribute), compilation);
        return (null, materialized.Count == 1 ? materialized[0] : null);
    }

    /// <summary>
    /// Why the condition type <paramref name="written"/> does not fit the shape, or null with its
    /// <paramref name="model"/>. <paramref name="negate"/> is true for <c>Not&lt;T&gt;</c>, whose <c>T</c> is matched.
    /// </summary>
    public static string? Check(ITypeSymbol written, Compilation compilation, out bool negate, out SkipConditionModel? model)
    {
        model = null;
        negate = false;
        var type = written;
        if (IsNot(type, out var inner))
        {
            negate = true;
            type = inner!;
            if (IsNot(type, out _))
            {
                return "is Not<Not<T>>, which asks T. Write [SkipWhen<T>] instead";
            }
        }

        if (TestDiscovery.IsUnresolved(type))
        {
            return UnresolvedReason;
        }

        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct or TypeKind.Interface } named)
        {
            return "is not a class, a struct or an interface";
        }

        if (!compilation.IsSymbolAccessibleWithin(named, compilation.Assembly))
        {
            return "is not accessible to the generated code";
        }

        var skips = new List<ISymbol>();
        var descriptions = new List<ISymbol>();
        Collect(named, skips, descriptions);
        var contracts = named.AllInterfaces
            .Where(candidate => candidate.ToDisplayString() is KnownTypes.ISkipCondition or KnownTypes.IAsyncSkipCondition)
            .OrderBy(candidate => candidate.ToDisplayString(), System.StringComparer.Ordinal)
            .ToList();
        var fromInterface = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        if (skips.Count == 0)
        {
            foreach (var contract in contracts)
            {
                var member = contract.GetMembers(contract.ToDisplayString() == KnownTypes.ISkipCondition ? SkipName : SkipAsyncName).First();
                skips.Add(member);
                fromInterface.Add(member);
            }
        }

        if (descriptions.Count == 0)
        {
            foreach (var contract in contracts)
            {
                var member = contract.GetMembers(DescriptionName).First();
                descriptions.Add(member);
                fromInterface.Add(member);
            }
        }

        if (skips.Count == 0)
        {
            return "has no member named Skip or SkipAsync";
        }

        if (skips.Count > 1)
        {
            return $"has more than one Skip or SkipAsync member: {Describe(skips)}. It needs exactly one";
        }

        if (descriptions.Count > 1)
        {
            return $"has more than one Description or DescriptionAsync member: {Describe(descriptions)}. It may have one";
        }

        var names = new TypeNames(compilation);
        if (Member(skips[0], fromInterface, compilation, names, out var skip) is { } skipError)
        {
            return skipError;
        }

        SkipMemberModel? description = null;
        if (descriptions.Count == 1 && Member(descriptions[0], fromInterface, compilation, names, out description) is { } descriptionError)
        {
            return descriptionError;
        }

        var constructor = new List<SkipParameterModel>();
        if (!skip!.IsStatic || description is { IsStatic: false })
        {
            var instanceMember = !skip.IsStatic ? skip.Name : description!.Name;
            if (named.TypeKind == TypeKind.Interface || named.IsAbstract)
            {
                return $"is {(named.TypeKind == TypeKind.Interface ? "an interface" : "abstract")}, so the generated code cannot create it to call {instanceMember}";
            }

            if (TestDiscovery.Constructor(named, compilation) is not { } chosen)
            {
                return $"has no constructor the generated code can call to create it for {instanceMember}";
            }

            foreach (var parameter in chosen.Parameters)
            {
                if (Parameter(parameter, compilation, names, out var value) is { } parameterError)
                {
                    return "has a constructor that takes " + parameterError;
                }

                constructor.Add(value!);
            }
        }

        var typeName = names.Write(named);
        var dispose = named.AllInterfaces.Any(candidate => candidate.ToDisplayString() == "System.IAsyncDisposable") ? SkipDispose.DisposeAsync
            : named.AllInterfaces.Any(candidate => candidate.SpecialType == SpecialType.System_IDisposable) ? SkipDispose.Dispose
            : SkipDispose.None;
        model = new SkipConditionModel(
            typeName,
            named.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            SkipConditionModel.InvokerName(typeName),
            skip,
            description,
            constructor.ToArray(),
            named.TypeKind == TypeKind.Class,
            dispose,
            names.Aliases);
        return null;
    }

    /// <summary>
    /// Why the generated code cannot supply <paramref name="parameter"/>, as the end of a sentence that starts with
    /// "takes", or null with its <paramref name="model"/>: a built-in value by its type, or a service.
    /// </summary>
    private static string? Parameter(IParameterSymbol parameter, Compilation compilation, TypeNames names, out SkipParameterModel? model)
    {
        model = null;
        var described = $"the parameter '{parameter.Name}' of type {parameter.Type.ToDisplayString()}";
        if (parameter.RefKind != RefKind.None)
        {
            return $"the {parameter.RefKind.ToString().ToLowerInvariant()} parameter '{parameter.Name}'. A condition's parameters take no ref, out or in";
        }

        if (TestDiscovery.IsUnresolved(parameter.Type))
        {
            return described + ", which " + UnresolvedReason;
        }

        if (parameter.GetAttributes().Any(attribute => MockAttributeNames.IsMockAttribute(attribute.AttributeClass?.ToDisplayString())))
        {
            return described + " with [Mock]. A skip condition does not take a mock. Take the service from the container instead";
        }

        if (TestDiscovery.IsFake(parameter))
        {
            return described + " with [Fake<TService>]. A skip condition does not take a fake. Take the service from the container instead";
        }

        if (BuiltIn(parameter) is { } value)
        {
            model = SkipParameterModel.BuiltIn(value);
            return null;
        }

        if (!TestDiscovery.CanBox(parameter.Type) || !compilation.IsSymbolAccessibleWithin(parameter.Type, compilation.Assembly))
        {
            return described + ", which the generated code cannot resolve from the container";
        }

        var serviceKey = parameter.GetAttributes()
            .FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.FromKeyedServicesAttribute && attribute.ConstructorArguments.Length == 1)
            is { } keyed
            ? AttributeMaterializer.Write(keyed.ConstructorArguments[0], compilation)
            : null;
        model = new SkipParameterModel(
            BuiltInValue.Service,
            parameter.Name,
            names.Write(parameter.Type),
            parameter.Type.ToDisplayString(),
            serviceKey,
            AttributeMaterializer.WriteDefault(parameter, names));
        return null;
    }

    private static bool IsNot(ITypeSymbol type, out ITypeSymbol? inner)
    {
        inner = type is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named && named.ConstructedFrom.ToDisplayString() == KnownTypes.Not + "<T>"
            ? named.TypeArguments[0]
            : null;
        return inner is not null;
    }

    /// <summary>
    /// The members of <paramref name="type"/> and its base classes named for a condition, without a base member
    /// that a collected member overrides.
    /// </summary>
    private static void Collect(INamedTypeSymbol type, List<ISymbol> skips, List<ISymbol> descriptions)
    {
        var overridden = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object && current.SpecialType != SpecialType.System_ValueType; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member.IsImplicitlyDeclared || overridden.Contains(member))
                {
                    continue;
                }

                if (member is IMethodSymbol { OverriddenMethod: { } method })
                {
                    overridden.Add(method.OriginalDefinition);
                    overridden.Add(method);
                }
                else if (member is IPropertySymbol { OverriddenProperty: { } property })
                {
                    overridden.Add(property.OriginalDefinition);
                    overridden.Add(property);
                }

                if (member is IMethodSymbol { MethodKind: not MethodKind.Ordinary })
                {
                    continue;
                }

                switch (member.Name)
                {
                    case SkipName or SkipAsyncName:
                        skips.Add(member);
                        break;
                    case DescriptionName or DescriptionAsyncName:
                        descriptions.Add(member);
                        break;
                }
            }
        }
    }

    private static string Describe(IEnumerable<ISymbol> members) =>
        string.Join(" and ", members.Select(member => member switch
        {
            IMethodSymbol method => method.ContainingType.Name + "." + method.Name + "(" + string.Join(", ", method.Parameters.Select(parameter => parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat))) + ")",
            _ => member.ContainingType.Name + "." + member.Name,
        }));

    /// <summary>Why <paramref name="symbol"/> cannot be called for its name, or null with its <paramref name="model"/>.</summary>
    private static string? Member(ISymbol symbol, HashSet<ISymbol> fromInterface, Compilation compilation, TypeNames names, out SkipMemberModel? model)
    {
        model = null;
        var name = symbol.Name;
        ITypeSymbol returnType;
        ImmutableArray<IParameterSymbol> parameters;
        switch (symbol)
        {
            case IMethodSymbol { IsGenericMethod: true }:
                return $"has the generic method {name}, which the generated code cannot call without type arguments";
            case IMethodSymbol method:
                returnType = method.ReturnType;
                parameters = method.Parameters;
                break;
            case IPropertySymbol { GetMethod: null }:
                return $"has the property {name}, which has no getter";
            case IPropertySymbol property:
                returnType = property.Type;
                parameters = [];
                break;
            default:
                return $"has the {Kind(symbol)} {name}, which is not a method or a property";
        }

        var throughInterface = fromInterface.Contains(symbol);
        if (!throughInterface &&
            (!compilation.IsSymbolAccessibleWithin(symbol, compilation.Assembly) ||
             (symbol is IPropertySymbol { GetMethod: { } getter } && !compilation.IsSymbolAccessibleWithin(getter, compilation.Assembly))))
        {
            return $"has the member {name}, which is not accessible to the generated code";
        }

        var isAsync = name is SkipAsyncName or DescriptionAsyncName;
        var expected = name is SkipName or SkipAsyncName ? SpecialType.System_Boolean : SpecialType.System_String;
        var awaited = isAsync ? Awaited(returnType) : null;
        if (isAsync ? awaited?.SpecialType != expected : returnType.SpecialType != expected)
        {
            var keyword = expected == SpecialType.System_Boolean ? "bool" : "string";
            var shape = isAsync ? $"Task<{keyword}> or ValueTask<{keyword}>" : keyword;
            return $"has the member {name}, which returns {returnType.ToDisplayString()}, not {shape}";
        }

        var values = new List<SkipParameterModel>();
        foreach (var parameter in parameters)
        {
            if (Parameter(parameter, compilation, names, out var value) is { } parameterError)
            {
                return $"has the member {name}, which takes {parameterError}";
            }

            values.Add(value!);
        }

        var contract = throughInterface ? symbol.ContainingType.ToDisplayString() : null;
        model = new SkipMemberModel(
            name,
            symbol is IMethodSymbol,
            symbol.IsStatic,
            contract,
            !isAsync ? SkipAwait.None : returnType.Name == "Task" ? SkipAwait.Task : SkipAwait.ValueTask,
            values.ToArray());
        return null;
    }

    private static string Kind(ISymbol symbol) => symbol switch
    {
        IFieldSymbol => "field",
        IEventSymbol => "event",
        ITypeSymbol => "nested type",
        _ => "member",
    };

    /// <summary>The <c>T</c> of a <c>Task&lt;T&gt;</c> or <c>ValueTask&lt;T&gt;</c>, or null.</summary>
    private static ITypeSymbol? Awaited(ITypeSymbol type) =>
        type is INamedTypeSymbol { Name: "Task" or "ValueTask", TypeArguments.Length: 1, ContainingNamespace: { Name: "Tasks", ContainingNamespace: { Name: "Threading", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } } } named
            ? named.TypeArguments[0]
            : null;

    private static BuiltInValue? BuiltIn(IParameterSymbol parameter) =>
        parameter.RefKind != RefKind.None
            ? null
            : parameter.Type.ToDisplayString() switch
            {
                KnownTypes.TestContext => BuiltInValue.TestContext,
                KnownTypes.CancellationToken => BuiltInValue.CancellationToken,
                KnownTypes.ITestOutput => BuiltInValue.Output,
                _ => null,
            };
}
