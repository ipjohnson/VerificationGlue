using System.Collections.Generic;
using System.Linq;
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
/// <see cref="Type"/> then holds as written in source. <see cref="Construct"/> is set when the runner
/// can construct the parameter's class. <see cref="Fake"/> is set for a <c>[Fake&lt;TService&gt;]</c> parameter.
/// <see cref="GenerateKey"/> is set for a <c>[Generate]</c> parameter: the key that the VerificationGlue.Data generator
/// registers its plan under, the documentation ID of its method, <c>#</c> and its name.
/// </summary>
internal sealed record ParameterModel(
    string Name,
    string Type,
    string TypeName,
    bool IsMock,
    string? ServiceKey,
    string? DefaultValue,
    EquatableArray<AttributeModel> Attributes,
    ScopeModel? Scope = null,
    ConstructModel? Construct = null,
    FakeModel? Fake = null,
    string? GenerateKey = null);

/// <summary>
/// The <c>TService</c> of a <c>[Fake&lt;TService&gt;]</c> parameter, written for <c>typeof</c>, and the VGT0016
/// message the generated factory throws when the runner cannot create the fake, or null when it can.
/// </summary>
internal sealed record FakeModel(string Service, string? Error);

/// <summary>The class to construct for a parameter, written for <c>new</c>, and the parameters of the constructor to call.</summary>
internal sealed record ConstructModel(string Type, EquatableArray<ParameterModel> Parameters);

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

/// <summary>What a test method returns. <see cref="Awaitable"/> is any other awaitable type.</summary>
internal enum ReturnKind
{
    Void,
    Task,
    TaskOfT,
    ValueTask,
    ValueTaskOfT,
    Awaitable,
}

/// <summary>
/// One <c>[Row]</c> that matches its parameters: its segment of the test ID, such as <c>#row(System.Int32:2)</c> or
/// <c>#class-row(System.String:"SqlServer")#2</c>, its values as C# expressions of type <c>object?</c>, and its
/// <c>DisplayName</c>, <c>Skip</c> and <c>Traits</c>.
/// </summary>
internal sealed record RowModel(string Segment, EquatableArray<string> Arguments, string? DisplayName, string? Skip, EquatableArray<TraitModel> Traits);

/// <summary>
/// One <c>[VerifyTest]</c> method that the runner can call. A method with <c>[Row]</c> attributes
/// registers one test for each row in <see cref="Rows"/>, and none when every row is invalid.
/// <see cref="NameFormatter"/> is the global type name of its <c>ITestNameFormatter</c>. A method with
/// <c>[RowSource]</c> or <c>ITestDataSource</c> attributes also registers one test that discovery expands
/// into its rows; <see cref="Sources"/> holds the <c>[RowSource]</c> members that match it. A method with
/// <c>[InvalidData]</c> registers one such test too, and <see cref="InvalidData"/> is its source, or null when the
/// method cannot take its cases (VGT0022).
/// <see cref="ExternAliases"/> are the extern aliases its type names use, including those of the
/// constructor parameters. <see cref="Container"/> builds its container, or is null when the test has
/// none or it cannot be wired (VGT0009, VGT0010). <see cref="MethodLookup"/> is the C# expression that
/// finds the method by reflection, written only for a container that needs a <c>MethodInfo</c>.
/// <see cref="Skips"/> are its <c>[Skip]</c> and <c>[SkipWhen&lt;T&gt;]</c> attributes in the order the runner asks them.
/// <see cref="IsExplicit"/> is true when <c>[Explicit]</c> is on the method or its class.
/// <see cref="OwnProcess"/> is true when <c>[OwnProcess]</c> is on the method or its class.
/// <see cref="AllowNoChecks"/> is the <c>Allow</c> of the nearest <c>[AllowNoChecks]</c>, or with none, true when the
/// compilation references another check library. It is also true when the method checks only through calls that the
/// runner cannot count, such as a <c>[CountsAsCheck]</c> method.
/// <see cref="TimeLimit"/> is the narrowest <c>[TimeLimit]</c>, or null when none applies.
/// <see cref="Attempts"/> is the narrowest <c>[Retry]</c> or <c>[Repeat]</c>, or null when none gives more than one attempt.
/// <see cref="Leases"/> are the pools its tests lease from.
/// <see cref="TypeArguments"/> are the type arguments of one closed form of a generic method, written for the call,
/// and <see cref="TypeArgumentNames"/> are the same types as the display name writes them. Both are empty for a
/// method that is not generic.
/// <see cref="DeclaringType"/> is the class that declares the method when the test runs on a class that inherits
/// it, and null when the test's class declares it. The registration calls the method through that type, so a
/// method of the derived class that hides it with <c>new</c> is not called.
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
    EquatableArray<string> ExternAliases,
    EquatableArray<SkipUseModel> Skips,
    bool IsExplicit,
    TimeLimitModel? TimeLimit,
    AttemptsModel? Attempts,
    EquatableArray<LeaseModel> Leases,
    EquatableArray<string> TypeArguments,
    EquatableArray<string> TypeArgumentNames,
    ITypeDefinition? DeclaringType = null,
    bool OwnProcess = false,
    bool AllowNoChecks = false,
    bool HasInvalidData = false,
    InvalidDataModel? InvalidData = null)
{
    /// <summary>True when the method registers a test that discovery expands into rows.</summary>
    public bool ExpandsAtDiscovery => Sources.Count > 0 || HasDataSourceAttributes || InvalidData is not null;

    /// <summary>True when the method registers one test with no rows.</summary>
    public bool IsPlain => !HasRows && !HasRowSources && !HasDataSourceAttributes && !HasInvalidData;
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

/// <summary>
/// The narrowest <c>[TimeLimit]</c> of a test, in milliseconds, and where it is: the method's full name, the
/// class's full name, or "the assembly" and its name.
/// </summary>
internal sealed record TimeLimitModel(int Milliseconds, string Source);

/// <summary>
/// The narrowest <c>[Retry]</c> or <c>[Repeat]</c> of a test. <see cref="Retry"/> and <see cref="RetryDelay"/>
/// come from a <c>[Retry]</c>, and <see cref="Repeat"/> from a <c>[Repeat]</c>. The other count is 0.
/// </summary>
internal sealed record AttemptsModel(int Retry, int RetryDelay, int Repeat);

/// <summary>A pool that a test leases from: its pooled type, written for <c>typeof</c>, and how many instances the test holds.</summary>
internal sealed record LeaseModel(string Type, int Count);

/// <summary>One <c>[Trait]</c> of a test's class or method.</summary>
internal sealed record TraitModel(string Name, string Value);

/// <summary>
/// The schedule group of a test, from the narrowest <c>[ScheduleGroup]</c> or <c>[NotInParallel]</c> with its limit and
/// whether it runs alone, the groups its class runs after, and its resource keys.
/// </summary>
internal sealed record ScheduleModel(string Group, int MaxParallel, bool Exclusive, EquatableArray<string> RunAfter, EquatableArray<string> Resources)
{
    public const string DefaultGroup = "default";

    /// <summary>The group of a <c>[NotInParallel]</c> without keys, as <c>NotInParallelAttribute.GroupName</c> names it.</summary>
    public const string NotInParallelGroup = "not-in-parallel";
}

/// <summary>
/// The type that declares test methods, as the registration file names it. A class with <c>[Row]</c> attributes
/// registers each of its tests once for each class row in <see cref="ClassRows"/>, and none when every class row
/// is invalid.
/// </summary>
internal sealed record TestClassModel(
    string MetadataName,
    ITypeDefinition Type,
    string Namespace,
    string TypeName,
    bool CanConstruct,
    EquatableArray<ParameterModel> ConstructorParameters,
    EquatableArray<AttributeModel> Attributes,
    bool HasClassRows,
    EquatableArray<RowModel> ClassRows,
    ClassStateModel? State = null);

/// <summary>
/// A test method with its class, before the methods are grouped by class. <see cref="ConstructsUnresolved"/>
/// says which of the assembly's unresolved attributes are written from syntax for this test.
/// </summary>
internal sealed record TestEntry(TestClassModel Class, TestMethodModel Method, UnresolvedAttributes ConstructsUnresolved);

/// <summary>The tests one declaration registers, and the JSON writers for their parameters and their class's fields.</summary>
internal sealed record DiscoveredTests(EquatableArray<TestEntry> Tests, EquatableArray<WriterModel> Writers);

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

/// <summary>When the runner asks a skip condition. The runtime's <c>SkipConditionLevel</c> has the same values.</summary>
internal enum SkipLevel
{
    None,
    Context,
    Services,
}

/// <summary>What a parameter of a skip condition member or constructor takes: a built-in value or a service.</summary>
internal enum BuiltInValue
{
    TestContext,
    CancellationToken,
    Output,
    Service,
}

/// <summary>
/// A parameter of a skip condition member or constructor. For a <see cref="BuiltInValue.Service"/>,
/// <see cref="Name"/> names it, <see cref="Type"/> is its C# type, <see cref="TypeName"/> is the type as a message
/// shows it, <see cref="ServiceKey"/> is the C#
/// of its <c>[FromKeyedServices]</c> key, and <see cref="DefaultValue"/> the C# of its default value.
/// </summary>
internal sealed record SkipParameterModel(BuiltInValue Value, string Name, string Type, string TypeName, string? ServiceKey, string? DefaultValue)
{
    public static SkipParameterModel BuiltIn(BuiltInValue value) => new(value, "", "", "", null, null);
}

/// <summary>How the invoker disposes a condition instance it created.</summary>
internal enum SkipDispose
{
    None,
    Dispose,
    DisposeAsync,
}

/// <summary>What a skip condition member returns: a value, a <c>Task&lt;T&gt;</c> or a <c>ValueTask&lt;T&gt;</c>.</summary>
internal enum SkipAwait
{
    None,
    Task,
    ValueTask,
}

internal enum SkipKind
{
    /// <summary>A <c>[Skip(reason)]</c>.</summary>
    Always,

    /// <summary>A <c>[SkipWhen&lt;T&gt;]</c> whose <c>T</c> fits the shape.</summary>
    Condition,

    /// <summary>A <c>[SkipWhen&lt;T&gt;]</c> whose <c>T</c> does not fit. The test fails with VGT0013.</summary>
    Invalid,
}

/// <summary>
/// The <c>Skip</c>, <c>SkipAsync</c>, <c>Description</c> or <c>DescriptionAsync</c> of a condition.
/// <see cref="Interface"/> is the full name of <c>ISkipCondition</c> or <c>IAsyncSkipCondition</c> when the
/// member is called through it.
/// </summary>
internal sealed record SkipMemberModel(string Name, bool IsMethod, bool IsStatic, string? Interface, SkipAwait Await, EquatableArray<SkipParameterModel> Parameters);

/// <summary>
/// A condition type that fits the shape. <see cref="Type"/> is the C# type, <see cref="Name"/> the name a
/// reason shows, and <see cref="Invoker"/> the generated class that asks it. <see cref="Constructor"/> holds the
/// parameters of the constructor that creates it when a member is an instance member. <see cref="IsClass"/> is
/// true when the invoker of a condition that takes a service asks the container for the instance first, and
/// <see cref="Dispose"/> says how the invoker disposes an instance it created.
/// </summary>
internal sealed record SkipConditionModel(
    string Type,
    string Name,
    string Invoker,
    SkipMemberModel Skip,
    SkipMemberModel? Description,
    EquatableArray<SkipParameterModel> Constructor,
    bool IsClass,
    SkipDispose Dispose,
    EquatableArray<string> ExternAliases)
{
    /// <summary>True when the invoker creates the condition. A negated condition does not call <see cref="Description"/>.</summary>
    public bool NeedsInstance(bool negate) => !Skip.IsStatic || (!negate && Description is { IsStatic: false });

    /// <summary>The highest level that the members the invoker calls and the constructor need together.</summary>
    public SkipLevel Level(bool negate)
    {
        var used = Used(negate).ToList();
        return used.Any(parameter => parameter.Value == BuiltInValue.Service) ? SkipLevel.Services
            : used.Count > 0 ? SkipLevel.Context
            : SkipLevel.None;
    }

    /// <summary>The first service parameter the invoker supplies, or null.</summary>
    public SkipParameterModel? FirstService(bool negate) => Used(negate).FirstOrDefault(parameter => parameter.Value == BuiltInValue.Service);

    /// <summary>The parameters of the members the invoker calls and of the constructor when it creates the condition.</summary>
    private IEnumerable<SkipParameterModel> Used(bool negate) =>
        Skip.Parameters
            .Concat(NeedsInstance(negate) ? Constructor : [])
            .Concat(!negate && Description is not null ? Description.Parameters : []);

    /// <summary>A class name for the invoker of <paramref name="type"/> that no other condition type shares.</summary>
    public static string InvokerName(string type)
    {
        var name = new System.Text.StringBuilder("SkipCondition_");
        foreach (var character in type.StartsWith("global::", System.StringComparison.Ordinal) ? type.Substring(8) : type)
        {
            name.Append(char.IsLetterOrDigit(character) ? character : '_');
        }

        unchecked
        {
            var hash = 2166136261u;
            foreach (var character in type)
            {
                hash = (hash ^ character) * 16777619u;
            }

            return name.Append('_').Append(hash.ToString("x8", System.Globalization.CultureInfo.InvariantCulture)).ToString();
        }
    }
}

/// <summary>
/// One <c>[Skip]</c> or <c>[SkipWhen&lt;T&gt;]</c> of a test. <see cref="Reason"/> is the attribute's reason, and
/// <see cref="ReasonFrom"/> is a derived attribute whose <c>Reason</c> the registration reads. For an invalid
/// condition, <see cref="Name"/> and <see cref="Error"/> give the VGT0013 message, and <see cref="ReportAt"/> is
/// where the generator reports it when only the generator can see the problem.
/// </summary>
internal sealed record SkipUseModel(
    SkipKind Kind,
    SkipLevel Level,
    string? Reason,
    AttributeModel? ReasonFrom,
    bool Negate,
    SkipConditionModel? Condition,
    string? Name,
    string? Error,
    LocationModel? ReportAt);

/// <summary>A source location without a syntax tree, so a model that holds it stays equatable.</summary>
internal sealed record LocationModel(string Path, Microsoft.CodeAnalysis.Text.TextSpan Span, Microsoft.CodeAnalysis.Text.LinePositionSpan LineSpan)
{
    public Microsoft.CodeAnalysis.Location ToLocation() => Microsoft.CodeAnalysis.Location.Create(Path, Span, LineSpan);

    public static LocationModel? Of(Microsoft.CodeAnalysis.AttributeData attribute) =>
        attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() is { } location && location.GetLineSpan() is var span
            ? new LocationModel(span.Path, location.SourceSpan, span.Span)
            : null;
}

/// <summary>The invoker file of one condition type, with the directions the tests use it in.</summary>
internal sealed record SkipInvokerFile(SkipConditionModel Condition, bool When, bool Unless);
