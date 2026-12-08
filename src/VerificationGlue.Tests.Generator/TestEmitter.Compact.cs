using System.Collections.Generic;
using System.Linq;
using CSharpAuthor;
using CSharpAuthor.Collections;
using CSharpAuthor.Expressions;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// The compact registration of a test class, which docs/design/tests.md "Compact registration" describes: a
/// <c>TestClassInfo</c> of constants and <c>typeof</c>, each distinct <c>TestSettings</c> once, and a file-scoped
/// <c>TestClassHooks</c> with one <c>case</c> for each test.
/// </summary>
internal static partial class TestEmitter
{
    private static readonly Ex Instance = Ex.Id("instance");
    private static readonly Ex MethodIndex = Ex.Id("method");
    private static readonly Ex RowIndex = Ex.Id("row");
    private static readonly ITypeDefinition Hooks = TypeDefinition.Get(KnownTypes.GeneratedNamespace, "Hooks");
    private static readonly ITypeDefinition ReadOnlyAttributes =
        new GenericTypeDefinition(TypeDefinitionEnum.InterfaceDefinition, "System.Collections.Generic", "IReadOnlyList", new[] { KnownTypes.Attribute });
    private static readonly ITypeDefinition ArgumentOutOfRangeException = TypeDefinition.Get(typeof(System.ArgumentOutOfRangeException));

    /// <summary>
    /// True when the compact shape covers every test of the class. Data sources, name formatters, containers,
    /// skip conditions, <c>WriteState</c>, parameters that are mocks, fakes, constructed or attributed, and copied
    /// using directives keep the <c>TestDescriptor</c> shape.
    /// </summary>
    public static bool CanEmitCompact(TestClassFile file) =>
        Scope(file) is null &&
        file.Class.State is not { Partial: null } &&
        file.Class.ConstructorParameters.All(IsPlain) &&
        file.Methods.All(method =>
            !method.HasRowSources &&
            !method.HasDataSourceAttributes &&
            method.NameFormatter == KnownTypes.DefaultNameFormatter &&
            method.Container is null &&
            method.Skips.Count == 0 &&
            method.MethodLookup is null &&
            method.Parameters.All(IsPlain));

    public static string EmitCompact(TestClassFile file)
    {
        var testClass = file.Class;
        var aliases = file.Methods.SelectMany(method => method.ExternAliases).Distinct().OrderBy(alias => alias, System.StringComparer.Ordinal);
        var source = new CSharpFileDefinition(KnownTypes.GeneratedNamespace);
        var registration = source.AddClass("Registration");
        registration.Modifiers = ComponentModifier.File | ComponentModifier.Static;
        var hooks = source.AddClass("Hooks");
        hooks.Modifiers = ComponentModifier.File | ComponentModifier.Sealed;
        hooks.AddBaseType(KnownTypes.TestClassHooks);

        // The runtime registers a method without rows once, so a method or class whose rows are all invalid,
        // which registers no test, is left out.
        var methods = testClass.HasClassRows && testClass.ClassRows.Count == 0
            ? []
            : file.Methods.Where(method => !method.HasRows || method.Rows.Count > 0).ToList();
        var settings = new Dictionary<SettingsKey, Ex>();
        var filePath = file.Methods.Count > 0 ? file.Methods[0].FilePath : "";
        var methodInfos = methods.Select(method => MethodInfo(method, filePath, Settings(registration, settings, method))).ToArray();

        var arguments = new List<Ex>
        {
            Ex.TypeOf(testClass.Type),
            Ex.Str(testClass.Namespace),
            Ex.Str(testClass.TypeName),
            Ex.Str(filePath),
            methodInfos.Length == 0 ? Ex.Collection() : Ex.NewArrayMultiLine(KnownTypes.TestMethodInfo, methodInfos),
        };

        if (testClass.ConstructorParameters.Count > 0)
        {
            arguments.Add(Ex.Named("constructorParameters", ParameterInfos(testClass.ConstructorParameters)));
        }

        if (testClass.ClassRows.Count > 0)
        {
            arguments.Add(Ex.Named("classRows", Ex.NewArrayMultiLine(
                KnownTypes.TestClassRowInfo,
                testClass.ClassRows.Select(row => Ex.NewTargetTyped(RowInfoArguments(row))).ToArray())));
        }

        var register = AddRegister(registration);
        register.LambdaSyntax = true;
        register.AddIndentedStatement(Ex.Call(KnownTypes.TestRegistry, "AddClass", NewOnLines(KnownTypes.TestClassInfo, arguments.ToArray()), Ex.New(Hooks)));

        AddInvoke(hooks, testClass, methods);
        if (testClass.CanConstruct && methods.Any(method => !method.IsStatic))
        {
            var create = hooks.AddMethod("Create");
            create.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            create.SetReturnType(Object);
            create.AddParameter(KnownTypes.TestContextType, "context");
            create.LambdaSyntax = true;
            create.AddIndentedStatement(Ex.New(testClass.Type, Arguments(testClass.ConstructorParameters, "ConstructorArgument")));
        }

        if (testClass.Attributes.Count > 0)
        {
            var classAttributes = hooks.AddMethod("ClassAttributes");
            classAttributes.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            classAttributes.SetReturnType(ReadOnlyAttributes);
            classAttributes.LambdaSyntax = true;
            classAttributes.AddIndentedStatement(AttributeCollection(testClass.Attributes));
        }

        if (methods.Any(method => method.Attributes.Count > 0))
        {
            var methodAttributes = hooks.AddMethod("MethodAttributes");
            methodAttributes.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            methodAttributes.SetReturnType(ReadOnlyAttributes);
            methodAttributes.AddParameter(typeof(int), "method");
            var cases = methodAttributes.Switch(MethodIndex);
            for (var index = 0; index < methods.Count; index++)
            {
                if (methods[index].Attributes.Count > 0)
                {
                    cases.AddCase(Ex.Int(index)).Return(AttributeCollection(methods[index].Attributes));
                }
            }

            cases.AddDefault().Return(Ex.Collection());
        }

        if (methods.Any(method => method.Rows.Count > 0))
        {
            var rowValues = hooks.AddMethod("RowValues");
            rowValues.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            rowValues.SetReturnType(Object.MakeArray());
            rowValues.AddParameter(typeof(int), "method");
            rowValues.AddParameter(typeof(int), "row");
            rowValues.LambdaSyntax = true;
            var arms = methods
                .Select((method, index) => (method, index))
                .Where(entry => entry.method.Rows.Count > 0)
                .Select(entry => Ex.Arm(Pat.Constant(Ex.Int(entry.index)), RowSwitch(entry.method.Rows)))
                .Append(Ex.Arm(Pat.Discard, OutOfRange(MethodIndex)));
            rowValues.AddIndentedStatement(Ex.Switch(MethodIndex, arms.ToArray()));
        }

        if (testClass.ClassRows.Count > 0)
        {
            var classRowValues = hooks.AddMethod("ClassRowValues");
            classRowValues.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            classRowValues.SetReturnType(Object.MakeArray());
            classRowValues.AddParameter(typeof(int), "row");
            classRowValues.LambdaSyntax = true;
            classRowValues.AddIndentedStatement(RowSwitch(testClass.ClassRows));
        }

        return Write(source, aliases, []);
    }

    /// <summary><c>row switch { 0 =&gt; [values], …, _ =&gt; throw … }</c>, with one arm for each row.</summary>
    private static Ex RowSwitch(EquatableArray<RowModel> rows) =>
        Ex.Switch(
            RowIndex,
            rows.Select((row, index) => Ex.Arm(Pat.Constant(Ex.Int(index)), Ex.Collection(row.Arguments.Select(Code).ToArray())))
                .Append(Ex.Arm(Pat.Discard, OutOfRange(RowIndex)))
                .ToArray());

    private static Ex OutOfRange(Ex parameter) => Ex.Throw(Ex.New(ArgumentOutOfRangeException, Ex.NameOf(parameter)));

    /// <summary>The ID segment of a row or class row, then its display name, skip reason and traits as named arguments when it has them.</summary>
    private static Ex[] RowInfoArguments(RowModel row)
    {
        var arguments = new List<Ex> { TypeNameText(row.Segment) };
        if (row.DisplayName is not null)
        {
            arguments.Add(Ex.Named("displayName", Ex.Str(row.DisplayName)));
        }

        if (row.Skip is not null)
        {
            arguments.Add(Ex.Named("skip", Ex.Str(row.Skip)));
        }

        if (row.Traits.Count > 0)
        {
            arguments.Add(Ex.Named("traits", Traits(row.Traits)));
        }

        return arguments.ToArray();
    }

    private static Ex Traits(IEnumerable<TraitModel> traits) =>
        Ex.NewArray(Trait, traits.Select(trait => Ex.New(Trait, Ex.Str(trait.Name), Ex.Str(trait.Value))).ToArray());

    private static bool IsPlain(ParameterModel parameter) =>
        !parameter.IsMock && parameter.Fake is null && parameter.Construct is null && parameter.Attributes.Count == 0 && parameter.Scope is null;

    /// <summary>
    /// <c>Invoke</c> with one <c>case</c> for each method and no state machine: a <c>Task</c> or a <c>ValueTask</c> is
    /// returned as a <c>ValueTask</c>, and any other awaitable is awaited in a static async method of its own.
    /// </summary>
    private static void AddInvoke(ClassDefinition hooks, TestClassModel testClass, IReadOnlyList<TestMethodModel> methods)
    {
        var invoke = hooks.AddMethod("Invoke");
        invoke.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
        invoke.SetReturnType(KnownTypes.ValueTask);
        invoke.AddParameter(typeof(int), "method");
        invoke.AddParameter(KnownTypes.TestContextType, "context");
        invoke.AddParameter(Object, "instance");
        var cases = invoke.Switch(MethodIndex);
        for (var index = 0; index < methods.Count; index++)
        {
            var method = methods[index];
            var call = CallTarget(testClass, method).Call(CallName(method), Arguments(method.Parameters, "Argument"));
            var arm = cases.AddCase(Ex.Int(index));
            switch (method.Return)
            {
                case ReturnKind.Void:
                    arm.AddIndentedStatement(call);
                    arm.Return(Ex.Default());
                    break;
                case ReturnKind.Task or ReturnKind.TaskOfT:
                    arm.Return(Ex.New(KnownTypes.ValueTask, call));
                    break;
                case ReturnKind.ValueTask:
                    arm.Return(call);
                    break;
                case ReturnKind.ValueTaskOfT:
                    arm.Return(Ex.New(KnownTypes.ValueTask, call.Call("AsTask")));
                    break;
                default:
                    var awaits = hooks.AddMethod("Invoke" + index);
                    awaits.Modifiers = ComponentModifier.Private | ComponentModifier.Static | ComponentModifier.Async;
                    awaits.SetReturnType(KnownTypes.ValueTask);
                    awaits.AddParameter(KnownTypes.TestContextType, "context");
                    awaits.AddParameter(Object, "instance");
                    awaits.AddIndentedStatement(Ex.Await(call));
                    arm.Return(Ex.Id("Invoke" + index).Invoke(Context, Instance));
                    break;
            }
        }

        cases.AddDefault().Throw(ArgumentOutOfRangeException, Ex.NameOf(MethodIndex));
    }

    /// <summary><c>new("Name", "ID", TestReturn.Void, line, parameters, settings)</c>, with the named arguments it needs.</summary>
    private static Ex MethodInfo(TestMethodModel method, string classFilePath, Ex settings)
    {
        var returns = method switch
        {
            { Return: ReturnKind.Void, ReturnTypeName: "System.Void" } => "Void",
            { Return: ReturnKind.Task, ReturnTypeName: "System.Threading.Tasks.Task" } => "Task",
            { Return: ReturnKind.ValueTask, ReturnTypeName: "System.Threading.Tasks.ValueTask" } => "ValueTask",
            _ => "Other",
        };

        var arguments = new List<Ex>
        {
            Ex.Str(method.Name),
            TypeNameText(method.Uid),
            Ex.On(KnownTypes.TestReturn, returns),
            Ex.Int(method.Line),
            ParameterInfos(method.Parameters),
            settings,
        };

        if (method.Rows.Count > 0)
        {
            arguments.Add(Ex.Named("rows", Ex.NewArrayMultiLine(KnownTypes.TestRowInfo, method.Rows.Select(row => Ex.NewTargetTyped(RowInfoArguments(row))).ToArray())));
        }

        if (method.TypeArgumentNames.Count > 0)
        {
            arguments.Add(Ex.Named("typeArguments", Strings(method.TypeArgumentNames)));
        }

        if (method.Attributes.Count > 0)
        {
            arguments.Add(Ex.Named("hasAttributes", Ex.True));
        }

        if (method.IsStatic)
        {
            arguments.Add(Ex.Named("isStatic", Ex.True));
        }

        if (returns == "Other")
        {
            arguments.Add(Ex.Named("returnTypeName", Ex.Str(method.ReturnTypeName)));
        }

        if (method.FilePath != classFilePath)
        {
            arguments.Add(Ex.Named("filePath", Ex.Str(method.FilePath)));
        }

        return Ex.NewTargetTyped(arguments.ToArray());
    }

    private static Ex ParameterInfos(EquatableArray<ParameterModel> parameters)
    {
        if (parameters.Count == 0)
        {
            return Ex.Collection();
        }

        return Ex.NewArrayMultiLine(KnownTypes.TestParameterInfo, parameters.Select(parameter =>
        {
            var arguments = new List<Ex> { Ex.Str(parameter.Name), TypeOf(parameter.Type), TypeNameText(parameter.TypeName) };
            if (parameter.DefaultValue is not null)
            {
                arguments.Add(Ex.On(KnownTypes.TestParameterFlags, "HasDefaultValue"));
            }

            if (parameter.ServiceKey is not null)
            {
                arguments.Add(Ex.Named("serviceKey", Code(parameter.ServiceKey)));
            }

            if (parameter.DefaultValue is not null)
            {
                arguments.Add(Ex.Named("defaultValue", Code(parameter.DefaultValue)));
            }

            return Ex.NewTargetTyped(arguments.ToArray());
        }).ToArray());
    }

    /// <summary>
    /// The field of the method's settings. Each distinct set gets one <c>static readonly</c> field, in the order
    /// of the first method that has it.
    /// </summary>
    private static Ex Settings(ClassDefinition registration, Dictionary<SettingsKey, Ex> fields, TestMethodModel method)
    {
        var key = new SettingsKey(
            method.Traits.Distinct().ToArray(),
            method.IsExplicit,
            method.OwnProcess,
            method.TakesNoContainer,
            method.Schedule,
            method.Leases,
            method.TimeLimit,
            method.Attempts,
            method.AllowNoChecks);
        if (fields.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var name = "s_settings" + fields.Count;
        var field = registration.AddField(KnownTypes.TestSettings, name);
        field.Modifiers = ComponentModifier.Private | ComponentModifier.Static | ComponentModifier.Readonly;
        field.InitializeValue = NewOnLines(KnownTypes.TestSettings, SettingsArguments(key));
        var reference = Ex.Id(name);
        fields.Add(key, reference);
        return reference;
    }

    private static Ex[] SettingsArguments(SettingsKey key)
    {
        var arguments = new List<Ex>();
        if (key.Traits.Count > 0)
        {
            arguments.Add(Ex.Named("traits", Traits(key.Traits)));
        }

        if (key.IsExplicit)
        {
            arguments.Add(Ex.Named("isExplicit", Ex.True));
        }

        if (key.OwnProcess)
        {
            arguments.Add(Ex.Named("ownProcess", Ex.True));
        }

        if (key.TakesNoContainer)
        {
            arguments.Add(Ex.Named("takesNoContainer", Ex.True));
        }

        if (Schedule(key.Schedule, key.Leases) is { } schedule)
        {
            arguments.Add(Ex.Named("schedule", schedule));
        }

        if (Attempts(key.TimeLimit, key.Attempts) is { } attempts)
        {
            arguments.Add(Ex.Named("attempts", attempts));
        }

        if (key.AllowNoChecks)
        {
            arguments.Add(Ex.Named("allowNoChecks", Ex.True));
        }

        return arguments.ToArray();
    }

    /// <summary>A <c>TestSchedule</c>, or null for the default group with no resources and no leases.</summary>
    private static Ex? Schedule(ScheduleModel schedule, EquatableArray<LeaseModel> leases)
    {
        var arguments = new List<Ex>();
        if (schedule.Group != ScheduleModel.DefaultGroup)
        {
            arguments.Add(Ex.Named("group", Ex.Str(schedule.Group)));
        }

        if (schedule.MaxParallel != 0)
        {
            arguments.Add(Ex.Named("maxParallel", Ex.Int(schedule.MaxParallel)));
        }

        if (schedule.Exclusive)
        {
            arguments.Add(Ex.Named("exclusive", Ex.True));
        }

        if (schedule.RunAfter.Count > 0)
        {
            arguments.Add(Ex.Named("runAfter", Strings(schedule.RunAfter)));
        }

        if (schedule.Resources.Count > 0)
        {
            arguments.Add(Ex.Named("resources", Strings(schedule.Resources)));
        }

        if (leases.Count > 0)
        {
            arguments.Add(Ex.Named("leases", Ex.NewArray(KnownTypes.TestLease, leases.Select(lease => Ex.New(KnownTypes.TestLease, TypeOf(lease.Type), Ex.Int(lease.Count))).ToArray())));
        }

        return arguments.Count == 0 ? null : Ex.New(KnownTypes.TestSchedule, arguments.ToArray());
    }

    /// <summary>A <c>TestAttempts</c>, or null when the test has no time limit and one attempt.</summary>
    private static Ex? Attempts(TimeLimitModel? timeLimit, AttemptsModel? attempts)
    {
        var arguments = new List<Ex>();
        if (timeLimit is not null)
        {
            arguments.Add(Ex.Named("timeLimit", Ex.Int(timeLimit.Milliseconds)));
            arguments.Add(Ex.Named("timeLimitSource", Ex.Str(timeLimit.Source)));
        }

        if (attempts is { Repeat: > 0 })
        {
            arguments.Add(Ex.Named("repeat", Ex.Int(attempts.Repeat)));
        }
        else if (attempts is not null)
        {
            arguments.Add(Ex.Named("retry", Ex.Int(attempts.Retry)));
            if (attempts.RetryDelay > 0)
            {
                arguments.Add(Ex.Named("retryDelay", Ex.Int(attempts.RetryDelay)));
            }
        }

        return arguments.Count == 0 ? null : Ex.New(KnownTypes.TestAttempts, arguments.ToArray());
    }

    private static Ex AttributeCollection(EquatableArray<AttributeModel> attributes) =>
        Ex.Collection(attributes.Select(New).ToArray());

    /// <summary>The values of one <c>TestSettings</c>. Methods with equal keys share one field.</summary>
    private sealed record SettingsKey(
        EquatableArray<TraitModel> Traits,
        bool IsExplicit,
        bool OwnProcess,
        bool TakesNoContainer,
        ScheduleModel Schedule,
        EquatableArray<LeaseModel> Leases,
        TimeLimitModel? TimeLimit,
        AttemptsModel? Attempts,
        bool AllowNoChecks);
}
