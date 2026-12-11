using System;
using System.Globalization;
using System.Text;

namespace VerificationGlue.Data;

public partial class EnglishData
{
    private static readonly string[] s_usernameFormats = ["{first}.{last}", "{first}.{l}##", "{f}{last}", "{first}_{last}##", "{first}{last}##"];

    /// <summary>
    /// A first name and a last name, such as <c>Mary Smith</c>: a draw from <see cref="FirstNames"/>, then one from
    /// <see cref="LastNames"/>.
    /// </summary>
    public virtual string FullName(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var first = FirstNames.Pick(source);
        return first + " " + LastNames.Pick(source);
    }

    /// <summary>
    /// A city. The first draw makes one city in five a real one from <see cref="RealCities"/>. The others are made
    /// from a root, a last name or a place word, in one of three forms: the root joined to a suffix, such as
    /// <c>Smithton</c>, the same with a word from <see cref="PlacePrefixes"/> before it, such as <c>North Oakbury</c>,
    /// or the root and a word from <see cref="PlaceSecondWords"/>, such as <c>Harrison Falls</c>. A draw of 0 at
    /// each step gives <c>Smithton</c>.
    /// </summary>
    public virtual string City(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Int(0, 4) == 4)
        {
            return RealCities.Pick(source);
        }

        var form = source.Int(0, 5);
        var root = source.Bool() ? PlaceWords.Pick(source) : LastNames.Pick(source);
        return form switch
        {
            <= 3 => JoinPlace(root, PlaceSuffixes.Pick(source)),
            4 => PlacePrefixes.Pick(source) + " " + JoinPlace(root, PlaceSuffixes.Pick(source)),
            _ => root + " " + PlaceSecondWords.Pick(source),
        };
    }

    /// <summary>
    /// The first line of a street address from one of <see cref="StreetAddressFormats"/>, such as
    /// <c>4127 Ashford Lane</c>. The format is drawn first, then each part in the order the format names it. The
    /// house number is from 1 to 9999, the name is a last name, a first name or a place word, and the ordinal is
    /// from <c>1st</c> to <c>99th</c>. A draw of 0 at each step gives <c>1 Smith Street</c>.
    /// </summary>
    public virtual string Street(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FillFormat(StreetAddressFormats.Pick(source), source, part => part switch
        {
            "number" => source.Int(1, 9999).ToString(CultureInfo.InvariantCulture),
            "name" => source.Int(0, 2) switch
            {
                0 => LastNames.Pick(source),
                1 => FirstNames.Pick(source),
                _ => PlaceWords.Pick(source),
            },
            "ordinal" => Ordinal(source.Int(1, 99)),
            "type" => StreetTypes.Pick(source),
            "abbreviation" => StreetTypes.Field(StreetTypes.PickIndex(source), 1),
            _ => null,
        });
    }

    /// <summary>
    /// A county, such as <c>Smith County</c>: a draw from <see cref="LastNames"/> and the word <c>County</c>.
    /// </summary>
    public virtual string County(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return LastNames.Pick(source) + " County";
    }

    /// <summary>The second line of a street address from one of <see cref="SecondaryAddressFormats"/>, such as <c>Apt 214</c>.</summary>
    public virtual string SecondaryAddress(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new Template(SecondaryAddressFormats.Pick(source)).Fill(source);
    }

    /// <summary>A postal code from one of <see cref="PostalCodeFormats"/>, such as <c>43215</c>.</summary>
    public virtual string PostalCode(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new Template(PostalCodeFormats.Pick(source)).Fill(source);
    }

    /// <summary>
    /// A company in one of three forms, drawn first: a last name and one of <see cref="CompanyEndings"/>, such as
    /// <c>Smith Inc</c>, two last names, such as <c>Harrison &amp; Okafor</c>, or a place word and one of
    /// <see cref="Industries"/>, such as <c>Oak Logistics</c>.
    /// </summary>
    public virtual string Company(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        switch (source.Int(0, 2))
        {
            case 0:
                var name = LastNames.Pick(source);
                return name + " " + CompanyEndings.Pick(source);
            case 1:
                var first = LastNames.Pick(source);
                return first + " & " + LastNames.Pick(source);
            default:
                var word = PlaceWords.Pick(source);
                return word + " " + Industries.Pick(source);
        }
    }

    /// <summary>
    /// A product name of an adjective, a material and a noun, each its own draw, such as
    /// <c>Ergonomic Steel Kettle</c>.
    /// </summary>
    public virtual string ProductName(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var adjective = ProductAdjectives.Pick(source);
        var material = ProductMaterials.Pick(source);
        return adjective + " " + material + " " + ProductNouns.Pick(source);
    }

    /// <summary>
    /// A stock keeping unit, such as <c>KE-58213</c>: the first two letters of a drawn product noun in upper case, a
    /// hyphen and five digits.
    /// </summary>
    public virtual string Sku(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var noun = ProductNouns.Pick(source);
        return noun[..Math.Min(2, noun.Length)].ToUpperInvariant() + new Template("-#####").Fill(source);
    }

    /// <summary>
    /// A job title of a seniority, an area from <see cref="Departments"/> and a role, each its own draw, such as
    /// <c>Senior Data Analyst</c>.
    /// </summary>
    public virtual string JobTitle(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var seniority = JobSeniorities.Pick(source);
        var area = Departments.Pick(source);
        return seniority + " " + area + " " + JobRoles.Pick(source);
    }

    /// <summary>An email built from a drawn first and last name, as the other overload builds it, such as <c>mary.smith@example.com</c>.</summary>
    public string Email(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var first = FirstNames.Pick(source);
        return Email(source, first, LastNames.Pick(source));
    }

    /// <summary>
    /// An email built from <paramref name="first"/> and <paramref name="last"/> in lower case at one of
    /// <see cref="EmailDomains"/>, which are reserved for examples, such as <c>ava.harrison@example.com</c>. The
    /// format is drawn from <see cref="EmailFormats"/> first, then each part in the order the format names it.
    /// Characters other than the letters a to z and the digits are left out of each name.
    /// </summary>
    public virtual string Email(GenerateSource source, string first, string last)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(last);
        return FillFormat(EmailFormats.Pick(source), source, part => part == "domain" ? EmailDomains.Pick(source) : NamePart(part, first, last));
    }

    /// <summary>
    /// An email built from <paramref name="first"/> and <paramref name="last"/> as the overload without a domain
    /// builds it, at <paramref name="domain"/>, such as <c>ava.harrison@smith.example.com</c>.
    /// </summary>
    public virtual string Email(GenerateSource source, string first, string last, string domain)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(domain);
        return FillFormat(EmailFormats.Pick(source), source, part => part == "domain" ? domain : NamePart(part, first, last));
    }

    /// <summary>
    /// The domain of one company's emails: a drawn last name in lower case under one of <see cref="EmailDomains"/>,
    /// such as <c>smith.example.com</c>, so it stays under a domain reserved for examples.
    /// </summary>
    public virtual string CompanyDomain(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var name = LastNames.Pick(source);
        return LocalName(name) + "." + EmailDomains.Pick(source);
    }

    /// <summary>
    /// An address in the United States, the first of <see cref="Countries"/>, whose parts agree. The city is drawn
    /// first, as <see cref="City"/> draws it. When it is one of <see cref="RealCities"/> and its state is in
    /// <see cref="UsStates"/>, the state is that city's, and otherwise the state is drawn. The street is drawn next,
    /// then the first three digits of the postal code from the state's range and the last two. The point is within
    /// 0.02 degrees of the city when it is real, and otherwise of a drawn real city of the state, or of the country
    /// when the state has none.
    /// </summary>
    public virtual PostalAddress Address(GenerateSource source)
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
        var prefix = source.Int(Whole(UsStates.Field(state, 2)), Whole(UsStates.Field(state, 3)));
        var postalCode = prefix.ToString("D3", CultureInfo.InvariantCulture) + source.Int(0, 99).ToString("D2", CultureInfo.InvariantCulture);

        var near = real;
        if (near < 0)
        {
            var code = UsStates.Field(state, 1);
            var inState = 0;
            for (var i = 0; i < RealCities.Count; i++)
            {
                inState += RealCities.Field(i, 1) == code ? 1 : 0;
            }

            near = inState == 0 ? RealCities.PickIndex(source) : NthOf(RealCities, 1, code, source.Int(0, inState - 1));
        }

        var latitude = Math.Round(Real(RealCities.Field(near, 2)) + source.Double(-0.02, 0.02), 6);
        var longitude = Math.Round(Real(RealCities.Field(near, 3)) + source.Double(-0.02, 0.02), 6);
        return new PostalAddress(street, city, UsStates[state], UsStates.Field(state, 1), postalCode, Countries[0], Countries.Field(0, 1), latitude, longitude);
    }

    /// <summary>
    /// An address on one line, such as <c>4127 Ashford Lane, Northbrook, OH 43215</c>. It draws the street as
    /// <see cref="Street"/> draws it, then the city as <see cref="City"/> draws it, then the abbreviation of a state
    /// from <see cref="UsStates"/>, then the postal code as <see cref="PostalCode"/> draws it, and joins them with
    /// <see cref="FormatAddress"/>. The parts are drawn on their own, so they need not agree as those of
    /// <see cref="Address"/> do.
    /// </summary>
    public virtual string AddressText(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var street = Street(source);
        var city = City(source);
        var state = UsStates.Field(UsStates.PickIndex(source), 1);
        return FormatAddress(street, city, state, PostalCode(source));
    }

    /// <summary>
    /// The parts of an address on one line, in the order of the language: <c>{street}, {city}, {state} {postalCode}</c>
    /// in English, such as <c>4127 Ashford Lane, Northbrook, OH 43215</c>. A language pack overrides it to change the
    /// order, such as <c>Lindenstraße 12, 10115 Müllersdorf</c>, or to leave out the state.
    /// </summary>
    public virtual string FormatAddress(string street, string city, string state, string postalCode)
    {
        ArgumentNullException.ThrowIfNull(street);
        ArgumentNullException.ThrowIfNull(city);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(postalCode);
        return street + ", " + city + ", " + state + " " + postalCode;
    }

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

    private static int NthOf(Dataset list, int field, string value, int n)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list.Field(i, field) == value && n-- == 0)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"The list has no entry {n} whose field {field} is '{value}'.");
    }

    private static int Whole(string text) => int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);

    private static double Real(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>
    /// A phone number from one of <see cref="PhoneFormats"/>, such as <c>(614) 555-0148</c>, in the range 555-0100
    /// to 555-0199 that North American numbering reserves for fiction. The format is drawn first, then each digit.
    /// </summary>
    public virtual string PhoneNumber(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new Template(PhoneFormats.Pick(source)).Fill(source);
    }

    /// <summary>A username built from a drawn first and last name, as the other overload builds it.</summary>
    public string Username(GenerateSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var first = FirstNames.Pick(source);
        return Username(source, first, LastNames.Pick(source));
    }

    /// <summary>
    /// A username built from <paramref name="first"/> and <paramref name="last"/> in lower case, such as
    /// <c>mary.s42</c>. The format is drawn first, then its digits. Characters other than the letters a to z and the
    /// digits are left out of each name.
    /// </summary>
    public virtual string Username(GenerateSource source, string first, string last)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(last);
        return FillFormat(source.Pick(s_usernameFormats), source, part => NamePart(part, first, last));
    }

    /// <summary>
    /// A city made of <paramref name="root"/> and <paramref name="suffix"/> in lower case, such as <c>Smithton</c>.
    /// When the root ends in two of the letter that starts the suffix, one is dropped, so <c>Hill</c> and <c>ley</c>
    /// give <c>Hilley</c>.
    /// </summary>
    public virtual string JoinPlace(string root, string suffix)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(suffix);
        var lower = suffix.ToLowerInvariant();
        if (root.Length >= 2 && lower.Length > 0
            && char.ToLowerInvariant(root[^1]) == lower[0]
            && char.ToLowerInvariant(root[^2]) == lower[0])
        {
            return root + lower[1..];
        }

        return root + lower;
    }

    /// <summary>
    /// <paramref name="format"/> with each part in braces replaced by <paramref name="part"/>, each <c>#</c> by a digit
    /// and each <c>?</c> by an upper-case letter, drawn from left to right. A language pack that overrides a combination
    /// fills its formats with it, as <see cref="Street"/> and <see cref="Email(GenerateSource, string, string)"/> do.
    /// </summary>
    /// <param name="format">A format such as <c>{name}{type} {number}</c>.</param>
    /// <param name="source">The source of the digits and letters.</param>
    /// <param name="part">The text of the part with the name it is given, or null when the format may not name it.</param>
    /// <exception cref="FormatException">The format names a part that <paramref name="part"/> does not fill, or a brace is not closed.</exception>
    protected internal static string FillFormat(string format, GenerateSource source, Func<string, string?> part)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(part);
        var text = new StringBuilder(format.Length + 16);
        for (var i = 0; i < format.Length; i++)
        {
            switch (format[i])
            {
                case '{':
                    var end = format.IndexOf('}', i + 1);
                    if (end < 0)
                    {
                        throw new FormatException($"The format '{format}' has a '{{' with no '}}'.");
                    }

                    var name = format[(i + 1)..end];
                    text.Append(part(name) ?? throw new FormatException($"The format '{format}' names the part '{name}', which this value does not have."));
                    i = end;
                    break;
                case '#':
                    text.Append((char)('0' + source.Int(0, 9)));
                    break;
                case '?':
                    text.Append((char)('A' + source.Int(0, 25)));
                    break;
                default:
                    text.Append(format[i]);
                    break;
            }
        }

        return text.ToString();
    }

    private static string? NamePart(string part, string first, string last) => part switch
    {
        "first" => LocalName(first),
        "last" => LocalName(last),
        "f" => Initial(first),
        "l" => Initial(last),
        _ => null,
    };

    /// <summary><paramref name="name"/> in lower case with only the letters a to z and the digits, or <c>user</c> when none are left.</summary>
    private static string LocalName(string name)
    {
        var text = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            var lower = char.ToLowerInvariant(c);
            if (lower is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                text.Append(lower);
            }
        }

        return text.Length == 0 ? "user" : text.ToString();
    }

    private static string Initial(string name) => LocalName(name)[..1];

    /// <summary>
    /// The ordinal of <paramref name="number"/> that the part <c>{ordinal}</c> of a street format gives, such as
    /// <c>1st</c>, <c>22nd</c> or <c>13th</c>. A language pack overrides it, such as to <c>1.</c>.
    /// </summary>
    protected virtual string Ordinal(int number)
    {
        var ending = (number % 100) is 11 or 12 or 13 ? "th" : (number % 10) switch
        {
            1 => "st",
            2 => "nd",
            3 => "rd",
            _ => "th",
        };
        return number.ToString(CultureInfo.InvariantCulture) + ending;
    }
}
