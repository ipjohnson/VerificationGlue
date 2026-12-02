using System.Collections.Generic;
using CSharpAuthor;
using CSharpAuthor.Expressions;

namespace VerificationGlue.Tests.Generator;

/// <summary>The container of the tests whose container loads DependencyModules modules.</summary>
internal static partial class TestEmitter
{
    private static readonly ITypeDefinition ContainerTask = Generic(TypeDefinitionEnum.ClassDefinition, "System.Threading.Tasks", "ValueTask", KnownTypes.ITestContainer);
    private static readonly ITypeDefinition ModuleFactory = Generic(TypeDefinitionEnum.ClassDefinition, "System", "Func", KnownTypes.IDependencyModuleType);
    private static readonly ITypeDefinition ModuleList = Generic(TypeDefinitionEnum.ClassDefinition, "System.Collections.Generic", "List", KnownTypes.IDependencyModuleType);
    private static readonly ITypeDefinition CurrentTestProvider = TypeDefinition.Get(KnownTypes.GeneratedNamespace, "DependencyModulesCurrentTest");

    private static readonly Ex AttributeList = Ex.Id("attributes");
    private static readonly Ex ContainerModule = Ex.Id("containerModule");
    private static readonly Ex Modules = Ex.Id("modules");
    private static readonly Ex Services = Ex.Id("services");
    private static readonly Ex Parameter = Ex.Id("parameter");
    private static readonly Ex Value = Ex.Id("value");
    private static readonly Ex Entry = Ex.Id("entry");
    private static readonly Ex I = Ex.Id("i");
    private static readonly Ex Running = Ex.Id("Running");

    /// <summary>
    /// The container of the tests whose container loads DependencyModules modules, written once per
    /// assembly. It adds the modules, then the overrides as instances, and calls
    /// <c>BuildServiceProvider()</c>. With <paramref name="environments"/>, the narrowest
    /// <c>IModuleEnvironmentProvider</c> that answers names the environment before any module is added.
    /// </summary>
    public static string EmitDependencyModules(bool environments)
    {
        var source = new CSharpFileDefinition(KnownTypes.GeneratedNamespace);
        var type = AddContainer(source);
        var provider = Ex.Id("_services");
        AddField(type, KnownTypes.ServiceProvider, "_services");

        var constructor = type.AddConstructor();
        constructor.Modifiers = ComponentModifier.Private;
        constructor.AddParameter(KnownTypes.ServiceProvider, "services");
        Arrow(constructor, Ex.Assign(provider, Services));

        AddGetter(type, KnownTypes.IServiceProvider, "Services", provider);

        var build = type.AddMethod("BuildAsync");
        build.Modifiers = ComponentModifier.Public | ComponentModifier.Static;
        build.SetReturnType(ContainerTask);
        build.AddParameter(KnownTypes.TestContainerContext, "context");
        build.AddParameter(ModuleFactory.MakeNullable(), "containerModule");
        build.If(Ex.Is(Context.Dot("Test"), Pat.Null)).AddIndentedStatement(Ex.Throw(Ex.Id("Shared").Invoke(Context.Dot("Uid"))));
        build.Assign(Context.Dot("Attributes")).ToVar("attributes");
        build.Assign(Ex.Int(-1)).ToVar("container");
        build.For("i", Ex.Int(0), AttributeList.Dot("Count"))
            .If(Ex.Is(AttributeList.Index(I), KnownTypes.ContainerAttributeType))
            .AddIndentedStatement(Ex.Assign(Ex.Id("container"), I));
        build.AddLineComment(
            "AddModules inserts each module before the ones it has, so the attributes are read from the\n" +
            "method back to the assembly, and the method's modules are applied last.");
        build.Assign(Ex.New(ModuleList)).ToVar("modules");
        var each = build.For(
            new AppendStatement("var i = ", Ex.Subtract(AttributeList.Dot("Count"), Ex.Int(1))),
            Ex.GreaterThanOrEqual(I, Ex.Int(0)),
            Ex.PostDecrement(I));
        each.If(Ex.AndAlso(Ex.Equal(I, Ex.Id("container")), Ex.Is(ContainerModule, Pat.NotNull())))
            .AddIndentedStatement(Modules.Call("Add", ContainerModule.Invoke()));
        AddModuleCases(each.Switch(AttributeList.Index(I)));

        build.Assign(Ex.New(KnownTypes.ServiceCollection)).ToVar("services");
        if (environments)
        {
            var environment = Ex.Id("environment");
            build.Assign(Ex.Null).ToLocal(KnownTypes.IModuleEnvironment.MakeNullable(), "environment");
            build.If(Ex.Is(Context.Dot("Test").Dot("Method"), Pat.Property(null, [], "method")))
                .ForEach("attribute", AttributeList)
                .If(Ex.Is(Ex.Id("attribute"), Pat.Declaration(KnownTypes.IModuleEnvironmentProviderType, "provider")))
                .AddIndentedStatement(Ex.Assign(environment, Ex.Coalesce(Ex.Id("provider").Call("ProvideEnvironment", Ex.Id("method")), environment)));
            build.AddIndentedStatement(Ex.Call(KnownTypes.ModuleServiceCollectionExtensions, "AddModules", Services, environment, Modules.Call("ToArray")));
        }
        else
        {
            build.AddIndentedStatement(Ex.Call(KnownTypes.ModuleServiceCollectionExtensions, "AddModules", Services, Modules.Call("ToArray")));
        }

        var unkeyed = build.ForEach("entry", Context.Dot("Overrides")).If(Ex.Is(Entry.Dot("Key"), Pat.Null));
        unkeyed.AddIndentedStatement(Ex.Call(
            KnownTypes.ServiceCollectionServiceExtensions, "AddSingleton", Services, Entry.Dot("ServiceType"), Entry.Dot("Instance")));
        unkeyed.Else().AddIndentedStatement(Ex.Call(
            KnownTypes.ServiceCollectionServiceExtensions, "AddKeyedSingleton", Services, Entry.Dot("ServiceType"), Entry.Dot("Key"), Entry.Dot("Instance")));
        build.Return(Ex.NewTargetTyped(Ex.New(
            DependencyModulesContainer,
            Ex.Call(KnownTypes.ServiceCollectionContainerBuilderExtensionsType, "BuildServiceProvider", Services))));

        var resolve = AddTryResolve(type);
        resolve.AddIndentedStatement(Ex.Assign(Value, Ex.Conditional(
            Ex.Is(Parameter.Dot("ServiceKey"), Pat.Null),
            provider.Call("GetService", Parameter.Dot("Type")),
            Ex.Paren(Ex.Cast(KnownTypes.IKeyedServiceProvider, provider)).Call("GetKeyedService", Parameter.Dot("Type"), Parameter.Dot("ServiceKey")))));
        resolve.Return(Ex.Is(Value, Pat.NotNull()));

        Arrow(AddCreateChild(type), Ex.Throw(Ex.Id("Shared").Invoke(Context.Dot("Uid"))));
        Arrow(AddDisposeAsync(type), provider.Call("DisposeAsync"));

        var shared = type.AddMethod("Shared");
        shared.Modifiers = ComponentModifier.Private | ComponentModifier.Static;
        shared.SetReturnType(InvalidOperationException);
        shared.AddParameter(String, "uid");
        Arrow(shared, Ex.NewTargetTyped(Ex.Add(
            Ex.Add(Ex.Str("VGT0009: The DependencyModules container of "), Ex.Id("uid")),
            Ex.Str(" is shared with Scope = Class or Scope = Assembly. Without DependencyModules.Testing a module container is built for each test. Remove Scope."))));

        return Write(source, [], []);
    }

    /// <summary>
    /// The container of the tests whose container loads DependencyModules modules, in the Testing mode,
    /// written once per assembly. DependencyModules.Testing's <c>ModuleTestComposition</c> builds it, so the
    /// testing attributes apply as they do under DependencyModules.xUnit. A class or assembly scope gets
    /// <c>BuildScopeAsync</c>, and each of its tests a child that takes the parent's shared services. The
    /// file also installs an <c>ICurrentTestProvider</c> that reads <c>TestContext.Current</c>.
    /// </summary>
    public static string EmitDependencyModulesTesting()
    {
        var source = new CSharpFileDefinition(KnownTypes.GeneratedNamespace);
        var registration = source.AddClass("DependencyModulesRegistration");
        registration.Modifiers = ComponentModifier.File | ComponentModifier.Static;
        var register = AddRegister(registration);
        register.LambdaSyntax = true;
        register.AddIndentedStatement(Ex.CoalesceAssign(Ex.On(KnownTypes.CurrentTest, "Provider"), Ex.New(CurrentTestProvider, Ex.Null)));

        var type = AddContainer(source);
        var container = Ex.Id("_container");
        var containerModuleField = Ex.Id("_containerModule");
        var parameters = Ex.Id("_parameters");
        var provided = Ex.Id("_provided");
        var parameterInfos = KnownTypes.ParameterInfo.MakeArray().MakeNullable();
        AddField(type, KnownTypes.ModuleTestContainer, "_container");
        AddField(type, ModuleFactory.MakeNullable(), "_containerModule");
        AddField(type, parameterInfos, "_parameters");
        AddField(type, Generic(TypeDefinitionEnum.ClassDefinition, "System.Collections.Generic", "Dictionary", KnownTypes.TestParameter, TypeDefinition.Get(typeof(object))), "_provided")
            .InitializeValue = Ex.NewTargetTyped();

        var constructor = type.AddConstructor();
        constructor.Modifiers = ComponentModifier.Private;
        constructor.AddParameter(KnownTypes.ModuleTestContainer, "container");
        constructor.AddParameter(ModuleFactory.MakeNullable(), "containerModule");
        constructor.AddParameter(parameterInfos, "parameters");
        constructor.AddIndentedStatement(Ex.Assign(container, Ex.Id("container")));
        constructor.AddIndentedStatement(Ex.Assign(containerModuleField, ContainerModule));
        constructor.AddIndentedStatement(Ex.Assign(parameters, Ex.Id("parameters")));

        AddGetter(type, KnownTypes.IServiceProvider, "Services", container.Dot("Services"));

        var build = type.AddMethod("BuildAsync");
        build.Modifiers = ComponentModifier.Public | ComponentModifier.Static | ComponentModifier.Async;
        build.SetReturnType(ContainerTask);
        build.AddParameter(KnownTypes.TestContainerContext, "context");
        build.AddParameter(ModuleFactory.MakeNullable(), "containerModule");
        var shared = build.If(Ex.Is(Context.Dot("Test"), Pat.Null));
        shared.Assign(Ex.Await(Ex.Call(
            KnownTypes.ModuleTestCompositionType,
            "BuildScopeAsync",
            Ex.New(KnownTypes.ServiceCollection),
            Ex.Id("Modules").Invoke(Context, ContainerModule),
            Context.Dot("Attributes")))).ToVar("scope");
        shared.Return(Ex.New(DependencyModulesContainer, Ex.Id("scope"), ContainerModule, Ex.Null));
        build.Return(Ex.Await(Ex.Id("BuildTestAsync").Invoke(Context, ContainerModule, Ex.Null)));

        var resolve = AddTryResolve(type);
        var found = resolve.If(provided.Call("TryGetValue", Parameter, Ex.OutVar("provided")));
        found.AddIndentedStatement(Ex.Assign(Value, Ex.Id("provided")));
        found.Return(Ex.True);
        resolve.AddLineComment("VerificationGlue supplies these after the container, so the container must not construct them.");
        var builtIn = resolve.If(Ex.OrElse(
            Ex.OrElse(
                Ex.Equal(Parameter.Dot("Type"), Ex.TypeOf(KnownTypes.CancellationTokenType)),
                Ex.Equal(Parameter.Dot("Type"), Ex.TypeOf(KnownTypes.TestContextType))),
            Ex.Equal(Parameter.Dot("Type"), Ex.TypeOf(KnownTypes.ITestOutputType))));
        builtIn.AddIndentedStatement(Ex.Assign(Value, Ex.Null));
        builtIn.Return(Ex.False);
        resolve.AddLineComment(
            "A method parameter can be an unregistered class built with its [InjectValues]. A parameter with a\n" +
            "default value takes that value when nothing is registered, so it is not constructed.");
        resolve.AddIndentedStatement(Ex.Assign(Value, Ex.Conditional(
            Ex.OrElse(Ex.OrElse(Parameter.Dot("IsConstructorParameter"), Parameter.Dot("HasDefaultValue")), Ex.Is(parameters, Pat.Null)),
            container.Call("Resolve", Parameter.Dot("Type"), Parameter.Dot("ServiceKey")),
            container.Call("Resolve", parameters.Index(Parameter.Dot("Position"))))));
        resolve.Return(Ex.Is(Value, Pat.NotNull()));

        Arrow(AddCreateChild(type), Ex.Id("BuildTestAsync").Invoke(Context, containerModuleField, container));
        Arrow(AddDisposeAsync(type), container.Call("DisposeAsync"));

        var buildTest = type.AddMethod("BuildTestAsync");
        buildTest.Modifiers = ComponentModifier.Private | ComponentModifier.Static | ComponentModifier.Async;
        buildTest.SetReturnType(ContainerTask);
        buildTest.AddParameter(KnownTypes.TestContainerContext, "context");
        buildTest.AddParameter(ModuleFactory.MakeNullable(), "containerModule");
        buildTest.AddParameter(KnownTypes.ModuleTestContainer.MakeNullable(), "parent");
        buildTest.Assign(Ex.SuppressNullWarning(Context.Dot("Test"))).ToVar("test");
        buildTest.Assign(Ex.Coalesce(Ex.Id("test").Dot("Method"), Ex.Throw(Ex.New(
            InvalidOperationException,
            Ex.Add(
                Ex.Add(Ex.Str("The DependencyModules container of "), Context.Dot("Uid")),
                Ex.Str(" needs the test method, and the generated registration has no method lookup for it.")))))).ToVar("method");
        buildTest.Assign(Ex.New(
            Generic(TypeDefinitionEnum.ClassDefinition, "System.Collections.Generic", "List", KnownTypes.TestServiceOverride),
            Context.Dot("Overrides").Dot("Count"))).ToVar("overrides");
        buildTest.ForEach("entry", Context.Dot("Overrides")).AddIndentedStatement(Ex.Id("overrides").Call(
            "Add", Ex.New(KnownTypes.TestServiceOverride, Entry.Dot("ServiceType"), Entry.Dot("Instance"), Entry.Dot("Key"))));
        buildTest.Assign(Ex.Await(Ex.Call(
            KnownTypes.ModuleTestCompositionType,
            "BuildAsync",
            Ex.New(KnownTypes.ServiceCollection),
            Ex.Id("Modules").Invoke(Context, ContainerModule),
            Ex.New(KnownTypes.TestMethodContext, Ex.Id("method"), Context.Dot("Attributes")),
            Ex.Id("overrides"),
            Ex.New(CurrentTestProvider, Ex.Id("test")),
            Ex.Id("parent")))).ToVar("built");
        buildTest.Assign(Ex.New(DependencyModulesContainer, Ex.Id("built"), ContainerModule, Ex.Id("method").Call("GetParameters"))).ToVar("container");
        var attempt = buildTest.Try();
        attempt.AddIndentedStatement(Ex.Await(Ex.Id("container").Call("ProvideAsync", Context.Dot("Parameters"))));
        var failed = attempt.Catch(KnownTypes.Exception);
        failed.AddIndentedStatement(Ex.Await(Ex.Id("built").Call("DisposeAsync")));
        // CSharpAuthor 2.0.0 has no statement that rethrows the caught exception.
        failed.AddIndentedStatement(Ex.RawAt(ExPrecedence.Primary, "throw"));
        buildTest.Return(Ex.Id("container"));

        var provide = type.AddMethod("ProvideAsync");
        provide.Modifiers = ComponentModifier.Private | ComponentModifier.Async;
        provide.SetReturnType(KnownTypes.ValueTask);
        provide.AddParameter(Generic(TypeDefinitionEnum.InterfaceDefinition, "System.Collections.Generic", "IReadOnlyList", KnownTypes.TestParameter), "parameters");
        provide.AddLeadingTrait(new LineCommentComponent(
            "DependencyModules parameter attributes are asynchronous and ITestContainer.TryResolve is not.\n" +
            "They run here, after the startup attributes, which is where DependencyModules.xUnit runs them."));
        var each = provide.ForEach("parameter", Ex.Id("parameters"));
        each.If(Ex.OrElse(
                Ex.OrElse(Ex.OrElse(Parameter.Dot("IsConstructorParameter"), Parameter.Dot("IsMock")), Parameter.Dot("IsFake")),
                Ex.Not(Ex.Id("HasValueProvider").Invoke(Parameter))))
            .Continue();
        each.If(Ex.Is(
                Ex.Await(container.Call("GetParameterValueAsync", Ex.SuppressNullWarning(parameters).Index(Parameter.Dot("Position")))),
                Pat.Property(null, [], "value")))
            .AddIndentedStatement(Ex.Assign(provided.Index(Parameter), Value));

        var hasProvider = type.AddMethod("HasValueProvider");
        hasProvider.Modifiers = ComponentModifier.Private | ComponentModifier.Static;
        hasProvider.SetReturnType(typeof(bool));
        hasProvider.AddParameter(KnownTypes.TestParameter, "parameter");
        hasProvider.ForEach("attribute", Parameter.Dot("Attributes"))
            .If(Ex.Is(Ex.Id("attribute"), KnownTypes.ITestParameterValueProvider))
            .Return(Ex.True);
        hasProvider.Return(Ex.False);

        var modules = type.AddMethod("Modules");
        modules.Modifiers = ComponentModifier.Private | ComponentModifier.Static;
        modules.SetReturnType(Generic(TypeDefinitionEnum.InterfaceDefinition, "System.Collections.Generic", "IReadOnlyList", KnownTypes.IDependencyModuleType));
        modules.AddParameter(KnownTypes.TestContainerContext, "context");
        modules.AddParameter(ModuleFactory.MakeNullable(), "containerModule");
        modules.AddLeadingTrait(new LineCommentComponent(
            "The modules in declaration order: the module of [Container<T>], then the module attributes, widest\n" +
            "scope first. ModuleTestComposition reverses them, as DependencyModules.xUnit's do."));
        modules.Assign(Ex.New(ModuleList)).ToVar("modules");
        modules.If(Ex.Is(ContainerModule, Pat.NotNull())).AddIndentedStatement(Modules.Call("Add", ContainerModule.Invoke()));
        AddModuleCases(modules.ForEach("attribute", Context.Dot("Attributes")).Switch(Ex.Id("attribute")));
        modules.Return(Modules);

        var current = source.AddClass("DependencyModulesCurrentTest");
        current.Modifiers = ComponentModifier.Internal | ComponentModifier.Sealed;
        current.AddBaseType(KnownTypes.ICurrentTestProvider);
        current.AddLeadingTrait(new LineCommentComponent(
            "The running test for DependencyModules' CurrentTest. Bound to one test, it answers for that test on any\n" +
            "thread. Unbound, it answers for TestContext.Current."));
        var primary = current.AddConstructor();
        primary.IsPrimary = true;
        primary.AddParameter(KnownTypes.TestContextType.MakeNullable(), "test");
        AddGetter(current, KnownTypes.TestContextType.MakeNullable(), "Running", Ex.Conditional(
            Ex.Is(
                Ex.Coalesce(Ex.Id("test"), Ex.On(KnownTypes.TestContextType, "Current")),
                Pat.Property(null, [new KeyValuePair<string, Pat>("IsRunning", Pat.Constant(Ex.True))], "running")),
            Ex.Id("running"),
            Ex.Null), ComponentModifier.Private);
        AddGetter(current, TypeDefinition.Get(typeof(object)).MakeNullable(), "Key", Running);
        AddGetter(current, String.MakeNullable(), "DisplayName", Running.NullDot("DisplayName"));
        AddGetter(current, KnownTypes.Assembly.MakeNullable(), "Assembly", Running.NullAccess(running => running.Dot("TestClass").Dot("Assembly")));
        var write = current.AddMethod("TryWriteLine");
        write.SetReturnType(typeof(bool));
        write.AddParameter(String, "message");
        write.If(Ex.Is(Running, Pat.Not(Pat.Property(null, [], "running")))).Return(Ex.False);
        write.AddIndentedStatement(Ex.Id("running").Dot("Output").Call("WriteLine", Ex.Id("message")));
        write.Return(Ex.True);

        return Write(source, [], []);
    }

    private static ClassDefinition AddContainer(CSharpFileDefinition source)
    {
        var type = source.AddClass("DependencyModulesContainer");
        type.Modifiers = ComponentModifier.Internal | ComponentModifier.Sealed;
        type.AddBaseType(KnownTypes.ITestContainer);
        return type;
    }

    private static FieldDefinition AddField(ClassDefinition type, ITypeDefinition fieldType, string name)
    {
        var field = type.AddField(fieldType, name);
        field.Modifiers = ComponentModifier.Private | ComponentModifier.Readonly;
        return field;
    }

    private static void AddGetter(ClassDefinition type, ITypeDefinition propertyType, string name, Ex value, ComponentModifier modifiers = ComponentModifier.Public)
    {
        var property = type.AddProperty(propertyType, name);
        property.Modifiers = modifiers;
        property.Set = null;
        Arrow(property.Get, value);
    }

    private static MethodDefinition AddTryResolve(ClassDefinition type)
    {
        var resolve = type.AddMethod("TryResolve");
        resolve.SetReturnType(typeof(bool));
        resolve.AddParameter(KnownTypes.TestParameter, "parameter");
        resolve.AddParameter(TypeDefinition.Get(typeof(object)).MakeNullable(), "value").Modifier = ParameterModifier.Out;
        return resolve;
    }

    private static MethodDefinition AddCreateChild(ClassDefinition type)
    {
        var create = type.AddMethod("CreateChildAsync");
        create.SetReturnType(ContainerTask);
        create.AddParameter(KnownTypes.TestContainerContext, "context");
        return create;
    }

    private static MethodDefinition AddDisposeAsync(ClassDefinition type)
    {
        var dispose = type.AddMethod("DisposeAsync");
        dispose.SetReturnType(KnownTypes.ValueTask);
        return dispose;
    }

    /// <summary>Adds the module of a module provider attribute, or the attribute itself when it is a module.</summary>
    private static void AddModuleCases(SwitchBlockDefinition attribute)
    {
        var provider = attribute.AddCase(Pat.Declaration(KnownTypes.IDependencyModuleProviderType, "provider"));
        provider.AddIndentedStatement(Modules.Call("Add", Ex.Id("provider").Call("GetModule")));
        provider.Break();
        var module = attribute.AddCase(Pat.Declaration(KnownTypes.IDependencyModuleType, "module"));
        module.AddIndentedStatement(Modules.Call("Add", Ex.Id("module")));
        module.Break();
    }

    private static void Arrow(MethodDefinition method, Ex body)
    {
        method.LambdaSyntax = true;
        method.AddIndentedStatement(body);
    }

    private static ITypeDefinition Generic(TypeDefinitionEnum kind, string ns, string name, params ITypeDefinition[] arguments) =>
        new GenericTypeDefinition(kind, ns, name, arguments);
}
