using System;

namespace VerificationGlue;

/// <summary>
/// Marks a method whose failures name the line that called it. With the generator running, each
/// call of the method adds its file and line to the message of a failure inside the call, as a
/// <c>called from</c> line after the <c>at</c> line. A helper called from another helper adds a
/// line for each call, the innermost first.
/// </summary>
/// <remarks>
/// A call adds its line in an async method and in a lambda. A call that the generator cannot
/// reach, such as a method group passed as a delegate, adds nothing, and VG0012 reports it.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class VerifyHelperAttribute : Attribute
{
}
