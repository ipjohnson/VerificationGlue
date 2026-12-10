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

    /// <summary>A phone number in the range reserved for fiction, 555-0100 to 555-0199.</summary>
    public virtual Template Phone => "(###) 555-01##";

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

        private static Dataset Weighted(string name) => Dataset.Parse(s_text[name], weighted: true);
    }
}
