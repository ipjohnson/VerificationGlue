using System;
using System.ComponentModel;

namespace VerificationGlue.Data;

/// <summary>
/// Names the class whose <c>Register()</c> puts the generated plans of this assembly in <see cref="Plans{T}"/>, and the
/// types it has plans for. The generator writes it in each assembly that has plans or references an assembly with one.
/// The generator of a project that references this assembly reads it, calls <c>Register()</c> before it registers its
/// own plans, and writes its own plan for a type that two references both have a plan for.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class GeneratedDataAttribute : Attribute
{
    /// <summary>The registration class and the types this assembly has plans for.</summary>
    public GeneratedDataAttribute(Type registration, params Type[] plans)
    {
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentNullException.ThrowIfNull(plans);
        Registration = registration;
        Plans = plans;
    }

    /// <summary>The generated class with the static <c>Register()</c> method.</summary>
    public Type Registration { get; }

    /// <summary>The types this assembly has generated plans for.</summary>
    public Type[] Plans { get; }
}
