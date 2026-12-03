using System;
using System.Collections.Concurrent;
using System.ComponentModel;

namespace VerificationGlue.Mocks;

/// <summary>Creates mocks.</summary>
public static class Mock
{
    /// <summary>
    /// Creates a mock of <typeparamref name="T"/>. The generator makes the mock for each
    /// <typeparamref name="T"/> named at a call site, in a <c>[Mock]</c> attribute or in
    /// <c>[assembly: GenerateMock(typeof(T))]</c>.
    /// </summary>
    public static T Of<T>()
        where T : class =>
        MockFactory<T>.Create is { } create
            ? create()
            : throw new InvalidOperationException(MockRegistry.Missing(typeof(T)));

    /// <summary>
    /// Creates a mock of the class <typeparamref name="T"/> through the constructor that takes
    /// <paramref name="constructorArguments"/>. Each argument must be an instance of its parameter's
    /// type, or null for a parameter that takes null.
    /// </summary>
    /// <exception cref="ArgumentException">No constructor, or more than one, takes the arguments, or <typeparamref name="T"/> is an interface or a delegate and arguments were passed.</exception>
    public static T Of<T>(params object?[] constructorArguments)
        where T : class =>
        Of<T>(MockOptions.None, constructorArguments);

    /// <summary>
    /// Creates a mock of <typeparamref name="T"/> with <paramref name="options"/>, through the
    /// constructor that takes <paramref name="constructorArguments"/> when <typeparamref name="T"/> is a class.
    /// </summary>
    /// <exception cref="ArgumentException">No constructor, or more than one, takes the arguments, or <typeparamref name="T"/> is an interface or a delegate and arguments were passed.</exception>
    public static T Of<T>(MockOptions options, params object?[] constructorArguments)
        where T : class =>
        MockFactory<T>.Construct is { } construct
            ? construct(options, constructorArguments ?? [null])
            : throw new InvalidOperationException(MockRegistry.Missing(typeof(T)));

    /// <summary>
    /// Creates one mock that implements the interfaces <typeparamref name="T1"/> and
    /// <typeparamref name="T2"/>. A cast from one to the other returns the same mock, and a setup
    /// made through either answers calls made through either. The generator makes the mock for each
    /// pair named at a call site.
    /// </summary>
    public static T1 Of<T1, T2>()
        where T1 : class
        where T2 : class =>
        MockFactory<T1, T2>.Create is { } create
            ? create()
            : throw new InvalidOperationException(MockRegistry.Missing(typeof(T1), typeof(T2)));

    /// <summary>
    /// Creates one mock that implements the interfaces <typeparamref name="T1"/>,
    /// <typeparamref name="T2"/> and <typeparamref name="T3"/>. A cast from one to another returns the
    /// same mock. The generator makes the mock for each set of types named at a call site.
    /// </summary>
    public static T1 Of<T1, T2, T3>()
        where T1 : class
        where T2 : class
        where T3 : class =>
        MockFactory<T1, T2, T3>.Create is { } create
            ? create()
            : throw new InvalidOperationException(MockRegistry.Missing(typeof(T1), typeof(T2), typeof(T3)));
}

/// <summary>Changes how one mock answers.</summary>
[Flags]
public enum MockOptions
{
    /// <summary>A class mock calls the base member of each virtual member that no setup answers.</summary>
    None = 0,

    /// <summary>
    /// A class mock never calls a base member, including during its base constructor. A member no setup
    /// answers returns the auto-value an interface mock returns. An interface mock is the same either way.
    /// </summary>
    NoBase = 1,
}

/// <summary>The generated factory for mocks of <typeparamref name="T"/>, set by <see cref="MockRegistry"/>.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class MockFactory<T>
    where T : class
{
    /// <summary>Creates a mock, or is null when no mock of <typeparamref name="T"/> was generated.</summary>
    public static Func<T>? Create { get; internal set; }

    /// <summary>Creates a mock with options and constructor arguments, or is null when no mock of <typeparamref name="T"/> was generated.</summary>
    public static Func<MockOptions, object?[], T>? Construct { get; internal set; }
}

/// <summary>The generated factory for mocks of <typeparamref name="T1"/> and <typeparamref name="T2"/>, set by <see cref="MockRegistry"/>.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class MockFactory<T1, T2>
    where T1 : class
    where T2 : class
{
    /// <summary>Creates a mock, or is null when no mock of the two types was generated.</summary>
    public static Func<T1>? Create { get; internal set; }
}

/// <summary>The generated factory for mocks of <typeparamref name="T1"/>, <typeparamref name="T2"/> and <typeparamref name="T3"/>, set by <see cref="MockRegistry"/>.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class MockFactory<T1, T2, T3>
    where T1 : class
    where T2 : class
    where T3 : class
{
    /// <summary>Creates a mock, or is null when no mock of the three types was generated.</summary>
    public static Func<T1>? Create { get; internal set; }
}

/// <summary>
/// The generated mocks of this process, filled by a generated module initializer. It serves callers
/// that only have a <see cref="Type"/>, such as a test framework's parameter hook.
/// </summary>
public static class MockRegistry
{
    private static readonly ConcurrentDictionary<Type, Func<object>> s_factories = new();

    /// <summary>Registers the factory of a generated mock. Generated code calls this.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void Register<T>(Func<T> factory)
        where T : class
    {
        MockFactory<T>.Create = factory;
        MockFactory<T>.Construct = (_, arguments) => arguments.Length == 0
            ? factory()
            : throw new ArgumentException(
                $"{typeof(T)} is {(typeof(Delegate).IsAssignableFrom(typeof(T)) ? "a delegate" : "an interface")}, so its mock takes no constructor arguments, but {arguments.Length} were passed.",
                "constructorArguments");
        s_factories[typeof(T)] = factory;
    }

    /// <summary>
    /// Registers the factory of a generated class mock, which picks the constructor that takes the
    /// arguments. A mock created without arguments uses the parameterless constructor. Generated code calls this.
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void Register<T>(Func<MockOptions, object?[], T> construct)
        where T : class
    {
        Func<T> factory = () => construct(MockOptions.None, []);
        MockFactory<T>.Create = factory;
        MockFactory<T>.Construct = construct;
        s_factories[typeof(T)] = factory;
    }

    /// <summary>Registers the factory of a generated mock of two interfaces. Generated code calls this.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void Register<T1, T2>(Func<T1> factory)
        where T1 : class
        where T2 : class =>
        MockFactory<T1, T2>.Create = factory;

    /// <summary>Registers the factory of a generated mock of three interfaces. Generated code calls this.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void Register<T1, T2, T3>(Func<T1> factory)
        where T1 : class
        where T2 : class
        where T3 : class =>
        MockFactory<T1, T2, T3>.Create = factory;

    /// <summary>Creates a mock of <paramref name="type"/>.</summary>
    public static object Create(Type type) =>
        s_factories.TryGetValue(type, out var factory) ? factory() : throw new InvalidOperationException(Missing(type));

    internal static string Missing(Type type) =>
        $"No mock was generated for {type}. Name the type at a call site, such as Mock.Of<{type.Name}>(), " +
        $"or add [assembly: GenerateMock(typeof({type.Name}))] when the call is inside a generic helper.";

    internal static string Missing(params Type[] types) =>
        $"No mock was generated for {string.Join(", ", (object[])types)} together. Each type must be an interface, " +
        $"and the call must name them, such as Mock.Of<{string.Join(", ", Array.ConvertAll(types, type => type.Name))}>(), " +
        "because a call inside a generic helper does not tell the generator which types to combine.";
}

/// <summary>Marks a test parameter, property or field that receives a generated mock.</summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.Field)]
public sealed class MockAttribute : Attribute;

/// <summary>Generates a mock of a type that no call site names, such as one a generic helper creates with <c>Mock.Of&lt;T&gt;()</c>.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class GenerateMockAttribute(Type type) : Attribute
{
    /// <summary>The type to mock.</summary>
    public Type Type { get; } = type;
}
