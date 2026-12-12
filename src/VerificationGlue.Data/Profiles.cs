using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;

namespace VerificationGlue.Data;

/// <summary>
/// The names of the profiles of generated data. A profile changes which values a plan draws, never the plan, so one
/// plan serves every profile. <c>[Generate(Profile = ...)]</c> on a parameter, the <c>profile</c> of
/// <see cref="Generate.Scope"/> and <see cref="GenerateProfileAttribute"/> on an assembly choose one, in that order.
/// </summary>
public static class Profiles
{
    /// <summary>The default: values that look real, spread across each rule.</summary>
    public const string Typical = "typical";

    /// <summary>
    /// The edges of each rule: the lowest and highest number, date or time of a range, the shortest and longest text
    /// that a length allows, the fewest and most items of a collection, with none when no rule asks for one, and null
    /// for a nullable value half the time. A <see cref="Validity.Invalid"/> value breaks its rule just past an edge.
    /// </summary>
    public const string Boundary = "boundary";

    /// <summary>
    /// <see cref="Typical"/>, with emails, domains and URLs under <c>.com</c> domains such as <c>gmail.com</c>, and phone
    /// numbers outside the ranges reserved for fiction. Such a value can reach a real person or system.
    /// </summary>
    public const string Realistic = "realistic";

    /// <summary>
    /// <see cref="Typical"/>, with free text drawn from the Big List of Naughty Strings where a string of the list fits
    /// the value's length and rules: quotes, control characters, right-to-left text, emoji and injections. Names,
    /// words, titles, sentences, companies, cities and streets are free text. An email, a phone number, a code and any
    /// other value with a form are not, and neither is a name that a shape of the type builds an email or a username
    /// from.
    /// </summary>
    public const string Hostile = "hostile";

    private static string s_default = Typical;

    /// <summary>The four profiles, <see cref="Typical"/> first.</summary>
    public static IReadOnlyList<string> All { get; } = [Typical, Boundary, Realistic, Hostile];

    /// <summary>
    /// The profile of a scope that names none and has no scope open before it: the profile of the last
    /// <see cref="GenerateProfileAttribute"/> registered, or <see cref="Typical"/>.
    /// </summary>
    public static string Default => Volatile.Read(ref s_default);

    /// <summary>
    /// Makes <paramref name="profile"/> the <see cref="Default"/>. The registration of an assembly with
    /// <see cref="GenerateProfileAttribute"/> calls it, after the registrations of its references, so the attribute of
    /// the test project wins over one of a library it references.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="profile"/> is not one of <see cref="All"/>.</exception>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void UseByDefault(string profile) => Volatile.Write(ref s_default, Name(profile, nameof(profile)));

    /// <summary>The constant of <paramref name="profile"/>, ignoring case.</summary>
    /// <exception cref="ArgumentException"><paramref name="profile"/> is not one of <see cref="All"/>.</exception>
    internal static string Name(string profile, string parameter)
    {
        ArgumentNullException.ThrowIfNull(profile, parameter);
        foreach (var name in All)
        {
            if (string.Equals(name, profile, StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }
        }

        throw new ArgumentException($"'{profile}' is not a profile. The profiles are {string.Join(", ", All)}.", parameter);
    }
}
