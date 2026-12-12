using System;
using System.Globalization;
using System.Text;

namespace VerificationGlue.Data.Locale.De;

/// <summary>
/// The German language pack. A value made under <c>[Culture("de-DE")]</c>, <c>Generate.Scope(culture: "de")</c> or
/// any other <c>de</c> culture reads its lists and rules: German first and last names, cities such as
/// <c>Müllersdorf</c>, streets with the type after the name such as <c>Lindenstraße 12</c>, the 16 states, five-digit
/// postal codes and phone numbers in the blocks that the Bundesnetzagentur reserves for films and drama. The other
/// lists, such as <see cref="EnglishData.Countries"/> and <see cref="EnglishData.Departments"/>, stay English.
/// </summary>
/// <remarks>
/// The lists are the files in <c>de/</c>, compiled into the assembly as one Brotli blob. A pack for a region, such
/// as <c>de-AT</c>, derives from this class and overrides what the region does differently.
/// </remarks>
[LanguagePack("de")]
public partial class GermanData : EnglishData
{
    /// <summary>
    /// A city. The first draw makes one city in five a real one from <see cref="EnglishData.RealCities"/>. The others
    /// join a root, a last name or a place word, to a suffix with <see cref="JoinPlace"/>, such as
    /// <c>Müllersdorf</c>, in one of three forms: the joined name alone, a word from
    /// <see cref="EnglishData.PlacePrefixes"/> before it, such as <c>Bad Lindenheim</c>, or a word from
    /// <see cref="EnglishData.PlaceSecondWords"/> after it, such as <c>Schmidtsfeld am Main</c>. A draw of 0 at each
    /// step gives <c>Müllersdorf</c>.
    /// </summary>
    public override string City(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Int(0, 4) == 4)
        {
            return RealCities.Pick(source);
        }

        var form = source.Int(0, 5);
        var root = source.Bool() ? PlaceWords.Pick(source) : LastNames.Pick(source);
        var city = JoinPlace(root, PlaceSuffixes.Pick(source));
        return form switch
        {
            <= 3 => city,
            4 => PlacePrefixes.Pick(source) + " " + city,
            _ => city + " " + PlaceSecondWords.Pick(source),
        };
    }

    /// <summary>
    /// A city made of <paramref name="root"/> and <paramref name="suffix"/> in lower case, joined as German place
    /// names are. A suffix that starts with a vowel, such as <c>ingen</c>, follows the root without a final <c>en</c>
    /// or <c>e</c>, so <c>Linden</c> gives <c>Lindingen</c>. Otherwise a root that ends in <c>en</c> takes the suffix
    /// directly, as in <c>Lindenberg</c>, a root that ends in <c>e</c> takes an <c>n</c>, as in <c>Schulzendorf</c>,
    /// a root that ends in <c>s</c>, <c>ß</c>, <c>x</c> or <c>z</c> takes the suffix directly, as in
    /// <c>Fuchsberg</c>, and any other root takes the linking <c>s</c>, as in <c>Müllersdorf</c>.
    /// </summary>
    public override string JoinPlace(string root, string suffix)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(suffix);
        var lower = suffix.ToLowerInvariant();
        if (lower.Length == 0 || root.Length == 0)
        {
            return root + lower;
        }

        if (IsVowel(lower[0]))
        {
            var stem = root.Length > 3 && EndsWith(root, "en") ? root[..^2] : root.Length > 2 && EndsWith(root, "e") ? root[..^1] : root;
            return stem + lower;
        }

        if (EndsWith(root, "en"))
        {
            return root + lower;
        }

        if (EndsWith(root, "e"))
        {
            return root + "n" + lower;
        }

        return char.ToLowerInvariant(root[^1]) is 's' or 'ß' or 'x' or 'z' ? root + lower : root + "s" + lower;
    }

    /// <summary>
    /// The first line of a street address from one of <see cref="EnglishData.StreetAddressFormats"/>, with the type
    /// after the name and the house number last, such as <c>Lindenstraße 12</c> or <c>Müllerstr. 7</c>. The format is
    /// drawn first, then each part in the order the format names it. The name is a last name or a place word, and the
    /// house number is from 1 to 199. A draw of 0 at each step gives <c>Müllerstraße 1</c>.
    /// </summary>
    public override string Street(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FillFormat(StreetAddressFormats.Pick(source), source, part => part switch
        {
            "number" => source.Int(1, 199).ToString(CultureInfo.InvariantCulture),
            "name" => source.Bool() ? PlaceWords.Pick(source) : LastNames.Pick(source),
            "ordinal" => Ordinal(source.Int(1, 99)),
            "type" => StreetTypes.Pick(source),
            "abbreviation" => StreetTypes.Field(StreetTypes.PickIndex(source), 1),
            _ => null,
        });
    }

    /// <summary>
    /// A district, such as <c>Landkreis Müllersdorf</c>: the word <c>Landkreis</c> and a last name joined to a drawn
    /// suffix with <see cref="JoinPlace"/>.
    /// </summary>
    public override string County(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var root = LastNames.Pick(source);
        return "Landkreis " + JoinPlace(root, PlaceSuffixes.Pick(source));
    }

    /// <summary>
    /// An address in Germany whose city and state agree. The city is drawn first, as <see cref="City"/> draws it.
    /// When it is one of <see cref="EnglishData.RealCities"/> and its state is in <see cref="EnglishData.UsStates"/>,
    /// which holds the 16 German states, the state is that city's, and otherwise the state is drawn. The street is
    /// drawn next, then the postal code as <see cref="EnglishData.PostalCode"/> draws it, so it need not be one of the
    /// city's. The point is within 0.02 degrees of the city when it is real, and otherwise of the state's capital.
    /// </summary>
    public override PostalAddress Address(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var city = City(source);
        var real = IndexOf(RealCities, 0, city);
        var state = real >= 0 ? IndexOf(UsStates, 1, RealCities.Field(real, 1)) : -1;
        if (state < 0)
        {
            real = -1;
            state = UsStates.PickIndex(source);
        }

        var street = Street(source);
        var postalCode = PostalCode(source);
        var (list, at) = real >= 0 ? (RealCities, real) : (UsStates, state);
        var latitude = Math.Round(Real(list.Field(at, 2)) + source.Double(-0.02, 0.02), 6);
        var longitude = Math.Round(Real(list.Field(at, 3)) + source.Double(-0.02, 0.02), 6);
        return new PostalAddress(street, city, UsStates[state], UsStates.Field(state, 1), postalCode, "Deutschland", "DE", latitude, longitude);
    }

    /// <summary>
    /// The parts of an address on one line in the German order, <c>{street}, {postalCode} {city}</c>, such as
    /// <c>Lindenstraße 12, 10115 Müllersdorf</c>. A German address leaves out the state.
    /// </summary>
    public override string FormatAddress(string street, string city, string state, string postalCode)
    {
        ArgumentNullException.ThrowIfNull(street);
        ArgumentNullException.ThrowIfNull(city);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(postalCode);
        return street + ", " + postalCode + " " + city;
    }

    /// <summary>
    /// An email built as <see cref="EnglishData"/> builds it, after <c>ä</c>, <c>ö</c> and <c>ü</c> in each name are
    /// written <c>ae</c>, <c>oe</c> and <c>ue</c> and <c>ß</c> is written <c>ss</c>, so <c>Jürgen Weiß</c> gives
    /// <c>juergen.weiss@example.com</c>.
    /// </summary>
    public override string Email(GenerateSource source, string first, string last)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(last);
        return base.Email(source, Latin(first), Latin(last));
    }

    /// <summary>An email at <paramref name="domain"/>, with each name written as the overload without a domain writes it.</summary>
    public override string Email(GenerateSource source, string first, string last, string domain)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(last);
        return base.Email(source, Latin(first), Latin(last), domain);
    }

    /// <summary>A username built as <see cref="EnglishData"/> builds it, with each name written as <see cref="Email(GenerateSource, string, string)"/> writes it.</summary>
    public override string Username(GenerateSource source, string first, string last)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(last);
        return base.Username(source, Latin(first), Latin(last));
    }

    /// <summary>
    /// The domain of one company's emails: a drawn last name, written as <see cref="Email(GenerateSource, string, string)"/>
    /// writes it and in lower case, under one of <see cref="EnglishData.EmailDomains"/>, such as
    /// <c>mueller.example.com</c>.
    /// </summary>
    public override string CompanyDomain(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var name = LastNames.Pick(source);
        return LocalName(name) + "." + EmailDomains.Pick(source);
    }

    /// <summary>The ordinal of <paramref name="number"/> with a full stop, such as <c>1.</c>.</summary>
    protected override string Ordinal(int number) => number.ToString(CultureInfo.InvariantCulture) + ".";

    /// <summary>The list of the German blob that <paramref name="name"/> names, or the English one when the blob holds none.</summary>
    protected override Dataset? FindList(string name) => Lists.Value.Find(name) ?? base.FindList(name);

    /// <summary>The lists of the German blob.</summary>
    internal static LanguageLists BlobLists => Lists.Value;

    /// <summary>
    /// <paramref name="name"/> with <c>ä</c>, <c>ö</c>, <c>ü</c> and <c>ß</c> written as <c>ae</c>, <c>oe</c>,
    /// <c>ue</c> and <c>ss</c>, and the letters with an accent that German names borrow written without it.
    /// </summary>
    internal static string Latin(string name)
    {
        var text = new StringBuilder(name.Length + 4);
        foreach (var c in name)
        {
            text.Append(c switch
            {
                'ä' => "ae",
                'ö' => "oe",
                'ü' => "ue",
                'Ä' => "Ae",
                'Ö' => "Oe",
                'Ü' => "Ue",
                'ß' => "ss",
                'á' or 'à' or 'â' => "a",
                'é' or 'è' or 'ê' or 'ë' => "e",
                'í' or 'ì' or 'î' or 'ï' => "i",
                'ó' or 'ò' or 'ô' => "o",
                'ú' or 'ù' or 'û' => "u",
                'ç' => "c",
                'ñ' => "n",
                _ => c.ToString(),
            });
        }

        return text.ToString();
    }

    private static string LocalName(string name)
    {
        var text = new StringBuilder(name.Length + 4);
        foreach (var c in Latin(name).ToLowerInvariant())
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                text.Append(c);
            }
        }

        return text.Length == 0 ? "user" : text.ToString();
    }

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u' or 'ä' or 'ö' or 'ü';

    private static bool EndsWith(string text, string ending) => text.EndsWith(ending, StringComparison.OrdinalIgnoreCase);

    private static int IndexOf(Dataset list, int field, string value)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list.Field(i, field) == value)
            {
                return i;
            }
        }

        return -1;
    }

    private static double Real(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static class Lists
    {
        internal static readonly LanguageLists Value = new(Blob, BlobLength);
    }
}
