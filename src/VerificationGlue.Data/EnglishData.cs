using System;
using System.Collections.Generic;
using System.IO.Compression;
using System.Text;

namespace VerificationGlue.Data;

/// <summary>
/// The English lists and rules that generated values are built from. A language pack derives from this class and
/// overrides what its language does differently, and what it does not override stays English.
/// </summary>
/// <remarks>
/// The lists are compiled into the assembly as one Brotli blob. The first read of a list expands the whole blob
/// once, and every <see cref="EnglishData"/> shares the result.
/// </remarks>
public partial class EnglishData
{
    /// <summary>The 100 most common female first names, weighted by the number of babies given each name.</summary>
    public virtual Dataset FemaleFirstNames => Lists.FemaleFirstNames;

    /// <summary>The 100 most common male first names, weighted by the number of babies given each name.</summary>
    public virtual Dataset MaleFirstNames => Lists.MaleFirstNames;

    /// <summary>The female first names followed by the male first names, with their weights.</summary>
    public virtual Dataset FirstNames => Lists.FirstNames;

    /// <summary>The 200 most common last names, weighted by the number of people with each name.</summary>
    public virtual Dataset LastNames => Lists.LastNames;

    /// <summary>Trees, colors and landforms that start a city or a street, such as <c>Oak</c>.</summary>
    public virtual Dataset PlaceWords => Lists.PlaceWords;

    /// <summary>The endings joined to a root to make a city, such as <c>ton</c> in <c>Smithton</c>.</summary>
    public virtual Dataset PlaceSuffixes => Lists.PlaceSuffixes;

    /// <summary>The words before a city, such as <c>North</c> in <c>North Smithton</c>.</summary>
    public virtual Dataset PlacePrefixes => Lists.PlacePrefixes;

    /// <summary>The second words of a two-word city, such as <c>Falls</c> in <c>Harrison Falls</c>.</summary>
    public virtual Dataset PlaceSecondWords => Lists.PlaceSecondWords;

    /// <summary>Real cities. Field 1 of each entry is the city's state, such as <c>NY</c>.</summary>
    public virtual Dataset RealCities => Lists.RealCities;

    /// <summary>Street types, such as <c>Street</c>. Field 1 of each entry is its abbreviation, such as <c>St</c>.</summary>
    public virtual Dataset StreetTypes => Lists.StreetTypes;

    /// <summary>
    /// The 50 US states, weighted by population. Field 1 of each entry is the state's postal abbreviation, such as
    /// <c>CA</c>.
    /// </summary>
    public virtual Dataset UsStates => Lists.UsStates;

    /// <summary>
    /// The ISO 3166-1 countries and territories by their English short name, <c>United States</c> first and the rest
    /// in alphabetical order. Field 1 is the alpha-2 code, such as <c>US</c>, and field 2 the alpha-3 code, such as
    /// <c>USA</c>.
    /// </summary>
    public virtual Dataset Countries => Lists.Countries;

    /// <summary>
    /// The ISO 4217 currencies by their code, <c>USD</c> first and the rest in order of code, without funds and
    /// without the units that have no minor unit. Field 1 is the name, such as <c>US Dollar</c>, field 2 the numeric
    /// code, such as <c>840</c>, and field 3 the number of decimal places, such as <c>2</c>.
    /// </summary>
    public virtual Dataset Currencies => Lists.Currencies;

    /// <summary>The words after a name that end a company, such as <c>Inc</c> in <c>Harrison Inc</c>.</summary>
    public virtual Dataset CompanyEndings => Lists.CompanyEndings;

    /// <summary>The words after a place word that make a company, such as <c>Logistics</c> in <c>Oak Logistics</c>.</summary>
    public virtual Dataset Industries => Lists.Industries;

    /// <summary>Departments, such as <c>Sales</c>, which are also the area of a job title.</summary>
    public virtual Dataset Departments => Lists.Departments;

    /// <summary>The words that start a job title, such as <c>Senior</c>.</summary>
    public virtual Dataset JobSeniorities => Lists.JobSeniorities;

    /// <summary>The words that end a job title, such as <c>Analyst</c>.</summary>
    public virtual Dataset JobRoles => Lists.JobRoles;

    /// <summary>The first words of a product name, such as <c>Ergonomic</c>.</summary>
    public virtual Dataset ProductAdjectives => Lists.ProductAdjectives;

    /// <summary>The materials in a product name, such as <c>Steel</c>.</summary>
    public virtual Dataset ProductMaterials => Lists.ProductMaterials;

    /// <summary>The last words of a product name, such as <c>Kettle</c>.</summary>
    public virtual Dataset ProductNouns => Lists.ProductNouns;

    /// <summary>200 lower-case words of Lorem ipsum, starting with <c>lorem</c>.</summary>
    public virtual Dataset LoremWords => Lists.LoremWords;

    /// <summary>
    /// Phone number templates, each in the range reserved for fiction, 555-0100 to 555-0199. A template is the
    /// pattern of a <see cref="Template"/>.
    /// </summary>
    public virtual Dataset PhoneFormats => Lists.PhoneFormats;

    /// <summary>A phone number in the range reserved for fiction. It is the first of <see cref="PhoneFormats"/>.</summary>
    public virtual Template Phone => Lists.Phone;

    /// <summary>Postal code templates, such as <c>#####</c>.</summary>
    public virtual Dataset PostalCodeFormats => Lists.PostalCodeFormats;

    /// <summary>
    /// The first lines of a street address, such as <c>{number} {name} {type}</c>. Each name in braces is a part that
    /// the combination fills, and each <c>#</c> is a digit as in a <see cref="Template"/>.
    /// </summary>
    public virtual Dataset StreetAddressFormats => Lists.StreetAddressFormats;

    /// <summary>The second lines of a street address, such as <c>Apt ###</c>.</summary>
    public virtual Dataset SecondaryAddressFormats => Lists.SecondaryAddressFormats;

    /// <summary>Email templates, such as <c>{first}.{last}@{domain}</c>. Each name in braces is a part that the combination fills.</summary>
    public virtual Dataset EmailFormats => Lists.EmailFormats;

    /// <summary>The domains reserved for examples that an email uses, such as <c>example.com</c>.</summary>
    public virtual Dataset EmailDomains => Lists.EmailDomains;

    /// <summary>
    /// The tokens of member and type names that guessing reads, such as <c>email</c> and <c>qty</c>. Field 1 is the
    /// token's kind: <c>pattern</c>, <c>alias</c>, <c>prefix</c>, <c>modifier</c>, <c>unit</c> or <c>context</c>.
    /// Field 2 is its meaning, such as the pattern <c>email</c> or the token <c>quantity</c> that <c>qty</c> stands for.
    /// </summary>
    public virtual Dataset NameTokens => Lists.NameTokens;

    /// <summary>A city made of <paramref name="root"/> and <paramref name="suffix"/>, such as <c>Smithton</c>.</summary>
    public virtual string JoinPlace(string root, string suffix)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(suffix);
        return root + suffix.ToLowerInvariant();
    }

    /// <summary>The text of each list in the blob, by the name of its file without the extension.</summary>
    internal static IReadOnlyDictionary<string, string> ExpandBlob()
    {
        var text = new byte[BlobLength];
        if (!BrotliDecoder.TryDecompress(Blob, text, out var written) || written != BlobLength)
        {
            throw new InvalidOperationException("The English data did not expand to its length.");
        }

        var parts = Encoding.UTF8.GetString(text).Split('\0');
        var lists = new Dictionary<string, string>(parts.Length / 2, StringComparer.Ordinal);
        for (var i = 0; i + 1 < parts.Length; i += 2)
        {
            lists.Add(parts[i], parts[i + 1]);
        }

        return lists;
    }

    private static class Lists
    {
        private static readonly IReadOnlyDictionary<string, string> s_text = ExpandBlob();

        internal static readonly Dataset FemaleFirstNames = Weighted("first-names-female");
        internal static readonly Dataset MaleFirstNames = Weighted("first-names-male");
        internal static readonly Dataset FirstNames = Dataset.Parse(s_text["first-names-female"] + "\n" + s_text["first-names-male"], weighted: true);
        internal static readonly Dataset LastNames = Weighted("last-names");
        internal static readonly Dataset PlaceWords = Dataset.Parse(s_text["place-words"]);
        internal static readonly Dataset PlaceSuffixes = Dataset.Parse(s_text["place-suffixes"]);
        internal static readonly Dataset PlacePrefixes = Dataset.Parse(s_text["place-prefixes"]);
        internal static readonly Dataset PlaceSecondWords = Dataset.Parse(s_text["place-second-words"]);
        internal static readonly Dataset RealCities = Dataset.Parse(s_text["real-cities"]);
        internal static readonly Dataset StreetTypes = Dataset.Parse(s_text["street-types"]);
        internal static readonly Dataset UsStates = Weighted("us-states");
        internal static readonly Dataset Countries = Dataset.Parse(s_text["countries"]);
        internal static readonly Dataset Currencies = Dataset.Parse(s_text["currencies"]);
        internal static readonly Dataset CompanyEndings = Dataset.Parse(s_text["company-endings"]);
        internal static readonly Dataset Industries = Dataset.Parse(s_text["industries"]);
        internal static readonly Dataset Departments = Dataset.Parse(s_text["departments"]);
        internal static readonly Dataset JobSeniorities = Dataset.Parse(s_text["job-seniorities"]);
        internal static readonly Dataset JobRoles = Dataset.Parse(s_text["job-roles"]);
        internal static readonly Dataset ProductAdjectives = Dataset.Parse(s_text["product-adjectives"]);
        internal static readonly Dataset ProductMaterials = Dataset.Parse(s_text["product-materials"]);
        internal static readonly Dataset ProductNouns = Dataset.Parse(s_text["product-nouns"]);
        internal static readonly Dataset LoremWords = Dataset.Parse(s_text["lorem-words"]);
        internal static readonly Dataset PhoneFormats = Dataset.Parse(s_text["phone-formats"]);
        internal static readonly Template Phone = PhoneFormats[0];
        internal static readonly Dataset PostalCodeFormats = Dataset.Parse(s_text["postal-code-formats"]);
        internal static readonly Dataset StreetAddressFormats = Dataset.Parse(s_text["street-address-formats"]);
        internal static readonly Dataset SecondaryAddressFormats = Dataset.Parse(s_text["secondary-address-formats"]);
        internal static readonly Dataset EmailFormats = Dataset.Parse(s_text["email-formats"]);
        internal static readonly Dataset EmailDomains = Dataset.Parse(s_text["email-domains"]);
        internal static readonly Dataset NameTokens = Dataset.Parse(s_text["name-tokens"]);

        private static Dataset Weighted(string name) => Dataset.Parse(s_text[name], weighted: true);
    }
}
