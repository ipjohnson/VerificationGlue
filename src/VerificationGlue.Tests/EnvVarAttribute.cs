using System;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Sets an environment variable of the child process of a test with <see cref="OwnProcessAttribute"/>, before
/// the child starts, so code that reads it once, such as a static initializer, sees it. Values add up from the
/// assembly to the class to the method, and a narrower value for the same name replaces a wider one. A null
/// value removes the variable from the child. A test without <see cref="OwnProcessAttribute"/> does not apply it.
/// </summary>
/// <param name="name">The variable's name.</param>
/// <param name="value">The value, or null to remove the variable.</param>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class EnvVarAttribute(string name, string? value) : Attribute, IOwnProcessMiddleware
{
    /// <summary>The variable's name.</summary>
    public string Name { get; } = name;

    /// <summary>The value, or null to remove the variable.</summary>
    public string? Value { get; } = value;

    /// <inheritdoc />
    public ValueTask InvokeAsync(OwnProcessContext context, Func<ValueTask> next)
    {
        context.Environment[Name] = Value;
        return next();
    }
}
