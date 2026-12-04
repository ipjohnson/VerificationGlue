using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Runs the test, or each test of the class, in a child process of the test executable, so a change it
/// makes to process state, such as an environment variable or a static field, does not reach another
/// test. Each test and each data row gets a process of its own, with its own class and assembly scopes.
/// Its result, output and failure message appear under the test as for a test in the runner's process.
/// Every other test stays in the runner's process.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class OwnProcessAttribute : Attribute
{
}
