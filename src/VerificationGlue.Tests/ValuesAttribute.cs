using System;
using System.Collections.Generic;

namespace VerificationGlue.Tests;

/// <summary>
/// The values of one parameter of a <c>[VerifyTest]</c> method. The generator registers one row for each
/// combination of the values of the parameters that have <c>[Values]</c>, and each row is its own test. A
/// combination has the test ID and the display name of a <c>[Row]</c> with the same values.
/// The parameters with <c>[Values]</c> are the method's first parameters, and the other parameters are
/// resolved as usual. With no values, a <c>bool</c> parameter takes <c>false</c> and <c>true</c>, and an
/// enum parameter takes each distinct value of its members. A nullable one also takes <c>null</c>.
/// A value that does not match its parameter type fails the build with VGT0002.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
public sealed class ValuesAttribute : Attribute
{
    /// <summary>Creates the list of values of a parameter.</summary>
    /// <param name="values">The values of the parameter, in order. None for every value of a <c>bool</c> or an enum.</param>
    public ValuesAttribute(params object?[]? values) => Values = values ?? [null];

    /// <summary>The values of the parameter, in order.</summary>
    public IReadOnlyList<object?> Values { get; }
}
