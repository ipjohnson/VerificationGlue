using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using VerificationGlue.Data;

namespace VerificationGlue.Tests;

/// <summary>Helpers that generated test registrations call.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class TestRuntime
{
    private const string BuiltIns = "built-in values (CancellationToken, TestContext, ITestOutput)";

    /// <summary>
    /// The value of the test method's parameter at <paramref name="position"/>. A second call in the same test returns
    /// the value the first call resolved, so a body the runner calls more than once resolves and boxes nothing again.
    /// </summary>
    /// <param name="context">The running test.</param>
    /// <param name="position">The zero-based position.</param>
    public static object? Argument(TestContext context, int position)
    {
        var parameter = context.Parameters[position];
        return context.TryGetValue(parameter, out var value) ? value : Supplied(context, parameter);
    }

    /// <summary>The value of the test class constructor's parameter at <paramref name="position"/>.</summary>
    /// <param name="context">The running test.</param>
    /// <param name="position">The zero-based position.</param>
    public static object? ConstructorArgument(TestContext context, int position) => Supplied(context, context.ConstructorParameters[position]);

    private static object? Supplied(TestContext context, TestParameter parameter)
    {
        var value = Resolve(context, parameter);
        context.SetValue(parameter, value);
        return value;
    }

    /// <summary>
    /// The value of a skip condition's parameter that is not a built-in value, from the test's container, or its
    /// default value when the container has none. The generated invoker of a condition calls it.
    /// </summary>
    /// <param name="context">The running test.</param>
    /// <param name="condition">The condition type, as the failure names it.</param>
    /// <param name="name">The parameter name.</param>
    /// <param name="type">The parameter type.</param>
    /// <param name="typeName">The parameter type, as the failure names it.</param>
    /// <param name="serviceKey">The key from <c>[FromKeyedServices]</c>, or null.</param>
    /// <param name="hasDefaultValue">True when the parameter has a default value.</param>
    /// <param name="defaultValue">The default value.</param>
    public static object? SkipConditionArgument(
        TestContext context,
        string condition,
        string name,
        Type type,
        string typeName,
        object? serviceKey,
        bool hasDefaultValue,
        object? defaultValue)
    {
        ArgumentNullException.ThrowIfNull(context);
        var described = $"The skip condition '{condition}' takes the parameter '{name}' of type {typeName}";
        if (context.Container is not { } container)
        {
            return hasDefaultValue
                ? defaultValue
                : throw new InvalidOperationException($"{described} from the test's container, and the test has no container. Name one with [Container<T>] on the test, its class or the assembly.");
        }

        // A constructor parameter, so a container resolves it by its type and key, not by the test method's parameters.
        var parameter = new TestParameter(name, type, typeName, 0, true, static () => [], null, serviceKey, hasDefaultValue, defaultValue);
        bool resolved;
        object? value;
        try
        {
            resolved = container.TryResolve(parameter, out value);
        }
        catch (Exception failure) when (failure is not SkipException)
        {
            throw new InvalidOperationException($"{described}, and the container ({container.GetType().Name}) threw {failure.GetType().Name}: {failure.Message}", failure);
        }

        return resolved ? value
            : hasDefaultValue ? defaultValue
            : throw new InvalidOperationException($"{described}, and the test's container ({container.GetType().Name}) does not resolve it.");
    }

    /// <summary>
    /// Builds a container with <typeparamref name="T"/>. The generated registration calls it for a
    /// bootstrap that implements <see cref="ITestContainerBootstrap.BuildAsync"/> explicitly, and
    /// calls <c>T.BuildAsync</c> directly otherwise.
    /// </summary>
    /// <typeparam name="T">The bootstrap.</typeparam>
    /// <param name="context">The scope, its attributes and the overrides.</param>
    public static ValueTask<ITestContainer> BuildContainerAsync<T>(TestContainerContext context)
        where T : ITestContainerBootstrap =>
        T.BuildAsync(context);

    /// <summary>
    /// <paramref name="type"/> as test IDs write it, such as <c>System.Collections.Generic.List&lt;System.Int32&gt;</c>.
    /// The generated registration calls it for a parameter type that another generator writes, which the
    /// generator cannot name itself.
    /// </summary>
    /// <param name="type">The type.</param>
    public static string TypeName(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var text = new System.Text.StringBuilder();
        AppendTypeName(text, type);
        return text.ToString();
    }

    private static void AppendTypeName(System.Text.StringBuilder text, Type type)
    {
        if (type.IsArray)
        {
            AppendTypeName(text, type.GetElementType()!);
            text.Append('[').Append(',', type.GetArrayRank() - 1).Append(']');
            return;
        }

        if (type.IsGenericParameter)
        {
            text.Append(type.Name);
            return;
        }

        var arguments = type.IsGenericType ? type.GetGenericArguments() : Type.EmptyTypes;
        AppendNamed(text, type, arguments, arguments.Length);
    }

    /// <summary>
    /// A named type whose own type arguments end at <paramref name="end"/> in <paramref name="arguments"/>.
    /// A nested type's arguments start with those of the types around it, as reflection gives them.
    /// </summary>
    private static void AppendNamed(System.Text.StringBuilder text, Type type, Type[] arguments, int end)
    {
        var start = 0;
        if (type.DeclaringType is { } outer)
        {
            start = outer.IsGenericType ? outer.GetGenericArguments().Length : 0;
            AppendNamed(text, outer, arguments, start);
            text.Append('.');
        }
        else if (!string.IsNullOrEmpty(type.Namespace))
        {
            text.Append(type.Namespace).Append('.');
        }

        var name = type.Name;
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        text.Append(tick < 0 ? name : name.Substring(0, tick));
        if (end > start)
        {
            text.Append('<');
            for (var i = start; i < end; i++)
            {
                if (i > start)
                {
                    text.Append(',');
                }

                AppendTypeName(text, arguments[i]);
            }

            text.Append('>');
        }
    }

    /// <summary>The failure for a test class the runner cannot create.</summary>
    /// <param name="type">The test class.</param>
    public static InvalidOperationException NoConstructor(string type) =>
        new($"The runner cannot create {type}. A test class needs a public constructor without ref, out or in parameters, or the test method must be static.");

    /// <summary>
    /// Supplies a parameter from, in order: the data row, or the class row for a constructor parameter, the <c>[Mock]</c> or <c>[Fake&lt;TService&gt;]</c> instance or a provider
    /// attribute on the parameter, provider attributes of the method, the class and the assembly, the
    /// container, the built-in values, the generated constructor of the parameter's class, and the default value.
    /// </summary>
    internal static object? Resolve(TestContext context, TestParameter parameter)
    {
        var row = parameter.IsConstructorParameter ? context.Test.ClassArguments : context.Test.Arguments;
        if (parameter.Position < row.Count)
        {
            if (row[parameter.Position] is not IDeferredRowValue deferred)
            {
                return row[parameter.Position];
            }

            try
            {
                return deferred.Read();
            }
            catch (Exception failure) when (failure is not SkipException)
            {
                throw SourceThrew(parameter, "the row's case " + deferred, failure);
            }
        }

        var tried = new List<string>();
        if (context.TryGetOverride(parameter, out var instance))
        {
            return instance;
        }

        if (parameter.Generate is { } generate)
        {
            try
            {
                return generate(context, parameter);
            }
            catch (Exception failure) when (failure is not SkipException)
            {
                throw SourceThrew(parameter, "[Generate] on the parameter", failure);
            }
        }

        foreach (var attribute in parameter.Attributes)
        {
            if (attribute is ITestParameterProvider provider)
            {
                var run = provider as RunParameterAttribute;
                tried.Add(run?.Source ?? ShortName(provider.GetType()) + " on the parameter");
                if (TryProvide(provider, context, parameter, tried[^1], out var value))
                {
                    return value;
                }

                if (run is not null)
                {
                    tried[^1] = run.NotSet;
                }
            }
        }

        var attributes = context.Attributes;
        for (var i = attributes.Count - 1; i >= 0; i--)
        {
            if (attributes[i] is ITestParameterProvider provider)
            {
                tried.Add(ShortName(provider.GetType()));
                if (TryProvide(provider, context, parameter, tried[^1], out var value))
                {
                    return value;
                }
            }
        }

        if (context.Container is { } container)
        {
            tried.Add("the container (" + container.GetType().Name + ")");
            bool resolved;
            object? value;
            try
            {
                resolved = container.TryResolve(parameter, out value);
            }
            catch (Exception failure) when (failure is not SkipException)
            {
                throw SourceThrew(parameter, tried[^1], failure);
            }

            if (resolved)
            {
                return value;
            }
        }
        else
        {
            tried.Add("the container (none, because no [Container<T>] applies)");
        }

        tried.Add(BuiltIns);
        if (parameter.Type == typeof(CancellationToken))
        {
            return context.CancellationToken;
        }

        if (parameter.Type == typeof(TestContext))
        {
            return context;
        }

        if (parameter.Type == typeof(ITestOutput))
        {
            return context.Output;
        }

        if (parameter.Construct is { } construct)
        {
            return Construct(context, parameter, construct);
        }

        if (parameter.HasDefaultValue)
        {
            return parameter.DefaultValue;
        }

        throw NoValue(parameter, tried);
    }

    /// <summary>
    /// The value of a constructor parameter of the class that the runner constructs for <paramref name="parameter"/>,
    /// from, in order: the test's overrides, which hold its <c>[Mock]</c> and <c>[Fake&lt;TService&gt;]</c> parameters, the container, the
    /// built-in values, and the default value. The generated factory of the class calls it.
    /// </summary>
    /// <param name="context">The running test.</param>
    /// <param name="parameter">The test parameter whose class the runner constructs.</param>
    /// <param name="name">The name of the constructor parameter.</param>
    /// <param name="type">The type of the constructor parameter.</param>
    /// <param name="typeName">The type of the constructor parameter, as the failure names it.</param>
    /// <param name="serviceKey">The key from <c>[FromKeyedServices]</c>, or null.</param>
    /// <param name="hasDefaultValue">True when the constructor parameter has a default value.</param>
    /// <param name="defaultValue">The default value.</param>
    public static object? Dependency(
        TestContext context,
        TestParameter parameter,
        string name,
        Type type,
        string typeName,
        object? serviceKey,
        bool hasDefaultValue,
        object? defaultValue)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parameter);
        var overrides = context.Scope.OverridesFromWidest();
        for (var i = overrides.Count - 1; i >= 0; i--)
        {
            if (overrides[i].ServiceType == type && Equals(overrides[i].Key, serviceKey))
            {
                return overrides[i].Instance;
            }
        }

        var tried = new List<string> { "the test's [Mock] parameters and overrides" };
        if (context.Container is { } container)
        {
            tried.Add("the container (" + container.GetType().Name + ")");
            var dependency = new TestParameter(name, type, typeName, 0, true, static () => [], null, serviceKey, hasDefaultValue, defaultValue);
            bool resolved;
            object? value;
            try
            {
                resolved = container.TryResolve(dependency, out value);
            }
            catch (Exception failure) when (failure is not SkipException)
            {
                throw new TestParameterException(
                    $"{Describe(parameter)} has no value. The runner constructs {parameter.TypeName}, and {tried[^1]} threw " +
                    $"{failure.GetType().Name} for its constructor parameter '{name}' of type {typeName}: {failure.Message}",
                    failure);
            }

            if (resolved)
            {
                return value;
            }
        }
        else
        {
            tried.Add("the container (none, because no [Container<T>] applies)");
        }

        tried.Add(BuiltIns);
        if (type == typeof(CancellationToken))
        {
            return context.CancellationToken;
        }

        if (type == typeof(TestContext))
        {
            return context;
        }

        if (type == typeof(ITestOutput))
        {
            return context.Output;
        }

        if (hasDefaultValue)
        {
            return defaultValue;
        }

        throw new TestParameterException(
            $"{Describe(parameter)} has no value. The runner constructs {parameter.TypeName}, and its constructor parameter '{name}' of type {typeName} has no value. " +
            $"The providers tried were: {string.Join(", ", tried)}. It has no default value. " +
            $"Add a [Mock] parameter of type {typeName} to the test, or register {typeName} in the test's container.");
    }

    /// <summary>
    /// Constructs the class of <paramref name="parameter"/>, or returns the instance it constructed for an
    /// earlier parameter of the same type in this test.
    /// </summary>
    private static object Construct(TestContext context, TestParameter parameter, Func<TestContext, TestParameter, object> construct)
    {
        if (context.FindConstructed(parameter.Type) is { } shared)
        {
            return shared;
        }

        object instance;
        try
        {
            instance = construct(context, parameter);
        }
        catch (Exception failure) when (failure is not SkipException and not TestParameterException)
        {
            throw SourceThrew(parameter, "the constructor of " + parameter.TypeName, failure);
        }

        context.Constructed.Add(instance);
        return instance;
    }

    /// <summary>
    /// The value of a <c>[Generate]</c> parameter, from the plan that the VerificationGlue.Data generator registered
    /// under <paramref name="key"/>, in the scope of the test's attempt. Each parameter is made once in an attempt, so
    /// a <c>Shared</c> parameter that the runner made before the body keeps its value. Generated code calls it.
    /// </summary>
    /// <param name="context">The running test.</param>
    /// <param name="parameter">The parameter.</param>
    /// <param name="key">The documentation ID of the parameter's method, <c>#</c> and its name.</param>
    public static object? Generate<T>(TestContext context, TestParameter parameter, string key)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parameter);
        lock (context.GeneratedParameters)
        {
            if (context.GeneratedParameters.TryGetValue(parameter, out var made))
            {
                return made;
            }
        }

        GenerateAttribute? attribute = null;
        foreach (var each in parameter.Attributes)
        {
            if (each is GenerateAttribute generate)
            {
                attribute = generate;
                break;
            }
        }

        var value = VerificationGlue.Data.Generate.Parameter<T>(key, parameter.Name, attribute);
        lock (context.GeneratedParameters)
        {
            context.GeneratedParameters[parameter] = value;
        }

        return value;
    }

    /// <summary>Creates the fake of a <c>[Fake&lt;TService&gt;]</c> parameter. A constructor that throws fails the test with a message that names the parameter.</summary>
    internal static object CreateFake(TestParameter parameter)
    {
        try
        {
            return parameter.CreateFake!();
        }
        catch (Exception failure) when (failure is not SkipException and not TestParameterException)
        {
            throw SourceThrew(parameter, "the constructor of " + parameter.TypeName, failure);
        }
    }

    /// <summary>The failure for a <c>[Fake&lt;TService&gt;]</c> parameter whose fake the runner cannot create (VGT0016). Generated code throws it.</summary>
    /// <param name="message">The VGT0016 message.</param>
    public static InvalidOperationException FakeNotCreated(string message) => new TestParameterException(message);

    /// <summary>
    /// The failure for a <c>[Mock]</c> or <c>[Fake&lt;TService&gt;]</c> parameter whose service type and key
    /// an earlier parameter of another kind or class already registered.
    /// </summary>
    internal static InvalidOperationException OverrideConflict(TestParameter parameter, TestParameter first, Type service) =>
        new($"{Describe(parameter)} has no value, because the parameter '{first.Name}' of type {first.TypeName} already registers its " +
            $"{(first.IsMock ? "mock" : "fake")} for {service.FullName}{(parameter.ServiceKey is null ? "" : " under the key " + parameter.ServiceKey)}. " +
            $"Parameters share an instance only when each is a [Mock] of the same type or each is a [Fake<{service.Name}>] of the same class.");

    /// <summary>A parameter of a class the runner constructs has no value, so the class has none.</summary>
    private sealed class TestParameterException(string message, Exception? inner = null) : InvalidOperationException(message, inner);

    internal static InvalidOperationException NoValue(TestParameter parameter, IReadOnlyList<string> tried) =>
        new($"{Describe(parameter)} has no value. " +
            $"The providers tried were: {string.Join(", ", tried)}. It has no default value.");

    private static bool TryProvide(ITestParameterProvider provider, TestContext context, TestParameter parameter, string source, out object? value)
    {
        try
        {
            return provider.TryProvide(context, parameter, out value);
        }
        catch (Exception failure) when (failure is not SkipException)
        {
            throw SourceThrew(parameter, source, failure);
        }
    }

    private static InvalidOperationException SourceThrew(TestParameter parameter, string source, Exception failure) =>
        new($"{Describe(parameter)} has no value, because {source} threw {failure.GetType().Name}: {failure.Message}", failure);

    private static string Describe(TestParameter parameter) =>
        $"{(parameter.IsConstructorParameter ? "Constructor" : "Test")} parameter '{parameter.Name}' of type {parameter.TypeName}";

    /// <summary><paramref name="type"/> without its namespace, such as <c>FixtureAttribute&lt;SqlServer&gt;</c>.</summary>
    internal static string ShortName(Type type)
    {
        if (!type.IsGenericType)
        {
            return type.Name;
        }

        var name = type.Name;
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        return (tick < 0 ? name : name.Substring(0, tick)) + "<" + string.Join(",", Array.ConvertAll(type.GetGenericArguments(), ShortName)) + ">";
    }

    /// <summary>Disposes an instance that the runner created.</summary>
    internal static ValueTask DisposeAsync(object instance)
    {
        if (instance is IAsyncDisposable asyncDisposable)
        {
            return asyncDisposable.DisposeAsync();
        }

        (instance as IDisposable)?.Dispose();
        return default;
    }
}
