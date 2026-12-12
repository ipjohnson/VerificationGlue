using System;
using System.Collections.Generic;
using System.IO.Compression;
using System.Text;

namespace VerificationGlue.Data;

/// <summary>
/// The lists of one language, expanded from the Brotli blob that <c>eng/DataBlob</c> writes from its list files. A
/// language pack keeps one in a static field and returns <see cref="Find"/> from its override of
/// <see cref="EnglishData.FindList"/>, so each list its files hold replaces the English one.
/// </summary>
/// <remarks>
/// The file of each list has the name of the English file, such as <c>last-names.txt</c> for
/// <see cref="Dataset.LastName"/>. <see cref="Dataset.FirstName"/> is the female first names followed by the male
/// first names. The lists of first names, last names and states are weighted, so the last field of each line is its
/// weight.
/// </remarks>
/// <example>
/// <code>
/// public partial class GermanData : EnglishData
/// {
///     private static class Lists
///     {
///         internal static readonly LanguageLists Value = new(Blob, BlobLength);
///     }
///
///     protected override Dataset? FindList(string name) => Lists.Value.Find(name) ?? base.FindList(name);
/// }
/// </code>
/// </example>
public sealed class LanguageLists
{
    /// <summary>The files of each list that a <see cref="Dataset"/> constant names, and whether the list is weighted.</summary>
    private static readonly Dictionary<string, (string[] Files, bool Weighted)> s_files = new(StringComparer.Ordinal)
    {
        [Dataset.FemaleFirstName] = (["first-names-female"], true),
        [Dataset.MaleFirstName] = (["first-names-male"], true),
        [Dataset.FirstName] = (["first-names-female", "first-names-male"], true),
        [Dataset.LastName] = (["last-names"], true),
        [Dataset.PlaceWord] = (["place-words"], false),
        [Dataset.PlaceSuffix] = (["place-suffixes"], false),
        [Dataset.PlacePrefix] = (["place-prefixes"], false),
        [Dataset.PlaceSecondWord] = (["place-second-words"], false),
        [Dataset.RealCity] = (["real-cities"], false),
        [Dataset.StreetType] = (["street-types"], false),
        [Dataset.UsState] = (["us-states"], true),
        [Dataset.Country] = (["countries"], false),
        [Dataset.Currency] = (["currencies"], false),
        [Dataset.CompanyEnding] = (["company-endings"], false),
        [Dataset.Industry] = (["industries"], false),
        [Dataset.Department] = (["departments"], false),
        [Dataset.JobSeniority] = (["job-seniorities"], false),
        [Dataset.JobRole] = (["job-roles"], false),
        [Dataset.ProductAdjective] = (["product-adjectives"], false),
        [Dataset.ProductMaterial] = (["product-materials"], false),
        [Dataset.ProductNoun] = (["product-nouns"], false),
        [Dataset.LoremWord] = (["lorem-words"], false),
        [Dataset.PhoneFormat] = (["phone-formats"], false),
        [Dataset.PostalCodeFormat] = (["postal-code-formats"], false),
        [Dataset.StreetAddressFormat] = (["street-address-formats"], false),
        [Dataset.SecondaryAddressFormat] = (["secondary-address-formats"], false),
        [Dataset.EmailFormat] = (["email-formats"], false),
        [Dataset.EmailDomain] = (["email-domains"], false),
        [Dataset.RealisticEmailDomain] = (["realistic-email-domains"], false),
        [Dataset.RealisticPhoneFormat] = (["realistic-phone-formats"], false),
    };

    private readonly IReadOnlyDictionary<string, string> _text;
    private readonly Dictionary<string, Dataset> _lists = new(StringComparer.Ordinal);

    /// <summary>
    /// Expands <paramref name="blob"/>, which holds <paramref name="length"/> bytes of text, and reads each list that a
    /// <see cref="Dataset"/> constant names from the files it holds.
    /// </summary>
    /// <param name="blob">The <c>Blob</c> property that <c>eng/DataBlob</c> writes.</param>
    /// <param name="length">The <c>BlobLength</c> constant that <c>eng/DataBlob</c> writes.</param>
    /// <exception cref="InvalidOperationException">The blob does not expand to <paramref name="length"/> bytes.</exception>
    /// <exception cref="FormatException">A list file has no entries, or a line of a weighted list does not end in a weight.</exception>
    public LanguageLists(ReadOnlySpan<byte> blob, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        _text = Expand(blob, length);
        foreach (var (name, (files, weighted)) in s_files)
        {
            var text = new List<string>(files.Length);
            foreach (var file in files)
            {
                if (_text.TryGetValue(file, out var lines))
                {
                    text.Add(lines);
                }
            }

            if (text.Count > 0)
            {
                _lists.Add(name, Dataset.Parse(string.Join("\n", text), weighted));
            }
        }
    }

    /// <summary>The names of the files in the blob, without their extension.</summary>
    public IEnumerable<string> Files => _text.Keys;

    /// <summary>
    /// The list that the <see cref="Dataset"/> constant <paramref name="name"/> names, such as
    /// <see cref="Dataset.LastName"/>, or null when the blob holds no file of it.
    /// </summary>
    public Dataset? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _lists.TryGetValue(name, out var list) ? list : null;
    }

    /// <summary>
    /// The list of the file <paramref name="file"/>, without its extension, for a list of the language that no
    /// <see cref="Dataset"/> constant names. Null when the blob holds no such file. Each call reads the file again.
    /// </summary>
    /// <param name="file">The name of the file without its extension, such as <c>states</c>.</param>
    /// <param name="weighted">Whether the last field of each line is the entry's weight.</param>
    /// <exception cref="FormatException">A line of a weighted list does not end in a weight.</exception>
    public Dataset? File(string file, bool weighted = false)
    {
        ArgumentNullException.ThrowIfNull(file);
        return _text.TryGetValue(file, out var text) ? Dataset.Parse(text, weighted) : null;
    }

    /// <summary>True when <paramref name="name"/> is a <see cref="Dataset"/> constant of a built-in list.</summary>
    internal static bool IsList(string name) => s_files.ContainsKey(name);

    /// <summary>The text of each file in the blob, by its name without the extension.</summary>
    internal static IReadOnlyDictionary<string, string> Expand(ReadOnlySpan<byte> blob, int length)
    {
        var text = new byte[length];
        if (!BrotliDecoder.TryDecompress(blob, text, out var written) || written != length)
        {
            throw new InvalidOperationException($"The blob of a language did not expand to its length of {length} bytes.");
        }

        var parts = Encoding.UTF8.GetString(text).Split('\0');
        var files = new Dictionary<string, string>(parts.Length / 2, StringComparer.Ordinal);
        for (var i = 0; i + 1 < parts.Length; i += 2)
        {
            files.Add(parts[i], parts[i + 1]);
        }

        return files;
    }
}
