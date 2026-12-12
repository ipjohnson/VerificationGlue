using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace VerificationGlue.Data;

/// <summary>
/// The English lists and rules that generated values are built from. A language pack derives from this class and
/// overrides what its language does differently, and what it does not override stays English: its lists through
/// <see cref="FindList"/>, and its rules, such as <see cref="JoinPlace"/> and <see cref="FormatAddress"/>, through
/// their virtual methods. A pack for a region derives from the pack of its language, so what <c>de-AT</c> does not
/// override comes from <c>de</c>. <see cref="LanguagePackAttribute"/> registers a pack in <see cref="Locales"/>.
/// </summary>
/// <remarks>
/// The lists are compiled into the assembly as one Brotli blob. The first read of a list expands the whole blob
/// once, and every <see cref="EnglishData"/> shares the result.
/// </remarks>
public partial class EnglishData
{
    /// <summary>The 100 most common female first names, weighted by the number of babies given each name.</summary>
    public virtual Dataset FemaleFirstNames => Find(Dataset.FemaleFirstName) ?? Lists.FemaleFirstNames;

    /// <summary>The 100 most common male first names, weighted by the number of babies given each name.</summary>
    public virtual Dataset MaleFirstNames => Find(Dataset.MaleFirstName) ?? Lists.MaleFirstNames;

    /// <summary>The female first names followed by the male first names, with their weights.</summary>
    public virtual Dataset FirstNames => Find(Dataset.FirstName) ?? Lists.FirstNames;

    /// <summary>The 200 most common last names, weighted by the number of people with each name.</summary>
    public virtual Dataset LastNames => Find(Dataset.LastName) ?? Lists.LastNames;

    /// <summary>Trees, colors and landforms that start a city or a street, such as <c>Oak</c>.</summary>
    public virtual Dataset PlaceWords => Find(Dataset.PlaceWord) ?? Lists.PlaceWords;

    /// <summary>The endings joined to a root to make a city, such as <c>ton</c> in <c>Smithton</c>.</summary>
    public virtual Dataset PlaceSuffixes => Find(Dataset.PlaceSuffix) ?? Lists.PlaceSuffixes;

    /// <summary>The words before a city, such as <c>North</c> in <c>North Smithton</c>.</summary>
    public virtual Dataset PlacePrefixes => Find(Dataset.PlacePrefix) ?? Lists.PlacePrefixes;

    /// <summary>The second words of a two-word city, such as <c>Falls</c> in <c>Harrison Falls</c>.</summary>
    public virtual Dataset PlaceSecondWords => Find(Dataset.PlaceSecondWord) ?? Lists.PlaceSecondWords;

    /// <summary>
    /// Real cities. Field 1 of each entry is the city's state, such as <c>NY</c>, and fields 2 and 3 the latitude and
    /// longitude of its centre in degrees, such as <c>40.71</c> and <c>-74.01</c>.
    /// </summary>
    public virtual Dataset RealCities => Find(Dataset.RealCity) ?? Lists.RealCities;

    /// <summary>Street types, such as <c>Street</c>. Field 1 of each entry is its abbreviation, such as <c>St</c>.</summary>
    public virtual Dataset StreetTypes => Find(Dataset.StreetType) ?? Lists.StreetTypes;

    /// <summary>
    /// The 50 US states, weighted by population. Field 1 of each entry is the state's postal abbreviation, such as
    /// <c>CA</c>, and fields 2 and 3 the lowest and highest first three digits of its ZIP codes, such as <c>900</c>
    /// and <c>961</c>.
    /// </summary>
    public virtual Dataset UsStates => Find(Dataset.UsState) ?? Lists.UsStates;

    /// <summary>
    /// The ISO 3166-1 countries and territories by their English short name, <c>United States</c> first and the rest
    /// in alphabetical order. Field 1 is the alpha-2 code, such as <c>US</c>, and field 2 the alpha-3 code, such as
    /// <c>USA</c>.
    /// </summary>
    public virtual Dataset Countries => Find(Dataset.Country) ?? Lists.Countries;

    /// <summary>
    /// The ISO 4217 currencies by their code, <c>USD</c> first and the rest in order of code, without funds and
    /// without the units that have no minor unit. Field 1 is the name, such as <c>US Dollar</c>, field 2 the numeric
    /// code, such as <c>840</c>, and field 3 the number of decimal places, such as <c>2</c>.
    /// </summary>
    public virtual Dataset Currencies => Find(Dataset.Currency) ?? Lists.Currencies;

    /// <summary>The words after a name that end a company, such as <c>Inc</c> in <c>Harrison Inc</c>.</summary>
    public virtual Dataset CompanyEndings => Find(Dataset.CompanyEnding) ?? Lists.CompanyEndings;

    /// <summary>The words after a place word that make a company, such as <c>Logistics</c> in <c>Oak Logistics</c>.</summary>
    public virtual Dataset Industries => Find(Dataset.Industry) ?? Lists.Industries;

    /// <summary>Departments, such as <c>Sales</c>, which are also the area of a job title.</summary>
    public virtual Dataset Departments => Find(Dataset.Department) ?? Lists.Departments;

    /// <summary>The words that start a job title, such as <c>Senior</c>.</summary>
    public virtual Dataset JobSeniorities => Find(Dataset.JobSeniority) ?? Lists.JobSeniorities;

    /// <summary>The words that end a job title, such as <c>Analyst</c>.</summary>
    public virtual Dataset JobRoles => Find(Dataset.JobRole) ?? Lists.JobRoles;

    /// <summary>The first words of a product name, such as <c>Ergonomic</c>.</summary>
    public virtual Dataset ProductAdjectives => Find(Dataset.ProductAdjective) ?? Lists.ProductAdjectives;

    /// <summary>The materials in a product name, such as <c>Steel</c>.</summary>
    public virtual Dataset ProductMaterials => Find(Dataset.ProductMaterial) ?? Lists.ProductMaterials;

    /// <summary>The last words of a product name, such as <c>Kettle</c>.</summary>
    public virtual Dataset ProductNouns => Find(Dataset.ProductNoun) ?? Lists.ProductNouns;

    /// <summary>200 lower-case words of Lorem ipsum, starting with <c>lorem</c>.</summary>
    public virtual Dataset LoremWords => Find(Dataset.LoremWord) ?? Lists.LoremWords;

    /// <summary>
    /// Phone number templates, each in the range reserved for fiction, 555-0100 to 555-0199. A template is the
    /// pattern of a <see cref="Template"/>.
    /// </summary>
    public virtual Dataset PhoneFormats => Find(Dataset.PhoneFormat) ?? Lists.PhoneFormats;

    /// <summary>A phone number in the range reserved for fiction. It is the first of <see cref="PhoneFormats"/>.</summary>
    public virtual Template Phone
    {
        get
        {
            var formats = PhoneFormats;
            return ReferenceEquals(formats, Lists.PhoneFormats) ? Lists.Phone : formats[0];
        }
    }

    /// <summary>Postal code templates, such as <c>#####</c>.</summary>
    public virtual Dataset PostalCodeFormats => Find(Dataset.PostalCodeFormat) ?? Lists.PostalCodeFormats;

    /// <summary>
    /// The first lines of a street address, such as <c>{number} {name} {type}</c>. Each name in braces is a part that
    /// the combination fills, and each <c>#</c> is a digit as in a <see cref="Template"/>.
    /// </summary>
    public virtual Dataset StreetAddressFormats => Find(Dataset.StreetAddressFormat) ?? Lists.StreetAddressFormats;

    /// <summary>The second lines of a street address, such as <c>Apt ###</c>.</summary>
    public virtual Dataset SecondaryAddressFormats => Find(Dataset.SecondaryAddressFormat) ?? Lists.SecondaryAddressFormats;

    /// <summary>Email templates, such as <c>{first}.{last}@{domain}</c>. Each name in braces is a part that the combination fills.</summary>
    public virtual Dataset EmailFormats => Find(Dataset.EmailFormat) ?? Lists.EmailFormats;

    /// <summary>The domains reserved for examples that an email uses, such as <c>example.com</c>.</summary>
    public virtual Dataset EmailDomains => Find(Dataset.EmailDomain) ?? Lists.EmailDomains;

    /// <summary>
    /// The <c>.com</c> domains of common email providers, such as <c>gmail.com</c>, which the
    /// <see cref="Profiles.Realistic"/> profile uses in place of <see cref="EmailDomains"/>.
    /// </summary>
    public virtual Dataset RealisticEmailDomains => Find(Dataset.RealisticEmailDomain) ?? Lists.RealisticEmailDomains;

    /// <summary>
    /// Phone number templates outside the range reserved for fiction, such as <c>(2#4) 3#6-####</c>, which the
    /// <see cref="Profiles.Realistic"/> profile uses in place of <see cref="PhoneFormats"/>. Each fixes the first and
    /// last digit of the area code and of the exchange, so no area code starts with 0, 1, 3, 5 or 9, no exchange starts
    /// with 0, 1 or 5, and neither ends in <c>11</c>.
    /// </summary>
    public virtual Dataset RealisticPhoneFormats => Find(Dataset.RealisticPhoneFormat) ?? Lists.RealisticPhoneFormats;

    /// <summary>
    /// A copy of this data whose <see cref="EmailDomains"/> are its <see cref="RealisticEmailDomains"/> and whose
    /// <see cref="PhoneFormats"/> are its <see cref="RealisticPhoneFormats"/>, as <see cref="WithLists"/> makes it.
    /// <see cref="Locales.For(GenerateContext)"/> gives it under <see cref="Profiles.Realistic"/>.
    /// </summary>
    internal EnglishData Realistic
    {
        get
        {
            if (Volatile.Read(ref _realistic) is { } realistic)
            {
                return realistic;
            }

            var lists = new Dictionary<string, Dataset>(StringComparer.Ordinal)
            {
                [Dataset.EmailDomain] = RealisticEmailDomains,
                [Dataset.PhoneFormat] = RealisticPhoneFormats,
            };
            return Interlocked.CompareExchange(ref _realistic, WithLists(lists), null) ?? _realistic;
        }
    }

    /// <summary>
    /// The tokens of member and type names that guessing reads, such as <c>email</c> and <c>qty</c>. Field 1 is the
    /// token's kind: <c>pattern</c>, <c>alias</c>, <c>prefix</c>, <c>modifier</c>, <c>unit</c> or <c>context</c>.
    /// Field 2 is its meaning, such as the pattern <c>email</c> or the token <c>quantity</c> that <c>qty</c> stands for.
    /// </summary>
    public virtual Dataset NameTokens => Lists.NameTokens;

    /// <summary>
    /// A copy of this data whose lists that <paramref name="lists"/> names, by their <see cref="Dataset"/> constant,
    /// are those lists. The other lists and every rule stay as this data has them, so the replacements apply on top of
    /// a language pack. The plans that the generator writes call it with the lists that <see cref="GenerateForAttribute"/>
    /// providers replace. A second call with the same dictionary returns the same copy.
    /// </summary>
    /// <exception cref="ArgumentException">A key of <paramref name="lists"/> is not a <see cref="Dataset"/> constant of a built-in list.</exception>
    public EnglishData WithLists(IReadOnlyDictionary<string, Dataset> lists)
    {
        ArgumentNullException.ThrowIfNull(lists);
        if (lists.Count == 0)
        {
            return this;
        }

        if (_copies.TryGetValue(lists, out var known))
        {
            return known;
        }

        var replaced = new Dictionary<string, Dataset>(StringComparer.Ordinal);
        if (_replaced is not null)
        {
            foreach (var (name, list) in _replaced)
            {
                replaced[name] = list;
            }
        }

        foreach (var (name, list) in lists)
        {
            if (!LanguageLists.IsList(name))
            {
                throw new ArgumentException($"'{name}' is not the Dataset constant of a built-in list, such as Dataset.LastName.", nameof(lists));
            }

            replaced[name] = list ?? throw new ArgumentException($"The list of '{name}' is null.", nameof(lists));
        }

        var copy = (EnglishData)MemberwiseClone();
        copy._realistic = null;
        copy._replaced = replaced;
        copy._copies = new ConditionalWeakTable<IReadOnlyDictionary<string, Dataset>, EnglishData>();
        return _copies.GetValue(lists, _ => copy);
    }

    /// <summary>
    /// The list of this language that the <see cref="Dataset"/> constant <paramref name="name"/> names, such as
    /// <see cref="Dataset.LastName"/>, or null to keep the list of the class this one derives from. Each list property
    /// reads it, so a language pack overrides this method to give the lists of its blob through
    /// <see cref="LanguageLists.Find"/>, and calls the base method for the lists its blob does not hold. A list that a
    /// <see cref="WithLists"/> copy replaces is not read from it.
    /// </summary>
    /// <param name="name">A <see cref="Dataset"/> constant, such as <see cref="Dataset.LastName"/>.</param>
    protected virtual Dataset? FindList(string name) => null;

    /// <summary>The text of each list in the blob, by the name of its file without the extension.</summary>
    internal static IReadOnlyDictionary<string, string> ExpandBlob() => LanguageLists.Expand(Blob, BlobLength);

    private Dataset? Find(string name) =>
        _replaced is not null && _replaced.TryGetValue(name, out var list) ? list : FindList(name);

    private Dictionary<string, Dataset>? _replaced;

    private EnglishData? _realistic;

    private ConditionalWeakTable<IReadOnlyDictionary<string, Dataset>, EnglishData> _copies = new();

    private static class Lists
    {
        private static readonly LanguageLists s_english = new(Blob, BlobLength);

        internal static readonly Dataset FemaleFirstNames = s_english.Find(Dataset.FemaleFirstName)!;
        internal static readonly Dataset MaleFirstNames = s_english.Find(Dataset.MaleFirstName)!;
        internal static readonly Dataset FirstNames = s_english.Find(Dataset.FirstName)!;
        internal static readonly Dataset LastNames = s_english.Find(Dataset.LastName)!;
        internal static readonly Dataset PlaceWords = s_english.Find(Dataset.PlaceWord)!;
        internal static readonly Dataset PlaceSuffixes = s_english.Find(Dataset.PlaceSuffix)!;
        internal static readonly Dataset PlacePrefixes = s_english.Find(Dataset.PlacePrefix)!;
        internal static readonly Dataset PlaceSecondWords = s_english.Find(Dataset.PlaceSecondWord)!;
        internal static readonly Dataset RealCities = s_english.Find(Dataset.RealCity)!;
        internal static readonly Dataset StreetTypes = s_english.Find(Dataset.StreetType)!;
        internal static readonly Dataset UsStates = s_english.Find(Dataset.UsState)!;
        internal static readonly Dataset Countries = s_english.Find(Dataset.Country)!;
        internal static readonly Dataset Currencies = s_english.Find(Dataset.Currency)!;
        internal static readonly Dataset CompanyEndings = s_english.Find(Dataset.CompanyEnding)!;
        internal static readonly Dataset Industries = s_english.Find(Dataset.Industry)!;
        internal static readonly Dataset Departments = s_english.Find(Dataset.Department)!;
        internal static readonly Dataset JobSeniorities = s_english.Find(Dataset.JobSeniority)!;
        internal static readonly Dataset JobRoles = s_english.Find(Dataset.JobRole)!;
        internal static readonly Dataset ProductAdjectives = s_english.Find(Dataset.ProductAdjective)!;
        internal static readonly Dataset ProductMaterials = s_english.Find(Dataset.ProductMaterial)!;
        internal static readonly Dataset ProductNouns = s_english.Find(Dataset.ProductNoun)!;
        internal static readonly Dataset LoremWords = s_english.Find(Dataset.LoremWord)!;
        internal static readonly Dataset PhoneFormats = s_english.Find(Dataset.PhoneFormat)!;
        internal static readonly Template Phone = PhoneFormats[0];
        internal static readonly Dataset PostalCodeFormats = s_english.Find(Dataset.PostalCodeFormat)!;
        internal static readonly Dataset StreetAddressFormats = s_english.Find(Dataset.StreetAddressFormat)!;
        internal static readonly Dataset SecondaryAddressFormats = s_english.Find(Dataset.SecondaryAddressFormat)!;
        internal static readonly Dataset EmailFormats = s_english.Find(Dataset.EmailFormat)!;
        internal static readonly Dataset EmailDomains = s_english.Find(Dataset.EmailDomain)!;
        internal static readonly Dataset RealisticEmailDomains = s_english.Find(Dataset.RealisticEmailDomain)!;
        internal static readonly Dataset RealisticPhoneFormats = s_english.Find(Dataset.RealisticPhoneFormat)!;
        internal static readonly Dataset NameTokens = s_english.File("name-tokens")!;
    }
}
