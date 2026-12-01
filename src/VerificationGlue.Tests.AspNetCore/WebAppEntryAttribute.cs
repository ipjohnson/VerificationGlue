using System;

namespace VerificationGlue.Tests.AspNetCore;

/// <summary>
/// Marks a partial class as the entry type of an app assembly that the test project references. A
/// generator makes the class implement <see cref="IWebAppEntry"/>, so <c>[WebApp&lt;TEntry&gt;]</c> can name it.
/// </summary>
/// <remarks>
/// <c>[WebAppEntry]</c> alone names the one referenced assembly that has an entry point. When the test
/// project references more than one app, name the app with <see cref="WebAppEntryAttribute{TApp}"/> or
/// with its assembly name.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class WebAppEntryAttribute : Attribute
{
    /// <summary>Names the one app that the test project references.</summary>
    public WebAppEntryAttribute()
    {
    }

    /// <summary>Names the app by its assembly name.</summary>
    /// <param name="assemblyName">The name of the app's assembly, which the test project references.</param>
    public WebAppEntryAttribute(string assemblyName)
    {
        AssemblyName = assemblyName;
    }

    /// <summary>The name of the app's assembly, or null when the attribute names the one app the test project references.</summary>
    public string? AssemblyName { get; }
}
