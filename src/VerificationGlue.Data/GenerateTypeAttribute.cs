using System;

namespace VerificationGlue.Data;

/// <summary>
/// Asks the generator for a plan for <see cref="Type"/>. A <see cref="Generate"/> call with a concrete type needs
/// none. A call in a generic helper, such as <c>Generate.A&lt;T&gt;()</c>, does not name the type, so the project
/// that calls the helper names it here.
/// </summary>
/// <example><c>[assembly: GenerateType(typeof(Order))]</c></example>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class GenerateTypeAttribute : Attribute
{
    /// <summary>Asks for a plan for <paramref name="type"/>.</summary>
    public GenerateTypeAttribute(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        Type = type;
    }

    /// <summary>The type that gets a plan.</summary>
    public Type Type { get; }
}
