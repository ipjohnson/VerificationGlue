using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace VerificationGlue.Data;

/// <summary>
/// The values of one list of a language, such as its last names. Each entry has a value and may have more fields,
/// such as the state of a city. A weighted list draws each entry in proportion to its weight. The first entry is the
/// plainest, and a draw of 0 picks it, so a reduced value reads plainly.
/// </summary>
public sealed class Dataset : IReadOnlyList<string>
{
    /// <summary>The name of <see cref="EnglishData.FemaleFirstNames"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string FemaleFirstName = "dataset:FemaleFirstNames";

    /// <summary>The name of <see cref="EnglishData.MaleFirstNames"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string MaleFirstName = "dataset:MaleFirstNames";

    /// <summary>The name of <see cref="EnglishData.FirstNames"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string FirstName = "dataset:FirstNames";

    /// <summary>The name of <see cref="EnglishData.LastNames"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string LastName = "dataset:LastNames";

    /// <summary>The name of <see cref="EnglishData.PlaceWords"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string PlaceWord = "dataset:PlaceWords";

    /// <summary>The name of <see cref="EnglishData.PlaceSuffixes"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string PlaceSuffix = "dataset:PlaceSuffixes";

    /// <summary>The name of <see cref="EnglishData.PlacePrefixes"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string PlacePrefix = "dataset:PlacePrefixes";

    /// <summary>The name of <see cref="EnglishData.PlaceSecondWords"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string PlaceSecondWord = "dataset:PlaceSecondWords";

    /// <summary>The name of <see cref="EnglishData.RealCities"/> for <see cref="GenerateForAttribute"/>, which replaces it with a <see cref="Dataset"/> of four fields.</summary>
    public const string RealCity = "dataset:RealCities";

    /// <summary>The name of <see cref="EnglishData.StreetTypes"/> for <see cref="GenerateForAttribute"/>, which replaces it with a <see cref="Dataset"/> of two fields.</summary>
    public const string StreetType = "dataset:StreetTypes";

    /// <summary>The name of <see cref="EnglishData.UsStates"/> for <see cref="GenerateForAttribute"/>, which replaces it with a <see cref="Dataset"/> of four fields.</summary>
    public const string UsState = "dataset:UsStates";

    /// <summary>The name of <see cref="EnglishData.Countries"/> for <see cref="GenerateForAttribute"/>, which replaces it with a <see cref="Dataset"/> of three fields.</summary>
    public const string Country = "dataset:Countries";

    /// <summary>The name of <see cref="EnglishData.Currencies"/> for <see cref="GenerateForAttribute"/>, which replaces it with a <see cref="Dataset"/> of four fields.</summary>
    public const string Currency = "dataset:Currencies";

    /// <summary>The name of <see cref="EnglishData.CompanyEndings"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string CompanyEnding = "dataset:CompanyEndings";

    /// <summary>The name of <see cref="EnglishData.Industries"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string Industry = "dataset:Industries";

    /// <summary>The name of <see cref="EnglishData.Departments"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string Department = "dataset:Departments";

    /// <summary>The name of <see cref="EnglishData.JobSeniorities"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string JobSeniority = "dataset:JobSeniorities";

    /// <summary>The name of <see cref="EnglishData.JobRoles"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string JobRole = "dataset:JobRoles";

    /// <summary>The name of <see cref="EnglishData.ProductAdjectives"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string ProductAdjective = "dataset:ProductAdjectives";

    /// <summary>The name of <see cref="EnglishData.ProductMaterials"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string ProductMaterial = "dataset:ProductMaterials";

    /// <summary>The name of <see cref="EnglishData.ProductNouns"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string ProductNoun = "dataset:ProductNouns";

    /// <summary>The name of <see cref="EnglishData.LoremWords"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string LoremWord = "dataset:LoremWords";

    /// <summary>The name of <see cref="EnglishData.PhoneFormats"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string PhoneFormat = "dataset:PhoneFormats";

    /// <summary>The name of <see cref="EnglishData.PostalCodeFormats"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string PostalCodeFormat = "dataset:PostalCodeFormats";

    /// <summary>The name of <see cref="EnglishData.StreetAddressFormats"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string StreetAddressFormat = "dataset:StreetAddressFormats";

    /// <summary>The name of <see cref="EnglishData.SecondaryAddressFormats"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string SecondaryAddressFormat = "dataset:SecondaryAddressFormats";

    /// <summary>The name of <see cref="EnglishData.EmailFormats"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string EmailFormat = "dataset:EmailFormats";

    /// <summary>The name of <see cref="EnglishData.EmailDomains"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string EmailDomain = "dataset:EmailDomains";

    /// <summary>The name of <see cref="EnglishData.RealisticEmailDomains"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string RealisticEmailDomain = "dataset:RealisticEmailDomains";

    /// <summary>The name of <see cref="EnglishData.RealisticPhoneFormats"/> for <see cref="GenerateForAttribute"/>, which replaces it with a list.</summary>
    public const string RealisticPhoneFormat = "dataset:RealisticPhoneFormats";

    private readonly string[][] _entries;
    private readonly long[]? _cumulative;

    /// <summary>A list of <paramref name="values"/> with one field each, all equally likely.</summary>
    /// <exception cref="ArgumentException"><paramref name="values"/> is empty.</exception>
    public Dataset(IReadOnlyList<string> values)
        : this(ToEntries(values), null)
    {
    }

    private Dataset(string[][] entries, long[]? cumulative)
    {
        _entries = entries;
        _cumulative = cumulative;
    }

    /// <summary>
    /// Reads a list of one entry per line, with the fields of an entry separated by a tab. When
    /// <paramref name="weighted"/> is true, the last field of each line is the entry's weight, a whole number from 1.
    /// </summary>
    /// <exception cref="FormatException">The text has no entries, or a weight is not a whole number from 1.</exception>
    public static Dataset Parse(string text, bool weighted = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n');
        if (lines is [""])
        {
            throw new FormatException("The list has no entries.");
        }

        var entries = new string[lines.Length][];
        var cumulative = weighted ? new long[lines.Length] : null;
        var total = 0L;
        for (var i = 0; i < lines.Length; i++)
        {
            var fields = lines[i].Split('\t');
            if (cumulative is null)
            {
                entries[i] = fields;
                continue;
            }

            if (fields.Length < 2
                || !long.TryParse(fields[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var weight)
                || weight < 1)
            {
                throw new FormatException($"Line {i + 1} of the list, '{lines[i]}', does not end in a weight that is a whole number from 1.");
            }

            entries[i] = fields[..^1];
            total = checked(total + weight);
            cumulative[i] = total;
        }

        return new Dataset(entries, cumulative);
    }

    /// <summary>The number of entries.</summary>
    public int Count => _entries.Length;

    /// <summary>True when the entries have weights.</summary>
    public bool IsWeighted => _cumulative is not null;

    /// <summary>The value of the entry at <paramref name="index"/>, which is its first field.</summary>
    public string this[int index] => _entries[index][0];

    /// <summary>
    /// The field at <paramref name="field"/> of the entry at <paramref name="index"/>. Field 0 is the value. The weight
    /// of a weighted list is not a field.
    /// </summary>
    public string Field(int index, int field) => _entries[index][field];

    /// <summary>The weight of the entry at <paramref name="index"/>, which is 1 in a list with no weights.</summary>
    public long Weight(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        return _cumulative is null ? 1 : _cumulative[index] - (index == 0 ? 0 : _cumulative[index - 1]);
    }

    /// <summary>
    /// The index of one entry, drawn from <paramref name="source"/> in proportion to the weights. It takes one draw,
    /// and the lower the drawn number, the nearer the entry is to the start.
    /// </summary>
    public int PickIndex(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (_cumulative is null)
        {
            return source.Int(0, Count - 1);
        }

        var drawn = source.Long(0, _cumulative[^1] - 1);
        var index = Array.BinarySearch(_cumulative, drawn);
        return index < 0 ? ~index : index + 1;
    }

    /// <summary>The value of one entry, drawn as <see cref="PickIndex"/> draws it.</summary>
    public string Pick(GenerateSource source) => this[PickIndex(source)];

    /// <inheritdoc/>
    public IEnumerator<string> GetEnumerator()
    {
        foreach (var entry in _entries)
        {
            yield return entry[0];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private static string[][] ToEntries(IReadOnlyList<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            throw new ArgumentException("The list has no entries.", nameof(values));
        }

        var entries = new string[values.Count][];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = [values[i]];
        }

        return entries;
    }
}
