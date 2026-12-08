using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Makes a failed fluent check record its failure and lets the test go on. The test fails with every failure when
/// it ends, and the failure record keeps both the failed checks and an exception the test threw after them. It
/// applies to an assembly, a class or a test. The attribute nearest the test wins: the test's, then its class's,
/// then its assembly's. Without it, a failed fluent check throws at once unless the test opens a
/// <see cref="VerifyScope"/>.
/// </summary>
/// <param name="enabled">True makes fluent checks soft. False makes them throw at once below a wider attribute that made them soft.</param>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class SoftChecksAttribute(bool enabled = true) : Attribute
{
    /// <summary>True when a failed fluent check records its failure and the test goes on.</summary>
    public bool Enabled { get; } = enabled;
}
