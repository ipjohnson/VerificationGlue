using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// The code of one test class's compact registration. Each member takes the index of the method in
/// <see cref="TestClassInfo.Methods"/>, and a row member takes the index of the row too. Every member
/// except <see cref="Invoke"/> has a default, so a class without a feature overrides nothing for it.
/// The runner calls a member only inside the test or scope it belongs to, never during registration.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class TestClassHooks
{
    /// <summary>The method index of a constructor parameter.</summary>
    public const int Constructor = -1;

    /// <summary>
    /// Runs the test method on <paramref name="instance"/>, which is null for a static method. The runner
    /// awaits the result inside the test, so a method that throws before it returns fails its test.
    /// </summary>
    /// <param name="method">The index of the method.</param>
    /// <param name="context">The running test.</param>
    /// <param name="instance">The test class, or null for a static method.</param>
    public abstract ValueTask Invoke(int method, TestContext context, object? instance);

    /// <summary>Creates the test class when the container does not supply it. Null means the runner cannot create it.</summary>
    /// <param name="context">The running test.</param>
    public virtual object? Create(TestContext context) => null;

    /// <summary>The values of one row of a method, which go to its first parameters in order.</summary>
    /// <param name="method">The index of the method.</param>
    /// <param name="row">The index of the row in <see cref="TestMethodInfo.Rows"/>.</param>
    public virtual object?[] RowValues(int method, int row) => throw new ArgumentOutOfRangeException(nameof(method));

    /// <summary>The values of one class row, which go to the first constructor parameters in order.</summary>
    /// <param name="row">The index of the row in <see cref="TestClassInfo.ClassRows"/>.</param>
    public virtual object?[] ClassRowValues(int row) => throw new ArgumentOutOfRangeException(nameof(row));

    /// <summary>Creates the attributes of the class. The runner calls it inside the class scope and each test.</summary>
    public virtual IReadOnlyList<Attribute> ClassAttributes() => [];

    /// <summary>Creates the attributes of a method whose <see cref="TestMethodInfo.HasAttributes"/> is true. The runner calls it inside the test.</summary>
    /// <param name="method">The index of the method.</param>
    public virtual IReadOnlyList<Attribute> MethodAttributes(int method) => [];

    /// <summary>Creates the attributes of a parameter. The runner calls it inside the test.</summary>
    /// <param name="method">The index of the method, or <see cref="Constructor"/>.</param>
    /// <param name="position">The zero-based position of the parameter.</param>
    public virtual IReadOnlyList<Attribute> ParameterAttributes(int method, int position) => [];

    /// <summary>Calls <c>Mock.Of&lt;T&gt;()</c> for a <see cref="TestParameterFlags.Mock"/> parameter.</summary>
    /// <param name="method">The index of the method, or <see cref="Constructor"/>.</param>
    /// <param name="position">The zero-based position of the parameter.</param>
    public virtual object CreateMock(int method, int position) => throw new ArgumentOutOfRangeException(nameof(method));

    /// <summary>Creates the fake of a <see cref="TestParameterFlags.Fake"/> parameter.</summary>
    /// <param name="method">The index of the method, or <see cref="Constructor"/>.</param>
    /// <param name="position">The zero-based position of the parameter.</param>
    public virtual object CreateFake(int method, int position) => throw new ArgumentOutOfRangeException(nameof(method));

    /// <summary>
    /// Calls the constructor of a <see cref="TestParameterFlags.Construct"/> parameter's class, with a value for
    /// each of its parameters from <see cref="TestRuntime.Dependency"/>.
    /// </summary>
    /// <param name="method">The index of the method, or <see cref="Constructor"/>.</param>
    /// <param name="position">The zero-based position of the parameter.</param>
    /// <param name="context">The running test.</param>
    public virtual object Construct(int method, int position, TestContext context) => throw new ArgumentOutOfRangeException(nameof(method));

    /// <summary>
    /// Makes the value of a <see cref="TestParameterFlags.Generate"/> parameter with <see cref="TestRuntime.Generate{T}"/>,
    /// from the plan that the VerificationGlue.Data generator wrote for it.
    /// </summary>
    /// <param name="method">The index of the method, or <see cref="Constructor"/>.</param>
    /// <param name="position">The zero-based position of the parameter.</param>
    /// <param name="context">The running test.</param>
    public virtual object? Generate(int method, int position, TestContext context) => throw new ArgumentOutOfRangeException(nameof(method));

    /// <summary>Creates the data sources of a method whose <see cref="TestMethodInfo.HasDataSources"/> is true. Discovery calls it.</summary>
    /// <param name="method">The index of the method.</param>
    /// <param name="test">The test that discovery replaces with one test per row.</param>
    public virtual IReadOnlyList<ITestDataSource> DataSources(int method, TestDescriptor test) => [];

    /// <summary>Writes the display name of a test of the method with its <see cref="ITestNameFormatter"/>.</summary>
    /// <param name="method">The index of the method.</param>
    /// <param name="context">The test's names and values.</param>
    public virtual string FormatName(int method, TestNameContext context) => DefaultNameFormatter.Format(in context);

    /// <summary>Looks up the test method, or returns null when no <see cref="MethodInfo"/> is needed.</summary>
    /// <param name="method">The index of the method.</param>
    public virtual MethodInfo? Method(int method) => null;

    /// <summary>
    /// Writes the fields of a test class that is not <c>partial</c> to the record, when
    /// <see cref="TestClassInfo.WritesState"/> is true. It writes the static fields when the instance is null.
    /// </summary>
    /// <param name="instance">The test class, or null.</param>
    /// <param name="state">The fields to write to.</param>
    public virtual void WriteState(object? instance, TestClassState state)
    {
    }
}
