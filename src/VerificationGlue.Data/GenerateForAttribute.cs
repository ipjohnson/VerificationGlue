using System;

namespace VerificationGlue.Data;

/// <summary>
/// Makes a static method <c>T M(GenerateContext)</c> or a static list of <c>T</c> a provider. The plan of each type in
/// the project calls it directly for each member that it matches. With a name, it matches a member of type <c>T</c>
/// whose name matches, ignoring case, where <c>*</c> stands for any characters. Without a name, it matches each value of
/// type <c>T</c>. A list gives one of its values. With the name of a <see cref="Dataset"/> constant, such as
/// <see cref="Dataset.FirstName"/>, a list of strings replaces that built-in list, for every language or for
/// <see cref="Culture"/>.
/// </summary>
/// <remarks>
/// A generator attribute on the member or on its type wins over a provider. A provider with an exact name wins over one
/// with a <c>*</c>, which wins over one without a name. Two providers that match one value at the same rank are the build
/// error VGD0011, and a provider of the wrong shape is VGD0010. A library shares its providers with the projects that
/// reference it through <see cref="GenerateProvidersAttribute"/>.
/// </remarks>
/// <example>
/// <code>
/// [GenerateFor("*Sku")]
/// public static string Sku(GenerateContext c) => $"SKU-{c.Source.Int(1000, 9999)}";
///
/// [GenerateFor(Dataset.FirstName, Culture = "fr")]
/// public static readonly string[] FrenchFirstNames = ["Camille", "Louis", "Chloé"];
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true)]
public sealed class GenerateForAttribute : Attribute
{
    /// <summary>A provider for each value of the type that the method returns or that the list holds.</summary>
    public GenerateForAttribute()
    {
    }

    /// <summary>A provider for each member named <paramref name="name"/>, or the replacement of the built-in list that a <see cref="Dataset"/> constant names.</summary>
    /// <param name="name">A member name, where <c>*</c> stands for any characters, such as <c>*Sku</c>, or a <see cref="Dataset"/> constant.</param>
    public GenerateForAttribute(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
    }

    /// <summary>The member name or the <see cref="Dataset"/> constant, or null for a provider by type.</summary>
    public string? Name { get; }

    /// <summary>
    /// The language whose built-in list a list replaces, such as <c>fr</c>, which also covers <c>fr-CA</c>. Null
    /// replaces it for every language. It applies only with a <see cref="Dataset"/> constant.
    /// </summary>
    public string? Culture { get; init; }
}
