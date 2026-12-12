using System;

namespace VerificationGlue.Data;

/// <summary>
/// Marks a test parameter whose value is generated from its plan, such as <c>[Generate] Order order</c>. The
/// VerificationGlue.Data generator writes a plan for each such parameter from its type, its name and its validation
/// attributes, so <c>[Generate, Range(1, 10)] int quantity</c> gets a number from 1 to 10. VerificationGlue.Tests
/// supplies the value as a parameter-level provider. Each parameter draws from a stream of the test's seed keyed by
/// its name. A test that needs a specific value calls <see cref="Generate.A{T}(Action{Overrides{T}}, Validity, string, int)"/>
/// in its body.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class GenerateAttribute : Attribute
{
    /// <summary>
    /// The pattern of the value by name, such as <c>Email</c> or <c>PostalCode</c>, in place of the pattern that the
    /// parameter's name gives. The build reports VGD0012 when no pattern of that name fits the parameter's type.
    /// </summary>
    public string? As { get; init; }

    /// <summary>
    /// True to make one value of the parameter's type for the test. Every other value of that type that the test
    /// generates is this one: another <c>[Generate]</c> parameter, a <see cref="Generate.A{T}(Validity, string, int)"/> or
    /// <see cref="Generate.Many{T}"/> call, and a member of another generated value whose type has a plan.
    /// </summary>
    public bool Shared { get; init; }

    /// <summary>
    /// The profile of the value, one of <see cref="Profiles.All"/> such as <c>boundary</c>, which
    /// <see cref="GenerateContext.Profile"/> gives to its plan and generators. Null keeps the profile of the scope,
    /// <c>typical</c> unless the scope or <see cref="GenerateProfileAttribute"/> sets another. Another name is VGD0018.
    /// </summary>
    public string? Profile { get; init; }

    /// <summary>
    /// <see cref="Data.Validity.Invalid"/> for a value that breaks exactly one declared rule, of the parameter's own
    /// attributes or of a member of its value, chosen by a recorded draw. The value is never the shared value of its type.
    /// </summary>
    public Validity Validity { get; init; }
}
