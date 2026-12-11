using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Runs a <c>[VerifyTest]</c> method once for each declared rule of its first parameter's type, as
/// <c>Generate.EachInvalid&lt;T&gt;()</c> under a <c>[RowSource]</c> does. The first parameter is
/// <c>InvalidCase&lt;T&gt;</c> or <c>T</c>, and the generator writes a typed call for <c>T</c>. Each row's test ID ends
/// with <c>#key("Path:Rule")</c>. The rows run breadth first: the first rule of each path in plan order, then the
/// second rule of each path, and so on. The first <see cref="MaxRows"/> rows run, and each row past them is skipped
/// with a reason that names <c>MaxRows</c>. Any other first parameter fails the build with VGT0022.
/// </summary>
/// <example><c>[VerifyTest, InvalidData(MaxRows = 20)] public async Task Rejects(InvalidCase&lt;CreateOrder&gt; invalid, HttpClient client)</c></example>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class InvalidDataAttribute : Attribute
{
    /// <summary>
    /// The most rows that run. 0 takes the <c>MaxRows</c> of <see cref="InvalidDataDefaultsAttribute"/> on the
    /// assembly, or 50 without one.
    /// </summary>
    public int MaxRows { get; set; }

    /// <summary>True to add a row for each rule that the generator inferred, as <c>EachInvalid&lt;T&gt;(inferred: true)</c> does.</summary>
    public bool Inferred { get; set; }
}

/// <summary>
/// Sets the <c>MaxRows</c> of each <see cref="InvalidDataAttribute"/> of the assembly that gives none. Without it the
/// default is 50.
/// </summary>
/// <example><c>[assembly: InvalidDataDefaults(MaxRows = 100)]</c></example>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false, Inherited = false)]
public sealed class InvalidDataDefaultsAttribute : Attribute
{
    /// <summary>The most rows that an <c>[InvalidData]</c> test with no <c>MaxRows</c> runs. 0 keeps the default of 50.</summary>
    public int MaxRows { get; set; }
}
