using System;

namespace VerificationGlue.Data;

/// <summary>
/// Leaves a member alone: the plan does not fill it and does not reach its type. A constructor parameter, or a
/// <c>required</c> member the constructor does not set, gets <c>default</c>.
/// </summary>
/// <example><c>[DoNotGenerate] public List&lt;Order&gt; Orders { get; set; } = [];</c></example>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter, Inherited = true)]
public sealed class DoNotGenerateAttribute : Attribute
{
}

/// <summary>
/// Leaves the member <see cref="Member"/> of <typeparamref name="T"/> alone, as <see cref="DoNotGenerateAttribute"/>
/// does, for a type the project does not own.
/// </summary>
/// <typeparam name="T">The type that declares the member.</typeparam>
/// <example><c>[assembly: DoNotGenerate&lt;User&gt;(nameof(User.Orders))]</c></example>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class DoNotGenerateAttribute<T> : Attribute
{
    /// <summary>Leaves the member <paramref name="member"/> of <typeparamref name="T"/> alone.</summary>
    /// <param name="member">The name of the member, such as <c>nameof(User.Orders)</c>.</param>
    public DoNotGenerateAttribute(string member)
    {
        ArgumentNullException.ThrowIfNull(member);
        Member = member;
    }

    /// <summary>The name of the member to leave alone.</summary>
    public string Member { get; }
}
