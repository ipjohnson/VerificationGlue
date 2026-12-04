using System;
using System.Collections.Generic;

namespace VerificationGlue.Tests;

/// <summary>
/// One data row of a <c>[VerifyTest]</c> method. Each row is its own test with its own result and
/// container. The values go to the method's first parameters, in order. The other parameters are
/// resolved as usual. A value that does not match its parameter type fails the build with VGT0002.
/// The row's test ID comes from its values only. <see cref="DisplayName"/>, <see cref="Skip"/> and
/// <see cref="Traits"/> apply to this row and no other, and never change its ID.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class RowAttribute : Attribute
{
    /// <summary>Creates a row.</summary>
    /// <param name="values">The values of the method's first parameters, in order.</param>
    public RowAttribute(params object?[]? values) => Values = values ?? [null];

    /// <summary>The values of the method's first parameters, in order.</summary>
    public IReadOnlyList<object?> Values { get; }

    /// <summary>
    /// The name a test explorer shows for this row, in place of the name that the test's
    /// <see cref="ITestNameFormatter"/> writes. Null for that name.
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Why this row is skipped, or null when it runs. A skipped row is reported as skipped with this
    /// reason before the runner creates any scope for it. The other rows of the test run.
    /// </summary>
    public string? Skip { get; set; }

    /// <summary>
    /// Traits of this row, each written <c>"Name=Value"</c>. They add to the <c>[Trait]</c> attributes of
    /// the class and the method for this row only, so a trait filter can select one row.
    /// </summary>
    public string[]? Traits { get; set; }
}
