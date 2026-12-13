using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Marks a test. The generator registers each public <c>[VerifyTest]</c> method, and the runner
/// calls it.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class VerifyTestAttribute : Attribute, ITestAttribute
{
}
