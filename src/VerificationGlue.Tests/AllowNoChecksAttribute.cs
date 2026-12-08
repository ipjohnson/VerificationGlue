using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Turns off the VGT0021 build warning and the <c>Ran no check.</c> mark for a test that makes no check, such
/// as a test that checks only that the code does not throw. It applies to an assembly, a class or a test. The
/// attribute nearest the test wins: the test's, then its class's, then its assembly's.
/// </summary>
/// <param name="allow">True lets a test pass with no check. False turns the warning and the mark back on below a wider attribute that turned them off.</param>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class AllowNoChecksAttribute(bool allow = true) : Attribute
{
    /// <summary>True when a test may pass with no check.</summary>
    public bool Allow { get; } = allow;
}
