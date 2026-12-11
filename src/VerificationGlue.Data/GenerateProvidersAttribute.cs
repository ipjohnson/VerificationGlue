using System;

namespace VerificationGlue.Data;

/// <summary>
/// Shares the <see cref="GenerateForAttribute"/> providers of <see cref="Types"/> with each project that references this
/// assembly. The generator of such a project reads this attribute and writes direct calls to the providers into its own
/// plans. It reads no other types of this assembly, so a provider that is not listed here stays in this assembly.
/// </summary>
/// <example><c>[assembly: GenerateProviders(typeof(ShopData))]</c></example>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class GenerateProvidersAttribute : Attribute
{
    /// <summary>Shares the providers of <paramref name="types"/>.</summary>
    public GenerateProvidersAttribute(params Type[] types)
    {
        ArgumentNullException.ThrowIfNull(types);
        Types = types;
    }

    /// <summary>The types whose public static members with <see cref="GenerateForAttribute"/> are shared.</summary>
    public Type[] Types { get; }
}
