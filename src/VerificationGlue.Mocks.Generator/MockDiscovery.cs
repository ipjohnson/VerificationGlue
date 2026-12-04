using System.Linq;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using VerificationGlue.Shared;

namespace VerificationGlue.Mocks.Generator;

internal enum ArgKind
{
    Any,
    IsPredicate,
    IsValue,
    Do,
}

/// <summary>Recognises the runtime's members and the places that name a type to mock. The generator and the analyzer share it.</summary>
internal static class MockDiscovery
{
    public const string MockAttribute = MockAttributeNames.VerificationGlue;
    public const string DependencyModulesMockAttribute = MockAttributeNames.DependencyModules;
    public const string GenerateMockAttribute = "VerificationGlue.Mocks.GenerateMockAttribute";

    /// <summary>The <c>VerificationGlueMockAttribute</c> items, joined with semicolons by <c>buildTransitive/VerificationGlue.Mocks.targets</c>.</summary>
    public const string MockAttributesOption = "build_property.VerificationGlueMockAttributes";

    /// <summary>The full names of the other attributes that mark a mock, such as a test framework hook's own <c>[Mock]</c>.</summary>
    public static EquatableArray<string> ReadMockAttributes(AnalyzerConfigOptions options)
    {
        options.TryGetValue(MockAttributesOption, out var text);

        var names = (text ?? "")
            .Split(';')
            .Select(name => name.Trim())
            .Where(name => name.Length > 0 && !MockAttributeNames.IsMockAttribute(name))
            .Distinct(System.StringComparer.Ordinal)
            .OrderBy(name => name, System.StringComparer.Ordinal)
            .ToArray();
        return new EquatableArray<string>(names);
    }

    /// <summary>A syntax check for an attribute on a parameter, a property or a field, the places a mock attribute can mark.</summary>
    public static bool IsAttributeOnMockTarget(SyntaxNode node) =>
        node is AttributeSyntax { Parent: AttributeListSyntax { Parent: ParameterSyntax or PropertyDeclarationSyntax or FieldDeclarationSyntax } };

    /// <summary>The symbol an attribute on a parameter, a property or a field marks. For a field it is the first variable.</summary>
    public static ISymbol? TargetOf(AttributeSyntax attribute, SemanticModel model, System.Threading.CancellationToken token) =>
        attribute.Parent?.Parent switch
        {
            FieldDeclarationSyntax field => field.Declaration.Variables.Select(variable => model.GetDeclaredSymbol(variable, token)).FirstOrDefault(),
            { } target => model.GetDeclaredSymbol(target, token),
            null => null,
        };

    /// <summary>A syntax check for <c>Mock.Of&lt;T&gt;(...)</c> and <c>Mock.Of&lt;T1, T2&gt;()</c>, written with or without the class name.</summary>
    public static bool IsMockOfSyntax(SyntaxNode node) =>
        node is InvocationExpressionSyntax invocation &&
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax { Name: GenericNameSyntax { Identifier.ValueText: "Of", TypeArgumentList.Arguments.Count: >= 1 and <= 3 } } => true,
            GenericNameSyntax { Identifier.ValueText: "Of", TypeArgumentList.Arguments.Count: >= 1 and <= 3 } => true,
            _ => false,
        };

    /// <summary>A syntax check for <c>Arg.Any</c>, <c>Arg.Is</c> or <c>Arg.Do</c> written directly as an argument.</summary>
    public static bool IsArgSyntax(SyntaxNode node) =>
        node is InvocationExpressionSyntax { Parent: ArgumentSyntax } invocation &&
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Any" or "Is" or "Do" } => true,
            SimpleNameSyntax { Identifier.ValueText: "Any" or "Is" or "Do" } => true,
            _ => false,
        };

    /// <summary>True for <c>Mock.Of&lt;T&gt;()</c> and its overloads that take options and constructor arguments.</summary>
    public static bool IsMockOf(IMethodSymbol method) =>
        method is { Name: "Of", TypeArguments.Length: 1 } && IsRuntimeType(method.ContainingType, "Mock");

    /// <summary>True for <c>Mock.Of&lt;T1, T2&gt;()</c> and <c>Mock.Of&lt;T1, T2, T3&gt;()</c>, which create one mock of several interfaces.</summary>
    public static bool IsMockOfSeveral(IMethodSymbol method) =>
        method is { Name: "Of", TypeArguments.Length: 2 or 3 } && IsRuntimeType(method.ContainingType, "Mock");

    public static ArgKind? ArgKindOf(IMethodSymbol method)
    {
        if (!IsRuntimeType(method.ContainingType, "Arg"))
        {
            return null;
        }

        return method switch
        {
            { Name: "Any", Parameters.Length: 0 } => ArgKind.Any,
            { Name: "Is", Parameters.Length: 1 } when method.Parameters[0].Type.TypeKind == TypeKind.Delegate => ArgKind.IsPredicate,
            { Name: "Is", Parameters.Length: 1 } => ArgKind.IsValue,
            { Name: "Do", Parameters.Length: 1 } => ArgKind.Do,
            _ => null,
        };
    }

    /// <summary>True for <c>Returns</c>, <c>ReturnsForAnyArgs</c>, <c>Throws</c> and <c>ThrowsAsync</c>, which apply to the mock call before them.</summary>
    public static bool IsSetup(IMethodSymbol method)
    {
        var definition = method.ReducedFrom ?? method;
        return definition.Name is "Returns" or "ReturnsForAnyArgs" or "Throws" or "ThrowsAsync" && IsRuntimeType(definition.ContainingType, "MockSyntax");
    }

    /// <summary>True for <c>Received</c>, <c>DidNotReceive</c> and their <c>WithAnyArgs</c> forms, which check the next call on the mock.</summary>
    public static bool IsCheck(IMethodSymbol method)
    {
        var definition = method.ReducedFrom ?? method;
        return definition.Name is "Received" or "DidNotReceive" or "ReceivedWithAnyArgs" or "DidNotReceiveWithAnyArgs" &&
            IsRuntimeType(definition.ContainingType, "MockSyntax");
    }

    /// <summary>
    /// A member a generated mock implements and records: an abstract or virtual instance member of an
    /// interface, an instance member of a class that a class mock overrides, or the <c>Invoke</c>
    /// method of a delegate, which a call such as <c>format(1)</c> makes.
    /// </summary>
    public static bool IsMockableMember(ISymbol? member) => member switch
    {
        { IsStatic: false, ContainingType.TypeKind: TypeKind.Interface } => member.IsAbstract || member.IsVirtual,
        { IsStatic: false, ContainingType.TypeKind: TypeKind.Class } => IsOverridable(member),
        IMethodSymbol { MethodKind: MethodKind.DelegateInvoke } => true,
        _ => false,
    };

    /// <summary>
    /// True for an instance member of a class that a class mock overrides: abstract, virtual or a
    /// non-sealed override, and not a member of <see cref="object"/> or an override of one.
    /// </summary>
    public static bool IsOverridable(ISymbol member) =>
        member is { IsStatic: false, IsSealed: false, ContainingType: { TypeKind: TypeKind.Class, IsSealed: false } } &&
        (member.IsAbstract || member.IsVirtual || member.IsOverride) &&
        !OverridesObject(member);

    /// <summary>
    /// True for an instance member of a class that a class mock cannot override, such as a non-virtual
    /// method, called on a class that could be mocked. VGM0006 reports a setup or check on one.
    /// </summary>
    public static bool IsNonVirtualClassMember(ISymbol? member, ITypeSymbol? receiver) =>
        member is { IsStatic: false, ContainingType.TypeKind: TypeKind.Class } &&
        receiver is { TypeKind: TypeKind.Class, IsSealed: false, IsStatic: false } &&
        !IsOverridable(member);

    /// <summary>True when <paramref name="member"/> is a member of <see cref="object"/>, or overrides one, such as <c>ToString</c>.</summary>
    public static bool OverridesObject(ISymbol member)
    {
        var root = member as IMethodSymbol;
        while (root?.OverriddenMethod is { } overridden)
        {
            root = overridden;
        }

        return root is { ContainingType.SpecialType: SpecialType.System_Object };
    }

    /// <summary>
    /// The type to mock, when it is a named type with no type parameters in it. A type parameter is
    /// only known when the code runs, so the generator cannot discover it.
    /// </summary>
    public static INamedTypeSymbol? Closed(ITypeSymbol? type) =>
        type?.WithNullableAnnotation(NullableAnnotation.NotAnnotated) is INamedTypeSymbol { IsUnboundGenericType: false } named && !ContainsTypeParameter(named)
            ? named
            : null;

    /// <summary>The type of the parameter, property or field a <c>[Mock]</c> attribute marks.</summary>
    public static ITypeSymbol? TypeOfTarget(ISymbol? target) => target switch
    {
        IParameterSymbol parameter => parameter.Type,
        IPropertySymbol property => property.Type,
        IFieldSymbol field => field.Type,
        _ => null,
    };

    public static bool ContainsTypeParameter(ITypeSymbol type) => type switch
    {
        ITypeParameterSymbol => true,
        IArrayTypeSymbol array => ContainsTypeParameter(array.ElementType),
        IPointerTypeSymbol pointer => ContainsTypeParameter(pointer.PointedAtType),
        INamedTypeSymbol named => AnyTypeParameter(named),
        _ => false,
    };

    private static bool AnyTypeParameter(INamedTypeSymbol named)
    {
        foreach (var argument in named.TypeArguments)
        {
            if (ContainsTypeParameter(argument))
            {
                return true;
            }
        }

        return named.ContainingType != null && ContainsTypeParameter(named.ContainingType);
    }

    /// <summary>True for <c>Arg&lt;T&gt;</c>, the parameter type of every typed <c>Setup()</c> and <c>Calls()</c> member.</summary>
    public static bool IsTypedArg(ITypeSymbol? type) => type is INamedTypeSymbol named && IsRuntimeType(named, "Arg", arity: 1);

    private static bool IsRuntimeType(INamedTypeSymbol? type, string name, int arity = 0) =>
        type is { ContainingNamespace: { Name: "Mocks", ContainingNamespace: { Name: "VerificationGlue", ContainingNamespace.IsGlobalNamespace: true } } } &&
        type.Name == name &&
        type.Arity == arity;
}
