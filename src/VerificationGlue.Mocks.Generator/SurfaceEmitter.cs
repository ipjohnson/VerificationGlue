using System.Collections.Generic;
using System.Linq;
using CSharpAuthor;
using CSharpAuthor.Expressions;

namespace VerificationGlue.Mocks.Generator;

/// <summary>
/// Writes the typed setup surface of one mock: a <c>_Setup</c> class and a <c>_Calls</c> class
/// with one member per mocked member, each taking <c>Arg&lt;T&gt;</c> for each parameter, or
/// <c>SpanArg&lt;T&gt;</c> for a <c>Span&lt;T&gt;</c> or <c>ReadOnlySpan&lt;T&gt;</c>, and the
/// <c>Setup()</c> and <c>Calls()</c> extension methods. The extension methods are in the
/// <c>VerificationGlue.Mocks</c> namespace, which a test imports for <c>Mock.Of</c>.
/// </summary>
/// <remarks>
/// A member is left out when it throws (VGM0003), has a pointer, has no getter, or is an event.
/// A protected member of a class mock is in the surface, because the surface reaches it through the
/// adapter and not by calling it. It is left out only when its signature has a type the test
/// assembly cannot name, such as a protected nested type.
/// A member is also left out when an earlier one already has its C# signature, such as a member
/// inherited from two interfaces, or <c>M(int)</c> and <c>M(out int)</c>.
/// </remarks>
internal static class SurfaceEmitter
{
    private const string ExtensionsNamespace = "VerificationGlue.Mocks";
    private const string MockSuffix = "_Mock";

    private static readonly Ex Adapter = Ex.This.Dot("__adapter");
    private static readonly Ex NoArguments = Ex.CallGeneric(KnownTypes.Array, "Empty", new[] { KnownTypes.NullableObject });

    /// <summary>Adds the namespace of the two surface classes and the namespace of the extension methods to <paramref name="file"/>.</summary>
    public static void AddTo(CSharpFileDefinition file, MockModel model)
    {
        var members = SurfaceMembers(model);
        var generated = new NamespaceDefinition(MockEmitter.GeneratedNamespace);
        var setup = AddClass(generated, BaseName(model) + "_Setup", model, members, setup: true);
        var calls = AddClass(generated, BaseName(model) + "_Calls", model, members, setup: false);
        file.AddComponent(generated);

        var extensions = new NamespaceDefinition(ExtensionsNamespace);
        var type = extensions.AddClass(BaseName(model) + "_MockExtensions");
        type.Modifiers = ComponentModifier.Internal | ComponentModifier.Static;
        if (model.IsObsolete)
        {
            type.AddAttribute(typeof(System.ObsoleteAttribute));
        }

        AddExtension(type, "Setup", setup, model);
        AddExtension(type, "Calls", calls, model);
        file.AddComponent(extensions);
    }

    /// <summary>Adds a surface class and returns the type that names it, closed over the mock's type parameters.</summary>
    private static ITypeDefinition AddClass(NamespaceDefinition ns, string name, MockModel model, List<MockMemberModel> members, bool setup)
    {
        var type = ns.AddClass(name);
        type.Modifiers = ComponentModifier.Internal | ComponentModifier.Sealed;
        if (model.IsObsolete)
        {
            type.AddAttribute(typeof(System.ObsoleteAttribute));
        }

        foreach (var parameter in model.TypeParameters)
        {
            type.AddGenericParameter(parameter.Name);
        }

        type.WhereStatement = Constraints(model);

        var adapter = type.AddField(KnownTypes.MockAdapter, "__adapter");
        adapter.Modifiers = ComponentModifier.Private | ComponentModifier.Readonly;

        var constructor = type.AddConstructor();
        constructor.Modifiers = ComponentModifier.Internal;
        constructor.AddParameter(KnownTypes.MockAdapter, "adapter");
        constructor.AddIndentedStatement(Ex.Assign(Adapter, Ex.Id("adapter")));

        foreach (var member in members)
        {
            type.AddComponent(Member(member, setup));
        }

        return model.TypeParameters.Count == 0
            ? TypeDefinition.Get(MockEmitter.GeneratedNamespace, name)
            : new GenericTypeDefinition(
                TypeDefinitionEnum.ClassDefinition,
                MockEmitter.GeneratedNamespace,
                name,
                model.TypeParameters.Select(parameter => (ITypeDefinition)new TypeParameterDefinition(parameter.Name)).ToArray());
    }

    private static ExpressionBodiedMember Member(MockMemberModel member, bool setup)
    {
        var typeArguments = member.TypeParameters.Count == 0
            ? Ex.Null
            : Ex.NewArray(KnownTypes.Type, member.TypeParameters.Select(p => Ex.TypeOf(new TypeParameterDefinition(MockEmitter.Escape(p.Name)))).ToArray());
        var arguments = member.Parameters.Count == 0
            ? NoArguments
            : Ex.NewArray(KnownTypes.NullableObject, member.Parameters.Select(p => Ex.Id(MockEmitter.Escape(p.Name))).ToArray());
        var memberName = Ex.Str(member.Kind == MemberKind.Method ? member.Name : "get_" + member.Name);
        var callArguments = new[] { Ex.Int(member.Id), memberName, typeArguments, arguments };

        Ex call;
        ITypeDefinition result;
        if (!setup)
        {
            call = Adapter.Call("CountCalls", callArguments);
            result = KnownTypes.CallCount;
        }
        else if (member.ReturnKind == ReturnKind.Void)
        {
            call = Adapter.Call("SetupVoidCall", callArguments);
            result = KnownTypes.MockSetup;
        }
        else
        {
            call = Adapter.CallGeneric("SetupCall", new[] { member.BoxedType! }, callArguments);
            result = KnownTypes.MockSetupOf(member.BoxedType!);
        }

        var definition = new ExpressionBodiedMember(member.Kind, MockEmitter.Escape(member.Name), call);
        definition.SetReturnType(result);
        foreach (var parameter in member.TypeParameters)
        {
            definition.AddGenericParameter(new TypeParameterDefinition(MockEmitter.Escape(parameter.Name)));
        }

        foreach (var parameter in member.Parameters)
        {
            definition.AddParameter(
                parameter.SpanItem is { } item ? KnownTypes.SpanArgOf(item) : KnownTypes.ArgOf(parameter.Type),
                MockEmitter.Escape(parameter.Name));
        }

        definition.WhereStatement = new ConstraintLines(member.TypeParameters
            .Where(parameter => parameter.Primary is "class" or "struct")
            .Select(parameter => parameter.Primary == "class"
                ? new ConstraintDefinition(MockEmitter.Escape(parameter.Name)).Class()
                : new ConstraintDefinition(MockEmitter.Escape(parameter.Name)).Struct())
            .ToList());
        return definition;
    }

    private static void AddExtension(ClassDefinition type, string name, ITypeDefinition surface, MockModel model)
    {
        // The mock name lets a mock of several interfaces map this surface's member IDs to its own.
        var adapter = Ex.NewTargetTyped(Ex.Call(KnownTypes.MockAdapter, "Of", Ex.Id("mock"), Ex.Str(model.MockName)));
        var method = new ExpressionBodiedMember(MemberKind.Method, name, adapter)
        {
            Modifiers = ComponentModifier.Public | ComponentModifier.Static,
        };
        method.SetReturnType(surface);
        foreach (var parameter in model.TypeParameters)
        {
            method.AddGenericParameter(new TypeParameterDefinition(parameter.Name));
        }

        method.AddParameter(model.Type, "mock").This = true;
        method.WhereStatement = Constraints(model);
        type.AddComponent(method);
    }

    private static ConstraintLines Constraints(MockModel model) =>
        new(model.TypeParameters
            .Select(parameter => MockEmitter.Constrain(new ConstraintDefinition(MockEmitter.Escape(parameter.Name)), parameter))
            .ToList());

    /// <summary>The members the surface writes, in model order, without those whose C# signature an earlier member already has.</summary>
    private static List<MockMemberModel> SurfaceMembers(MockModel model)
    {
        var names = new Dictionary<string, MemberKind>();
        var signatures = new HashSet<string>();
        var result = new List<MockMemberModel>();
        foreach (var member in model.Members)
        {
            if (member.Kind == MemberKind.Event || member.Unsupported != null || member.IsUnsafe ||
                (member.Kind != MemberKind.Method && !member.HasGetter) ||
                member.Override is { CanBeNamed: false })
            {
                continue;
            }

            var name = member.Kind == MemberKind.Indexer ? "Item" : member.Name;
            if (names.TryGetValue(name, out var kind) && (kind != member.Kind || kind == MemberKind.Property))
            {
                continue;
            }

            if (!signatures.Add(member.SurfaceKey))
            {
                continue;
            }

            names[name] = member.Kind;
            result.Add(member);
        }

        return result;
    }

    private static string BaseName(MockModel model) =>
        model.MockName.EndsWith(MockSuffix, System.StringComparison.Ordinal)
            ? model.MockName.Substring(0, model.MockName.Length - MockSuffix.Length)
            : model.MockName;
}
