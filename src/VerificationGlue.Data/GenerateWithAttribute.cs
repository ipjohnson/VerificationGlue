using System;

namespace VerificationGlue.Data;

/// <summary>
/// Makes the value of a member, a parameter or a type with <typeparamref name="TGenerator"/>, which implements
/// <see cref="IGenerator{T}"/> for its type. On a member or a parameter, it wins over every other rule. On a type, the
/// plan of the type calls it for every value of the type, and <see cref="GenerateContext.Default{T}"/> gives the value
/// the plan would make without it. The class is not sealed, so a team derives its own attribute from it.
/// </summary>
/// <remarks>
/// A generator that does not implement <see cref="IGenerator{T}"/> for the type it is on is the build error VGD0008.
/// A derived type and an overriding member do not inherit the attribute. <c>Generate.Populate</c> fills the members of
/// a value it is given and does not call the generator of its type.
/// </remarks>
/// <example>
/// <code>
/// public sealed class CustomerEmailAttribute : GenerateWithAttribute&lt;CustomerEmailGenerator&gt;;
///
/// [CustomerEmail] public required string Email { get; init; }
/// </code>
/// </example>
/// <typeparam name="TGenerator">The generator. The plan makes one instance with its constructor that takes no arguments.</typeparam>
[AttributeUsage(
    AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.Class | AttributeTargets.Struct,
    Inherited = false)]
public class GenerateWithAttribute<TGenerator> : Attribute
    where TGenerator : new()
{
}
