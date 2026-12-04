using CSharpAuthor;

namespace VerificationGlue.Mocks.Generator;

internal static class KnownTypes
{
    private const string Runtime = "VerificationGlue.Mocks";

    public static readonly ITypeDefinition MockAdapter = TypeDefinition.Get(Runtime, "MockAdapter");
    public static readonly ITypeDefinition IMock = TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, Runtime, "IMock");
    public static readonly ITypeDefinition MockRegistry = TypeDefinition.Get(Runtime, "MockRegistry");
    public static readonly ITypeDefinition MockSetup = TypeDefinition.Get(Runtime, "MockSetup");
    public static readonly ITypeDefinition CallCount = TypeDefinition.Get(Runtime, "CallCount");
    public static readonly ITypeDefinition Arg = TypeDefinition.Get(Runtime, "Arg");
    public static readonly ITypeDefinition ClassMock = TypeDefinition.Get(Runtime, "ClassMock");
    public static readonly ITypeDefinition MockOptions = TypeDefinition.Get(TypeDefinitionEnum.EnumDefinition, Runtime, "MockOptions");

    public static readonly ITypeDefinition NullableObject = TypeDefinition.Get(typeof(object)).MakeNullable();
    public static readonly ITypeDefinition Type = TypeDefinition.Get(typeof(System.Type));
    public static readonly ITypeDefinition Array = TypeDefinition.Get(typeof(System.Array));
    public static readonly ITypeDefinition Bool = TypeDefinition.Get(typeof(bool));
    public static readonly ITypeDefinition Attribute = TypeDefinition.Get(typeof(System.Attribute));
    public static readonly ITypeDefinition AttributeUsageAttribute = TypeDefinition.Get(typeof(System.AttributeUsageAttribute));
    public static readonly ITypeDefinition AttributeTargets = TypeDefinition.Get(typeof(System.AttributeTargets));
    public static readonly ITypeDefinition SetsRequiredMembersAttribute = TypeDefinition.Get("System.Diagnostics.CodeAnalysis", "SetsRequiredMembersAttribute");
    public static readonly ITypeDefinition InterceptsLocationAttribute = TypeDefinition.Get("System.Runtime.CompilerServices", "InterceptsLocationAttribute");
    public static readonly ITypeDefinition ModuleInitializerAttribute = TypeDefinition.Get("System.Runtime.CompilerServices", "ModuleInitializerAttribute");

    /// <summary><c>MockSetup&lt;T&gt;</c>, the setup of a member that returns a value.</summary>
    public static ITypeDefinition MockSetupOf(ITypeDefinition result) => Generic("MockSetup", result);

    /// <summary><c>Arg&lt;T&gt;</c>, the parameter type of every typed setup member.</summary>
    public static ITypeDefinition ArgOf(ITypeDefinition type) => Generic("Arg", type);

    /// <summary><c>SpanArg&lt;T&gt;</c>, the typed setup parameter for a <c>Span&lt;T&gt;</c> or <c>ReadOnlySpan&lt;T&gt;</c>.</summary>
    public static ITypeDefinition SpanArgOf(ITypeDefinition item) => Generic("SpanArg", item);

    public static ITypeDefinition FuncOf(ITypeDefinition argument, ITypeDefinition result) =>
        new GenericTypeDefinition(TypeDefinitionEnum.ClassDefinition, "System", "Func", new[] { argument, result });

    public static ITypeDefinition ActionOf(ITypeDefinition argument) =>
        new GenericTypeDefinition(TypeDefinitionEnum.ClassDefinition, "System", "Action", new[] { argument });

    private static ITypeDefinition Generic(string name, ITypeDefinition argument) =>
        new GenericTypeDefinition(TypeDefinitionEnum.ClassDefinition, Runtime, name, new[] { argument });
}
