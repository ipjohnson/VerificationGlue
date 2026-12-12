using System;

namespace VerificationGlue.Data;

/// <summary>
/// Sets the profile of the values generated in the process when no scope names one, such as
/// <c>[assembly: GenerateProfile(Profiles.Boundary)]</c>. The generator writes it into the registration of the
/// assembly, which runs when the assembly loads, so it is <see cref="Profiles.Default"/> before the first value is made.
/// <c>[Generate(Profile = ...)]</c> and the <c>profile</c> of <see cref="Generate.Scope"/> win over it.
/// </summary>
/// <remarks>A name that is not one of <see cref="Profiles.All"/> is VGD0018, and the registration does not set it.</remarks>
/// <param name="profile">One of <see cref="Profiles.All"/>, such as <c>boundary</c>.</param>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class GenerateProfileAttribute(string profile) : Attribute
{
    /// <summary>The profile, such as <c>boundary</c>.</summary>
    public string Profile { get; } = profile;
}
