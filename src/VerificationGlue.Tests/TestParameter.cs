using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace VerificationGlue.Tests;

/// <summary>A parameter of a test method or of its class's constructor. The generator creates one per parameter.</summary>
public sealed class TestParameter
{
    private readonly Func<IReadOnlyList<Attribute>> _createAttributes;
    private IReadOnlyList<Attribute>? _attributes;

    /// <summary>Creates a parameter. Generated code calls this.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="type">The parameter type.</param>
    /// <param name="typeName">The parameter type written as the test ID writes it.</param>
    /// <param name="position">The zero-based position.</param>
    /// <param name="isConstructorParameter">True for a parameter of the test class's constructor.</param>
    /// <param name="createAttributes">Creates the parameter's attributes.</param>
    /// <param name="createMock">Calls <c>Mock.Of&lt;T&gt;()</c> for a <c>[Mock]</c> parameter, or is null.</param>
    /// <param name="serviceKey">The key from <c>[FromKeyedServices]</c>, or null.</param>
    /// <param name="hasDefaultValue">True when the parameter has a default value.</param>
    /// <param name="defaultValue">The default value.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public TestParameter(
        string name,
        Type type,
        string typeName,
        int position,
        bool isConstructorParameter,
        Func<IReadOnlyList<Attribute>> createAttributes,
        Func<object>? createMock,
        object? serviceKey,
        bool hasDefaultValue,
        object? defaultValue)
        : this(name, type, typeName, position, isConstructorParameter, createAttributes, createMock, serviceKey, hasDefaultValue, defaultValue, null)
    {
    }

    /// <summary>Creates a parameter whose class the runner can construct. Generated code calls this.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="type">The parameter type.</param>
    /// <param name="typeName">The parameter type written as the test ID writes it.</param>
    /// <param name="position">The zero-based position.</param>
    /// <param name="isConstructorParameter">True for a parameter of the test class's constructor.</param>
    /// <param name="createAttributes">Creates the parameter's attributes.</param>
    /// <param name="createMock">Calls <c>Mock.Of&lt;T&gt;()</c> for a <c>[Mock]</c> parameter, or is null.</param>
    /// <param name="serviceKey">The key from <c>[FromKeyedServices]</c>, or null.</param>
    /// <param name="hasDefaultValue">True when the parameter has a default value.</param>
    /// <param name="defaultValue">The default value.</param>
    /// <param name="construct">
    /// Calls the constructor of the parameter's class with a value for each of its parameters from
    /// <see cref="TestRuntime.Dependency"/>, or is null.
    /// </param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public TestParameter(
        string name,
        Type type,
        string typeName,
        int position,
        bool isConstructorParameter,
        Func<IReadOnlyList<Attribute>> createAttributes,
        Func<object>? createMock,
        object? serviceKey,
        bool hasDefaultValue,
        object? defaultValue,
        Func<TestContext, TestParameter, object>? construct)
        : this(name, type, typeName, position, isConstructorParameter, createAttributes, createMock, serviceKey, hasDefaultValue, defaultValue, construct, null, null)
    {
    }

    /// <summary>Creates a <c>[Fake&lt;TService&gt;]</c> parameter. Generated code calls this.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="type">The parameter type.</param>
    /// <param name="typeName">The parameter type written as the test ID writes it.</param>
    /// <param name="position">The zero-based position.</param>
    /// <param name="isConstructorParameter">True for a parameter of the test class's constructor.</param>
    /// <param name="createAttributes">Creates the parameter's attributes.</param>
    /// <param name="createMock">Calls <c>Mock.Of&lt;T&gt;()</c> for a <c>[Mock]</c> parameter, or is null.</param>
    /// <param name="serviceKey">The key from <c>[FromKeyedServices]</c>, or null.</param>
    /// <param name="hasDefaultValue">True when the parameter has a default value.</param>
    /// <param name="defaultValue">The default value.</param>
    /// <param name="construct">
    /// Calls the constructor of the parameter's class with a value for each of its parameters from
    /// <see cref="TestRuntime.Dependency"/>, or is null.
    /// </param>
    /// <param name="fakeService">The <c>TService</c> of <c>[Fake&lt;TService&gt;]</c>, or null.</param>
    /// <param name="createFake">Calls the parameterless constructor of the parameter's class for a <c>[Fake&lt;TService&gt;]</c> parameter, or is null.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public TestParameter(
        string name,
        Type type,
        string typeName,
        int position,
        bool isConstructorParameter,
        Func<IReadOnlyList<Attribute>> createAttributes,
        Func<object>? createMock,
        object? serviceKey,
        bool hasDefaultValue,
        object? defaultValue,
        Func<TestContext, TestParameter, object>? construct,
        Type? fakeService,
        Func<object>? createFake)
    {
        Name = name;
        Type = type;
        TypeName = typeName;
        Position = position;
        IsConstructorParameter = isConstructorParameter;
        _createAttributes = createAttributes;
        CreateMock = createMock;
        ServiceKey = serviceKey;
        HasDefaultValue = hasDefaultValue;
        DefaultValue = defaultValue;
        Construct = construct;
        FakeService = createFake is null ? null : fakeService;
        CreateFake = fakeService is null ? null : createFake;
    }

    /// <summary>The parameter name.</summary>
    public string Name { get; }

    /// <summary>The parameter type.</summary>
    public Type Type { get; }

    /// <summary>The parameter type written as the test ID writes it, such as <c>System.Int32</c>.</summary>
    public string TypeName { get; }

    /// <summary>The zero-based position.</summary>
    public int Position { get; }

    /// <summary>True for a parameter of the test class's constructor.</summary>
    public bool IsConstructorParameter { get; }

    /// <summary>True for a <c>[Mock]</c> parameter.</summary>
    public bool IsMock => CreateMock is not null;

    /// <summary>True for a <c>[Fake&lt;TService&gt;]</c> parameter.</summary>
    public bool IsFake => CreateFake is not null;

    /// <summary>The service type that a <c>[Fake&lt;TService&gt;]</c> parameter stands for, or null.</summary>
    public Type? FakeService { get; }

    /// <summary>The key from <c>[FromKeyedServices]</c>, or null.</summary>
    public object? ServiceKey { get; }

    /// <summary>True when the parameter has a default value.</summary>
    public bool HasDefaultValue { get; }

    /// <summary>The default value, when <see cref="HasDefaultValue"/> is true.</summary>
    public object? DefaultValue { get; }

    /// <summary>
    /// The parameter's attributes, except attributes from <c>System</c> namespaces. They are created
    /// on first use, inside the test.
    /// </summary>
    public IReadOnlyList<Attribute> Attributes => _attributes ??= _createAttributes();

    /// <summary>
    /// True when the runner constructs the parameter's class, with the test's mocks, when no other source
    /// supplies it.
    /// </summary>
    public bool CanConstruct => Construct is not null;

    internal Func<object>? CreateMock { get; }

    internal Func<object>? CreateFake { get; }

    internal Func<TestContext, TestParameter, object>? Construct { get; }
}
