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

    /// <summary>Creates a mock of <paramref name="type"/>.</summary>
    public static object Create(Type type) =>
        s_factories.TryGetValue(type, out var factory) ? factory() : throw new InvalidOperationException(Missing(type));

    internal static string Missing(Type type) =>
        $"No mock was generated for {type}. Name the type at a call site, such as Mock.Of<{type.Name}>(), " +
        $"or add [assembly: GenerateMock(typeof({type.Name}))] when the call is inside a generic helper.";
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
