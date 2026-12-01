using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Runs the test, or every test of the class or assembly, with <see cref="System.Globalization.CultureInfo.CurrentCulture"/>
/// and <see cref="System.Globalization.CultureInfo.CurrentUICulture"/> set to a named culture, such as
/// <c>[Culture("fr-FR")]</c>. The narrowest attribute wins: the method's, then the class's, then the
/// assembly's. The culture is built without the machine's user overrides. It is set before the first
/// middleware runs and restored after the test's instance is disposed, also when the test fails. It is
/// set on the test's async flow only, so a test that runs at the same time keeps its own culture.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class CultureAttribute(string name) : Attribute
{
    /// <summary>The name of the culture, such as <c>fr-FR</c>, or an empty string for the invariant culture.</summary>
    public string Name { get; } = name;

    /// <summary>The name of the UI culture, or null to use <see cref="Name"/>.</summary>
    public string? UICulture { get; set; }
}
