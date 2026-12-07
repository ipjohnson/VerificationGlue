using System.Collections.Generic;
using System.ComponentModel;

namespace VerificationGlue.Tests;

/// <summary>What a test method returns.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public enum TestReturn
{
    /// <summary><c>void</c>.</summary>
    Void,

    /// <summary><see cref="System.Threading.Tasks.Task"/>.</summary>
    Task,

    /// <summary><see cref="System.Threading.Tasks.ValueTask"/>.</summary>
    ValueTask,

    /// <summary>Another awaitable type, such as <c>Task&lt;T&gt;</c>, which the method's <c>returnTypeName</c> names.</summary>
    Other,
}

/// <summary>A test method, or one closed form of a generic test method, as compact registration writes it.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestMethodInfo
{
    /// <summary>Creates a method. Generated code calls this.</summary>
    /// <param name="name">The method's name.</param>
    /// <param name="id">The method part of the test ID: the containing type, the method name and the parameter types.</param>
    /// <param name="returns">What the method returns.</param>
    /// <param name="line">The one-based line of the method name.</param>
    /// <param name="parameters">The parameters of the method.</param>
    /// <param name="settings">The method's settings, which other methods may share.</param>
    /// <param name="rows">The method's <c>[Row]</c> attributes and <c>[Values]</c> combinations, or null when it has none.</param>
    /// <param name="typeArguments">
    /// The type arguments of a generic method's closed form, as the display name writes them, such as <c>Int32</c>,
    /// or null for a method that is not generic.
    /// </param>
    /// <param name="hasAttributes">True when <see cref="TestClassHooks.MethodAttributes"/> creates the method's attributes.</param>
    /// <param name="hasDataSources">
    /// True when the method has <c>[RowSource]</c> or an <see cref="ITestDataSource"/> attribute, which
    /// <see cref="TestClassHooks.DataSources"/> creates.
    /// </param>
    /// <param name="isStatic">True for a static method, which runs with no instance of the class.</param>
    /// <param name="returnTypeName">The full name of the return type when <paramref name="returns"/> is <see cref="TestReturn.Other"/>.</param>
    /// <param name="filePath">The file that declares the method, or null when it is the class's file.</param>
    public TestMethodInfo(
        string name,
        string id,
        TestReturn returns,
        int line,
        TestParameterInfo[] parameters,
        TestSettings settings,
        TestRowInfo[]? rows = null,
        string[]? typeArguments = null,
        bool hasAttributes = false,
        bool hasDataSources = false,
        bool isStatic = false,
        string? returnTypeName = null,
        string? filePath = null)
    {
        Name = name;
        Id = id;
        Returns = returns;
        Line = line;
        Parameters = parameters;
        Settings = settings;
        Rows = rows ?? [];
        TypeArguments = typeArguments ?? [];
        HasAttributes = hasAttributes;
        HasDataSources = hasDataSources;
        IsStatic = isStatic;
        ReturnTypeName = returns switch
        {
            TestReturn.Void => "System.Void",
            TestReturn.Task => "System.Threading.Tasks.Task",
            TestReturn.ValueTask => "System.Threading.Tasks.ValueTask",
            _ => returnTypeName ?? "",
        };
        FilePath = filePath;
    }

    /// <summary>The method's name.</summary>
    public string Name { get; }

    /// <summary>The method part of the test ID.</summary>
    public string Id { get; }

    /// <summary>What the method returns.</summary>
    public TestReturn Returns { get; }

    /// <summary>The full name of the return type.</summary>
    public string ReturnTypeName { get; }

    /// <summary>The one-based line of the method name.</summary>
    public int Line { get; }

    /// <summary>The parameters of the method.</summary>
    public IReadOnlyList<TestParameterInfo> Parameters { get; }

    /// <summary>The method's settings.</summary>
    public TestSettings Settings { get; }

    /// <summary>The method's rows. Empty when it has none.</summary>
    public IReadOnlyList<TestRowInfo> Rows { get; }

    /// <summary>The type arguments of a generic method's closed form. Empty for a method that is not generic.</summary>
    public IReadOnlyList<string> TypeArguments { get; }

    /// <summary>True when <see cref="TestClassHooks.MethodAttributes"/> creates the method's attributes.</summary>
    public bool HasAttributes { get; }

    /// <summary>True when <see cref="TestClassHooks.DataSources"/> creates the method's data sources.</summary>
    public bool HasDataSources { get; }

    /// <summary>True for a static method.</summary>
    public bool IsStatic { get; }

    /// <summary>The file that declares the method, or null when it is the class's file.</summary>
    public string? FilePath { get; }
}

/// <summary>One <c>[Row]</c> or <c>[Values]</c> combination of a test method. <see cref="TestClassHooks.RowValues"/> gives its values.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestRowInfo
{
    /// <summary>Creates a row. Generated code calls this.</summary>
    /// <param name="id">The row's segment of the test ID, such as <c>#row(System.Int32:1)</c>.</param>
    /// <param name="displayName">The row's <c>DisplayName</c>, or null.</param>
    /// <param name="skip">The row's <c>Skip</c> reason, or null.</param>
    /// <param name="traits">The row's traits, or null.</param>
    public TestRowInfo(string id, string? displayName = null, string? skip = null, KeyValuePair<string, string>[]? traits = null)
    {
        Id = id;
        DisplayName = displayName;
        Skip = skip;
        Traits = traits ?? [];
    }

    /// <summary>The row's segment of the test ID.</summary>
    public string Id { get; }

    /// <summary>The row's <c>DisplayName</c>, or null.</summary>
    public string? DisplayName { get; }

    /// <summary>The row's <c>Skip</c> reason, or null.</summary>
    public string? Skip { get; }

    /// <summary>The row's traits.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Traits { get; }
}

/// <summary>One <c>[Row]</c> of a test class. <see cref="TestClassHooks.ClassRowValues"/> gives its values.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestClassRowInfo
{
    /// <summary>Creates a class row. Generated code calls this.</summary>
    /// <param name="id">The class row's segment of the test ID, such as <c>#class-row(System.String:"SqlServer")</c>.</param>
    /// <param name="displayName">The class row's <c>DisplayName</c>, or null.</param>
    /// <param name="skip">The class row's <c>Skip</c> reason, or null.</param>
    /// <param name="traits">The class row's traits, or null.</param>
    public TestClassRowInfo(string id, string? displayName = null, string? skip = null, KeyValuePair<string, string>[]? traits = null)
    {
        Id = id;
        DisplayName = displayName;
        Skip = skip;
        Traits = traits ?? [];
    }

    /// <summary>The class row's segment of the test ID.</summary>
    public string Id { get; }

    /// <summary>The class row's <c>DisplayName</c>, or null.</summary>
    public string? DisplayName { get; }

    /// <summary>The class row's <c>Skip</c> reason, or null.</summary>
    public string? Skip { get; }

    /// <summary>The class row's traits.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Traits { get; }
}
