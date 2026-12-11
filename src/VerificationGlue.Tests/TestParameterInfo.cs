using System;
using System.ComponentModel;

namespace VerificationGlue.Tests;

/// <summary>What the runner does for a parameter besides resolving it.</summary>
[Flags]
[EditorBrowsable(EditorBrowsableState.Never)]
public enum TestParameterFlags
{
    /// <summary>The runner resolves the parameter.</summary>
    None = 0,

    /// <summary>A <c>[Mock]</c> parameter. <see cref="TestClassHooks.CreateMock"/> creates it.</summary>
    Mock = 1,

    /// <summary>A <c>[Fake&lt;TService&gt;]</c> parameter. <see cref="TestClassHooks.CreateFake"/> creates it.</summary>
    Fake = 2,

    /// <summary>A parameter whose class the runner constructs when no other source supplies it. <see cref="TestClassHooks.Construct"/> calls the constructor.</summary>
    Construct = 4,

    /// <summary>The parameter has a default value.</summary>
    HasDefaultValue = 8,

    /// <summary>A <c>[Generate]</c> parameter. <see cref="TestClassHooks.Generate"/> makes its value from its generated plan.</summary>
    Generate = 16,
}

/// <summary>A parameter of a test method or of its class's constructor, as compact registration writes it.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestParameterInfo
{
    /// <summary>Creates a parameter. Generated code calls this.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="type">The parameter type.</param>
    /// <param name="typeName">The parameter type written as the test ID writes it.</param>
    /// <param name="flags">What the runner does for the parameter besides resolving it.</param>
    /// <param name="serviceKey">The key from <c>[FromKeyedServices]</c>, or null.</param>
    /// <param name="defaultValue">The default value, when <paramref name="flags"/> has <see cref="TestParameterFlags.HasDefaultValue"/>.</param>
    /// <param name="fakeService">The <c>TService</c> of <c>[Fake&lt;TService&gt;]</c>, when <paramref name="flags"/> has <see cref="TestParameterFlags.Fake"/>.</param>
    public TestParameterInfo(
        string name,
        Type type,
        string typeName,
        TestParameterFlags flags = TestParameterFlags.None,
        object? serviceKey = null,
        object? defaultValue = null,
        Type? fakeService = null)
    {
        Name = name;
        Type = type;
        TypeName = typeName;
        Flags = flags;
        ServiceKey = serviceKey;
        DefaultValue = defaultValue;
        FakeService = fakeService;
    }

    /// <summary>The parameter name.</summary>
    public string Name { get; }

    /// <summary>The parameter type.</summary>
    public Type Type { get; }

    /// <summary>The parameter type written as the test ID writes it.</summary>
    public string TypeName { get; }

    /// <summary>What the runner does for the parameter besides resolving it.</summary>
    public TestParameterFlags Flags { get; }

    /// <summary>The key from <c>[FromKeyedServices]</c>, or null.</summary>
    public object? ServiceKey { get; }

    /// <summary>The default value.</summary>
    public object? DefaultValue { get; }

    /// <summary>The <c>TService</c> of <c>[Fake&lt;TService&gt;]</c>, or null.</summary>
    public Type? FakeService { get; }

    /// <summary>
    /// The parameter as the runner reads it, whose lambdas call <paramref name="hooks"/> with
    /// <paramref name="method"/> and <paramref name="position"/>.
    /// </summary>
    internal TestParameter Create(TestClassHooks hooks, int method, int position)
    {
        var fake = (Flags & TestParameterFlags.Fake) != 0;
        return new TestParameter(
            Name,
            Type,
            TypeName,
            position,
            method == TestClassHooks.Constructor,
            () => hooks.ParameterAttributes(method, position),
            (Flags & TestParameterFlags.Mock) != 0 ? () => hooks.CreateMock(method, position) : null,
            ServiceKey,
            (Flags & TestParameterFlags.HasDefaultValue) != 0,
            DefaultValue,
            (Flags & TestParameterFlags.Construct) != 0 ? (context, _) => hooks.Construct(method, position, context) : null,
            fake ? FakeService : null,
            fake ? () => hooks.CreateFake(method, position) : null,
            (Flags & TestParameterFlags.Generate) != 0 ? (context, _) => hooks.Generate(method, position, context) : null);
    }
}
