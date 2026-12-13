using System;
using System.Collections.Generic;

namespace VerificationGlue.Tests;

/// <summary>
/// One data row of a <c>[VerifyTest]</c> method or of a test class. Each row is its own test with its own
/// result and container. On a method, the values go to the method's first parameters, in order. On a class,
/// they go to the first parameters of the constructor that the runner calls, and every test of the class runs
/// once for each class row, in a class scope of its own. The other parameters are resolved as usual. A value
/// that does not match its parameter type fails the build with VGT0002. The row's test ID comes from its values
/// only. <see cref="DisplayName"/>, <see cref="Skip"/>, <see cref="Traits"/> and <see cref="Categories"/> apply to this row and no other,
/// and never change its ID.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class RowAttribute : Attribute
{
    /// <summary>Creates a row.</summary>
    /// <param name="values">The values of the first parameters of the method or the constructor, in order.</param>
    public RowAttribute(params object?[]? values) => Values = values ?? [null];

    /// <summary>The values of the first parameters of the method or the constructor, in order.</summary>
    public IReadOnlyList<object?> Values { get; }

    /// <summary>
    /// The name a test explorer shows for this row, in place of the name that the test's
    /// <see cref="ITestNameFormatter"/> writes. Null for that name. On a class, it replaces the class row's
    /// values in the square brackets that follow each test's name.
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Why this row is skipped, or null when it runs. A skipped row is reported as skipped with this
    /// reason before the runner creates any scope for it. The other rows of the test run. On a class, every
    /// test of the class row is skipped.
    /// </summary>
    public string? Skip { get; set; }

    /// <summary>
    /// Traits of this row, each written <c>"Name=Value"</c>. They add to the <c>[Trait]</c> attributes of
    /// the class and the method for this row only, so a trait filter can select one row. On a class, they add
    /// to every test of the class row.
    /// </summary>
    public string[]? Traits { get; set; }

    /// <summary>
    /// Categories of this row. Each adds the trait <c>Category=value</c> to this row only, as <see cref="Traits"/>
    /// does, so <c>Categories = ["Slow"]</c> is <c>Traits = ["Category=Slow"]</c>.
    /// </summary>
    public string[]? Categories { get; set; }
}
