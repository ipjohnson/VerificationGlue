using System.Collections.Generic;
using System.Linq;
using System.Text;
using CSharpAuthor;
using CSharpAuthor.Collections;
using Microsoft.CodeAnalysis.CSharp;
using VerificationGlue.Shared;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// Writes the registration file of one test class: a module initializer that adds a
/// <c>TestDescriptor</c> per test to <c>TestRegistry</c>.
/// </summary>
internal static class TestEmitter
{
    public const string AssemblyAttributesHintName = "VerificationGlue.Tests.AssemblyAttributes.g.cs";
    public const string DependencyModulesHintName = "VerificationGlue.Tests.DependencyModules.g.cs";
    private const string AssemblyAttributesClass = "AssemblyAttributes";
    private const string DependencyModulesContainer = "global::" + KnownTypes.GeneratedNamespace + ".DependencyModulesContainer";

    public static string HintName(TestClassModel testClass) => testClass.MetadataName + ".Tests.g.cs";

    public static string Emit(TestClassFile file, bool rewrite)
    {
        var testClass = file.Class;
        var scope = Scope(file);
        var aliases = file.Methods.SelectMany(method => method.ExternAliases).Concat(scope?.ExternAliases ?? [])
            .Distinct().OrderBy(alias => alias, System.StringComparer.Ordinal);
        var text = scope is null ? Header(aliases) : Header(aliases, scope);
        text.Append("    file static class Registration\n    {\n");
        text.Append("        [").Append(Render(KnownTypes.ModuleInitializerAttribute)).Append("]\n");
        text.Append("        internal static void Register()\n        {\n");

        foreach (var method in file.Methods)
        {
            foreach (var row in method.Rows)
            {
                AppendDescriptor(text, testClass, method, row.Uid, "new object?[] { " + string.Join(", ", row.Arguments) + " }", rewrite, null);
            }

            if (method.IsPlain || method.ExpandsAtDiscovery)
            {
                AppendDescriptor(text, testClass, method, method.Uid, "global::System.Array.Empty<object?>()", rewrite, method.ExpandsAtDiscovery ? DataSources(method) : null);
            }
        }

        text.Append("        }\n    }\n");
        for (var i = 0; i < (scope?.Namespaces.Count ?? 1); i++)
        {
            text.Append("}\n");
        }

        return text.ToString();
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

    /// <summary>
    /// A lambda that creates the method's data sources: a typed reader for each <c>[RowSource]</c> member,
    /// then the method's attributes that implement <c>ITestDataSource</c>.
    /// </summary>
    private static string DataSources(TestMethodModel method)
    {
        var helper = Render(KnownTypes.TestDataSources);
        var members = method.Sources.Select(source =>
            "\n                    " + helper + "." + (source.IsAsync ? "AsyncMember" : "Member") + "<" + source.ElementType + ">(" +
            Literal(source.MemberName) + ", static () => " + source.Read + ", " + source.Values + ", " + (source.DeterministicReplay ? "true" : "false") + ")");
        return "static test => " + helper + ".With(test" + string.Concat(members.Select(member => "," + member)) + ")";
    }

    private static void AppendDescriptor(StringBuilder text, TestClassModel testClass, TestMethodModel method, string uid, string arguments, bool rewrite, string? dataSources)
    {
        text.Append("            ").Append(Render(KnownTypes.TestRegistry)).Append(".Add(new ").Append(Render(KnownTypes.TestDescriptor)).Append("(\n");
        text.Append("                ").Append(TypeNameText(uid)).Append(",\n");
        text.Append("                static context => ").Append(method.NameFormatter).Append(".Format(in context),\n");
        text.Append("                ").Append(arguments).Append(",\n");
        text.Append("                typeof(").Append(Render(testClass.Type)).Append("),\n");
        text.Append("                ").Append(Literal(testClass.Namespace)).Append(",\n");
        text.Append("                ").Append(Literal(testClass.TypeName)).Append(",\n");
        text.Append("                ").Append(Literal(method.Name)).Append(",\n");
        text.Append("                ").Append(Literal(method.ReturnTypeName)).Append(",\n");
        text.Append("                ").Append(Literal(method.FilePath)).Append(",\n");
        text.Append("                ").Append(method.Line).Append(",\n");
        text.Append("                ").Append(Attributes(testClass.Attributes)).Append(",\n");
        text.Append("                ").Append(Attributes(method.Attributes)).Append(",\n");
        text.Append("                ").Append(Parameters(method.IsStatic ? [] : testClass.ConstructorParameters, isConstructor: true)).Append(",\n");
        text.Append("                ").Append(Parameters(method.Parameters, isConstructor: false)).Append(",\n");
        text.Append("                ").Append(CreateInstance(testClass, method)).Append(",\n");
        text.Append("                static async (context, instance) =>\n                {\n");
        AppendInvoke(text, testClass, method, rewrite);
        text.Append("                }");
        AppendSchedule(text, method.Schedule);
        if (dataSources is not null)
        {
            text.Append(",\n                createDataSources: ").Append(dataSources);
        }

        if (method.Traits.Count > 0)
        {
            const string pair = "global::System.Collections.Generic.KeyValuePair<string, string>";
            text.Append(",\n                traits: new ").Append(pair).Append("[] { ")
                .Append(string.Join(", ", method.Traits.Select(trait => "new " + pair + "(" + Literal(trait.Name) + ", " + Literal(trait.Value) + ")")))
                .Append(" }");
        }

        if (method.MethodLookup is { } lookup)
        {
            text.Append(",\n                method: ").Append(lookup);
        }

        if (method.Container is { } container)
        {
            var build = container.Kind == ContainerKind.Modules
                ? DependencyModulesContainer + ".BuildAsync(context, " + (container.Type is null ? "null" : "static () => new " + container.Type + "()") + ")"
                : container.IsExplicit
                    ? Render(KnownTypes.TestRuntime) + ".BuildContainerAsync<" + container.Type + ">(context)"
                    : container.Type + ".BuildAsync(context)";
            text.Append(",\n                container: new ").Append(Render(KnownTypes.TestContainerBinding)).Append("(\n")
                .Append("                    static context => ").Append(build).Append(",\n")
                .Append("                    supportsChildOverrides: ").Append(container.SupportsChildOverrides ? "true" : "false").Append(')');
        }

        if (method.TakesNoContainer)
        {
            text.Append(",\n                takesNoContainer: true");
        }

        if (method.Skips.Count > 0)
        {
            text.Append(",\n                skipConditions: new ").Append(Render(KnownTypes.TestSkipCondition)).Append("[]\n                {\n");
            foreach (var skip in method.Skips)
            {
                text.Append("                    ").Append(SkipCondition(skip)).Append(",\n");
            }

            text.Append("                }");
        }

        text.Append("));\n");
    }

    /// <summary>
    /// One skip condition of a registration: a constant reason for <c>[Skip]</c>, or the level and a call to
    /// the condition's invoker, <c>Unless</c> for <c>Not&lt;T&gt;</c>. An invalid condition fails the test with
    /// its VGT0013 message.
    /// </summary>
    private static string SkipCondition(SkipUseModel skip)
    {
        if (skip.Kind == SkipKind.Always)
        {
            return "new(" + Literal(skip.Reason ?? "") + ")";
        }

        var level = Render(KnownTypes.SkipConditionLevel) + "." + skip.Level;
        if (skip.Kind == SkipKind.Invalid)
        {
            return "new(" + level + ", static _ => throw new global::System.InvalidOperationException(" +
                Literal("VGT0013: The skip condition '" + skip.Name + "' " + skip.Error + ".") + "))";
        }

        var reason = skip.ReasonFrom is { } attribute ? "(" + New(attribute) + ").Reason" : skip.Reason is null ? "null" : Literal(skip.Reason);
        return "new(" + level + ", static context => global::" + KnownTypes.GeneratedNamespace + "." + skip.Condition!.Invoker + "." +
            (skip.Negate ? "Unless" : "When") + "(context, " + reason + "))";
    }

    /// <summary>The assembly's attributes, which every scope's attribute list starts with.</summary>
    public static string EmitAssemblyAttributes(EquatableArray<AttributeModel> attributes)
    {
        var text = Header([]);
        text.Append("    file static class ").Append(AssemblyAttributesClass).Append("\n    {\n");
        text.Append("        [").Append(Render(KnownTypes.ModuleInitializerAttribute)).Append("]\n");
        text.Append("        internal static void Register() =>\n");
        text.Append("            ").Append(Render(KnownTypes.TestRegistry)).Append(".SetAssemblyAttributes(").Append(Attributes(attributes)).Append(");\n");
        text.Append("    }\n}\n");
        return text.ToString();
    }

    /// <summary>
    /// The container of the tests whose container loads DependencyModules modules, written once per
    /// assembly. It adds the modules, then the overrides as instances, and calls
    /// <c>BuildServiceProvider()</c>. With <paramref name="environments"/>, the narrowest
    /// <c>IModuleEnvironmentProvider</c> that answers names the environment before any module is added.
    /// </summary>
    public static string EmitDependencyModules(bool environments)
    {
        var text = new StringBuilder("// <auto-generated/>\n#nullable enable\n#pragma warning disable\nnamespace ")
            .Append(KnownTypes.GeneratedNamespace).Append('\n');
        text.Append("""
            {
                internal sealed class DependencyModulesContainer : global::VerificationGlue.Tests.ITestContainer
                {
                    private readonly global::Microsoft.Extensions.DependencyInjection.ServiceProvider _services;

                    private DependencyModulesContainer(global::Microsoft.Extensions.DependencyInjection.ServiceProvider services) => _services = services;

                    public global::System.IServiceProvider Services => _services;

                    public static global::System.Threading.Tasks.ValueTask<global::VerificationGlue.Tests.ITestContainer> BuildAsync(
                        global::VerificationGlue.Tests.TestContainerContext context,
                        global::System.Func<global::DependencyModules.Runtime.Interfaces.IDependencyModule>? containerModule)
                    {
                        if (context.Test is null)
                        {
                            throw Shared(context.Uid);
                        }

                        var attributes = context.Attributes;
                        var container = -1;
                        for (var i = 0; i < attributes.Count; i++)
                        {
                            if (attributes[i] is global::VerificationGlue.Tests.ContainerAttribute)
                            {
                                container = i;
                            }
                        }

                        // AddModules inserts each module before the ones it has, so the attributes are read from the
                        // method back to the assembly, and the method's modules are applied last.
                        var modules = new global::System.Collections.Generic.List<global::DependencyModules.Runtime.Interfaces.IDependencyModule>();
                        for (var i = attributes.Count - 1; i >= 0; i--)
                        {
                            if (i == container && containerModule is not null)
                            {
                                modules.Add(containerModule());
                            }

                            switch (attributes[i])
                            {
                                case global::DependencyModules.Runtime.Interfaces.IDependencyModuleProvider provider:
                                    modules.Add(provider.GetModule());
                                    break;
                                case global::DependencyModules.Runtime.Interfaces.IDependencyModule module:
                                    modules.Add(module);
                                    break;
                            }
                        }

                        var services = new global::Microsoft.Extensions.DependencyInjection.ServiceCollection();

            """);
        if (environments)
        {
            text.Append("""
                            global::DependencyModules.Runtime.Interfaces.IModuleEnvironment? environment = null;
                            if (context.Test.Method is { } method)
                            {
                                foreach (var attribute in attributes)
                                {
                                    if (attribute is global::DependencyModules.Runtime.Interfaces.IModuleEnvironmentProvider provider)
                                    {
                                        environment = provider.ProvideEnvironment(method) ?? environment;
                                    }
                                }
                            }

                            global::DependencyModules.Runtime.ServiceCollectionExtensions.AddModules(services, environment, modules.ToArray());

                """);
        }
        else
        {
            text.Append("""
                            global::DependencyModules.Runtime.ServiceCollectionExtensions.AddModules(services, modules.ToArray());

                """);
        }

        text.Append("""
                        foreach (var entry in context.Overrides)
                        {
                            if (entry.Key is null)
                            {
                                global::Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton(services, entry.ServiceType, entry.Instance);
                            }
                            else
                            {
                                global::Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddKeyedSingleton(services, entry.ServiceType, entry.Key, entry.Instance);
                            }
                        }

                        return new(new DependencyModulesContainer(
                            global::Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services)));
                    }

                    public bool TryResolve(global::VerificationGlue.Tests.TestParameter parameter, out object? value)
                    {
                        value = parameter.ServiceKey is null
                            ? _services.GetService(parameter.Type)
                            : ((global::Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider)_services).GetKeyedService(parameter.Type, parameter.ServiceKey);
                        return value is not null;
                    }

                    public global::System.Threading.Tasks.ValueTask<global::VerificationGlue.Tests.ITestContainer> CreateChildAsync(global::VerificationGlue.Tests.TestContainerContext context) =>
                        throw Shared(context.Uid);

                    public global::System.Threading.Tasks.ValueTask DisposeAsync() => _services.DisposeAsync();

                    private static global::System.InvalidOperationException Shared(string uid) =>
                        new("VGT0009: The DependencyModules container of " + uid + " is shared with Scope = Class or Scope = Assembly. " +
                            "Without DependencyModules.Testing a module container is built for each test. Remove Scope.");
                }
            }

            """);
        return text.ToString();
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
        var text = new StringBuilder("// <auto-generated/>\n#nullable enable\n#pragma warning disable\nnamespace ")
            .Append(KnownTypes.GeneratedNamespace).Append('\n');
        text.Append("""
            {
                file static class DependencyModulesRegistration
                {
                    [global::System.Runtime.CompilerServices.ModuleInitializer]
                    internal static void Register() =>
                        global::DependencyModules.Testing.Impl.CurrentTest.Provider ??= new DependencyModulesCurrentTest(null);
                }

                internal sealed class DependencyModulesContainer : global::VerificationGlue.Tests.ITestContainer
                {
                    private readonly global::DependencyModules.Testing.Impl.ModuleTestContainer _container;
                    private readonly global::System.Func<global::DependencyModules.Runtime.Interfaces.IDependencyModule>? _containerModule;
                    private readonly global::System.Reflection.ParameterInfo[]? _parameters;
                    private readonly global::System.Collections.Generic.Dictionary<global::VerificationGlue.Tests.TestParameter, object> _provided = new();

                    private DependencyModulesContainer(
                        global::DependencyModules.Testing.Impl.ModuleTestContainer container,
                        global::System.Func<global::DependencyModules.Runtime.Interfaces.IDependencyModule>? containerModule,
                        global::System.Reflection.ParameterInfo[]? parameters)
                    {
                        _container = container;
                        _containerModule = containerModule;
                        _parameters = parameters;
                    }

                    public global::System.IServiceProvider Services => _container.Services;

                    public static async global::System.Threading.Tasks.ValueTask<global::VerificationGlue.Tests.ITestContainer> BuildAsync(
                        global::VerificationGlue.Tests.TestContainerContext context,
                        global::System.Func<global::DependencyModules.Runtime.Interfaces.IDependencyModule>? containerModule)
                    {
                        if (context.Test is null)
                        {
                            var scope = await global::DependencyModules.Testing.Impl.ModuleTestComposition.BuildScopeAsync(
                                new global::Microsoft.Extensions.DependencyInjection.ServiceCollection(), Modules(context, containerModule), context.Attributes);
                            return new DependencyModulesContainer(scope, containerModule, null);
                        }

                        return await BuildTestAsync(context, containerModule, null);
                    }

                    public global::System.Threading.Tasks.ValueTask<global::VerificationGlue.Tests.ITestContainer> CreateChildAsync(global::VerificationGlue.Tests.TestContainerContext context) =>
                        BuildTestAsync(context, _containerModule, _container);

                    private static async global::System.Threading.Tasks.ValueTask<global::VerificationGlue.Tests.ITestContainer> BuildTestAsync(
                        global::VerificationGlue.Tests.TestContainerContext context,
                        global::System.Func<global::DependencyModules.Runtime.Interfaces.IDependencyModule>? containerModule,
                        global::DependencyModules.Testing.Impl.ModuleTestContainer? parent)
                    {
                        var test = context.Test!;
                        var method = test.Method ?? throw new global::System.InvalidOperationException(
                            "The DependencyModules container of " + context.Uid + " needs the test method, and the generated registration has no method lookup for it.");
                        var overrides = new global::System.Collections.Generic.List<global::DependencyModules.Testing.Impl.TestServiceOverride>(context.Overrides.Count);
                        foreach (var entry in context.Overrides)
                        {
                            overrides.Add(new global::DependencyModules.Testing.Impl.TestServiceOverride(entry.ServiceType, entry.Instance, entry.Key));
                        }

                        var built = await global::DependencyModules.Testing.Impl.ModuleTestComposition.BuildAsync(
                            new global::Microsoft.Extensions.DependencyInjection.ServiceCollection(),
                            Modules(context, containerModule),
                            new global::DependencyModules.Testing.Impl.TestMethodContext(method, context.Attributes),
                            overrides,
                            new DependencyModulesCurrentTest(test),
                            parent);

                        var container = new DependencyModulesContainer(built, containerModule, method.GetParameters());
                        try
                        {
                            await container.ProvideAsync(context.Parameters);
                        }
                        catch
                        {
                            await built.DisposeAsync();
                            throw;
                        }

                        return container;
                    }

                    // DependencyModules parameter attributes are asynchronous and ITestContainer.TryResolve is not.
                    // They run here, after the startup attributes, which is where DependencyModules.xUnit runs them.
                    private async global::System.Threading.Tasks.ValueTask ProvideAsync(global::System.Collections.Generic.IReadOnlyList<global::VerificationGlue.Tests.TestParameter> parameters)
                    {
                        foreach (var parameter in parameters)
                        {
                            if (parameter.IsConstructorParameter || parameter.IsMock || !HasValueProvider(parameter))
                            {
                                continue;
                            }

                            if (await _container.GetParameterValueAsync(_parameters![parameter.Position]) is { } value)
                            {
                                _provided[parameter] = value;
                            }
                        }
                    }

                    private static bool HasValueProvider(global::VerificationGlue.Tests.TestParameter parameter)
                    {
                        foreach (var attribute in parameter.Attributes)
                        {
                            if (attribute is global::DependencyModules.Testing.Attributes.Interfaces.ITestParameterValueProvider)
                            {
                                return true;
                            }
                        }

                        return false;
                    }

                    public bool TryResolve(global::VerificationGlue.Tests.TestParameter parameter, out object? value)
                    {
                        if (_provided.TryGetValue(parameter, out var provided))
                        {
                            value = provided;
                            return true;
                        }

                        // VerificationGlue supplies these after the container, so the container must not construct them.
                        if (parameter.Type == typeof(global::System.Threading.CancellationToken) ||
                            parameter.Type == typeof(global::VerificationGlue.Tests.TestContext) ||
                            parameter.Type == typeof(global::VerificationGlue.Tests.ITestOutput))
                        {
                            value = null;
                            return false;
                        }

                        // A method parameter can be an unregistered class built with its [InjectValues]. A parameter with a
                        // default value takes that value when nothing is registered, so it is not constructed.
                        value = parameter.IsConstructorParameter || parameter.HasDefaultValue || _parameters is null
                            ? _container.Resolve(parameter.Type, parameter.ServiceKey)
                            : _container.Resolve(_parameters[parameter.Position]);
                        return value is not null;
                    }

                    public global::System.Threading.Tasks.ValueTask DisposeAsync() => _container.DisposeAsync();

                    // The modules in declaration order: the module of [Container<T>], then the module attributes, widest
                    // scope first. ModuleTestComposition reverses them, as DependencyModules.xUnit's do.
                    private static global::System.Collections.Generic.IReadOnlyList<global::DependencyModules.Runtime.Interfaces.IDependencyModule> Modules(
                        global::VerificationGlue.Tests.TestContainerContext context,
                        global::System.Func<global::DependencyModules.Runtime.Interfaces.IDependencyModule>? containerModule)
                    {
                        var modules = new global::System.Collections.Generic.List<global::DependencyModules.Runtime.Interfaces.IDependencyModule>();
                        if (containerModule is not null)
                        {
                            modules.Add(containerModule());
                        }

                        foreach (var attribute in context.Attributes)
                        {
                            switch (attribute)
                            {
                                case global::DependencyModules.Runtime.Interfaces.IDependencyModuleProvider provider:
                                    modules.Add(provider.GetModule());
                                    break;
                                case global::DependencyModules.Runtime.Interfaces.IDependencyModule module:
                                    modules.Add(module);
                                    break;
                            }
                        }

                        return modules;
                    }
                }

                // The running test for DependencyModules' CurrentTest. Bound to one test, it answers for that test on any
                // thread. Unbound, it answers for TestContext.Current.
                internal sealed class DependencyModulesCurrentTest(global::VerificationGlue.Tests.TestContext? test) : global::DependencyModules.Testing.Attributes.Interfaces.ICurrentTestProvider
                {
                    private global::VerificationGlue.Tests.TestContext? Running =>
                        (test ?? global::VerificationGlue.Tests.TestContext.Current) is { IsRunning: true } running ? running : null;

                    public object? Key => Running;

                    public string? DisplayName => Running?.DisplayName;

                    public global::System.Reflection.Assembly? Assembly => Running?.TestClass.Assembly;

                    public bool TryWriteLine(string message)
                    {
                        if (Running is not { } running)
                        {
                            return false;
                        }

                        running.Output.WriteLine(message);
                        return true;
                    }
                }
            }

            """);
        return text.ToString();
    }

    private static string Attributes(EquatableArray<AttributeModel> attributes) =>
        "static () => [" + string.Join(", ", attributes.Select(New)) + "]";

    private static string Parameters(EquatableArray<ParameterModel> parameters, bool isConstructor)
    {
        if (parameters.Count == 0)
        {
            return "global::System.Array.Empty<" + Render(KnownTypes.TestParameter) + ">()";
        }

        var text = new StringBuilder("new ").Append(Render(KnownTypes.TestParameter)).Append("[]\n                {\n");
        var position = 0;
        foreach (var parameter in parameters)
        {
            text.Append("                    new(").Append(Literal(parameter.Name))
                .Append(", typeof(").Append(parameter.Type).Append(')')
                .Append(", ").Append(TypeNameText(parameter.TypeName))
                .Append(", ").Append(position++)
                .Append(", ").Append(isConstructor ? "true" : "false")
                .Append(", ").Append(Attributes(parameter.Attributes))
                .Append(", ").Append(parameter.IsMock ? "static () => " + Render(KnownTypes.Mock) + ".Of<" + parameter.Type + ">()" : "null")
                .Append(", ").Append(parameter.ServiceKey ?? "null")
                .Append(", ").Append(parameter.DefaultValue is null ? "false, null" : "true, " + parameter.DefaultValue)
                .Append("),\n");
        }

        return text.Append("                }").ToString();
    }

    private static string CreateInstance(TestClassModel testClass, TestMethodModel method)
    {
        if (method.IsStatic)
        {
            return "null";
        }

        if (!testClass.CanConstruct)
        {
            return "static context => throw " + Render(KnownTypes.TestRuntime) + ".NoConstructor(" +
                Literal(testClass.Namespace.Length == 0 ? testClass.TypeName : testClass.Namespace + "." + testClass.TypeName) + ")";
        }

        return "static context => new " + Render(testClass.Type) + "(" + Arguments(testClass.ConstructorParameters, "ConstructorArgument") + ")";
    }

    private static void AppendInvoke(StringBuilder text, TestClassModel testClass, TestMethodModel method, bool rewrite)
    {
        const string Indent = "                    ";
        var target = method.Name + (rewrite && method.WillRewrite ? VerifyRewriteRules.Suffix : "");
        text.Append(Indent)
            .Append(method.Return == ReturnKind.Awaitable ? "await " : "")
            .Append(method.IsStatic ? Render(testClass.Type) : "((" + Render(testClass.Type) + ")instance!)")
            .Append('.').Append(target).Append('(')
            .Append(Arguments(method.Parameters, "Argument"))
            .Append(");\n");
    }

    /// <summary>The schedule as named arguments, left out when the test is in the default group with no resources.</summary>
    private static void AppendSchedule(StringBuilder text, ScheduleModel schedule)
    {
        if (schedule.IsDefault)
        {
            return;
        }

        text.Append(",\n                scheduleGroup: ").Append(Literal(schedule.Group))
            .Append(",\n                maxParallel: ").Append(schedule.MaxParallel);
        if (schedule.Exclusive)
        {
            text.Append(",\n                exclusive: true");
        }

        if (schedule.RunAfter.Count > 0)
        {
            text.Append(",\n                runAfter: ").Append(Strings(schedule.RunAfter));
        }

        if (schedule.Resources.Count > 0)
        {
            text.Append(",\n                resources: ").Append(Strings(schedule.Resources));
        }
    }

    private static string Strings(EquatableArray<string> values) =>
        "new string[] { " + string.Join(", ", values.Select(Literal)) + " }";

    private static string Arguments(EquatableArray<ParameterModel> parameters, string helper) =>
        string.Join(", ", parameters.Select((parameter, position) =>
            "(" + parameter.Type + ")" + Render(KnownTypes.TestRuntime) + "." + helper + "(context, " + position + ")!"));

    private static StringBuilder Header(IEnumerable<string> externAliases)
    {
        var text = new StringBuilder("// <auto-generated/>\n#nullable enable\n#pragma warning disable\n");
        foreach (var alias in externAliases)
        {
            text.Append("extern alias ").Append(alias).Append(";\n");
        }

        return text.Append("namespace ").Append(KnownTypes.GeneratedNamespace).Append("\n{\n");
    }

    /// <summary>
    /// The header of a registration that names a type as written in source: the using directives and the
    /// namespace declarations of <paramref name="scope"/>, so the name binds as it does where it is declared.
    /// A test class in the global namespace gets a registration in the global namespace.
    /// </summary>
    private static StringBuilder Header(IEnumerable<string> externAliases, ScopeModel scope)
    {
        var text = new StringBuilder("// <auto-generated/>\n#nullable enable\n#pragma warning disable\n");
        foreach (var alias in externAliases)
        {
            text.Append("extern alias ").Append(alias).Append(";\n");
        }

        foreach (var directive in scope.Usings)
        {
            text.Append(directive).Append('\n');
        }

        foreach (var level in scope.Namespaces)
        {
            text.Append("namespace ").Append(level.Name).Append("\n{\n");
            foreach (var directive in level.Directives)
            {
                text.Append(directive).Append('\n');
            }
        }

        return text;
    }

    private static string New(AttributeModel attribute)
    {
        var text = new StringBuilder("new ").Append(Render(attribute.Type)).Append('(')
            .Append(string.Join(", ", attribute.Arguments)).Append(')');
        if (attribute.NamedArguments.Count > 0)
        {
            text.Append(" { ").Append(string.Join(", ", attribute.NamedArguments.Select(named => named.Name + " = " + named.Value))).Append(" }");
        }

        return text.ToString();
    }

    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote: true);

    /// <summary>
    /// A test ID or type name as a C# string expression. Each unresolved type that <see cref="TestDiscovery"/>
    /// marked is written by <c>TestRuntime.TypeName(typeof(T))</c>, which binds in the copied scope, so the ID
    /// names the type fully qualified, as it does for a type that resolves.
    /// </summary>
    private static string TypeNameText(string value)
    {
        if (value.IndexOf(TestDiscovery.UnresolvedStart) < 0)
        {
            return Literal(value);
        }

        var parts = new List<string>();
        var position = 0;
        while (value.IndexOf(TestDiscovery.UnresolvedStart, position) is var start and >= 0)
        {
            var end = value.IndexOf(TestDiscovery.UnresolvedEnd, start);
            if (start > position)
            {
                parts.Add(Literal(value.Substring(position, start - position)));
            }

            parts.Add(Render(KnownTypes.TestRuntime) + ".TypeName(typeof(" + value.Substring(start + 1, end - start - 1) + "))");
            position = end + 1;
        }

        if (position < value.Length)
        {
            parts.Add(Literal(value.Substring(position)));
        }

        return string.Join(" + ", parts);
    }

    private static string Render(ITypeDefinition type)
    {
        var builder = new StringBuilder();
        type.WriteTypeName(builder, TypeOutputMode.Global);
        return builder.ToString();
    }
}
