using CSharpAuthor;
using CSharpAuthor.Collections;

namespace VerificationGlue.Mocks.Generator;

internal enum MemberKind
{
    Method,
    Property,
    Indexer,
    Event,
}

/// <summary>Picks the <c>MockAdapter</c> method a member calls.</summary>
internal enum ReturnKind
{
    Void,
    Value,
    Ref,
    Task,
    TaskOfT,
    ValueTask,
    ValueTaskOfT,
}

/// <summary>The empty value an unconfigured member returns for an array, a collection or an async sequence.</summary>
internal enum AutoValueKind
{
    /// <summary><c>Array.Empty&lt;T&gt;()</c>, for an array and the read-only sequence interfaces.</summary>
    Array,

    /// <summary>A new <c>List&lt;T&gt;</c>.</summary>
    List,

    /// <summary>A new <c>HashSet&lt;T&gt;</c>.</summary>
    HashSet,

    /// <summary>A new <c>Dictionary&lt;TKey, TValue&gt;</c>.</summary>
    Dictionary,

    /// <summary>An empty <c>IAsyncEnumerable&lt;T&gt;</c>.</summary>
    AsyncEnumerable,
}

/// <summary>The auto-value of a return type, or of the awaited type of a <c>Task&lt;T&gt;</c> or <c>ValueTask&lt;T&gt;</c>, and the type arguments it is created with.</summary>
internal sealed record AutoValueModel(AutoValueKind Kind, EquatableArray<ITypeDefinition> TypeArguments);

internal enum RefReturn
{
    None,
    Ref,
    RefReadonly,
}

/// <summary>
/// A type parameter and the constraints the emitter writes for it. On the mock class these are the
/// interface's constraints. On an explicit method implementation C# allows only <c>class</c>,
/// <c>struct</c> and <c>default</c>, so <see cref="Primary"/> is one of those or null and the other
/// parts are empty.
/// </summary>
internal sealed record TypeParameterModel(
    string Name,
    string? Primary,
    EquatableArray<ITypeDefinition> Types,
    bool HasConstructor);

/// <summary>A parameter of a mocked member, an indexer, a constructor or an event's delegate.</summary>
/// <param name="SpanItem">
/// The item type T when the parameter is a <c>Span&lt;T&gt;</c> or <c>ReadOnlySpan&lt;T&gt;</c>, or null.
/// The generated member passes such an argument to the adapter as a copy in a <c>T[]</c>.
/// </param>
/// <param name="IsWritableSpan">True for a <c>Span&lt;T&gt;</c>, whose copy the generated member writes back after the call.</param>
internal sealed record ParameterModel(
    string Name,
    ITypeDefinition Type,
    ParameterModifier Modifier,
    bool IsParams,
    bool IsScoped,
    ITypeDefinition? SpanItem = null,
    bool IsWritableSpan = false)
{
    /// <summary>The type the argument has in the argument array: <c>T[]</c> for a span, and <see cref="Type"/> otherwise.</summary>
    public ITypeDefinition BoxedType => SpanItem?.MakeArray() ?? Type;
}

/// <summary>
/// One interface member, or one member a class mock overrides. <see cref="Unsupported"/> holds the
/// reason when the member compiles but throws, which the generator reports as VGM0003.
/// <see cref="SurfaceKey"/> is equal for two members whose typed setup members would have the same C#
/// signature, such as <c>M(string)</c> and <c>M(out string?)</c>, so the surface keeps only the first.
/// <see cref="MockReturn"/> is the return type when a recursive mock could stand for it, and
/// <see cref="ReturnsMock"/> is true when the generated member returns one. <see cref="AutoValue"/> is
/// set when an unconfigured call returns an empty array or collection instead of <c>default</c>.
/// <see cref="SpanItem"/> is the item type T when the return or property type is a <c>Span&lt;T&gt;</c>
/// or <c>ReadOnlySpan&lt;T&gt;</c>, which the adapter answers with a <c>T[]</c>.
/// </summary>
/// <remarks>
/// For a class mock, <see cref="Interface"/> is the class that declares the member, and
/// <see cref="Override"/> holds what the override needs. It is null for an interface member.
/// For a delegate mock, <see cref="Interface"/> is the delegate type.
/// </remarks>
internal sealed record MockMemberModel(
    MemberKind Kind,
    int Id,
    string Name,
    ITypeDefinition Interface,
    ITypeDefinition? Type,
    ReturnKind ReturnKind,
    RefReturn RefReturn,
    ITypeDefinition? AwaitedType,
    EquatableArray<ParameterModel> Parameters,
    EquatableArray<TypeParameterModel> TypeParameters,
    bool HasGetter,
    bool HasSetter,
    bool IsInit,
    bool IsUnsafe,
    bool CanRaise,
    string? Unsupported,
    string SurfaceKey,
    MockReturnModel? MockReturn = null,
    bool ReturnsMock = false,
    AutoValueModel? AutoValue = null,
    OverrideModel? Override = null,
    ITypeDefinition? SpanItem = null)
{
    /// <summary>The type the adapter answers with: <c>T[]</c> for a span, and <see cref="Type"/> otherwise.</summary>
    public ITypeDefinition? BoxedType => SpanItem?.MakeArray() ?? Type;
}

/// <summary>What the override of a class member needs.</summary>
/// <param name="Access">The accessibility the override repeats, such as <c>public</c> or <c>protected internal</c>.</param>
/// <param name="HasBase">False for an abstract member, which has no base member to call.</param>
/// <param name="GetterAccess">The getter's accessibility when it differs from <paramref name="Access"/>, or null.</param>
/// <param name="SetterAccess">The setter's accessibility when it differs from <paramref name="Access"/>, or null.</param>
/// <param name="IsRequired">True for a <c>required</c> property, whose override must be <c>required</c> too.</param>
/// <param name="CanBeNamed">
/// True when the test assembly can name each type in the member's signature, so the typed surface has
/// the member. A protected member that takes or returns a protected nested type is left out.
/// </param>
internal sealed record OverrideModel(string Access, bool HasBase, string? GetterAccess, string? SetterAccess, bool IsRequired, bool CanBeNamed);

/// <summary>A constructor of the mocked class that the class mock repeats and calls.</summary>
/// <param name="Parameters">The parameters, which the mock's constructor passes to the base constructor.</param>
/// <param name="Signature">The constructor as written in a message, such as <c>OrderService(IClock clock)</c>.</param>
internal sealed record ConstructorModel(EquatableArray<ParameterModel> Parameters, string Signature);

/// <summary>
/// An interface return type outside the <c>System</c> namespaces that a recursive mock can stand
/// for. <see cref="ReferenceId"/> and <see cref="Assembly"/> find its symbol again in a later
/// compilation, because a model holds no symbol.
/// </summary>
internal sealed record MockReturnModel(string TypeName, string MockName, string ReferenceId, string Assembly);

internal sealed record DiagnosticModel(string Id, EquatableArray<string> Arguments);

/// <summary>
/// How the <c>Setup()</c> and <c>Calls()</c> surface of one interface reaches a mock of several
/// interfaces. <see cref="Ids"/> holds, at each member ID of the interface's own mock
/// <see cref="MockName"/>, the ID of the same member in the mock of several interfaces.
/// </summary>
internal sealed record SurfaceIdsModel(string MockName, EquatableArray<int> Ids);

/// <summary>
/// Everything the emitter reads for one mocked type. It holds strings, enums, CSharpAuthor type
/// definitions and equatable arrays, and no symbol, syntax node or compilation.
/// </summary>
/// <param name="TypeName">The mocked type as written in a message.</param>
/// <param name="MockName">The generated class name.</param>
/// <param name="Type">The mocked type. For an open generic interface its arguments are the mock class's own type parameters.</param>
/// <param name="TypeParameters">The mock class's type parameters, empty unless the interface is an open generic.</param>
/// <param name="ExternAliases">The extern aliases the generated file declares.</param>
/// <param name="Members">The members, empty when the type is refused.</param>
/// <param name="Diagnostics">VGM0001 when the type is refused, and VGM0003 for each member that throws.</param>
/// <param name="IsObsolete">
/// True when the type or a type in its signatures is obsolete. The mock class is then marked
/// obsolete, because C# reports no use of an obsolete type inside an obsolete one, and
/// <c>[Obsolete(error: true)]</c> cannot be suppressed any other way.
/// </param>
/// <param name="Constructors">The constructors a class mock repeats. Empty for an interface.</param>
/// <param name="IsClass">True when the mocked type is a class, so the mock derives from it and overrides its members.</param>
/// <param name="SetsRequiredMembers">True when the class has <c>required</c> members, so each mock constructor is marked <c>[SetsRequiredMembers]</c>.</param>
/// <param name="IsDelegate">
/// True when the mocked type is a delegate. The mock class has a public <c>Invoke</c> method, the one
/// member, and a static <c>Create</c> method that returns a delegate bound to it.
/// </param>
/// <param name="OtherTypes">
/// The interfaces after the first in <c>Mock.Of&lt;T1, T2&gt;()</c> or <c>Mock.Of&lt;T1, T2, T3&gt;()</c>,
/// which the mock also implements. Empty for a mock of one type. <paramref name="Type"/> is the first.
/// </param>
/// <param name="SurfaceIds">For a mock of several interfaces, the member ID map of each interface's typed surface.</param>
internal sealed record MockModel(
    string TypeName,
    string MockName,
    ITypeDefinition Type,
    EquatableArray<TypeParameterModel> TypeParameters,
    EquatableArray<string> ExternAliases,
    EquatableArray<MockMemberModel> Members,
    EquatableArray<DiagnosticModel> Diagnostics,
    bool IsObsolete = false,
    EquatableArray<ConstructorModel> Constructors = default,
    bool IsClass = false,
    bool SetsRequiredMembers = false,
    bool IsDelegate = false,
    EquatableArray<ITypeDefinition> OtherTypes = default,
    EquatableArray<SurfaceIdsModel> SurfaceIds = default)
{
    /// <summary>True for a mock of several interfaces, which has no typed surface of its own.</summary>
    public bool IsCombined => OtherTypes.Count > 0;

    public bool IsRefused
    {
        get
        {
            foreach (var diagnostic in Diagnostics)
            {
                if (diagnostic.Id == MockDiagnostics.TypeCannotBeMocked.Id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
