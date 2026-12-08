using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// A test class as compact registration writes it: data of constants and <c>typeof</c>, with its code in a
/// <see cref="TestClassHooks"/>. <see cref="TestRegistry.AddClass"/> keeps it, and discovery creates one
/// <see cref="TestDescriptor"/> for each method, class row and row.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestClassInfo
{
    /// <summary>Creates a class. Generated code calls this.</summary>
    /// <param name="testClass">The type that declares the test methods.</param>
    /// <param name="namespace">The namespace of <paramref name="testClass"/>.</param>
    /// <param name="typeName">The type name without the namespace, with <c>+</c> between nested types.</param>
    /// <param name="filePath">The source file that declares the class.</param>
    /// <param name="methods">The test methods. A hook's method index is the position in this array.</param>
    /// <param name="constructorParameters">The parameters of the constructor that <see cref="TestClassHooks.Create"/> calls, or null for none.</param>
    /// <param name="classRows">The class's <c>[Row]</c> attributes, or null when it has none.</param>
    /// <param name="writesState">True when <see cref="TestClassHooks.WriteState"/> writes the class's fields to the record.</param>
    public TestClassInfo(
        Type testClass,
        string @namespace,
        string typeName,
        string filePath,
        TestMethodInfo[] methods,
        TestParameterInfo[]? constructorParameters = null,
        TestClassRowInfo[]? classRows = null,
        bool writesState = false)
    {
        TestClass = testClass;
        Namespace = @namespace;
        TypeName = typeName;
        FilePath = filePath;
        Methods = methods;
        ConstructorParameters = constructorParameters ?? [];
        ClassRows = classRows ?? [];
        WritesState = writesState;
    }

    /// <summary>The type that declares the test methods.</summary>
    public Type TestClass { get; }

    /// <summary>The namespace of <see cref="TestClass"/>.</summary>
    public string Namespace { get; }

    /// <summary>The type name without the namespace, with <c>+</c> between nested types.</summary>
    public string TypeName { get; }

    /// <summary>The source file that declares the class.</summary>
    public string FilePath { get; }

    /// <summary>The test methods.</summary>
    public IReadOnlyList<TestMethodInfo> Methods { get; }

    /// <summary>The parameters of the constructor that <see cref="TestClassHooks.Create"/> calls.</summary>
    public IReadOnlyList<TestParameterInfo> ConstructorParameters { get; }

    /// <summary>The class's <c>[Row]</c> attributes. Empty when it has none.</summary>
    public IReadOnlyList<TestClassRowInfo> ClassRows { get; }

    /// <summary>True when <see cref="TestClassHooks.WriteState"/> writes the class's fields to the record.</summary>
    public bool WritesState { get; }

    /// <summary>
    /// One test for each method, class row and row, in that order of loops. A method with no rows, or with
    /// data sources, also gets one test without a row. Each test's ID is the method part, the class row segment
    /// and the row segment. Every hook is called lazily, except <see cref="TestClassHooks.RowValues"/> and
    /// <see cref="TestClassHooks.ClassRowValues"/>, whose constants the descriptor holds.
    /// </summary>
    internal List<TestDescriptor> CreateDescriptors(TestClassHooks hooks)
    {
        var fullTypeName = Namespace.Length == 0 ? TypeName : Namespace + "." + TypeName;
        var constructorParameters = Parameters(hooks, ConstructorParameters, TestClassHooks.Constructor);
        Func<IReadOnlyList<Attribute>> classAttributes = hooks.ClassAttributes;
        Action<object?, TestClassState>? writeState = WritesState ? hooks.WriteState : null;
        Func<TestContext, object> create = context => hooks.Create(context) ?? throw TestRuntime.NoConstructor(fullTypeName);
        (TestClassRowInfo? Row, object?[]? Values)[] classRows = ClassRows.Count == 0
            ? [(null, null)]
            : [.. ClassRows.Select((row, index) => ((TestClassRowInfo?)row, (object?[]?)hooks.ClassRowValues(index)))];

        var tests = new List<TestDescriptor>();
        for (var index = 0; index < Methods.Count; index++)
        {
            var method = Methods[index];
            var methodIndex = index;
            var test = new MethodHooks(
                Parameters(hooks, method.Parameters, methodIndex),
                context => hooks.FormatName(methodIndex, context),
                method.HasAttributes ? () => hooks.MethodAttributes(methodIndex) : static () => [],
                (context, instance) => hooks.Invoke(methodIndex, context, instance),
                () => hooks.Method(methodIndex)!,
                method.HasDataSources ? descriptor => hooks.DataSources(methodIndex, descriptor) : null);

            foreach (var (classRow, classValues) in classRows)
            {
                for (var row = 0; row < method.Rows.Count; row++)
                {
                    tests.Add(Descriptor(method, test, classRow, classValues, method.Rows[row], hooks.RowValues(methodIndex, row), null));
                }

                if (method.Rows.Count == 0 || method.HasDataSources)
                {
                    tests.Add(Descriptor(method, test, classRow, classValues, null, [], test.DataSources));
                }
            }
        }

        return tests;

        TestDescriptor Descriptor(
            TestMethodInfo method,
            MethodHooks test,
            TestClassRowInfo? classRow,
            object?[]? classValues,
            TestRowInfo? row,
            object?[] arguments,
            Func<TestDescriptor, IReadOnlyList<ITestDataSource>>? dataSources)
        {
            var settings = method.Settings;
            var schedule = settings.Schedule;
            var attempts = settings.Attempts;
            var skips = settings.SkipConditions.ToList();
            if (row?.Skip is { } rowSkip)
            {
                skips.Insert(0, new TestSkipCondition(rowSkip));
            }

            if (classRow?.Skip is { } classSkip)
            {
                skips.Insert(0, new TestSkipCondition(classSkip));
            }

            return new TestDescriptor(
                method.Id + classRow?.Id + row?.Id,
                test.FormatName,
                arguments,
                TestClass,
                Namespace,
                TypeName,
                method.Name,
                method.ReturnTypeName,
                method.FilePath ?? FilePath,
                method.Line,
                classAttributes,
                test.MethodAttributes,
                method.IsStatic ? [] : constructorParameters,
                test.Parameters,
                method.IsStatic ? null : create,
                test.Invoke,
                schedule.Group,
                schedule.MaxParallel,
                [.. schedule.RunAfter],
                [.. schedule.Resources],
                dataSources,
                [.. settings.Traits.Concat(classRow?.Traits ?? []).Concat(row?.Traits ?? []).Distinct()],
                test.Method,
                settings.Container,
                settings.TakesNoContainer,
                schedule.Exclusive,
                [.. skips],
                settings.IsExplicit,
                attempts.TimeLimit,
                attempts.TimeLimitSource,
                attempts.Retry,
                attempts.RetryDelay,
                attempts.Repeat,
                [.. schedule.Leases],
                row?.DisplayName,
                classValues,
                classRow?.Id,
                classRow?.DisplayName,
                [.. method.TypeArguments],
                writeState,
                settings.OwnProcess,
                settings.AllowNoChecks);
        }
    }

    private static TestParameter[] Parameters(TestClassHooks hooks, IReadOnlyList<TestParameterInfo> parameters, int method) =>
        parameters.Select((parameter, position) => parameter.Create(hooks, method, position)).ToArray();

    /// <summary>The delegates that the tests of one method share.</summary>
    private sealed record MethodHooks(
        TestParameter[] Parameters,
        Func<TestNameContext, string> FormatName,
        Func<IReadOnlyList<Attribute>> MethodAttributes,
        Func<TestContext, object?, ValueTask> Invoke,
        Func<MethodInfo> Method,
        Func<TestDescriptor, IReadOnlyList<ITestDataSource>>? DataSources);
}
