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
    private static readonly Ex Position = Ex.Id("position");
    private static readonly Ex ConstructorIndex = Ex.On(KnownTypes.TestClassHooks, "Constructor");
    private static readonly ITypeDefinition MethodInfoType = TypeDefinition.Get(typeof(System.Reflection.MethodInfo)).MakeNullable();
    private static readonly ITypeDefinition Hooks = TypeDefinition.Get(KnownTypes.GeneratedNamespace, "Hooks");
    private static readonly ITypeDefinition ReadOnlyAttributes =
        new GenericTypeDefinition(TypeDefinitionEnum.InterfaceDefinition, "System.Collections.Generic", "IReadOnlyList", new[] { KnownTypes.Attribute });
    private static readonly ITypeDefinition ArgumentOutOfRangeException = TypeDefinition.Get(typeof(System.ArgumentOutOfRangeException));
    private static readonly ITypeDefinition TestClassState = TypeDefinition.Get(KnownTypes.TestsNamespace, "TestClassState");
    private static readonly ITypeDefinition ReadOnlyDataSources = new GenericTypeDefinition(
        TypeDefinitionEnum.InterfaceDefinition,
        "System.Collections.Generic",
        "IReadOnlyList",
        new[] { TypeDefinition.Get(TypeDefinitionEnum.InterfaceDefinition, KnownTypes.TestsNamespace, "ITestDataSource") });

    public static string Emit(TestClassFile file)
    {
        var testClass = file.Class;
        var scope = Scope(file);
        var source = NewFile(scope, out var addClass);
        var registration = addClass("Registration");
        registration.Modifiers = ComponentModifier.File | ComponentModifier.Static;
        var hooks = addClass("Hooks");
        hooks.Modifiers = ComponentModifier.File | ComponentModifier.Sealed;
        hooks.AddBaseType(KnownTypes.TestClassHooks);

        // The runtime registers a method without rows once, so a method or class that registers no test is left
        // out: one whose rows are all invalid, or whose row sources are all invalid and that has no other data source.
        var methods = testClass.HasClassRows && testClass.ClassRows.Count == 0
            ? []
            : file.Methods.Where(method => method.Rows.Count > 0 || method.IsPlain || method.ExpandsAtDiscovery).ToList();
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

        var writeState = testClass.State is { Partial: null } state ? ClassStateEmitter.WriteMethod(state) : null;
        if (writeState is not null)
        {
            arguments.Add(Ex.Named("writesState", Ex.True));
        }

        // In a copied scope the namespace is the test file's, so the file-local Hooks is named as it binds there.
        var newHooks = scope is null ? Ex.New(Hooks) : Ex.RawAt(ExPrecedence.Primary, "new Hooks()");
        var register = AddRegister(registration);
        register.LambdaSyntax = true;
        register.AddIndentedStatement(Ex.Call(KnownTypes.TestRegistry, "AddClass", NewOnLines(KnownTypes.TestClassInfo, arguments.ToArray()), newHooks));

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

        var parameters = testClass.ConstructorParameters
            .Select((parameter, position) => new HookParameter(ConstructorIndex, true, position, parameter))
            .Concat(methods.SelectMany((method, index) => method.Parameters.Select((parameter, position) => new HookParameter(Ex.Int(index), false, position, parameter))))
            .ToList();
        AddParameterHook(hooks, "CreateMock", parameters.Where(entry => entry.Parameter.IsMock), entry => NewMock(entry.Parameter));
        AddParameterHook(hooks, "CreateFake", parameters.Where(entry => entry.Parameter.Fake is not null), entry => NewFake(entry.Parameter, entry.Parameter.Fake!));
        AddParameterHook(
            hooks,
            "Construct",
            parameters.Where(entry => entry.Parameter.Fake is null && entry.Parameter.Construct is not null),
            entry => NewConstructed(entry.Parameter.Construct!, Context.Dot(entry.IsConstructor ? "ConstructorParameters" : "Parameters").Index(Ex.Int(entry.Position))),
            takesContext: true);
        AddParameterHook(
            hooks,
            "Generate",
            parameters.Where(entry => entry.Parameter.GenerateKey is not null),
            entry => NewGenerated(entry.Parameter, Context.Dot(entry.IsConstructor ? "ConstructorParameters" : "Parameters").Index(Ex.Int(entry.Position))),
            takesContext: true);

        if (parameters.Any(entry => entry.Parameter.Attributes.Count > 0))
        {
            var parameterAttributes = hooks.AddMethod("ParameterAttributes");
            parameterAttributes.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            parameterAttributes.SetReturnType(ReadOnlyAttributes);
            parameterAttributes.AddParameter(typeof(int), "method");
            parameterAttributes.AddParameter(typeof(int), "position");
            var cases = parameterAttributes.Switch(Ex.Tuple(MethodIndex, Position));
            foreach (var entry in parameters.Where(entry => entry.Parameter.Attributes.Count > 0))
            {
                cases.AddCase(Ex.Tuple(entry.Method, Ex.Int(entry.Position))).Return(AttributeCollection(entry.Parameter.Attributes));
            }

            cases.AddDefault().Return(Ex.Collection());
        }

        if (methods.Any(method => method.NameFormatter != KnownTypes.DefaultNameFormatter))
        {
            var formatName = hooks.AddMethod("FormatName");
            formatName.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            formatName.SetReturnType(String);
            formatName.AddParameter(typeof(int), "method");
            formatName.AddParameter(KnownTypes.TestNameContext, "context");
            var cases = formatName.Switch(MethodIndex);
            for (var index = 0; index < methods.Count; index++)
            {
                if (methods[index].NameFormatter != KnownTypes.DefaultNameFormatter)
                {
                    cases.AddCase(Ex.Int(index)).Return(Code(methods[index].NameFormatter).Call("Format", Ex.InArg(Context)));
                }
            }

            cases.AddDefault().Return(Code(KnownTypes.DefaultNameFormatter).Call("Format", Ex.InArg(Context)));
        }

        if (methods.Any(method => method.MethodLookup is not null))
        {
            var lookup = hooks.AddMethod("Method");
            lookup.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            lookup.SetReturnType(MethodInfoType);
            lookup.AddParameter(typeof(int), "method");
            lookup.LambdaSyntax = true;
            var arms = methods
                .Select((method, index) => (method, index))
                .Where(entry => entry.method.MethodLookup is not null)
                .Select(entry => Ex.Arm(Pat.Constant(Ex.Int(entry.index)), Code(entry.method.MethodLookup!)))
                .Append(Ex.Arm(Pat.Discard, Ex.Null));
            lookup.AddIndentedStatement(Ex.Switch(MethodIndex, arms.ToArray()));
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

        if (methods.Any(method => method.ExpandsAtDiscovery))
        {
            var dataSources = hooks.AddMethod("DataSources");
            dataSources.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            dataSources.SetReturnType(ReadOnlyDataSources);
            dataSources.AddParameter(typeof(int), "method");
            dataSources.AddParameter(KnownTypes.TestDescriptor, "test");
            dataSources.LambdaSyntax = true;
            var arms = methods
                .Select((method, index) => (method, index))
                .Where(entry => entry.method.ExpandsAtDiscovery)
                .Select(entry => Ex.Arm(Pat.Constant(Ex.Int(entry.index)), DataSourcesCall(entry.method)))
                .Append(Ex.Arm(Pat.Discard, OutOfRange(MethodIndex)));
            dataSources.AddIndentedStatement(Ex.Switch(MethodIndex, arms.ToArray()));
        }

        if (writeState is not null)
        {
            var write = hooks.AddMethod("WriteState");
            write.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
            write.AddParameter(Object, "instance");
            write.AddParameter(TestClassState, "state");
            write.LambdaSyntax = true;
            write.AddIndentedStatement(Code(writeState).Invoke(Instance, Ex.Id("state")));
        }

        return Write(source, ExternAliases(file, scope), scope?.Usings ?? []);
    }

    /// <summary><c>row switch { 0 =&gt; [values], …, _ =&gt; throw … }</c>, with one arm for each row.</summary>
    private static Ex RowSwitch(EquatableArray<RowModel> rows) =>
        Ex.Switch(
            RowIndex,
            rows.Select((row, index) => Ex.Arm(Pat.Constant(Ex.Int(index)), Ex.Collection(row.Arguments.Select(Code).ToArray())))
                .Append(Ex.Arm(Pat.Discard, OutOfRange(RowIndex)))
                .ToArray());

    private static Ex OutOfRange(Ex parameter) => Ex.Throw(Ex.New(ArgumentOutOfRangeException, Ex.NameOf(parameter)));

    /// <summary>
    /// A hook that takes a method index and a parameter position, such as <c>CreateMock</c>, as a
    /// <c>(method, position) switch</c> with one arm for each of <paramref name="parameters"/>. Nothing is
    /// written when there are none.
    /// </summary>
    private static void AddParameterHook(
        ClassDefinition hooks,
        string name,
        IEnumerable<HookParameter> parameters,
        System.Func<HookParameter, Ex> create,
        bool takesContext = false)
    {
        var arms = parameters
            .Select(entry => Ex.Arm(Pat.Positional(null!, Pat.Constant(entry.Method), Pat.Constant(Ex.Int(entry.Position))), create(entry)))
            .ToList();
        if (arms.Count == 0)
        {
            return;
        }

        var hook = hooks.AddMethod(name);
        hook.Modifiers = ComponentModifier.Public | ComponentModifier.Override;
        hook.SetReturnType(TypeDefinition.Get(typeof(object)));
        hook.AddParameter(typeof(int), "method");
        hook.AddParameter(typeof(int), "position");
        if (takesContext)
        {
            hook.AddParameter(KnownTypes.TestContextType, "context");
        }

        hook.LambdaSyntax = true;
        arms.Add(Ex.Arm(Pat.Discard, OutOfRange(MethodIndex)));
        hook.AddIndentedStatement(Ex.Switch(Ex.Tuple(MethodIndex, Position), arms.ToArray()));
    }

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

        if (method.ExpandsAtDiscovery)
        {
            arguments.Add(Ex.Named("hasDataSources", Ex.True));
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
            var flags = new List<string>();
            if (parameter.IsMock)
            {
                flags.Add("Mock");
            }

            if (parameter.Fake is not null)
            {
                flags.Add("Fake");
            }
            else if (parameter.Construct is not null)
            {
                flags.Add("Construct");
            }

            if (parameter.DefaultValue is not null)
            {
                flags.Add("HasDefaultValue");
            }

            if (parameter.GenerateKey is not null)
            {
                flags.Add("Generate");
            }

            if (flags.Count > 0)
            {
                arguments.Add(flags.Select(flag => Ex.On(KnownTypes.TestParameterFlags, flag)).Aggregate(Ex.BitOr));
            }

            if (parameter.ServiceKey is not null)
            {
                arguments.Add(Ex.Named("serviceKey", Code(parameter.ServiceKey)));
            }

            if (parameter.DefaultValue is not null)
            {
                arguments.Add(Ex.Named("defaultValue", Code(parameter.DefaultValue)));
            }

            if (parameter.Fake is { } fake)
            {
                arguments.Add(Ex.Named("fakeService", TypeOf(fake.Service)));
            }

            return Ex.NewTargetTyped(arguments.ToArray());
        }).ToArray());
    }

    /// <summary>
    /// The field of the method's settings. Each distinct set gets one <c>static readonly</c> field, in the order
    /// of the first method that has it. The key leaves out where a skip condition is reported, so methods
    /// with the same <c>[SkipWhen&lt;T&gt;]</c> share a field.
    /// </summary>
    private static Ex Settings(ClassDefinition registration, Dictionary<SettingsKey, Ex> fields, TestMethodModel method)
    {
        var key = new SettingsKey(
            method.Traits.Distinct().ToArray(),
            method.IsExplicit,
            method.OwnProcess,
            method.Container,
            method.TakesNoContainer,
            method.Skips.Select(skip => skip with { ReportAt = null }).ToArray(),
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

        if (key.Container is { } container)
        {
            arguments.Add(Ex.Named("container", ContainerBinding(container)));
        }

        if (key.TakesNoContainer)
        {
            arguments.Add(Ex.Named("takesNoContainer", Ex.True));
        }

        if (key.Skips.Count > 0)
        {
            arguments.Add(Ex.Named("skipConditions", Ex.NewArrayMultiLine(KnownTypes.TestSkipCondition, key.Skips.Select(SkipCondition).ToArray())));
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

    /// <summary>
    /// A parameter of the constructor or of a method, with the method index that its hooks take:
    /// <c>TestClassHooks.Constructor</c> for a constructor parameter.
    /// </summary>
    private sealed record HookParameter(Ex Method, bool IsConstructor, int Position, ParameterModel Parameter);

    /// <summary>The values of one <c>TestSettings</c>. Methods with equal keys share one field.</summary>
    private sealed record SettingsKey(
        EquatableArray<TraitModel> Traits,
        bool IsExplicit,
        bool OwnProcess,
        ContainerBindingModel? Container,
        bool TakesNoContainer,
        EquatableArray<SkipUseModel> Skips,
        ScheduleModel Schedule,
        EquatableArray<LeaseModel> Leases,
        TimeLimitModel? TimeLimit,
        AttemptsModel? Attempts,
        bool AllowNoChecks);
}
