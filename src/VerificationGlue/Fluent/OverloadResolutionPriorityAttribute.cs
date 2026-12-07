#if !NET9_0_OR_GREATER
namespace System.Runtime.CompilerServices;

/// <summary>
/// The attribute of .NET 9 that ranks overloads before the compiler compares them. The compiler finds it
/// by name, so the net8.0 build of <see cref="VerificationGlue.Fluent.ShouldExtensions"/> ranks its
/// overloads with this copy.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
internal sealed class OverloadResolutionPriorityAttribute(int priority) : Attribute
{
    public int Priority { get; } = priority;
}
#endif
