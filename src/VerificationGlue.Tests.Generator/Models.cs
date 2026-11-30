using CSharpAuthor;
using CSharpAuthor.Collections;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// An attribute to create for extension points: its type, its constructor arguments and its named
/// arguments, each already written as a C# expression.
/// </summary>
internal sealed record AttributeModel(ITypeDefinition Type, EquatableArray<string> Arguments, EquatableArray<NamedArgumentModel> NamedArguments);

internal sealed record NamedArgumentModel(string Name, string Value);

/// <summary>
/// One parameter of a test method or of its class's constructor. <see cref="Type"/> is the C# type
/// for <c>typeof</c> and casts, and <see cref="TypeName"/> is the type as the test ID writes it.
/// <see cref="ServiceKey"/> and <see cref="DefaultValue"/> are C# expressions, or null when absent.
/// <see cref="Scope"/> is set when the type names a type the compilation cannot resolve, which
/// <see cref="Type"/> then holds as written in source.
/// </summary>
internal sealed record ParameterModel(
    string Name,
    string Type,
    string TypeName,
    bool IsMock,
    string? ServiceKey,
    string? DefaultValue,
    EquatableArray<AttributeModel> Attributes,
    ScopeModel? Scope = null);

/// <summary>
/// The directives and namespace declarations of the file that declares a parameter: the extern aliases
/// and the using directives of the compilation unit, without global usings, then each enclosing
/// namespace declaration from the outermost, as written.
/// </summary>
internal sealed record ScopeModel(
    string FilePath,
    EquatableArray<string> ExternAliases,
    EquatableArray<string> Usings,
    EquatableArray<NamespaceScopeModel> Namespaces);

/// <summary>One namespace declaration: its name and its extern alias and using directives, as written.</summary>
internal sealed record NamespaceScopeModel(string Name, EquatableArray<string> Directives);

internal enum ReturnKind
{
    Void,
    Awaitable,
}

/// <summary>One <c>[Row]</c> that matches its parameters: its test ID and its values as C# expressions of type <c>object?</c>.</summary>
internal sealed record RowModel(string Uid, EquatableArray<string> Arguments);

/// <summary>
/// One <c>[VerifyTest]</c> method that the runner can call. A method with <c>[Row]</c> attributes
/// registers one test for each row in <see cref="Rows"/>, and none when every row is invalid.
/// <see cref="NameFormatter"/> is the global type name of its <c>ITestNameFormatter</c>. A method with
/// <c>[RowSource]</c> or <c>ITestDataSource</c> attributes also registers one test that discovery expands
/// into its rows; <see cref="Sources"/> holds the <c>[RowSource]</c> members that match it.
/// <see cref="ExternAliases"/> are the extern aliases its type names use, including those of the
/// constructor parameters. <see cref="Container"/> builds its container, or is null when the test has
/// none or it cannot be wired (VGT0009, VGT0010). <see cref="MethodLookup"/> is the C# expression that
/// finds the method by reflection, written only for a container that needs a <c>MethodInfo</c>.
/// </summary>
internal sealed record TestMethodModel(
    string Name,
    string Uid,
    string FilePath,
    int Line,
    bool IsStatic,
    ReturnKind Return,
    string ReturnTypeName,
    EquatableArray<ParameterModel> Parameters,
    bool WillRewrite,
    EquatableArray<AttributeModel> Attributes,
    bool HasRows,
    EquatableArray<RowModel> Rows,
    string NameFormatter,
    ScheduleModel Schedule,
    bool HasRowSources,
    EquatableArray<RowSourceModel> Sources,
    bool HasDataSourceAttributes,
    EquatableArray<TraitModel> Traits,
    ContainerBindingModel? Container,
    bool TakesNoContainer,
    string? MethodLookup,
    EquatableArray<string> ExternAliases)
{
    /// <summary>True when the method registers a test that discovery expands into rows.</summary>
    public bool ExpandsAtDiscovery => Sources.Count > 0 || HasDataSourceAttributes;

    /// <summary>True when the method registers one test with no rows.</summary>
    public bool IsPlain => !HasRows && !HasRowSources && !HasDataSourceAttributes;
}

/// <summary>
/// The <c>TestContainerBinding</c> of a test. For a bootstrap, <see cref="Type"/> is its C# type, and
/// <see cref="IsExplicit"/> is true when it implements <c>BuildAsync</c> explicitly, so the registration
/// calls it through <c>TestRuntime.BuildContainerAsync&lt;T&gt;</c>. For a DependencyModules container,
/// <see cref="Type"/> is the module that <c>[Container&lt;T&gt;]</c> names and the container creates with
/// <c>new T()</c>, or null when the module attributes in scope supply every module.
/// </summary>
internal sealed record ContainerBindingModel(ContainerKind Kind, string? Type, bool IsExplicit, bool SupportsChildOverrides);

internal enum ContainerKind
{
    Bootstrap,
    Modules,
}

/// <summary>One <c>[Trait]</c> of a test's class or method.</summary>
internal sealed record TraitModel(string Name, string Value);

/// <summary>
/// The schedule group of a test, from the narrowest <c>[ScheduleGroup]</c> with its limit and whether it
/// runs alone, the groups its class runs after, and its resource keys.
/// </summary>
internal sealed record ScheduleModel(string Group, int MaxParallel, bool Exclusive, EquatableArray<string> RunAfter, EquatableArray<string> Resources)
{
    public const string DefaultGroup = "default";

    public bool IsDefault => Group == DefaultGroup && MaxParallel == 0 && !Exclusive && RunAfter.Count == 0 && Resources.Count == 0;
}

/// <summary>The type that declares test methods, as the registration file names it.</summary>
internal sealed record TestClassModel(
    string MetadataName,
    ITypeDefinition Type,
    string Namespace,
    string TypeName,
    bool CanConstruct,
    EquatableArray<ParameterModel> ConstructorParameters,
    EquatableArray<AttributeModel> Attributes);

/// <summary>
/// A test method with its class, before the methods are grouped by class. <see cref="ConstructsUnresolved"/>
/// says which of the assembly's unresolved attributes are written from syntax for this test.
/// </summary>
internal sealed record TestEntry(TestClassModel Class, TestMethodModel Method, UnresolvedAttributes ConstructsUnresolved);

/// <summary>
/// Which unresolved attributes a registration writes from their syntax, as <c>new XAttribute(args)</c>.
/// A larger value writes more. <see cref="Modules"/> writes an attribute whose name finds a class marked
/// <c>[DependencyModule]</c>, for a test with a DependencyModules container. <see cref="AnyType"/> also
/// writes one whose name finds any one type, for a test under <c>[ServiceCollection]</c>.
/// </summary>
internal enum UnresolvedAttributes
{
    None,
    Modules,
    AnyType,
}

/// <summary>A class and its test methods, in source order. One registration file each.</summary>
internal sealed record TestClassFile(TestClassModel Class, EquatableArray<TestMethodModel> Methods);
