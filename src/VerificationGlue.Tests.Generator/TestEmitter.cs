using System.Collections.Generic;
using System.Linq;
using System.Text;
using CSharpAuthor;
using CSharpAuthor.Collections;
using CSharpAuthor.Expressions;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// Writes the registration file of one test class: a module initializer that adds a
/// <c>TestDescriptor</c> per test to <c>TestRegistry</c>.
/// </summary>
internal static partial class TestEmitter
{
    public const string AssemblyAttributesHintName = "VerificationGlue.Tests.AssemblyAttributes.g.cs";
    public const string DependencyModulesHintName = "VerificationGlue.Tests.DependencyModules.g.cs";

    private static readonly Ex Context = Ex.Id("context");
    private static readonly ITypeDefinition Object = TypeDefinition.Get(typeof(object)).MakeNullable();
    private static readonly ITypeDefinition String = TypeDefinition.Get(typeof(string));
    private static readonly ITypeDefinition Array = TypeDefinition.Get(typeof(System.Array));
    private static readonly ITypeDefinition InvalidOperationException = TypeDefinition.Get(typeof(System.InvalidOperationException));
    private static readonly ITypeDefinition Trait =
        new GenericTypeDefinition(TypeDefinitionEnum.ClassDefinition, "System.Collections.Generic", "KeyValuePair", new[] { String, String });
    private static readonly ITypeDefinition DependencyModulesContainer = TypeDefinition.Get(KnownTypes.GeneratedNamespace, "DependencyModulesContainer");
    private static readonly Ex NoRow = Ex.CallGeneric(Array, "Empty", new[] { Object });

    public static string HintName(TestClassModel testClass) => testClass.MetadataName + ".Tests.g.cs";

    public static string Emit(TestClassFile file)
    {
        var testClass = file.Class;
        var scope = Scope(file);
        var source = NewFile(scope, out var addClass);
        var type = addClass("Registration");
        type.Modifiers = ComponentModifier.File | ComponentModifier.Static;
        var register = AddRegister(type);
        var classRows = testClass.HasClassRows ? testClass.ClassRows.Select(row => (RowModel?)row).ToArray() : new RowModel?[] { null };
        foreach (var method in file.Methods)
        {
            foreach (var classRow in classRows)
            {
                var uid = method.Uid + classRow?.Segment;
                foreach (var row in method.Rows)
                {
                    register.AddIndentedStatement(Descriptor(
                        testClass, method, uid + row.Segment, Ex.NewArray(Object, row.Arguments.Select(Code).ToArray()), null, classRow, row));
                }

                if (method.IsPlain || method.ExpandsAtDiscovery)
                {
                    register.AddIndentedStatement(Descriptor(testClass, method, uid, NoRow, method.ExpandsAtDiscovery ? DataSources(method) : null, classRow, null));
                }
            }
        }

        return Write(source, ExternAliases(file, scope), scope?.Usings ?? []);
    }

    /// <summary>
    /// A registration file whose classes <paramref name="addClass"/> adds to the generated namespace, or, when
    /// <paramref name="scope"/> is set, to the innermost of its namespace declarations, each with its directives.
    /// The registration names types as written in source, so it repeats the declarations of the file they come from.
    /// </summary>
    private static CSharpFileDefinition NewFile(ScopeModel? scope, out System.Func<string, ClassDefinition> addClass)
    {
        if (scope is null)
        {
            var generated = new CSharpFileDefinition(KnownTypes.GeneratedNamespace);
            addClass = generated.AddClass;
            return generated;
        }

        var source = new CSharpFileDefinition();
        NamespaceDefinition? level = null;
        foreach (var declaration in scope.Namespaces)
        {
            var inner = new NamespaceDefinition(declaration.Name);
            if (level is null)
            {
                source.AddComponent(inner);
            }
            else
            {
                level.AddComponent(inner);
            }

            if (declaration.Directives.Count > 0)
            {
                inner.AddComponent(new Lines(declaration.Directives));
            }

            level = inner;
        }

        addClass = level is null ? source.AddClass : level.AddClass;
        return source;
    }

    /// <summary>The extern aliases that the type names of <paramref name="file"/> use, and those of the scope it copies, in order.</summary>
    private static IEnumerable<string> ExternAliases(TestClassFile file, ScopeModel? scope) =>
        file.Methods.SelectMany(method => method.ExternAliases).Concat(scope?.ExternAliases ?? [])
            .Distinct().OrderBy(alias => alias, System.StringComparer.Ordinal);

    /// <summary>The assembly's attributes, which every scope's attribute list starts with.</summary>
    public static string EmitAssemblyAttributes(EquatableArray<AttributeModel> attributes)
    {
        var source = new CSharpFileDefinition(KnownTypes.GeneratedNamespace);
        var type = source.AddClass("AssemblyAttributes");
        type.Modifiers = ComponentModifier.File | ComponentModifier.Static;
        var register = AddRegister(type);
        register.LambdaSyntax = true;
        register.AddIndentedStatement(Ex.Call(KnownTypes.TestRegistry, "SetAssemblyAttributes", Attributes(attributes)));
        return Write(source, [], []);
    }

    private static MethodDefinition AddRegister(ClassDefinition type)
    {
        var register = type.AddMethod("Register");
        register.Modifiers = ComponentModifier.Internal | ComponentModifier.Static;
        register.AddAttribute(KnownTypes.ModuleInitializerAttribute);
        return register;
    }

    /// <summary>
    /// The file's text: the header, the extern aliases and the compilation unit's using directives, then
    /// <paramref name="source"/>. CSharpAuthor 2.0.0 writes no extern alias and derives every using
    /// directive from the types it writes, so the directives copied from source go in front as text.
    /// </summary>
    private static string Write(CSharpFileDefinition source, IEnumerable<string> externAliases, IEnumerable<string> usings)
    {
        var context = new OutputContext(new OutputContextOptions { TypeOutputMode = TypeOutputMode.Global, GenerateDocumentation = false });
        source.WriteOutput(context);
        var text = new StringBuilder("// <auto-generated/>\n#nullable enable\n#pragma warning disable\n");
        foreach (var alias in externAliases)
        {
            text.Append("extern alias ").Append(alias).Append(";\n");
        }

        foreach (var directive in usings)
        {
            text.Append(directive).Append('\n');
        }

        return text.Append(context.Output()).ToString();
    }

    /// <summary>
    /// The scope that the registration of <paramref name="file"/> copies, or null when every parameter type
    /// resolves. One unresolved parameter type, or several from one file, give the scope of their file. The
    /// namespaces come from the file whose path sorts first, and each other file adds its directives that the
    /// result does not have yet: compilation unit directives to the compilation unit, and namespace directives
    /// to the same namespace declaration when the files declare the same names, or else to the innermost one.
    /// </summary>
    private static ScopeModel? Scope(TestClassFile file)
    {
        var scopes = file.Class.ConstructorParameters.Concat(file.Methods.SelectMany(method => method.Parameters))
            .Select(parameter => parameter.Scope)
            .OfType<ScopeModel>()
            .Distinct()
            .OrderBy(scope => scope.FilePath, System.StringComparer.Ordinal)
            .ToList();
        if (scopes.Count == 0)
        {
            return null;
        }

        var first = scopes[0];
        var names = first.Namespaces.Select(level => level.Name).ToList();
        var externs = new List<string>(first.ExternAliases);
        var usings = new List<string>(first.Usings);
        var levels = first.Namespaces.Select(level => new List<string>(level.Directives)).ToList();
        foreach (var other in scopes.Skip(1))
        {
            AddNew(externs, other.ExternAliases);
            AddNew(usings, other.Usings);
            var sameNames = other.Namespaces.Select(level => level.Name).SequenceEqual(names, System.StringComparer.Ordinal);
            for (var i = 0; i < other.Namespaces.Count; i++)
            {
                AddNew(sameNames ? levels[i] : levels.Count > 0 ? levels[levels.Count - 1] : usings, other.Namespaces[i].Directives);
            }
        }

        return new ScopeModel(
            first.FilePath,
            externs.ToArray(),
            usings.ToArray(),
            names.Select((name, i) => new NamespaceScopeModel(name, levels[i].ToArray())).ToArray());

        static void AddNew(List<string> target, IEnumerable<string> values)
        {
            foreach (var value in values)
            {
                if (!target.Contains(value))
                {
                    target.Add(value);
                }
            }
        }
    }

    /// <summary>A lambda that creates the method's data sources with <see cref="DataSourcesCall"/>.</summary>
    private static Ex DataSources(TestMethodModel method) => ExLambda.Of("test").Static().Body(DataSourcesCall(method));

    /// <summary>
    /// <c>TestDataSources.With(test, ...)</c>, which creates the method's data sources: a typed reader for each
    /// <c>[RowSource]</c> member, then the method's attributes that implement <c>ITestDataSource</c>.
    /// </summary>
    private static Ex DataSourcesCall(TestMethodModel method)
    {
        var members = method.Sources.Select(source =>
            Ex.RawAt(ExPrecedence.Primary, KnownTypes.TestDataSources, source.IsAsync ? ".AsyncMember<" : ".Member<", source.ElementType, ">").Invoke(
                Ex.Str(source.Name),
                Lambda(Code(source.Read)),
                Code(source.Values),
                Ex.Bool(source.DeterministicReplay)));
        return Ex.RawAt(ExPrecedence.Primary, KnownTypes.TestDataSources, ".With", new ArgumentLines([Ex.Id("test")], members.ToArray()));
    }

    private static Ex Descriptor(TestClassModel testClass, TestMethodModel method, string uid, Ex row, Ex? dataSources, RowModel? classRow, RowModel? rowModel)
    {
        var traits = method.Traits.Concat(classRow?.Traits ?? []).Concat(rowModel?.Traits ?? []).Distinct().ToList();
        var skips = method.Skips.Select(SkipCondition).ToList();
        if (rowModel?.Skip is { } rowSkip)
        {
            skips.Insert(0, Ex.NewTargetTyped(Ex.Str(rowSkip)));
        }

        if (classRow?.Skip is { } classSkip)
        {
            skips.Insert(0, Ex.NewTargetTyped(Ex.Str(classSkip)));
        }

        var arguments = new List<Ex>
        {
            TypeNameText(uid),
            Lambda("context", Code(method.NameFormatter).Call("Format", Ex.InArg(Context))),
            row,
            Ex.TypeOf(testClass.Type),
            Ex.Str(testClass.Namespace),
            Ex.Str(testClass.TypeName),
            Ex.Str(method.Name),
            Ex.Str(method.ReturnTypeName),
            Ex.Str(method.FilePath),
            Ex.Int(method.Line),
            Attributes(testClass.Attributes),
            Attributes(method.Attributes),
            Parameters(method.IsStatic ? [] : testClass.ConstructorParameters, isConstructor: true),
            Parameters(method.Parameters, isConstructor: false),
            CreateInstance(testClass, method),
            ExLambda.Of("context", "instance").Static().Async().Block(new IndentedStatementComponent(Invoke(testClass, method))),
        };

        AddSchedule(arguments, method.Schedule);
        if (dataSources is not null)
        {
            arguments.Add(Ex.Named("createDataSources", dataSources));
        }

        if (traits.Count > 0)
        {
            arguments.Add(Ex.Named("traits", Ex.NewArray(Trait, traits.Select(trait => Ex.New(Trait, Ex.Str(trait.Name), Ex.Str(trait.Value))).ToArray())));
        }

        if (method.MethodLookup is { } lookup)
        {
            arguments.Add(Ex.Named("method", Lambda(Code(lookup))));
        }

        if (method.Container is { } container)
        {
            arguments.Add(Ex.Named("container", ContainerBinding(container)));
        }

        if (method.TakesNoContainer)
        {
            arguments.Add(Ex.Named("takesNoContainer", Ex.True));
        }

        if (skips.Count > 0)
        {
            arguments.Add(Ex.Named("skipConditions", Ex.NewArrayMultiLine(KnownTypes.TestSkipCondition, skips.ToArray())));
        }

        if (method.IsExplicit)
        {
            arguments.Add(Ex.Named("isExplicit", Ex.True));
        }

        if (method.OwnProcess)
        {
            arguments.Add(Ex.Named("ownProcess", Ex.True));
        }

        if (method.AllowNoChecks)
        {
            arguments.Add(Ex.Named("allowNoChecks", Ex.True));
        }

        if (method.TimeLimit is { } limit)
        {
            arguments.Add(Ex.Named("timeLimit", Ex.Int(limit.Milliseconds)));
            arguments.Add(Ex.Named("timeLimitSource", Ex.Str(limit.Source)));
        }

        if (method.Attempts is { Repeat: > 0 } repeat)
        {
            arguments.Add(Ex.Named("repeat", Ex.Int(repeat.Repeat)));
        }
        else if (method.Attempts is { } retry)
        {
            arguments.Add(Ex.Named("retry", Ex.Int(retry.Retry)));
            if (retry.RetryDelay > 0)
            {
                arguments.Add(Ex.Named("retryDelay", Ex.Int(retry.RetryDelay)));
            }
        }

        if (method.Leases.Count > 0)
        {
            arguments.Add(Ex.Named("leases", Ex.NewArray(KnownTypes.TestLease, method.Leases.Select(lease => Ex.New(KnownTypes.TestLease, TypeOf(lease.Type), Ex.Int(lease.Count))).ToArray())));
        }

        if (rowModel?.DisplayName is { } displayName)
        {
            arguments.Add(Ex.Named("displayName", Ex.Str(displayName)));
        }

        if (method.TypeArgumentNames.Count > 0)
        {
            arguments.Add(Ex.Named("methodTypeArguments", Strings(method.TypeArgumentNames)));
        }

        if (testClass.State is { Partial: null } state)
        {
            arguments.Add(Ex.Named("writeState", Code(ClassStateEmitter.WriteMethod(state))));
        }

        if (classRow is not null)
        {
            arguments.Add(Ex.Named("classArguments", Ex.NewArray(Object, classRow.Arguments.Select(Code).ToArray())));
            arguments.Add(Ex.Named("classData", TypeNameText(classRow.Segment)));
            if (classRow.DisplayName is { } classDisplayName)
            {
                arguments.Add(Ex.Named("classDisplayName", Ex.Str(classDisplayName)));
            }
        }

        return Ex.Call(KnownTypes.TestRegistry, "Add", NewOnLines(KnownTypes.TestDescriptor, arguments.ToArray()));
    }

    /// <summary>
    /// <c>new TestContainerBinding(static context =&gt; ..., supportsChildOverrides: ...)</c>, which builds the
    /// DependencyModules container, calls the bootstrap's <c>BuildAsync</c>, or calls an explicit
    /// <c>BuildAsync</c> through <c>TestRuntime.BuildContainerAsync&lt;T&gt;</c>.
    /// </summary>
    private static Ex ContainerBinding(ContainerBindingModel container)
    {
        var build = container.Kind == ContainerKind.Modules
            ? Ex.Call(DependencyModulesContainer, "BuildAsync", Context, container.Type is null ? Ex.Null : Lambda(Ex.RawAt(ExPrecedence.Primary, "new ", container.Type, "()")))
            : container.IsExplicit
                ? Ex.RawAt(ExPrecedence.Primary, KnownTypes.TestRuntime, ".BuildContainerAsync<", container.Type, ">").Invoke(Context)
                : Code(container.Type!).Call("BuildAsync", Context);
        return NewOnLines(
            KnownTypes.TestContainerBinding,
            Lambda("context", build),
            Ex.Named("supportsChildOverrides", Ex.Bool(container.SupportsChildOverrides)));
    }

    /// <summary>
    /// One skip condition of a registration: a constant reason for <c>[Skip]</c>, or the level and a call to
    /// the condition's invoker, <c>Unless</c> for <c>Not&lt;T&gt;</c>. An invalid condition fails the test with
    /// its VGT0013 message.
    /// </summary>
    private static Ex SkipCondition(SkipUseModel skip)
    {
        if (skip.Kind == SkipKind.Always)
        {
            return Ex.NewTargetTyped(Ex.Str(skip.Reason ?? ""));
        }

        var level = Ex.On(KnownTypes.SkipConditionLevel, skip.Level.ToString());
        if (skip.Kind == SkipKind.Invalid)
        {
            return Ex.NewTargetTyped(level, Lambda("_", Ex.Throw(Ex.New(
                InvalidOperationException,
                Ex.Str("VGT0013: The skip condition '" + skip.Name + "' " + skip.Error + ".")))));
        }

        var reason = skip.ReasonFrom is { } attribute ? Ex.Paren(New(attribute)).Dot("Reason") : skip.Reason is null ? Ex.Null : Ex.Str(skip.Reason);
        var invoker = TypeDefinition.Get(KnownTypes.GeneratedNamespace, skip.Condition!.Invoker);
        return Ex.NewTargetTyped(level, Lambda("context", Ex.Call(invoker, skip.Negate ? "Unless" : "When", Context, reason)));
    }

    private static Ex Attributes(EquatableArray<AttributeModel> attributes) =>
        Lambda(Ex.Collection(attributes.Select(New).ToArray()));

    private static Ex Parameters(EquatableArray<ParameterModel> parameters, bool isConstructor)
    {
        if (parameters.Count == 0)
        {
            return Ex.CallGeneric(Array, "Empty", new[] { KnownTypes.TestParameter });
        }

        return Ex.NewArrayMultiLine(KnownTypes.TestParameter, parameters.Select((parameter, position) =>
        {
            var arguments = new List<Ex>
            {
                Ex.Str(parameter.Name),
                TypeOf(parameter.Type),
                TypeNameText(parameter.TypeName),
                Ex.Int(position),
                Ex.Bool(isConstructor),
                Attributes(parameter.Attributes),
                parameter.IsMock ? Lambda(NewMock(parameter)) : Ex.Null,
                parameter.ServiceKey is null ? Ex.Null : Code(parameter.ServiceKey),
                Ex.Bool(parameter.DefaultValue is not null),
                parameter.DefaultValue is null ? Ex.Null : Code(parameter.DefaultValue),
            };

            if (parameter.Fake is { } fake)
            {
                arguments.Add(Ex.Null);
                arguments.Add(TypeOf(fake.Service));
                arguments.Add(Lambda(NewFake(parameter, fake)));
            }
            else if (parameter.Construct is { } construct)
            {
                arguments.Add(Construct(construct));
            }

            return Ex.NewTargetTyped(arguments.ToArray());
        }).ToArray());
    }

    /// <summary><c>Mock.Of&lt;T&gt;()</c> for a <c>[Mock]</c> parameter.</summary>
    private static Ex NewMock(ParameterModel parameter) => Ex.RawAt(ExPrecedence.Primary, KnownTypes.Mock, ".Of<", parameter.Type, ">").Invoke();

    /// <summary><c>new T()</c>, or a throw of the VGT0016 failure when the runner cannot create the fake.</summary>
    private static Ex NewFake(ParameterModel parameter, FakeModel fake) =>
        fake.Error is null
            ? Ex.RawAt(ExPrecedence.Primary, "new ", parameter.Type, "()")
            : Ex.Throw(Ex.Call(KnownTypes.TestRuntime, "FakeNotCreated", Ex.Str(fake.Error)));

    /// <summary>
    /// <c>static (context, parameter) =&gt; new T(...)</c>, with each constructor argument from
    /// <c>TestRuntime.Dependency</c>. It calls the constructor directly, so it runs under Native AOT.
    /// </summary>
    private static Ex Construct(ConstructModel construct) =>
        ExLambda.Of("context", "parameter").Static().Body(NewConstructed(construct, Ex.Id("parameter")));

    /// <summary><c>new T(...)</c>, with each constructor argument from <c>TestRuntime.Dependency</c> for the test parameter <paramref name="parameter"/>.</summary>
    private static Ex NewConstructed(ConstructModel construct, Ex parameter)
    {
        var dependencies = construct.Parameters.Select(dependency => Ex.RawAt(
            ExPrecedence.Unary,
            "(", dependency.Type, ")",
            Ex.SuppressNullWarning(Ex.Call(
                KnownTypes.TestRuntime,
                "Dependency",
                Context,
                parameter,
                Ex.Str(dependency.Name),
                TypeOf(dependency.Type),
                Ex.Str(dependency.TypeName),
                dependency.ServiceKey is null ? Ex.Null : Code(dependency.ServiceKey),
                Ex.Bool(dependency.DefaultValue is not null),
                dependency.DefaultValue is null ? Ex.Null : Code(dependency.DefaultValue))))).ToArray();

        return Ex.RawAt(ExPrecedence.Primary, "new ", construct.Type, new ArgumentLines([], dependencies));
    }

    private static Ex CreateInstance(TestClassModel testClass, TestMethodModel method)
    {
        if (method.IsStatic)
        {
            return Ex.Null;
        }

        if (!testClass.CanConstruct)
        {
            return Lambda("context", Ex.Throw(Ex.Call(
                KnownTypes.TestRuntime,
                "NoConstructor",
                Ex.Str(testClass.Namespace.Length == 0 ? testClass.TypeName : testClass.Namespace + "." + testClass.TypeName))));
        }

        return Lambda("context", Ex.New(testClass.Type, Arguments(testClass.ConstructorParameters, "ConstructorArgument")));
    }

    private static Ex Invoke(TestClassModel testClass, TestMethodModel method)
    {
        var call = CallTarget(testClass, method).Call(CallName(method), Arguments(method.Parameters, "Argument"));
        return method.Return == ReturnKind.Void ? call : Ex.Await(call);
    }

    /// <summary>
    /// The type of a static test method, or the instance cast to the type that declares the method, so a method
    /// of a derived class that hides an inherited test with <c>new</c> is not called.
    /// </summary>
    private static Ex CallTarget(TestClassModel testClass, TestMethodModel method)
    {
        var declaring = method.DeclaringType ?? testClass.Type;
        return method.IsStatic ? Ex.Type(declaring) : Ex.Paren(Ex.Cast(declaring, Ex.SuppressNullWarning(Ex.Id("instance"))));
    }

    /// <summary>The method's name, with the type arguments of a closed generic method.</summary>
    private static string CallName(TestMethodModel method) =>
        method.TypeArguments.Count == 0 ? method.Name : method.Name + "<" + string.Join(", ", method.TypeArguments) + ">";

    /// <summary>The schedule as named arguments, left out when the test is in the default group with no resources.</summary>
    private static void AddSchedule(List<Ex> arguments, ScheduleModel schedule)
    {
        if (schedule.IsDefault)
        {
            return;
        }

        arguments.Add(Ex.Named("scheduleGroup", Ex.Str(schedule.Group)));
        arguments.Add(Ex.Named("maxParallel", Ex.Int(schedule.MaxParallel)));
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
    }

    private static Ex Strings(EquatableArray<string> values) =>
        Ex.NewArray(String, values.Select(Ex.Str).ToArray());

    private static Ex[] Arguments(EquatableArray<ParameterModel> parameters, string helper) =>
        parameters.Select((parameter, position) => Ex.RawAt(
            ExPrecedence.Unary,
            "(", parameter.Type, ")", Ex.SuppressNullWarning(Ex.Call(KnownTypes.TestRuntime, helper, Context, Ex.Int(position))))).ToArray();

    private static Ex New(AttributeModel attribute)
    {
        var arguments = attribute.Arguments.Select(Code).ToArray();
        return attribute.NamedArguments.Count == 0
            ? Ex.New(attribute.Type, arguments)
            : Ex.NewWithInitializer(attribute.Type, arguments, attribute.NamedArguments.Select(named => Ex.Assign(Ex.Id(named.Name), Code(named.Value))).ToArray());
    }

    /// <summary>
    /// A test ID or type name as a C# string expression. Each unresolved type that <see cref="TestDiscovery"/>
    /// marked is written by <c>TestRuntime.TypeName(typeof(T))</c>, which binds in the copied scope, so the ID
    /// names the type fully qualified, as it does for a type that resolves.
    /// </summary>
    private static Ex TypeNameText(string value)
    {
        if (value.IndexOf(TestDiscovery.UnresolvedStart) < 0)
        {
            return Ex.Str(value);
        }

        var parts = new List<Ex>();
        var position = 0;
        while (value.IndexOf(TestDiscovery.UnresolvedStart, position) is var start and >= 0)
        {
            var end = value.IndexOf(TestDiscovery.UnresolvedEnd, start);
            if (start > position)
            {
                parts.Add(Ex.Str(value.Substring(position, start - position)));
            }

            parts.Add(Ex.Call(KnownTypes.TestRuntime, "TypeName", TypeOf(value.Substring(start + 1, end - start - 1))));
            position = end + 1;
        }

        if (position < value.Length)
        {
            parts.Add(Ex.Str(value.Substring(position)));
        }

        return parts.Aggregate(Ex.Add);
    }

    /// <summary>
    /// A C# expression that discovery already wrote as text: a value from source, or a type as written in
    /// source, which only binds in the scope the registration copies.
    /// </summary>
    private static Ex Code(string text) => Ex.RawAt(ExPrecedence.Primary, text);

    private static Ex TypeOf(string type) => Ex.RawAt(ExPrecedence.Primary, "typeof(", type, ")");

    private static Ex Lambda(Ex body) => ExLambda.Of().Static().Body(body);

    private static Ex Lambda(string parameter, Ex body) => ExLambda.Of(parameter).Static().Body(body);

    private static Ex NewOnLines(ITypeDefinition type, params Ex[] arguments) =>
        Ex.RawAt(ExPrecedence.Primary, "new ", type, new ArgumentLines([], arguments));

    /// <summary>
    /// An argument list that writes <c>inline</c> after the open parenthesis and each of <c>lines</c> on a
    /// line of its own, one indent deeper than the line it starts on. CSharpAuthor 2.0.0 writes every
    /// argument list on one line.
    /// </summary>
    private sealed class ArgumentLines(IReadOnlyList<Ex> inline, IReadOnlyList<Ex> lines) : IOutputComponent
    {
        public void AddUsingNamespace(string ns)
        {
        }

        public void WriteOutput(IOutputContext context)
        {
            context.Write("(");
            for (var i = 0; i < inline.Count; i++)
            {
                if (i > 0)
                {
                    context.Write(", ");
                }

                inline[i].WriteOutput(context);
            }

            context.IncrementIndent();
            for (var i = 0; i < lines.Count; i++)
            {
                if (inline.Count > 0 || i > 0)
                {
                    context.Write(",");
                }

                context.WriteLine();
                context.WriteIndent();
                lines[i].WriteOutput(context);
            }

            context.DecrementIndent();
            context.Write(")");
        }
    }

    /// <summary>
    /// Directives copied from source, one per line. CSharpAuthor 2.0.0 has no API for a using or extern alias
    /// directive inside a namespace declaration.
    /// </summary>
    private sealed class Lines(IEnumerable<string> lines) : IOutputComponent
    {
        public void AddUsingNamespace(string ns)
        {
        }

        public void WriteOutput(IOutputContext context)
        {
            foreach (var line in lines)
            {
                context.WriteIndentedLine(line);
            }
        }
    }
}
