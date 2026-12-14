using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// One registered test. <see cref="TestRegistry"/> creates a descriptor for each <c>[VerifyTest]</c> method, or one
/// for each of its <c>[Row]</c> attributes, from the <see cref="TestClassInfo"/> that generated code adds.
/// A method with <c>[RowSource]</c> or an <see cref="ITestDataSource"/> attribute gets one descriptor that
/// discovery replaces with one descriptor per row.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestDescriptor
{
    private readonly Func<TestNameContext, string> _formatName;
    private readonly Func<MethodInfo>? _method;
    private readonly string? _rowDisplayName;
    private string? _displayName;
    private MethodInfo? _methodInfo;

    /// <summary>Creates a descriptor from the values of a <see cref="TestClassInfo"/> and its hooks.</summary>
    /// <param name="uid">
    /// The stable test ID: the containing type, the method name and the parameter types, then the typed values
    /// of the class row and of the row.
    /// </param>
    /// <param name="formatName">Calls the test's <see cref="ITestNameFormatter"/>.</param>
    /// <param name="arguments">The row values, or an empty array when the test has no rows.</param>
    /// <param name="testClass">The type that declares the test method.</param>
    /// <param name="namespace">The namespace of <paramref name="testClass"/>.</param>
    /// <param name="typeName">The type name without the namespace, with <c>+</c> between nested types.</param>
    /// <param name="methodName">The test method's name.</param>
    /// <param name="returnTypeName">The full name of the return type.</param>
    /// <param name="filePath">The source file that declares the method.</param>
    /// <param name="line">The one-based line of the method name.</param>
    /// <param name="createClassAttributes">Creates the attributes of the class.</param>
    /// <param name="createMethodAttributes">Creates the attributes of the method.</param>
    /// <param name="constructorParameters">The parameters of the constructor that <paramref name="createInstance"/> calls.</param>
    /// <param name="parameters">The parameters of the test method.</param>
    /// <param name="createInstance">Creates the test class, or is null for a static test.</param>
    /// <param name="invoke">Runs the test on the instance.</param>
    /// <param name="scheduleGroup">The schedule group, from the narrowest <c>[ScheduleGroup]</c>.</param>
    /// <param name="maxParallel">The <c>MaxParallel</c> of that <c>[ScheduleGroup]</c>, where 0 means the processor count.</param>
    /// <param name="runAfter">The groups in the <c>[RunAfter]</c> attributes of the class.</param>
    /// <param name="resources">The <c>[Resource]</c> keys of the class and the method.</param>
    /// <param name="createDataSources">
    /// Creates the method's data sources, or is null when its rows are literal or it has none. Discovery
    /// replaces a descriptor that has them with one descriptor per row.
    /// </param>
    /// <param name="traits">The <c>[Trait]</c> names and values of the class and the method, then the row's traits.</param>
    /// <param name="method">
    /// Looks up the test method, or is null. The generator writes it only where a <see cref="MethodInfo"/>
    /// is needed, as a typed <c>typeof(X).GetMethod(...)</c> call.
    /// </param>
    /// <param name="container">Builds the test's container, or is null when the test has none.</param>
    /// <param name="takesNoContainer">
    /// True when a container applies to the test's class or assembly but the test takes nothing from it, so
    /// the runner builds none.
    /// </param>
    /// <param name="exclusive">The <c>Exclusive</c> of the narrowest <c>[ScheduleGroup]</c>.</param>
    /// <param name="skipConditions">
    /// The row's <c>Skip</c>, then the <c>[Skip]</c> and <c>[SkipWhen&lt;T&gt;]</c> attributes of the class and the
    /// method, in the order the runner asks them: the cheapest first.
    /// </param>
    /// <param name="isExplicit">True when <c>[Explicit]</c> is on the method or the class, so the test runs only when a filter names it.</param>
    /// <param name="timeLimit">The milliseconds of the narrowest <c>[TimeLimit]</c>, or 0 for no limit.</param>
    /// <param name="timeLimitSource">Where that <c>[TimeLimit]</c> is, as the timeout's message names it.</param>
    /// <param name="retry">The count of the narrowest <c>[Retry]</c>, or 0 when a <c>[Repeat]</c> or neither applies.</param>
    /// <param name="retryDelay">The <c>Delay</c> of that <c>[Retry]</c> in milliseconds.</param>
    /// <param name="repeat">The count of the narrowest <c>[Repeat]</c>, or 0 when a <c>[Retry]</c> or neither applies.</param>
    /// <param name="leases">
    /// The pools the test leases from: each <c>[Lease&lt;T&gt;]</c> of the method, then each of the class that the
    /// method does not replace, then a lease of 1 for each parameter whose type has a <c>[Pool&lt;T&gt;]</c>.
    /// </param>
    /// <param name="displayName">
    /// The row's <c>DisplayName</c>, which replaces the name that <paramref name="formatName"/> writes, or null.
    /// </param>
    /// <param name="classArguments">
    /// The values of the class row, which go to the first constructor parameters in order, or null when the class
    /// has no class rows.
    /// </param>
    /// <param name="classData">
    /// The class row's segment of <paramref name="uid"/>, such as <c>#class-row(System.String:"SqlServer")</c>, or null.
    /// The runner keys the test's class scope by the class and this segment.
    /// </param>
    /// <param name="classDisplayName">The class row's <c>DisplayName</c>, which replaces its values in the display name, or null.</param>
    /// <param name="methodTypeArguments">
    /// The type arguments of a generic test method's closed form, as the display name writes them, such as <c>Int32</c>,
    /// or null for a method that is not generic.
    /// </param>
    /// <param name="writeState">
    /// Writes the fields of a test class that is not <c>partial</c> to the record, through <c>[UnsafeAccessor]</c>
    /// methods, or is null.
    /// </param>
    /// <param name="ownProcess">True when <c>[OwnProcess]</c> is on the method or the class, so the test runs in a child process.</param>
    /// <param name="allowNoChecks">
    /// The <c>Allow</c> of the nearest <c>[AllowNoChecks]</c>, or true with none when the assembly references another
    /// check library, so the runner does not mark a test that passed with no check. It is also true when the test
    /// checks only through calls that the runner cannot count, such as a <c>[CountsAsCheck]</c> method.
    /// </param>
    internal TestDescriptor(
        string uid,
        Func<TestNameContext, string> formatName,
        object?[] arguments,
        Type testClass,
        string @namespace,
        string typeName,
        string methodName,
        string returnTypeName,
        string filePath,
        int line,
        Func<IReadOnlyList<Attribute>> createClassAttributes,
        Func<IReadOnlyList<Attribute>> createMethodAttributes,
        TestParameter[] constructorParameters,
        TestParameter[] parameters,
        Func<TestContext, object>? createInstance,
        Func<TestContext, object?, ValueTask> invoke,
        string scheduleGroup = ScheduleGroupAttribute.DefaultName,
        int maxParallel = 0,
        string[]? runAfter = null,
        string[]? resources = null,
        Func<TestDescriptor, IReadOnlyList<ITestDataSource>>? createDataSources = null,
        KeyValuePair<string, string>[]? traits = null,
        Func<MethodInfo>? method = null,
        TestContainerBinding? container = null,
        bool takesNoContainer = false,
        bool exclusive = false,
        TestSkipCondition[]? skipConditions = null,
        bool isExplicit = false,
        int timeLimit = 0,
        string? timeLimitSource = null,
        int retry = 0,
        int retryDelay = 0,
        int repeat = 0,
        TestLease[]? leases = null,
        string? displayName = null,
        object?[]? classArguments = null,
        string? classData = null,
        string? classDisplayName = null,
        string[]? methodTypeArguments = null,
        Action<object?, TestClassState>? writeState = null,
        bool ownProcess = false,
        bool allowNoChecks = false)
    {
        WriteState = writeState;
        OwnProcess = ownProcess;
        AllowNoChecks = allowNoChecks;
        MethodTypeArguments = methodTypeArguments ?? [];
        _rowDisplayName = displayName;
        ClassArguments = classArguments ?? [];
        ClassData = classData ?? "";
        ClassDisplayName = classDisplayName;
        Leases = leases ?? [];
        Retry = retry;
        RetryDelay = retryDelay;
        Repeat = repeat;
        TimeLimit = timeLimit;
        TimeLimitSource = timeLimitSource ?? "";
        _method = method;
        IsExplicit = isExplicit;
        SkipConditions = skipConditions ?? [];
        Exclusive = exclusive;
        Container = container;
        TakesNoContainer = takesNoContainer;
        CreateDataSources = createDataSources;
        Traits = traits ?? [];
        ScheduleGroup = scheduleGroup;
        MaxParallel = maxParallel;
        RunAfter = runAfter ?? [];
        Resources = resources ?? [];
        Uid = uid;
        _formatName = formatName;
        Arguments = arguments;
        TestClass = testClass;
        Namespace = @namespace;
        TypeName = typeName;
        MethodName = methodName;
        ReturnTypeName = returnTypeName;
        FilePath = filePath;
        Line = line;
        CreateClassAttributes = createClassAttributes;
        CreateMethodAttributes = createMethodAttributes;
        ConstructorParameters = constructorParameters;
        Parameters = parameters;
        CreateInstance = createInstance;
        Invoke = invoke;
    }

    /// <summary>
    /// The stable test ID: the containing type, the method name and the parameter types, then the typed values
    /// of the class row and of the row.
    /// </summary>
    public string Uid { get; }

    /// <summary>
    /// The name a test explorer shows: the row's <c>DisplayName</c> followed by the class row in square brackets, or
    /// else the name from the test's <see cref="ITestNameFormatter"/>. When the formatter throws, the name comes from
    /// <see cref="DefaultNameFormatter"/>.
    /// </summary>
    public string DisplayName => _displayName ??= _rowDisplayName is null ? FormatName() : _rowDisplayName + DefaultNameFormatter.FormatClassRow(NameContext());

    /// <summary>The row values, which go to the first parameters in order. Empty when the test has no rows.</summary>
    public IReadOnlyList<object?> Arguments { get; }

    /// <summary>The class row values, which go to the first constructor parameters in order. Empty when the class has no class rows.</summary>
    public IReadOnlyList<object?> ClassArguments { get; }

    /// <summary>The class row's segment of <see cref="Uid"/>, or an empty string when the class has no class rows.</summary>
    internal string ClassData { get; }

    /// <summary>The class row's <c>DisplayName</c>, or null.</summary>
    internal string? ClassDisplayName { get; }

    /// <summary>The ID of the test's class scope: the class's full name followed by <see cref="ClassData"/>.</summary>
    internal string ClassScopeUid => FullTypeName + ClassData;

    /// <summary>The type that declares the test method.</summary>
    public Type TestClass { get; }

    /// <summary>The namespace of <see cref="TestClass"/>.</summary>
    public string Namespace { get; }

    /// <summary>The type name without the namespace, with <c>+</c> between nested types.</summary>
    public string TypeName { get; }

    /// <summary>The test method's name.</summary>
    public string MethodName { get; }

    /// <summary>
    /// The type arguments of a generic test method's closed form, as the display name writes them, such as <c>Int32</c>.
    /// Empty for a method that is not generic.
    /// </summary>
    public IReadOnlyList<string> MethodTypeArguments { get; }

    /// <summary>The full names of the parameter types.</summary>
    public IReadOnlyList<string> ParameterTypeNames => Parameters.Select(parameter => parameter.TypeName).ToArray();

    /// <summary>The full name of the return type.</summary>
    public string ReturnTypeName { get; }

    /// <summary>The source file that declares the method.</summary>
    public string FilePath { get; }

    /// <summary>The one-based line of the method name.</summary>
    public int Line { get; }

    /// <summary>Creates the attributes of the class. The runner calls it inside the class scope.</summary>
    public Func<IReadOnlyList<Attribute>> CreateClassAttributes { get; }

    /// <summary>Creates the attributes of the method. The runner calls it inside the test.</summary>
    public Func<IReadOnlyList<Attribute>> CreateMethodAttributes { get; }

    /// <summary>The parameters of the constructor that <see cref="CreateInstance"/> calls.</summary>
    public IReadOnlyList<TestParameter> ConstructorParameters { get; }

    /// <summary>The parameters of the test method.</summary>
    public IReadOnlyList<TestParameter> Parameters { get; }

    /// <summary>Creates the test class when the container does not supply it, or is null for a static test.</summary>
    public Func<TestContext, object>? CreateInstance { get; }

    /// <summary>Runs the test on the instance, which is null for a static test.</summary>
    public Func<TestContext, object?, ValueTask> Invoke { get; }

    /// <summary>
    /// Writes the fields of a test class that is not <c>partial</c> to the record, or is null. It writes the static
    /// fields when the instance is null. A <c>partial</c> class implements <see cref="ITestClassState"/> instead.
    /// </summary>
    public Action<object?, TestClassState>? WriteState { get; }

    /// <summary>The schedule group, from the narrowest <c>[ScheduleGroup]</c>.</summary>
    public string ScheduleGroup { get; }

    /// <summary>The <c>MaxParallel</c> of the narrowest <c>[ScheduleGroup]</c>, where 0 means the processor count.</summary>
    public int MaxParallel { get; }

    /// <summary>The <c>Exclusive</c> of the narrowest <c>[ScheduleGroup]</c>.</summary>
    public bool Exclusive { get; }

    /// <summary>The groups in the <c>[RunAfter]</c> attributes of the class.</summary>
    public IReadOnlyList<string> RunAfter { get; }

    /// <summary>The <c>[Resource]</c> keys of the class and the method, widest first.</summary>
    public IReadOnlyList<string> Resources { get; }

    /// <summary>The pools the test leases from, and how many instances of each it holds while it runs.</summary>
    public IReadOnlyList<TestLease> Leases { get; }

    /// <summary>The <c>[Trait]</c> names and values of the class and the method, class first, then the row's traits.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Traits { get; }

    /// <summary>True when <c>[Explicit]</c> is on the method or the class, so the test runs only when a filter names it.</summary>
    public bool IsExplicit { get; }

    /// <summary>True when <c>[OwnProcess]</c> is on the method or the class, so the test runs in a child process.</summary>
    public bool OwnProcess { get; }

    /// <summary>True when the test may pass with no check, so the runner does not mark it.</summary>
    public bool AllowNoChecks { get; }

    /// <summary>The milliseconds of the narrowest <c>[TimeLimit]</c>, or 0 for no limit.</summary>
    public int TimeLimit { get; }

    /// <summary>Where the narrowest <c>[TimeLimit]</c> is: the method, the class or the assembly.</summary>
    public string TimeLimitSource { get; }

    /// <summary>The count of the narrowest <c>[Retry]</c>: how many more times a failed test runs.</summary>
    public int Retry { get; }

    /// <summary>The milliseconds that the narrowest <c>[Retry]</c> waits between attempts.</summary>
    public int RetryDelay { get; }

    /// <summary>The count of the narrowest <c>[Repeat]</c>: how many times the test runs, or 0 when none applies.</summary>
    public int Repeat { get; }

    /// <summary>The most attempts the test can have. A test without <c>[Retry]</c> or <c>[Repeat]</c> has 1.</summary>
    internal int MaxAttempts => Repeat > 0 ? Repeat : Retry + 1;

    /// <summary>True when a <c>[Retry]</c> or <c>[Repeat]</c> gives the test more than one attempt.</summary>
    internal bool HasAttempts => MaxAttempts > 1;

    /// <summary>The full name of <see cref="TestClass"/>, with <c>+</c> between nested types.</summary>
    internal string FullTypeName => Namespace.Length == 0 ? TypeName : Namespace + "." + TypeName;

    /// <summary>Creates the method's data sources, or is null when it has none.</summary>
    internal Func<TestDescriptor, IReadOnlyList<ITestDataSource>>? CreateDataSources { get; }

    /// <summary>Builds the test's container, or is null when the test has none.</summary>
    internal TestContainerBinding? Container { get; }

    /// <summary>True when the test takes nothing from the container of its class or assembly, so it builds none.</summary>
    internal bool TakesNoContainer { get; }

    /// <summary>The row's <c>Skip</c> and the test's <c>[Skip]</c> and <c>[SkipWhen&lt;T&gt;]</c> conditions, cheapest first.</summary>
    internal IReadOnlyList<TestSkipCondition> SkipConditions { get; }

    /// <summary>The test method from the descriptor's <c>method:</c> lookup, or null when it has none.</summary>
    internal MethodInfo? Method => _method is null ? null : _methodInfo ??= _method();

    /// <summary>Why the method's data sources gave no rows to run. The test fails with it and runs nothing.</summary>
    internal Exception? SourceFailure { get; private init; }

    /// <summary>
    /// One row of this test, with its own ID and values. The row's traits follow the test's, and its skip
    /// reason is asked before the test's skip conditions.
    /// </summary>
    internal TestDescriptor WithRow(string uid, object?[] arguments, string? displayName, string? skip, KeyValuePair<string, string>[] traits) =>
        Copy(
            uid, arguments, null, [.. Leases], displayName, [.. Traits.Concat(traits).Distinct()],
            skip is null ? [.. SkipConditions] : [new TestSkipCondition(skip), .. SkipConditions]);

    /// <summary>This test under its own ID, failing with <paramref name="failure"/> instead of running. It leases nothing, so it waits for no pool.</summary>
    internal TestDescriptor WithSourceFailure(Exception failure) => Copy(Uid, [], failure, [], null, [.. Traits], [.. SkipConditions]);

    /// <summary>This test with no leases.</summary>
    internal TestDescriptor WithoutLeases() => Copy(Uid, [.. Arguments], SourceFailure, [], _rowDisplayName, [.. Traits], [.. SkipConditions]);

    private TestDescriptor Copy(
        string uid, object?[] arguments, Exception? failure, TestLease[] leases, string? displayName, KeyValuePair<string, string>[] traits, TestSkipCondition[] skipConditions) =>
        new(
            uid, _formatName, arguments, TestClass, Namespace, TypeName, MethodName, ReturnTypeName, FilePath, Line,
            CreateClassAttributes, CreateMethodAttributes, [.. ConstructorParameters], [.. Parameters], CreateInstance, Invoke,
            ScheduleGroup, MaxParallel, [.. RunAfter], [.. Resources], null, traits, _method, Container, TakesNoContainer, Exclusive, skipConditions, IsExplicit,
            TimeLimit, TimeLimitSource, Retry, RetryDelay, Repeat, leases, displayName, [.. ClassArguments], ClassData, ClassDisplayName, [.. MethodTypeArguments], WriteState, OwnProcess, AllowNoChecks)
        {
            SourceFailure = failure,
        };

    private TestNameContext NameContext() =>
        new(FullTypeName, MethodName, Parameters, Arguments, ConstructorParameters, ClassArguments, ClassDisplayName, MethodTypeArguments);

    private string FormatName()
    {
        var context = NameContext();
        try
        {
            return _formatName(context);
        }
        catch (Exception)
        {
            return DefaultNameFormatter.Format(context);
        }
    }
}
