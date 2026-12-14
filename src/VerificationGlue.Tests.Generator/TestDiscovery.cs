using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using CSharpAuthor.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using VerificationGlue.Shared;

namespace VerificationGlue.Tests.Generator;

/// <summary>
/// The rules for test methods, such as <c>[VerifyTest]</c> methods, that the generator and <see cref="TestAnalyzer"/> share:
/// which methods can run, the test ID, and how the runner supplies the class and the parameters.
/// </summary>
internal static class TestDiscovery
{
    /// <summary>Why the runner cannot call <paramref name="method"/>, or null when it can.</summary>
    public static string? WhyNotRunnable(IMethodSymbol method)
    {
        if (method.MethodKind != MethodKind.Ordinary)
        {
            return "is not an ordinary method";
        }

        if (method.DeclaredAccessibility != Accessibility.Public)
        {
            return "is not public";
        }

        if (method.IsGenericMethod && WhyNotClosed(method) is { } open)
        {
            return open;
        }

        if (WhyNotTestClass(method.ContainingType) is { } reason)
        {
            return reason;
        }

        if (method.ContainingType.TypeKind is not (TypeKind.Class or TypeKind.Struct))
        {
            return "is not declared in a class or a struct";
        }

        if (method.IsAsync && method.ReturnsVoid)
        {
            return "is async void, so the runner cannot wait for it";
        }

        if (!method.ReturnsVoid && (method.ReturnsByRef || method.ReturnsByRefReadonly || !IsAwaitable(method.ReturnType)))
        {
            return "does not return void, Task or ValueTask";
        }

        if (method.Parameters.Any(parameter => parameter.RefKind != RefKind.None))
        {
            return "has a ref, out or in parameter";
        }

        if (method.Parameters.FirstOrDefault(parameter => !CanBox(parameter.Type)) is { } unboxable)
        {
            return $"has the parameter {unboxable.Name}, whose type cannot be passed as an object";
        }

        return null;
    }

    /// <summary>
    /// Why the <c>[Row]</c> values of the generic <paramref name="method"/> cannot close it, or null when each row
    /// can. The generator infers the type arguments of each row from its values, so it needs literal rows and a
    /// parameter that uses each type parameter.
    /// </summary>
    private static string? WhyNotClosed(IMethodSymbol method)
    {
        var attributes = method.GetAttributes();
        if (attributes.Any(RowSourceReader.IsDataSource))
        {
            return "is generic, and its data source attribute gives values whose types are known only at run time";
        }

        if (attributes.Any(RowSourceReader.IsRowSource))
        {
            return "is generic, and the generator takes its type arguments only from [Row] values, not from a [RowSource]";
        }

        if (attributes.Any(InvalidDataReader.IsInvalidData))
        {
            return "is generic, and the generator takes its type arguments only from [Row] values, not from [InvalidData]";
        }

        if (method.Parameters.Any(parameter => parameter.GetAttributes().Any(RowReader.IsValues)))
        {
            return "is generic, and the generator takes its type arguments only from [Row] values, not from [Values]";
        }

        if (!attributes.Any(RowReader.IsRow))
        {
            return "is generic, and a test needs data rows to close it";
        }

        if (method.TypeParameters.FirstOrDefault(typeParameter => !method.Parameters.Any(parameter => Uses(parameter.Type, typeParameter.Ordinal))) is { } unfixed)
        {
            return $"is generic, and no parameter's type uses its type parameter {unfixed.Name}, so the row values cannot fix it";
        }

        return null;
    }

    /// <summary>True when <paramref name="type"/> is, or contains, the method type parameter at <paramref name="ordinal"/>.</summary>
    private static bool Uses(ITypeSymbol type, int ordinal) =>
        type switch
        {
            ITypeParameterSymbol { TypeParameterKind: TypeParameterKind.Method } parameter => parameter.Ordinal == ordinal,
            IArrayTypeSymbol array => Uses(array.ElementType, ordinal),
            INamedTypeSymbol named => named.TypeArguments.Any(argument => Uses(argument, ordinal)),
            _ => false,
        };

    /// <summary>Why generated code cannot run tests on <paramref name="type"/>, or null when it can.</summary>
    private static string? WhyNotTestClass(INamedTypeSymbol type)
    {
        for (var containing = type; containing is not null; containing = containing.ContainingType)
        {
            if (containing.DeclaredAccessibility is Accessibility.Private or Accessibility.Protected or Accessibility.ProtectedAndInternal || containing.IsFileLocal)
            {
                return $"is in {containing.Name}, which generated code cannot reach";
            }
        }

        return null;
    }

    /// <summary>
    /// The type with type parameters that no type argument fills: <paramref name="type"/> or a type around it, such
    /// as <c>ParserTests&lt;T&gt;</c>. Null for a closed type, such as <c>ParserTests&lt;int&gt;</c>, whose members
    /// a closed derived class inherits.
    /// </summary>
    public static INamedTypeSymbol? OpenGenericType(INamedTypeSymbol type)
    {
        for (var containing = type; containing is not null; containing = containing.ContainingType)
        {
            if (containing.TypeArguments.Any(HasTypeParameter))
            {
                return containing;
            }
        }

        return null;
    }

    /// <summary>
    /// True when the class that declares <paramref name="method"/> runs its tests. An instance method of an
    /// abstract class or of an open generic class runs only in the concrete closed classes that inherit it, and a
    /// static method of an open generic class does not run.
    /// </summary>
    public static bool RunsOnDeclaringClass(IMethodSymbol method) =>
        OpenGenericType(method.ContainingType) is null && (method.IsStatic || !method.ContainingType.IsAbstract);

    /// <summary>
    /// The runnable <c>[VerifyTest]</c> instance methods that the concrete class <paramref name="type"/> inherits
    /// from its base classes, from the nearest base out. A base method is left out when a narrower class
    /// overrides it with a <c>[VerifyTest]</c> method, which registers instead. A static method is not inherited.
    /// A method of a closed generic base, such as <c>ParserTests&lt;int&gt;</c>, has the base's type arguments in
    /// its parameter types.
    /// </summary>
    public static IReadOnlyList<IMethodSymbol> Inherited(INamedTypeSymbol type, Compilation compilation)
    {
        var tests = new List<IMethodSymbol>();
        if (type is not { TypeKind: TypeKind.Class, IsAbstract: false, IsStatic: false } || WhyNotTestClass(type) is not null || OpenGenericType(type) is not null)
        {
            return tests;
        }

        var replaced = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var method in current.GetMembers().OfType<IMethodSymbol>())
            {
                if (!IsTest(method))
                {
                    continue;
                }

                if (!ReferenceEquals(current, type) && !method.IsStatic && !replaced.Contains(method.OriginalDefinition) &&
                    WhyNotRunnable(method) is null && compilation.IsSymbolAccessibleWithin(method, compilation.Assembly))
                {
                    tests.Add(method);
                }

                for (var overridden = method.OverriddenMethod; overridden is not null; overridden = overridden.OverriddenMethod)
                {
                    replaced.Add(overridden.OriginalDefinition);
                }
            }
        }

        return tests;
    }

    /// <summary>The <c>[VerifyTest]</c> methods that run on <paramref name="type"/>: its own, then the ones it inherits.</summary>
    public static IEnumerable<IMethodSymbol> TestsOf(INamedTypeSymbol type, Compilation compilation) =>
        type.GetMembers().OfType<IMethodSymbol>().Where(method => IsTest(method) && RunsOnDeclaringClass(method))
            .Concat(Inherited(type, compilation));

    /// <summary>
    /// The class attributes of the tests that run on <paramref name="type"/>: those of its base classes, widest
    /// first, then its own, so that a narrower class's attribute comes later and wins where one attribute applies.
    /// A base class's attribute is left out when its <c>AttributeUsage</c> has <c>Inherited = false</c>, when it
    /// has <c>AllowMultiple = false</c> and a narrower class has one of the same type, and when it is a <c>[Row]</c>,
    /// which goes to the constructor of the class that declares it.
    /// </summary>
    public static ImmutableArray<AttributeData> ClassAttributes(INamedTypeSymbol type)
    {
        if (type.BaseType is not { SpecialType: not SpecialType.System_Object })
        {
            return type.GetAttributes();
        }

        var chain = new List<INamedTypeSymbol>();
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            chain.Add(current);
        }

        var result = new List<AttributeData>(type.GetAttributes());
        foreach (var baseType in chain.Skip(1))
        {
            var narrower = result.ToList();
            var kept = baseType.GetAttributes().Where(attribute =>
            {
                if (RowReader.IsRow(attribute))
                {
                    return false;
                }

                if (attribute.AttributeClass is not { TypeKind: not TypeKind.Error } attributeClass)
                {
                    return true;
                }

                var (inherited, allowMultiple) = Usage(attributeClass);
                return inherited && (allowMultiple || !narrower.Any(other => SymbolEqualityComparer.Default.Equals(other.AttributeClass, attributeClass)));
            });
            result.InsertRange(0, kept);
        }

        return result.ToImmutableArray();
    }

    /// <summary>The <c>Inherited</c> and <c>AllowMultiple</c> of the <c>AttributeUsage</c> that applies to <paramref name="attributeClass"/>.</summary>
    private static (bool Inherited, bool AllowMultiple) Usage(INamedTypeSymbol attributeClass)
    {
        for (var current = attributeClass; current is not null; current = current.BaseType)
        {
            if (current.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == "System.AttributeUsageAttribute") is { } usage)
            {
                return (
                    usage.NamedArguments.FirstOrDefault(pair => pair.Key == "Inherited").Value.Value is not false,
                    usage.NamedArguments.FirstOrDefault(pair => pair.Key == "AllowMultiple").Value.Value is true);
            }
        }

        return (true, false);
    }

    /// <summary>
    /// The constructor the runner calls on <paramref name="testClass"/>: the accessible one with the most parameters
    /// that it can supply. Null when there is none, or the method is static and needs no instance.
    /// </summary>
    public static IMethodSymbol? Constructor(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation) =>
        method.IsStatic || testClass.IsStatic ? null : Constructor(testClass, compilation);

    /// <summary>
    /// The constructor generated code calls to create <paramref name="type"/>: the accessible one with the most
    /// parameters that it can supply, or null.
    /// </summary>
    public static IMethodSymbol? Constructor(INamedTypeSymbol type, Compilation compilation) =>
        type.InstanceConstructors
            .Where(constructor =>
                compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly) &&
                constructor.Parameters.All(parameter => parameter.RefKind == RefKind.None && CanBox(parameter.Type)))
            .OrderByDescending(constructor => constructor.Parameters.Length)
            .FirstOrDefault();

    /// <summary>
    /// True for a parameter marked with VerificationGlue's or DependencyModules.Testing's <c>[Mock]</c>
    /// whose type <c>Mock.Of&lt;T&gt;()</c> accepts.
    /// </summary>
    public static bool IsMock(IParameterSymbol parameter) =>
        parameter.Type is { IsReferenceType: true } and not ITypeParameterSymbol &&
        parameter.GetAttributes().Any(attribute => MockAttributeNames.IsMockAttribute(attribute.AttributeClass?.ToDisplayString()));

    /// <summary>True for <c>VerificationGlue.Tests.FakeAttribute&lt;TService&gt;</c>.</summary>
    public static bool IsFakeAttribute(INamedTypeSymbol? type) =>
        type is { IsGenericType: true, MetadataName: "FakeAttribute`1" } &&
        type.ContainingNamespace?.ToDisplayString() == KnownTypes.TestsNamespace;

    /// <summary>The <c>[Fake&lt;TService&gt;]</c> on the parameter, or null.</summary>
    public static AttributeData? FakeAttribute(IParameterSymbol parameter) =>
        parameter.GetAttributes().FirstOrDefault(attribute => IsFakeAttribute(attribute.AttributeClass));

    /// <summary>The <c>TService</c> of the <c>[Fake&lt;TService&gt;]</c> on the parameter, or null.</summary>
    public static ITypeSymbol? FakeService(IParameterSymbol parameter) =>
        FakeAttribute(parameter)?.AttributeClass is { TypeArguments.Length: 1 } type ? type.TypeArguments[0] : null;

    /// <summary>True for a parameter marked with <c>[Fake&lt;TService&gt;]</c>.</summary>
    public static bool IsFake(IParameterSymbol parameter) => FakeAttribute(parameter) is not null;

    /// <summary>
    /// Why the runner cannot create the fake of a <c>[Fake&lt;TService&gt;]</c> parameter with <c>new T()</c> and
    /// register it for <paramref name="service"/> (VGT0016), or null when it can.
    /// </summary>
    public static string? WhyNotFake(IParameterSymbol parameter, ITypeSymbol service, Compilation compilation)
    {
        var type = parameter.Type;
        var name = type.ToDisplayString();
        if (parameter.GetAttributes().Any(attribute => MockAttributeNames.IsMockAttribute(attribute.AttributeClass?.ToDisplayString())))
        {
            return "the parameter also has [Mock]. Keep [Mock] for a generated mock, or [Fake<T>] for a class of your own";
        }

        if (IsUnresolved(type) || IsUnresolved(service))
        {
            return "the type " + (IsUnresolved(type) ? type : service).ToDisplayString() + " cannot be resolved. Another source generator may produce it, and this generator cannot see that output";
        }

        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false, IsStatic: false } named || HasTypeParameter(named))
        {
            return $"{name} is not a concrete class. The runner creates the fake with new(), so the parameter's type is the fake's class. Use [Mock] for an interface or an abstract class";
        }

        var conversion = compilation.ClassifyConversion(type, service);
        if (!conversion.IsIdentity && !(conversion.IsImplicit && conversion.IsReference))
        {
            return $"{name} does not derive from or implement {service.ToDisplayString()}, so the container could not return it for {service.ToDisplayString()}";
        }

        var constructor = named.InstanceConstructors.FirstOrDefault(candidate =>
            compilation.IsSymbolAccessibleWithin(candidate, compilation.Assembly) &&
            candidate.Parameters.All(parameter => parameter.IsOptional || parameter.IsParams));
        if (constructor is null)
        {
            return $"{name} has no accessible constructor that takes no arguments";
        }

        if (HasRequiredMembers(named) && !constructor.GetAttributes().Any(attribute =>
                attribute.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute"))
        {
            return $"{name} has a required member that its constructor does not set";
        }

        return null;
    }

    /// <summary>
    /// The bootstrap and scope of the class or assembly container of a test that has <c>[Mock]</c> or
    /// <c>[Fake&lt;TService&gt;]</c> parameters, when the bootstrap does not implement <c>ISupportsChildOverrides</c>
    /// (VGT0008), with what the parameters are and what the system under test would not receive.
    /// Null in every other case, including a <c>Scope</c> that a derived attribute sets in its own
    /// constructor, which only the runner can see.
    /// </summary>
    public static (string Bootstrap, string Scope, string Parameters, string Instances)? SharedContainerWithoutChildOverrides(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation)
    {
        var parameters = method.Parameters.AsEnumerable();
        if (Constructor(method, testClass, compilation) is { } constructor)
        {
            parameters = constructor.Parameters.Concat(parameters);
        }

        var mocks = parameters.Any(IsMock);
        var fakes = parameters.Any(IsFake);
        if (!mocks && !fakes)
        {
            return null;
        }

        var container = FindContainer(method.GetAttributes()) ?? FindContainer(ClassAttributes(testClass)) ?? FindContainer(compilation.Assembly.GetAttributes());
        if (container is null || Bootstrap(container.AttributeClass) is not { } bootstrap ||
            (ModuleDiscovery.HasModules(compilation) && ModuleDiscovery.IsModule(bootstrap)))
        {
            // VGT0009 reports a shared module container.
            return null;
        }

        var scope = container.NamedArguments.FirstOrDefault(pair => pair.Key == "Scope").Value.Value switch
        {
            1 => "Class",
            2 => "Assembly",
            _ => null,
        };

        return scope is not null && !bootstrap.AllInterfaces.Any(type => type.ToDisplayString() == KnownTypes.ISupportsChildOverrides)
            ? (bootstrap.ToDisplayString(), scope,
                mocks && fakes ? "[Mock] and [Fake<TService>]" : mocks ? "[Mock]" : "[Fake<TService>]",
                mocks && fakes ? "mocks and fakes" : mocks ? "mocks" : "fakes")
            : null;
    }

    /// <summary>
    /// Which unresolved attributes of <paramref name="method"/> are written from syntax. With
    /// <c>DependencyModules.Runtime</c> referenced, a test under a <c>ServiceCollectionAttribute</c> on the
    /// method, its class or the assembly writes each attribute whose name finds one type, and a test with a
    /// DependencyModules container writes each attribute whose name finds a module class.
    /// </summary>
    public static UnresolvedAttributes ConstructsUnresolved(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation)
    {
        if (!ReferencesDependencyModules(compilation))
        {
            return UnresolvedAttributes.None;
        }

        if (HasServiceCollection(method.GetAttributes()) || HasServiceCollection(ClassAttributes(testClass)) || HasServiceCollection(compilation.Assembly.GetAttributes()))
        {
            return UnresolvedAttributes.AnyType;
        }

        return Wiring(method, testClass, compilation).Kind == ContainerKind.Modules ? UnresolvedAttributes.Modules : UnresolvedAttributes.None;
    }

    /// <summary>
    /// The same rule for the class attributes of <paramref name="type"/>, which all of its tests share: the
    /// largest value of the <c>[VerifyTest]</c> methods that run on it.
    /// </summary>
    public static UnresolvedAttributes ConstructsUnresolved(INamedTypeSymbol type, Compilation compilation)
    {
        if (!ReferencesDependencyModules(compilation))
        {
            return UnresolvedAttributes.None;
        }

        var result = UnresolvedAttributes.None;
        foreach (var method in TestsOf(type, compilation))
        {
            if (ConstructsUnresolved(method, type, compilation) is var mode && mode > result)
            {
                result = mode;
            }
        }

        return result;
    }

    /// <summary>
    /// The same rule for the assembly's attributes, which every test shares: the largest value of the
    /// runnable <c>[VerifyTest]</c> methods of the compilation.
    /// </summary>
    public static UnresolvedAttributes ConstructsUnresolved(Compilation compilation)
    {
        if (!ReferencesDependencyModules(compilation))
        {
            return UnresolvedAttributes.None;
        }

        if (HasServiceCollection(compilation.Assembly.GetAttributes()))
        {
            return UnresolvedAttributes.AnyType;
        }

        var result = UnresolvedAttributes.None;
        var types = new Stack<INamespaceOrTypeSymbol>();
        types.Push(compilation.Assembly.GlobalNamespace);
        while (types.Count > 0)
        {
            foreach (var member in types.Pop().GetMembers())
            {
                if (member is not INamespaceOrTypeSymbol container)
                {
                    continue;
                }

                types.Push(container);
                if (container is not INamedTypeSymbol type)
                {
                    continue;
                }

                foreach (var method in TestsOf(type, compilation))
                {
                    if (WhyNotRunnable(method) is null && ConstructsUnresolved(method, type, compilation) is var mode && mode > result)
                    {
                        result = mode;
                        if (result == UnresolvedAttributes.AnyType)
                        {
                            return result;
                        }
                    }
                }
            }
        }

        return result;
    }

    /// <summary>True when <paramref name="method"/> has an attribute that <see cref="IsTestAttribute"/> accepts.</summary>
    public static bool IsTest(IMethodSymbol method) =>
        method.GetAttributes().Any(IsTestAttribute);

    /// <summary>
    /// True when <paramref name="attribute"/> makes a method a test: its class's name ends in <c>Test</c> or
    /// <c>TestAttribute</c>, and the class implements <c>ITestAttribute</c> or is <c>VerifyTestAttribute</c>. The name
    /// match on <c>VerifyTestAttribute</c> covers a <c>VerificationGlue.Tests</c> built before <c>ITestAttribute</c>.
    /// </summary>
    public static bool IsTestAttribute(AttributeData attribute) =>
        attribute.AttributeClass is { } type && HasTestName(type.Name) &&
        (ImplementsTestAttribute(type) || type.ToDisplayString() == KnownTypes.VerifyTestAttribute);

    /// <summary>True when <paramref name="type"/> implements <c>ITestAttribute</c>.</summary>
    public static bool ImplementsTestAttribute(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(candidate => candidate.Name == "ITestAttribute" && candidate.ContainingNamespace?.ToDisplayString() == KnownTypes.TestsNamespace);

    /// <summary>
    /// True when the name written for <paramref name="attribute"/> can name a test attribute: its rightmost identifier
    /// ends in <c>Test</c> or <c>TestAttribute</c>. The generator reads only the syntax of such an attribute's method.
    /// </summary>
    public static bool HasTestName(AttributeSyntax attribute) =>
        HasTestName(attribute.Name switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax aliased => aliased.Name.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => "",
        });

    private static bool HasTestName(string name) =>
        name.EndsWith("Test", System.StringComparison.Ordinal) || name.EndsWith("TestAttribute", System.StringComparison.Ordinal);

    private static bool ReferencesDependencyModules(Compilation compilation) =>
        compilation.ReferencedAssemblyNames.Any(identity => identity.Name == KnownTypes.DependencyModulesRuntime);

    /// <summary>True when <paramref name="attribute"/> is, or derives from, <c>ServiceCollectionAttribute</c> or <c>ServiceCollectionAttribute&lt;T&gt;</c>.</summary>
    private static bool IsServiceCollection(AttributeData? attribute) =>
        attribute is not null && HasServiceCollection([attribute]);

    /// <summary>True when one of <paramref name="attributes"/> is, or derives from, <c>ServiceCollectionAttribute</c> or <c>ServiceCollectionAttribute&lt;T&gt;</c>.</summary>
    private static bool HasServiceCollection(ImmutableArray<AttributeData> attributes) =>
        attributes.Any(attribute =>
        {
            for (var type = attribute.AttributeClass; type is not null; type = type.BaseType)
            {
                if (type.Name == KnownTypes.ServiceCollectionAttribute && type.ContainingNamespace?.ToDisplayString() == KnownTypes.ServiceCollectionNamespace)
                {
                    return true;
                }
            }

            return false;
        });

    /// <summary>
    /// The recognizers that give a test with no <c>[Container&lt;T&gt;]</c> a container. Each returns true
    /// when it claims the test. Two that claim one test are VGT0010.
    /// </summary>
    private static readonly (string Name, System.Func<IMethodSymbol, INamedTypeSymbol, Compilation, bool> Claims)[] Recognizers =
    [
        ("DependencyModules", ClaimsModules),
    ];

    /// <summary>
    /// The container of <paramref name="method"/>: none when <see cref="TakesNothingFromContainer"/> holds,
    /// and otherwise <see cref="Wiring"/>. VGT0009, VGT0010 and VGT0011 report from this decision, so a test
    /// that builds no container reports none of them.
    /// </summary>
    public static ContainerDecision Container(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation) =>
        TakesNothingFromContainer(method, testClass, compilation) ? ContainerDecision.None : Wiring(method, testClass, compilation);

    /// <summary>
    /// True when the generator knows that <paramref name="method"/> has no container: nothing wires one, and no
    /// attribute of the method, its class or the assembly has a type the generator cannot resolve, which
    /// another generator may write as a <c>[Container&lt;T&gt;]</c>.
    /// </summary>
    public static bool HasNoContainer(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation) =>
        Wiring(method, testClass, compilation) is { Kind: null, Problem: null } &&
        !method.GetAttributes().Concat(ClassAttributes(testClass)).Concat(compilation.Assembly.GetAttributes())
            .Any(attribute => attribute.AttributeClass is null || IsUnresolved(attribute.AttributeClass));

    /// <summary>
    /// True when the test takes nothing from a container, so it builds none: the method and the constructor
    /// the runner calls take only row values and built-in values, and the method itself has no
    /// <c>[Container&lt;T&gt;]</c>, module attribute, <c>[ServiceCollection]</c> or DependencyModules.Testing
    /// attribute. A parameter the generator cannot classify, such as one with an unresolved type, an
    /// attribute, or a value from a <c>[RowSource]</c>, <c>[InvalidData]</c> or <c>ITestDataSource</c>, keeps the container. A skip
    /// condition of the method or the class that takes a service keeps it too.
    /// </summary>
    public static bool TakesNothingFromContainer(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation)
    {
        var hasModules = ModuleDiscovery.HasModules(compilation);
        if (method.GetAttributes().Any(attribute =>
                Bootstrap(attribute.AttributeClass) is not null ||
                IsServiceCollection(attribute) ||
                IsTestingAttribute(attribute) ||
                (hasModules && ModuleDiscovery.IsModuleAttribute(attribute, compilation))))
        {
            return false;
        }

        if (SkipConditionReader.ReadsContainer(method, testClass, compilation))
        {
            return false;
        }

        var rowWidth = RowWidth(method);
        for (var i = 0; i < method.Parameters.Length; i++)
        {
            if (IsMock(method.Parameters[i]) || IsFake(method.Parameters[i]) || (i >= rowWidth && !IsBuiltIn(method.Parameters[i])))
            {
                return false;
            }
        }

        return Constructor(method, testClass, compilation) is not { } constructor ||
            constructor.Parameters.Skip(RowReader.ClassRowWidth(testClass)).All(IsBuiltIn);
    }

    /// <summary>
    /// The number of leading method parameters that every row gives a value: the fewest values of a
    /// <c>[Row]</c> or a combination of <c>[Values]</c>, or 0 when the method has no rows or reads rows at discovery.
    /// </summary>
    private static int RowWidth(IMethodSymbol method)
    {
        var attributes = method.GetAttributes();
        if (attributes.Any(attribute => RowSourceReader.IsRowSource(attribute) || RowSourceReader.IsDataSource(attribute) || InvalidDataReader.IsInvalidData(attribute)))
        {
            return 0;
        }

        var widths = attributes
            .Where(attribute => RowReader.IsRow(attribute) && attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Kind == TypedConstantKind.Array)
            .Select(attribute => attribute.ConstructorArguments[0].IsNull ? 1 : attribute.ConstructorArguments[0].Values.Length)
            .ToList();
        if (RowReader.ValuesWidth(method) is > 0 and var combined)
        {
            widths.Add(combined);
        }

        return widths.Count == 0 ? 0 : widths.Min();
    }

    /// <summary>
    /// True for a parameter without attributes whose type is one of the built-in values: <c>CancellationToken</c>,
    /// <c>TestContext</c> or <c>ITestOutput</c>.
    /// </summary>
    private static bool IsBuiltIn(IParameterSymbol parameter) =>
        parameter.GetAttributes().IsEmpty &&
        parameter.Type.ToDisplayString() is KnownTypes.CancellationToken or KnownTypes.TestContext or KnownTypes.ITestOutput;

    /// <summary>
    /// How the container of <paramref name="method"/> is wired when it has one. The narrowest
    /// <c>[Container&lt;T&gt;]</c> that the registration creates decides first: the method's, then the class's,
    /// then the assembly's. The runner picks the same attribute from the created attributes. A bootstrap
    /// <c>T</c> is built by its <c>BuildAsync</c>, and a DependencyModules module <c>T</c> by the module
    /// container. Without one, the recognizers are asked. The decision holds a VGT0009 or VGT0010 reason
    /// when the container cannot be wired.
    /// </summary>
    private static ContainerDecision Wiring(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation)
    {
        var attribute = Created(method.GetAttributes()) ?? Created(ClassAttributes(testClass)) ?? Created(compilation.Assembly.GetAttributes());
        if (attribute is not null)
        {
            return Explicit(method, testClass, attribute, Bootstrap(attribute.AttributeClass)!, compilation);
        }

        var claims = Recognizers.Where(recognizer => recognizer.Claims(method, testClass, compilation)).Select(recognizer => recognizer.Name).ToList();
        if (claims.Count > 1)
        {
            return ContainerDecision.Ambiguous(
                $"the {string.Join(" and the ", claims)} recognizers both claim it. Name its container with [Container<T>]");
        }

        if (claims.Count == 0)
        {
            return ContainerDecision.None;
        }

        return ModuleContainer(compilation, null, ContainerDecision.Modules(null));

        AttributeData? Created(ImmutableArray<AttributeData> attributes) =>
            attributes.LastOrDefault(candidate =>
                Bootstrap(candidate.AttributeClass) is not null &&
                !AttributeMaterializer.IsSkipped(candidate) &&
                AttributeMaterializer.WhyNotMaterialized(candidate, compilation) is null);
    }

    private static ContainerDecision Explicit(IMethodSymbol method, INamedTypeSymbol testClass, AttributeData attribute, ITypeSymbol type, Compilation compilation)
    {
        var name = type.ToDisplayString();
        var contract = type.AllInterfaces.FirstOrDefault(candidate => candidate.ToDisplayString() == KnownTypes.ITestContainerBootstrap);
        var isModule = ModuleDiscovery.HasModules(compilation) && ModuleDiscovery.IsModule(type);
        if (contract is not null && isModule)
        {
            return ContainerDecision.Ambiguous(
                $"{name} is both an ITestContainerBootstrap and a DependencyModules module. Name a type that is one of them in [Container<T>]",
                attribute);
        }

        if (contract is null && !isModule)
        {
            return ContainerDecision.Unwired($"{name} is neither an ITestContainerBootstrap nor a DependencyModules module", attribute);
        }

        if (type is not INamedTypeSymbol named || !compilation.IsSymbolAccessibleWithin(named, compilation.Assembly))
        {
            return ContainerDecision.Unwired($"the generated registration cannot access {name}", attribute);
        }

        if (contract is not null)
        {
            if (contract.GetMembers("BuildAsync").FirstOrDefault() is not { IsStatic: true } build)
            {
                return ContainerDecision.Unwired($"{name} has no static BuildAsync method", attribute);
            }

            var implementation = named.FindImplementationForInterfaceMember(build);
            var isDirect = implementation is IMethodSymbol { MethodKind: MethodKind.Ordinary, Name: "BuildAsync" } &&
                compilation.IsSymbolAccessibleWithin(implementation, compilation.Assembly);
            return ContainerDecision.Bootstrap(
                named,
                !isDirect,
                named.AllInterfaces.Any(candidate => candidate.ToDisplayString() == KnownTypes.ISupportsChildOverrides),
                attribute);
        }

        var scope = attribute.NamedArguments.FirstOrDefault(pair => pair.Key == "Scope").Value.Value is int value ? value : 0;
        if (scope is 1 or 2 && !ModuleDiscovery.HasTesting(compilation))
        {
            return ContainerDecision.Unwired(
                $"{name} is a DependencyModules module shared with Scope = {(scope == 1 ? "Class" : "Assembly")}, and without DependencyModules.Testing " +
                "a module container is built for each test. Remove Scope",
                attribute);
        }

        if (named is { TypeKind: TypeKind.Class, IsAbstract: false } &&
            named.InstanceConstructors.Any(constructor =>
                constructor.Parameters.Length == 0 && constructor.DeclaredAccessibility == Accessibility.Public &&
                compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly)))
        {
            return ModuleContainer(compilation, attribute, ContainerDecision.Modules(named, attribute));
        }

        // A shared container is built from the attributes of the scope that owns it, so the module
        // attribute must be on that scope.
        var inScope = scope switch
        {
            1 => ClassAttributes(testClass).Concat(compilation.Assembly.GetAttributes()),
            2 => compilation.Assembly.GetAttributes(),
            _ => method.GetAttributes().Concat(ClassAttributes(testClass)).Concat(compilation.Assembly.GetAttributes()),
        };
        var places = scope switch
        {
            1 => "the class or the assembly",
            2 => "the assembly",
            _ => "the method, the class or the assembly",
        };
        return ModuleDiscovery.HasAttributeFor(named, inScope, compilation)
            ? ModuleContainer(compilation, attribute, ContainerDecision.Modules(null, attribute))
            : ContainerDecision.Unwired(
                $"the module {name} has no public parameterless constructor, and no [{named.Name}(...)] on {places} supplies its arguments",
                attribute);
    }

    /// <summary><paramref name="decision"/>, or VGT0009 when the module container cannot call <c>BuildServiceProvider()</c>.</summary>
    private static ContainerDecision ModuleContainer(Compilation compilation, AttributeData? attribute, ContainerDecision decision) =>
        ModuleDiscovery.CanBuild(compilation)
            ? decision
            : ContainerDecision.Unwired(
                "a DependencyModules container calls BuildServiceProvider(), and the project does not reference Microsoft.Extensions.DependencyInjection",
                attribute);

    /// <summary>
    /// The DependencyModules.Testing attributes on <paramref name="method"/>, its parameters, its class and the
    /// assembly that its container does not apply, with the reason (VGT0011). Only the Testing mode applies
    /// them: a module container with DependencyModules.Testing 1.8.0 or later. An older DependencyModules.Testing
    /// and a <c>[ServiceCollection]</c> container leave them out. <c>[Mock]</c> is not counted, because it is
    /// a VerificationGlue mock in every mode.
    /// </summary>
    public static IEnumerable<AttributeData> UnappliedTestingAttributes(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation, out string? reason)
    {
        reason = null;
        if (!ModuleDiscovery.HasModules(compilation))
        {
            return [];
        }

        var decision = Container(method, testClass, compilation);
        if (decision.Kind == ContainerKind.Modules && ModuleDiscovery.HasOldTesting(compilation))
        {
            reason = "the project references a DependencyModules.Testing older than 1.8.0, which has no ModuleTestComposition. " +
                "Update DependencyModules.Testing to 1.8.0 or later";
        }
        else if (decision.Kind == ContainerKind.Bootstrap && IsServiceCollection(decision.Attribute))
        {
            reason = "[ServiceCollection] does not apply DependencyModules.Testing attributes. " +
                "Remove [ServiceCollection] so that the module attribute gives the test its container, or use [Container<TModule>]";
        }
        else
        {
            return [];
        }

        return method.GetAttributes()
            .Concat(method.Parameters.SelectMany(parameter => parameter.GetAttributes()))
            .Concat(ClassAttributes(testClass))
            .Concat(compilation.Assembly.GetAttributes())
            .Where(IsTestingAttribute);
    }

    private static bool IsTestingAttribute(AttributeData attribute) =>
        attribute.AttributeClass is { TypeKind: not TypeKind.Error } type &&
        !MockAttributeNames.IsMockAttribute(type.ToDisplayString()) &&
        type.ToDisplayString() != MockAttributeNames.MockSupport &&
        type.AllInterfaces.Any(candidate => candidate.ContainingNamespace?.ToDisplayString() == KnownTypes.TestingInterfacesNamespace);

    /// <summary>The DependencyModules recognizer:a module attribute is on the method, its class or the assembly (Part 1 of the design).</summary>
    private static bool ClaimsModules(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation) =>
        ModuleDiscovery.HasModules(compilation) &&
        method.GetAttributes().Concat(ClassAttributes(testClass)).Concat(compilation.Assembly.GetAttributes())
            .Any(attribute => !AttributeMaterializer.IsSkipped(attribute) && ModuleDiscovery.IsModuleAttribute(attribute, compilation));

    /// <summary>
    /// The binding of <paramref name="decision"/> as the registration writes it, or null when it has none.
    /// A module container takes child overrides in the Testing mode, where it builds a child per test.
    /// </summary>
    private static ContainerBindingModel? Binding(ContainerDecision decision, TypeNames names, Compilation compilation) =>
        decision.Kind switch
        {
            ContainerKind.Bootstrap => new ContainerBindingModel(ContainerKind.Bootstrap, names.Write(decision.Type!), decision.IsExplicit, decision.SupportsChildOverrides),
            ContainerKind.Modules => new ContainerBindingModel(
                ContainerKind.Modules, decision.Type is null ? null : names.Write(decision.Type), false, ModuleDiscovery.HasTesting(compilation)),
            _ => null,
        };

    /// <summary>
    /// The lookup of <paramref name="method"/> as a typed <c>GetMethod</c> expression, for a container that loads
    /// DependencyModules modules and passes the method to an <c>IModuleEnvironmentProvider</c>. Null for
    /// any other container.
    /// </summary>
    private static string? MethodLookup(IMethodSymbol method, ContainerDecision decision, Compilation compilation, TypeNames names, IReadOnlyList<ParameterModel> parameters)
    {
        var loadsModules = decision.Kind == ContainerKind.Modules ||
            (decision.Kind == ContainerKind.Bootstrap && IsServiceCollection(decision.Attribute) && ModuleDiscovery.HasEnvironments(compilation));
        if (!loadsModules)
        {
            return null;
        }

        const string Flags = "global::System.Reflection.BindingFlags";
        var flags = Flags + ".Public | " + Flags + "." + (method.IsStatic ? "Static" : "Instance") + " | " + Flags + ".DeclaredOnly";
        if (method.IsGenericMethod)
        {
            // GetMethod cannot match the declared parameter types of a generic method by closed types, so the
            // lookup gives the generic method definition, which has the same attributes. A parameter whose
            // declared type uses a type parameter matches any open type.
            var declared = method.ConstructedFrom.Parameters;
            var matches = string.Concat(declared.Select((parameter, i) =>
                " && candidate.GetParameters()[" + i + "].ParameterType" +
                (HasTypeParameter(parameter.Type) ? ".ContainsGenericParameters" : " == typeof(" + parameters[i].Type + ")")));
            return "global::System.Linq.Enumerable.First(typeof(" + names.Write(method.ContainingType) + ").GetMethods(" + flags + "), " +
                "static candidate => candidate.Name == " + Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(method.Name, quote: true) +
                " && candidate.IsGenericMethodDefinition && candidate.GetGenericArguments().Length == " + method.TypeArguments.Length +
                " && candidate.GetParameters().Length == " + parameters.Count + matches + ")";
        }

        var types = parameters.Count == 0
            ? "global::System.Type.EmptyTypes"
            : "new global::System.Type[] { " + string.Join(", ", parameters.Select(parameter => "typeof(" + parameter.Type + ")")) + " }";
        return "typeof(" + names.Write(method.ContainingType) + ").GetMethod(" +
            Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(method.Name, quote: true) + ", " + flags + ", " + types + ")!";
    }

    private static AttributeData? FindContainer(IEnumerable<AttributeData> attributes) =>
        attributes.LastOrDefault(attribute => Bootstrap(attribute.AttributeClass) is not null);

    private static ITypeSymbol? Bootstrap(INamedTypeSymbol? attribute) => TypeArgument(attribute, KnownTypes.ContainerAttribute);

    /// <summary>
    /// The global type name of the <c>ITestNameFormatter</c> from the narrowest <c>[NameFormatter&lt;T&gt;]</c>:
    /// the method's, then the class's, then the assembly's. <c>DefaultNameFormatter</c> when none applies.
    /// </summary>
    public static string NameFormatter(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation, TypeNames names)
    {
        var formatter = Formatter(method.GetAttributes()) ?? Formatter(ClassAttributes(testClass)) ?? Formatter(compilation.Assembly.GetAttributes());
        return formatter is null ? KnownTypes.DefaultNameFormatter : names.Write(formatter);

        static ITypeSymbol? Formatter(IEnumerable<AttributeData> attributes) =>
            attributes.Select(attribute => TypeArgument(attribute.AttributeClass, KnownTypes.NameFormatterAttribute)).LastOrDefault(type => type is not null);
    }

    /// <summary>The <c>T</c> of <paramref name="attribute"/> when it is, or derives from, <c>{genericName}&lt;T&gt;</c>.</summary>
    public static ITypeSymbol? TypeArgument(INamedTypeSymbol? attribute, string genericName)
    {
        for (var type = attribute; type is not null; type = type.BaseType)
        {
            if (type is { IsGenericType: true, TypeArguments.Length: 1 } && type.ConstructedFrom.ToDisplayString() == genericName + "<T>")
            {
                return type.TypeArguments[0];
            }
        }

        return null;
    }

    public static bool CanBox(ITypeSymbol type) =>
        type is not (IPointerTypeSymbol or IFunctionPointerTypeSymbol) && !type.IsRefLikeType && type.SpecialType != SpecialType.System_Void;

    /// <summary>
    /// The test ID of <paramref name="method"/> in the class that declares it.
    /// </summary>
    public static string Uid(IMethodSymbol method) => Uid(method, method.ContainingType);

    /// <summary>
    /// The test ID: the class the test runs on, the method name, the type arguments of a generic method, and the
    /// parameter types as declared, written with framework type names and each type parameter by its name. It does
    /// not depend on the display name, on the source position, or on the class that declares the method.
    /// </summary>
    public static string Uid(IMethodSymbol method, INamedTypeSymbol testClass)
    {
        var text = new StringBuilder();
        AppendTypeName(text, testClass);
        text.Append('.').Append(method.Name);
        if (method.IsGenericMethod)
        {
            text.Append('<');
            for (var i = 0; i < method.TypeArguments.Length; i++)
            {
                if (i > 0)
                {
                    text.Append(',');
                }

                AppendTypeName(text, method.TypeArguments[i]);
            }

            text.Append('>');
        }

        text.Append('(');
        var declared = method.OriginalDefinition.Parameters;
        for (var i = 0; i < declared.Length; i++)
        {
            if (i > 0)
            {
                text.Append(',');
            }

            AppendTypeName(text, declared[i].Type);
        }

        return text.Append(')').ToString();
    }

    /// <summary>
    /// A type as a display name writes it: its name without its namespace, in C# form, such as <c>Int32</c>,
    /// <c>List&lt;Int32&gt;</c> or <c>String[]</c>.
    /// </summary>
    public static string DisplayTypeName(ITypeSymbol type) =>
        type switch
        {
            IArrayTypeSymbol array => DisplayTypeName(array.ElementType) + "[" + new string(',', array.Rank - 1) + "]",
            INamedTypeSymbol { TypeArguments.Length: > 0 } named =>
                (named.TupleUnderlyingType ?? named).Name + "<" + string.Join(", ", (named.TupleUnderlyingType ?? named).TypeArguments.Select(DisplayTypeName)) + ">",
            _ => type.Name.Length > 0 ? type.Name : type.ToDisplayString(),
        };

    /// <summary>A type written as the test ID writes it, such as <c>System.Collections.Generic.List&lt;System.Int32&gt;</c>.</summary>
    public static string TypeName(ITypeSymbol type)
    {
        var text = new StringBuilder();
        AppendTypeName(text, type);
        return text.ToString();
    }

    /// <summary>
    /// The registrations of <paramref name="method"/> on <paramref name="type"/>: one for a method that is not
    /// generic, and for a generic method one for each closed form that its rows give it, in the order of each
    /// form's first row. Each comes with the closed method it registers.
    /// </summary>
    public static (IMethodSymbol Method, TestEntry Entry)[] BuildAll(IMethodSymbol method, INamedTypeSymbol type, Compilation compilation)
    {
        var rows = RowReader.Read(method, type, compilation);
        if (!method.IsGenericMethod)
        {
            return [(method, Build(method, type, compilation, rows))];
        }

        return rows
            .Where(row => row.Closed is not null)
            .GroupBy(row => row.Closed!, SymbolEqualityComparer.Default)
            .Select(form => ((IMethodSymbol)form.Key!, Build((IMethodSymbol)form.Key!, type, compilation, form.ToList())))
            .ToArray();
    }

    /// <summary>
    /// The registration of <paramref name="method"/> on <paramref name="type"/>, the class the test runs on: the
    /// class that declares the method, or a concrete class that inherits it. A method from another assembly has
    /// no source location, so the test takes the location of <paramref name="type"/>. A generic method is one
    /// closed form, with <paramref name="rows"/> the rows that close it so.
    /// </summary>
    private static TestEntry Build(IMethodSymbol method, INamedTypeSymbol type, Compilation compilation, IReadOnlyList<RowResult> rows)
    {
        var names = new TypeNames(compilation);
        var parameters = method.Parameters.Select(parameter => Parameter(parameter, compilation, names)).ToArray();
        var location = method.Locations.FirstOrDefault(candidate => candidate.IsInSource) ?? type.Locations.FirstOrDefault(candidate => candidate.IsInSource);
        var span = location?.GetLineSpan();
        var classRows = RowReader.ReadClass(type, compilation);
        var sources = RowSourceReader.Read(method, compilation, names);
        var invalidData = InvalidDataReader.Read(method, compilation, names);
        var nameFormatter = NameFormatter(method, type, compilation, names);

        // The class model is shared by every test of the class, so a static test gives it the constructor too.
        var classConstructor = type.IsStatic ? null : Constructor(type, compilation);
        var testClass = new TestClassModel(
            MetadataName(type),
            type.GetTypeDefinition(),
            type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString(),
            NestedName(type, '+'),
            classConstructor is not null,
            classConstructor?.Parameters.Select(parameter => Parameter(parameter, compilation, names)).ToArray() ?? [],
            AttributeMaterializer.Materialize(ClassAttributes(type).Where(attribute => !RowReader.IsRow(attribute)).ToImmutableArray(), compilation, ConstructsUnresolved(type, compilation)),
            classRows.Count > 0,
            classRows.Where(row => row.Row is not null).Select(row => row.Row!).ToArray(),
            ClassStateDiscovery.Read(type, compilation));

        var fromSyntax = ConstructsUnresolved(method, type, compilation);
        var wiring = Wiring(method, type, compilation);
        var takesNoContainer = wiring != ContainerDecision.None && TakesNothingFromContainer(method, type, compilation);
        var decision = takesNoContainer ? ContainerDecision.None : wiring;
        var container = Binding(decision, names, compilation);
        var lookup = MethodLookup(method, decision, compilation, names, parameters);

        var testMethod = new TestMethodModel(
            method.Name,
            Uid(method, type),
            span?.Path ?? "",
            (span?.StartLinePosition.Line ?? -1) + 1,
            method.IsStatic,
            Return(method),
            method.ReturnsVoid ? "System.Void" : TypeName(method.ReturnType),
            parameters,
            AttributeMaterializer.Materialize(method.GetAttributes().Where(attribute => !RowReader.IsRow(attribute)).ToImmutableArray(), compilation, fromSyntax),
            rows.Count > 0,
            rows.Where(row => row.Row is not null).Select(row => row.Row!).ToArray(),
            nameFormatter,
            Schedule(method, type, compilation),
            sources.Count > 0,
            sources.Where(source => source.Source is not null).Select(source => source.Source!).ToArray(),
            method.GetAttributes().Any(RowSourceReader.IsDataSource),
            Traits(method, type),
            container,
            takesNoContainer,
            lookup,
            names.Aliases,
            SkipConditionReader.Read(method, type, compilation).Select(result => result.Use).ToArray(),
            method.GetAttributes().Concat(ClassAttributes(type))
                .Any(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.ExplicitAttribute),
            TimeLimit(method, type, compilation),
            Attempts(method, type, compilation),
            Leases(method, type, compilation, names),
            method.TypeArguments.Select(names.Write).ToArray(),
            method.TypeArguments.Select(DisplayTypeName).ToArray(),
            SymbolEqualityComparer.Default.Equals(method.ContainingType, type) ? null : method.ContainingType.GetTypeDefinition(),
            OwnProcess(method, type),
            (AllowNoChecks(method, type, compilation) ?? CheckLibraries.Referenced(compilation)) || CheckLibraries.ChecksOnlyWhereNotCounted(method, compilation),
            invalidData is not null,
            invalidData?.Source);

        return new TestEntry(testClass, testMethod, fromSyntax);
    }

    private static ReturnKind Return(IMethodSymbol method) =>
        method.ReturnsVoid ? ReturnKind.Void : method.ReturnType.OriginalDefinition.ToDisplayString() switch
        {
            "System.Threading.Tasks.Task" => ReturnKind.Task,
            "System.Threading.Tasks.Task<TResult>" => ReturnKind.TaskOfT,
            "System.Threading.Tasks.ValueTask" => ReturnKind.ValueTask,
            "System.Threading.Tasks.ValueTask<TResult>" => ReturnKind.ValueTaskOfT,
            _ => ReturnKind.Awaitable,
        };

    /// <summary>True when <c>[OwnProcess]</c> is on <paramref name="method"/>, on <paramref name="type"/> or on a base class that <paramref name="type"/> inherits it from.</summary>
    public static bool OwnProcess(IMethodSymbol method, INamedTypeSymbol type) =>
        method.GetAttributes().Concat(ClassAttributes(type))
            .Any(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.OwnProcessAttribute);

    /// <summary>
    /// The <c>Allow</c> of the nearest <c>[AllowNoChecks]</c> of <paramref name="method"/>: the method's, the class's,
    /// then the assembly's. Null when none applies.
    /// </summary>
    public static bool? AllowNoChecks(IMethodSymbol method, INamedTypeSymbol type, Compilation compilation)
    {
        var attribute = FindLast(method.GetAttributes(), KnownTypes.AllowNoChecksAttribute)
            ?? FindLast(ClassAttributes(type), KnownTypes.AllowNoChecksAttribute)
            ?? FindLast(compilation.Assembly.GetAttributes(), KnownTypes.AllowNoChecksAttribute);
        return attribute is null
            ? null
            : attribute.ConstructorArguments.Length != 1 || attribute.ConstructorArguments[0].Value is not false;
    }

    /// <summary>
    /// The schedule group of <paramref name="method"/> from the narrowest declaration: the method's, then the one
    /// that the class of an attribute on the method declares, then the class's, then the assembly's, with its
    /// <c>MaxParallel</c> and <c>Exclusive</c>. At each level a <c>[ScheduleGroup]</c> wins over a <c>[NotInParallel]</c>
    /// without keys. The <c>[RunAfter]</c> groups come from the class. The resource keys come from the
    /// <c>[NotInParallel]</c> keys of the assembly, then the <c>[Resource]</c> and <c>[NotInParallel]</c> keys of the class
    /// and the method, widest first. With <c>[assembly: RunClassTestsOneAtATime]</c>, a test whose method, attribute
    /// classes and class declare no group also holds the key of its class, before the others.
    /// </summary>
    public static ScheduleModel Schedule(IMethodSymbol method, INamedTypeSymbol type, Compilation compilation)
    {
        var classAttributes = ClassAttributes(type);
        var methodAttributes = method.GetAttributes();
        var assemblyAttributes = compilation.Assembly.GetAttributes();
        var narrow = DeclaredGroup(methodAttributes)
            ?? CarriedScheduleGroup(methodAttributes)
            ?? DeclaredGroup(classAttributes);
        var group = narrow ?? DeclaredGroup(assemblyAttributes);
        var name = group?.Name;
        var byClass = narrow is null && assemblyAttributes
            .Any(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.RunClassTestsOneAtATimeAttribute);
        var resources = ResourceKeys(assemblyAttributes.Concat(classAttributes).Concat(methodAttributes));
        var classKey = ClassKeyPrefix + type.ToDisplayString();

        return new ScheduleModel(
            name ?? ScheduleModel.DefaultGroup,
            name is null ? 0 : group!.Value.MaxParallel,
            name is not null && group!.Value.Exclusive,
            Strings(classAttributes, KnownTypes.RunAfterAttribute),
            byClass ? [classKey, .. resources.Where(key => key != classKey)] : resources);
    }

    /// <summary>A schedule group as one level declares it. <see cref="Name"/> is null when the declaration names no group.</summary>
    private readonly record struct GroupDeclaration(string? Name, int MaxParallel, bool Exclusive);

    /// <summary>The group that <c>[NotInParallel]</c> without keys stands for.</summary>
    private static readonly GroupDeclaration NotInParallelGroup = new(ScheduleModel.NotInParallelGroup, 1, true);

    /// <summary>
    /// The group that one level of <paramref name="attributes"/> declares: its last <c>[ScheduleGroup]</c>, or else
    /// <see cref="NotInParallelGroup"/> for a <c>[NotInParallel]</c> without keys.
    /// </summary>
    private static GroupDeclaration? DeclaredGroup(ImmutableArray<AttributeData> attributes)
    {
        if (FindLast(attributes, KnownTypes.ScheduleGroupAttribute) is { } group)
        {
            return new GroupDeclaration(
                StringArgument(group),
                group.NamedArguments.FirstOrDefault(pair => pair.Key == "MaxParallel").Value.Value is int limit ? limit : 0,
                group.NamedArguments.FirstOrDefault(pair => pair.Key == "Exclusive").Value.Value is true);
        }

        return FindLast(attributes, KnownTypes.NotInParallelAttribute) is { } notInParallel && IsKeyless(notInParallel) ? NotInParallelGroup : null;
    }

    /// <summary>True when a <c>[NotInParallel]</c> passes no keys, so it stands for a group.</summary>
    private static bool IsKeyless(AttributeData notInParallel) =>
        notInParallel.ConstructorArguments.Length != 1 ||
        notInParallel.ConstructorArguments[0] is not { Kind: TypedConstantKind.Array, IsNull: false } keys ||
        keys.Values.IsEmpty;

    /// <summary>
    /// The <c>[Resource]</c> keys and the <c>[NotInParallel]</c> keys of <paramref name="attributes"/>, in order, without
    /// empty keys or repeats.
    /// </summary>
    private static string[] ResourceKeys(IEnumerable<AttributeData> attributes) =>
        attributes
            .SelectMany(ResourceKeys)
            .OfType<string>()
            .Where(key => key.Length > 0)
            .Distinct(System.StringComparer.Ordinal)
            .ToArray();

    private static IEnumerable<string?> ResourceKeys(AttributeData attribute)
    {
        switch (attribute.AttributeClass?.ToDisplayString())
        {
            case KnownTypes.ResourceAttribute:
                return [StringArgument(attribute)];
            case KnownTypes.NotInParallelAttribute when !IsKeyless(attribute):
                return attribute.ConstructorArguments[0].Values.Select(key => key.Value as string);
            default:
                return [];
        }
    }

    /// <summary>
    /// The group declared on the class of the last of <paramref name="attributes"/> whose class declares one, such as
    /// <c>BenchmarkTestAttribute&lt;T&gt;</c>, read as <see cref="DeclaredGroup"/> reads a level. A generic attribute is
    /// read from its definition, and a base class of the attribute class is not read.
    /// </summary>
    private static GroupDeclaration? CarriedScheduleGroup(ImmutableArray<AttributeData> attributes)
    {
        for (var index = attributes.Length - 1; index >= 0; index--)
        {
            if (attributes[index].AttributeClass?.OriginalDefinition is { } attributeClass &&
                DeclaredGroup(attributeClass.GetAttributes()) is { } group)
            {
                return group;
            }
        }

        return null;
    }

    /// <summary>
    /// The narrowest <c>[TimeLimit]</c> of <paramref name="method"/>: the method's, the class's, then the
    /// assembly's. Null when none applies, when the narrowest is 0, or when it is negative, which VGT0014 reports.
    /// </summary>
    public static TimeLimitModel? TimeLimit(IMethodSymbol method, INamedTypeSymbol type, Compilation compilation)
    {
        var (attribute, source) =
            FindLast(method.GetAttributes(), KnownTypes.TimeLimitAttribute) is { } onMethod ? (onMethod, method.ContainingType.ToDisplayString() + "." + method.Name)
            : FindLast(ClassAttributes(type), KnownTypes.TimeLimitAttribute) is { } onClass ? (onClass, Owner(onClass, type).ToDisplayString())
            : (FindLast(compilation.Assembly.GetAttributes(), KnownTypes.TimeLimitAttribute), "the assembly " + compilation.AssemblyName);
        return attribute is not null && IntArgument(attribute) is > 0 and var milliseconds
            ? new TimeLimitModel(milliseconds, source)
            : null;
    }

    /// <summary>
    /// The narrowest <c>[Retry]</c> or <c>[Repeat]</c> of <paramref name="method"/>: the method's, the class's,
    /// then the assembly's. The two count as one setting, so a method's <c>[Repeat]</c> beats its class's
    /// <c>[Retry]</c>. Null when none applies, when the narrowest gives one attempt, or when it is not valid,
    /// which VGT0015 reports.
    /// </summary>
    public static AttemptsModel? Attempts(IMethodSymbol method, INamedTypeSymbol type, Compilation compilation)
    {
        var attribute = FindLastAttempt(method.GetAttributes())
            ?? FindLastAttempt(ClassAttributes(type))
            ?? FindLastAttempt(compilation.Assembly.GetAttributes());
        if (attribute is null || IntArgument(attribute) is not { } count)
        {
            return null;
        }

        if (attribute.AttributeClass!.ToDisplayString() == KnownTypes.RepeatAttribute)
        {
            return count > 1 ? new AttemptsModel(0, 0, count) : null;
        }

        return count > 0 && RetryDelay(attribute) is >= 0 and var delay ? new AttemptsModel(count, delay, 0) : null;
    }

    /// <summary>The <c>Delay</c> of a <c>[Retry]</c>, or 0 when it is not set.</summary>
    public static int RetryDelay(AttributeData attribute) =>
        attribute.NamedArguments.FirstOrDefault(pair => pair.Key == "Delay").Value.Value is int delay ? delay : 0;

    /// <summary>The <c>[Retry]</c> and <c>[Repeat]</c> attributes in <paramref name="attributes"/>, in order.</summary>
    public static IEnumerable<AttributeData> AttemptAttributes(IEnumerable<AttributeData> attributes) =>
        attributes.Where(attribute => attribute.AttributeClass?.ToDisplayString() is KnownTypes.RetryAttribute or KnownTypes.RepeatAttribute);

    /// <summary>The count of a <c>[Retry]</c> or <c>[Repeat]</c>, or null when it has no constant count.</summary>
    public static int? AttemptCount(AttributeData attribute) => IntArgument(attribute);

    private static AttributeData? FindLastAttempt(IEnumerable<AttributeData> attributes) => AttemptAttributes(attributes).LastOrDefault();

    /// <summary>The single <c>int</c> constructor argument of <paramref name="attribute"/>, or null.</summary>
    private static int? IntArgument(AttributeData attribute) =>
        attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is int milliseconds ? milliseconds : null;

    /// <summary>The <c>[TimeLimit]</c> attributes whose value is negative, on a method, a class or the assembly.</summary>
    public static IEnumerable<AttributeData> NegativeTimeLimits(IEnumerable<AttributeData> attributes) =>
        attributes.Where(attribute =>
            attribute.AttributeClass?.ToDisplayString() == KnownTypes.TimeLimitAttribute &&
            IntArgument(attribute) < 0);

    /// <summary>The start of the resource key that <c>[assembly: RunClassTestsOneAtATime]</c> gives each test.</summary>
    private const string ClassKeyPrefix = "class:";

    /// <summary>The class in the base chain of <paramref name="type"/> whose own attributes hold <paramref name="attribute"/>.</summary>
    private static INamedTypeSymbol Owner(AttributeData attribute, INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetAttributes().Contains(attribute))
            {
                return current;
            }
        }

        return type;
    }

    /// <summary>The number of base class steps from <paramref name="type"/> to <paramref name="owner"/>: 0 for the type itself.</summary>
    private static int Depth(INamedTypeSymbol owner, INamedTypeSymbol type)
    {
        var depth = 0;
        for (var current = type; current is not null && !SymbolEqualityComparer.Default.Equals(current, owner); current = current.BaseType)
        {
            depth++;
        }

        return depth;
    }

    /// <summary>
    /// The <c>[Trait]</c> names and values of the class and the method, class first, without repeats. A
    /// <c>[Category(name)]</c> is the trait <c>Category=name</c>.
    /// </summary>
    private static TraitModel[] Traits(IMethodSymbol method, INamedTypeSymbol type) =>
        ClassAttributes(type).Concat(method.GetAttributes())
            .Select(attribute => (attribute.AttributeClass?.ToDisplayString(), attribute.ConstructorArguments) switch
            {
                (KnownTypes.TraitAttribute, { Length: 2 } arguments) => (Name: arguments[0].Value as string, Value: arguments[1].Value as string),
                (KnownTypes.CategoryAttribute, { Length: 1 } arguments) => (Name: "Category", Value: arguments[0].Value as string),
                _ => (Name: null, Value: null),
            })
            .Where(trait => trait.Name is { Length: > 0 } && trait.Value is not null)
            .Select(trait => new TraitModel(trait.Name!, trait.Value!))
            .Distinct()
            .ToArray();

    /// <summary>The <c>[RunAfter]</c> class attributes of the tests that run on <paramref name="type"/>, with their group names.</summary>
    public static IEnumerable<(AttributeData Attribute, string Group)> RunAfter(INamedTypeSymbol type) =>
        ClassAttributes(type)
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.RunAfterAttribute)
            .Select(attribute => (attribute, StringArgument(attribute)!))
            .Where(pair => pair.Item2 is not null);

    /// <summary>Each <c>[assembly: Pool&lt;T&gt;]</c> with its <c>T</c> and its <c>Size</c>, which is 1 when it is not set.</summary>
    public static IEnumerable<(AttributeData Attribute, ITypeSymbol Type, int Size)> Pools(Compilation compilation) =>
        compilation.Assembly.GetAttributes()
            .Where(attribute => attribute.AttributeClass is { TypeArguments.Length: 1 } type && type.OriginalDefinition.ToDisplayString() == KnownTypes.PoolAttribute)
            .Select(attribute => (attribute, attribute.AttributeClass!.TypeArguments[0], NamedInt(attribute, "Size") ?? 1));

    /// <summary>Each <c>[Lease&lt;T&gt;]</c> in <paramref name="attributes"/> with its <c>T</c> and its <c>Count</c>, which is 1 when it is not set.</summary>
    public static IEnumerable<(AttributeData Attribute, ITypeSymbol Type, int Count)> LeaseAttributes(IEnumerable<AttributeData> attributes) =>
        attributes
            .Where(attribute => attribute.AttributeClass is { TypeArguments.Length: 1 } type && type.OriginalDefinition.ToDisplayString() == KnownTypes.LeaseAttribute)
            .Select(attribute => (attribute, attribute.AttributeClass!.TypeArguments[0], NamedInt(attribute, "Count") ?? 1));

    /// <summary>
    /// The pools that each test of <paramref name="method"/> leases from: each <c>[Lease&lt;T&gt;]</c> of the
    /// method, then each of the class and its bases, narrowest class first, for a <c>T</c> that a narrower one does not name, then a lease of 1 for each
    /// parameter of the method or the constructor whose type has a <c>[Pool&lt;T&gt;]</c> and no lease yet.
    /// A <c>T</c> that the registration cannot name is left out, and VGT0017 reports it.
    /// </summary>
    public static LeaseModel[] Leases(IMethodSymbol method, INamedTypeSymbol testClass, Compilation compilation, TypeNames names)
    {
        var leases = new List<(ITypeSymbol Type, int Count)>();
        var classLeases = LeaseAttributes(ClassAttributes(testClass)).OrderBy(lease => Depth(Owner(lease.Attribute, testClass), testClass));
        foreach (var (_, type, count) in LeaseAttributes(method.GetAttributes()).Concat(classLeases))
        {
            if (!leases.Any(lease => SymbolEqualityComparer.Default.Equals(lease.Type, type)))
            {
                leases.Add((type, count));
            }
        }

        var pooled = Pools(compilation).Select(pool => pool.Type).ToList();
        var parameters = method.Parameters.Concat(Constructor(method, testClass, compilation)?.Parameters ?? []);
        foreach (var parameter in parameters)
        {
            if (pooled.Any(type => SymbolEqualityComparer.Default.Equals(type, parameter.Type)) &&
                !leases.Any(lease => SymbolEqualityComparer.Default.Equals(lease.Type, parameter.Type)))
            {
                leases.Add((parameter.Type, 1));
            }
        }

        return leases
            .Where(lease => lease.Type.TypeKind != TypeKind.Error && compilation.IsSymbolAccessibleWithin(lease.Type, compilation.Assembly))
            .Select(lease => new LeaseModel(names.Write(lease.Type), lease.Count))
            .ToArray();
    }

    private static int? NamedInt(AttributeData attribute, string name) =>
        attribute.NamedArguments.FirstOrDefault(pair => pair.Key == name).Value.Value is int value ? value : null;

    private static AttributeData? FindLast(IEnumerable<AttributeData> attributes, string name) =>
        attributes.LastOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == name);

    private static string? StringArgument(AttributeData attribute) =>
        attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is string { Length: > 0 } value ? value : null;

    private static string[] Strings(IEnumerable<AttributeData> attributes, string name) =>
        attributes
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == name)
            .Select(StringArgument)
            .OfType<string>()
            .Distinct(System.StringComparer.Ordinal)
            .ToArray();

    /// <summary>A name for the registration file that no other class shares.</summary>
    private static string MetadataName(INamedTypeSymbol type)
    {
        var name = NestedName(type, '+');
        return type.ContainingNamespace.IsGlobalNamespace ? name : type.ContainingNamespace.ToDisplayString() + "." + name;
    }

    private static string NestedName(INamedTypeSymbol type, char separator) =>
        type.ContainingType is { } outer ? NestedName(outer, separator) + separator + type.Name : type.Name;

    private static ParameterModel Parameter(IParameterSymbol parameter, Compilation compilation, TypeNames names)
    {
        var serviceKey = parameter.GetAttributes()
            .FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.FromKeyedServicesAttribute && attribute.ConstructorArguments.Length == 1)
            is { } keyed
            ? AttributeMaterializer.Write(keyed.ConstructorArguments[0], compilation)
            : null;

        var defaultValue = AttributeMaterializer.WriteDefault(parameter, names);
        var fake = FakeService(parameter) is { } service
            ? new FakeModel(names.Write(service), WhyNotFake(parameter, service, compilation) is { } why
                ? $"VGT0016: The runner cannot create the [Fake<{service.Name}>] parameter '{parameter.Name}', because {why}."
                : null)
            : null;
        var generateKey = parameter.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.GenerateAttribute)
            ? (parameter.ContainingSymbol.GetDocumentationCommentId() ?? parameter.ContainingSymbol.ToDisplayString()) + "#" + parameter.Name
            : null;
        return new ParameterModel(
            parameter.Name,
            names.Write(parameter.Type),
            TypeName(parameter.Type),
            IsMock(parameter) && fake is null,
            serviceKey,
            defaultValue,
            AttributeMaterializer.Materialize(parameter.GetAttributes().Where(attribute => !RowReader.IsValues(attribute)).ToImmutableArray(), compilation),
            IsUnresolved(parameter.Type) ? Scope(parameter) : null,
            serviceKey is null && defaultValue is null && !IsMock(parameter) && fake is null && generateKey is null && !IsBuiltIn(parameter) ? Construct(parameter.Type, compilation, names) : null,
            fake,
            generateKey);
    }

    /// <summary>
    /// The class the runner constructs for a parameter of <paramref name="type"/> that no other source supplies:
    /// a concrete class outside the <c>System</c> and <c>Microsoft</c> namespaces, with an accessible constructor
    /// and no required member that the constructor leaves unset. Null for any other type.
    /// </summary>
    private static ConstructModel? Construct(ITypeSymbol type, Compilation compilation, TypeNames names)
    {
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false, IsStatic: false } named ||
            IsUnresolved(named) ||
            HasTypeParameter(named) ||
            IsFrameworkNamespace(named.ContainingNamespace) ||
            Constructor(named, compilation) is not { } constructor ||
            constructor.Parameters.Any(parameter => IsUnresolved(parameter.Type) || HasTypeParameter(parameter.Type)) ||
            (HasRequiredMembers(named) && !constructor.GetAttributes().Any(attribute =>
                attribute.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute")))
        {
            return null;
        }

        var dependencies = constructor.Parameters.Select(parameter => new ParameterModel(
            parameter.Name,
            names.Write(parameter.Type),
            TypeName(parameter.Type),
            false,
            parameter.GetAttributes()
                .FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == KnownTypes.FromKeyedServicesAttribute && attribute.ConstructorArguments.Length == 1)
                is { } keyed
                ? AttributeMaterializer.Write(keyed.ConstructorArguments[0], compilation)
                : null,
            AttributeMaterializer.WriteDefault(parameter, names),
            [])).ToArray();

        return new ConstructModel(names.Write(named), dependencies);
    }

    private static bool HasTypeParameter(ITypeSymbol type) =>
        type switch
        {
            ITypeParameterSymbol => true,
            IArrayTypeSymbol array => HasTypeParameter(array.ElementType),
            INamedTypeSymbol named => named.TypeArguments.Any(HasTypeParameter) || (named.ContainingType is { } outer && HasTypeParameter(outer)),
            _ => false,
        };

    private static bool IsFrameworkNamespace(INamespaceSymbol? ns)
    {
        while (ns is { ContainingNamespace.IsGlobalNamespace: false })
        {
            ns = ns.ContainingNamespace;
        }

        return ns is { Name: "System" or "Microsoft" };
    }

    private static bool HasRequiredMembers(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers().Any(member => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true }))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when <paramref name="type"/> or a type in it, such as a type argument, cannot be resolved.
    /// A type that another generator writes is one, because a generator does not see the others' output.
    /// </summary>
    public static bool IsUnresolved(ITypeSymbol type) =>
        type switch
        {
            { TypeKind: TypeKind.Error } => true,
            IArrayTypeSymbol array => IsUnresolved(array.ElementType),
            IPointerTypeSymbol pointer => IsUnresolved(pointer.PointedAtType),
            INamedTypeSymbol named => named.TypeArguments.Any(IsUnresolved) || (named.ContainingType is { } outer && IsUnresolved(outer)),
            _ => false,
        };

    /// <summary>The directives and namespace declarations around the declaration of <paramref name="parameter"/>, or null when it has no syntax.</summary>
    private static ScopeModel? Scope(IParameterSymbol parameter)
    {
        if (parameter.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not { } node ||
            node.SyntaxTree.GetRoot() is not CompilationUnitSyntax unit)
        {
            return null;
        }

        var namespaces = node.Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .Reverse()
            .Select(declaration => new NamespaceScopeModel(
                declaration.Name.ToString(),
                declaration.Externs.Select(directive => directive.ToString()).Concat(declaration.Usings.Select(directive => directive.ToString())).ToArray()))
            .ToArray();

        return new ScopeModel(
            node.SyntaxTree.FilePath,
            unit.Externs.Select(directive => directive.Identifier.ValueText).ToArray(),
            unit.Usings.Where(directive => directive.GlobalKeyword.IsKind(SyntaxKind.None)).Select(directive => directive.ToString()).ToArray(),
            namespaces);
    }

    private static bool IsAwaitable(ITypeSymbol type) =>
        type is INamedTypeSymbol { ContainingNamespace: { Name: "Tasks", ContainingNamespace: { Name: "Threading", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } } } named &&
        named.Name is "Task" or "ValueTask" && named.TypeArguments.Length <= 1;

    /// <summary>
    /// Marks the start of a type in a test ID or type name that the compilation cannot resolve. The text up
    /// to <see cref="UnresolvedEnd"/> is the type as C#, and the registration writes its name with
    /// <c>TestRuntime.TypeName(typeof(...))</c>, so the ID is the one the analyzer computes once the type resolves.
    /// </summary>
    public const char UnresolvedStart = '\u0001';

    public const char UnresolvedEnd = '\u0002';

    private static void AppendTypeName(StringBuilder text, ITypeSymbol type)
    {
        switch (type)
        {
            case { TypeKind: TypeKind.Error }:
                text.Append(UnresolvedStart).Append(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).Append(UnresolvedEnd);
                return;
            case IArrayTypeSymbol array:
                AppendTypeName(text, array.ElementType);
                text.Append('[').Append(',', array.Rank - 1).Append(']');
                return;
            case IPointerTypeSymbol pointer:
                AppendTypeName(text, pointer.PointedAtType);
                text.Append('*');
                return;
            case IDynamicTypeSymbol:
                text.Append("System.Object");
                return;
            case INamedTypeSymbol named:
                named = named.TupleUnderlyingType ?? named;
                if (named.ContainingType is { } outer)
                {
                    AppendTypeName(text, outer);
                    text.Append('.');
                }
                else if (!named.ContainingNamespace.IsGlobalNamespace)
                {
                    text.Append(named.ContainingNamespace.ToDisplayString()).Append('.');
                }

                text.Append(named.Name);
                IReadOnlyList<ITypeSymbol> arguments = named.TypeArguments;
                if (arguments.Count > 0)
                {
                    text.Append('<');
                    for (var i = 0; i < arguments.Count; i++)
                    {
                        if (i > 0)
                        {
                            text.Append(',');
                        }

                        AppendTypeName(text, arguments[i]);
                    }

                    text.Append('>');
                }

                return;
            default:
                text.Append(type.ToDisplayString());
                return;
        }
    }
}
