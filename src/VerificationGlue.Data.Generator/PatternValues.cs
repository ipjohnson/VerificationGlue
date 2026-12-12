using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// How a plan draws each pattern for each type it fits, as a method of the generated <c>Values</c> class and the
/// arguments after the context. The methods call <c>EnglishData</c>, <c>Computed</c> and <c>Dates</c>.
/// </summary>
internal static partial class PatternValues
{
    private const string Source = "context.Source";
    private const string Invariant = "global::System.Globalization.CultureInfo.InvariantCulture";
    private const string Year = "year";

    private static readonly HashSet<string> s_integers = new(StringComparer.Ordinal)
    {
        "Byte", "SByte", "Int16", "UInt16", "Int32", "UInt32", "Int64", "UInt64",
    };

    private static readonly HashSet<string> s_reals = new(StringComparer.Ordinal) { "Single", "Double", "Decimal" };

    private static readonly HashSet<string> s_dates = new(StringComparer.Ordinal) { "DateTime", "DateTimeOffset", "DateOnly" };

    /// <summary>The range of each pattern that is a number, and its digits after the decimal point.</summary>
    private static readonly Dictionary<string, (decimal Min, decimal Max, int Scale)> s_ranges = new(StringComparer.Ordinal)
    {
        ["age"] = (18, 90, 0),
        ["money"] = (1, 1000, 2),
        ["quantity"] = (1, 20, 0),
        ["count"] = (0, 100, 0),
        ["number"] = (1, 99_999, 0),
        ["percent"] = (0, 100, 2),
        ["ratio"] = (0, 1, 4),
        ["rate"] = (0, 100, 2),
        ["rating"] = (1, 5, 1),
        ["score"] = (0, 100, 0),
        ["rank"] = (1, 100, 0),
        ["level"] = (1, 10, 0),
        ["priority"] = (1, 5, 0),
        ["index"] = (0, 99, 0),
        ["sequence"] = (1, 100_000, 0),
        ["version"] = (1, 20, 0),
        ["month"] = (1, 12, 0),
        ["day"] = (1, 28, 0),
        ["week"] = (1, 52, 0),
        ["hour"] = (0, 23, 0),
        ["minute"] = (0, 59, 0),
        ["duration"] = (1, 3600, 0),
        ["id"] = (1, 100_000, 0),
        ["key"] = (1, 100_000, 0),
        ["postal-code"] = (10_000, 99_999, 0),
        ["size"] = (1, 100, 0),
        ["latitude"] = (-90, 90, 6),
        ["longitude"] = (-180, 180, 6),
    };

    /// <summary>The range of money that the token which picked it gives, such as <c>salary</c>.</summary>
    private static readonly Dictionary<string, (decimal Min, decimal Max, int Scale)> s_money = new(StringComparer.Ordinal)
    {
        ["salary"] = (20_000, 250_000, 0),
        ["wage"] = (10, 100, 2),
        ["budget"] = (1_000, 1_000_000, 2),
        ["revenue"] = (1_000, 1_000_000, 2),
    };

    /// <summary>The range of a number in each unit.</summary>
    private static readonly Dictionary<string, (decimal Min, decimal Max, int Scale)> s_units = new(StringComparer.Ordinal)
    {
        ["kilogram"] = (0.1m, 200, 2),
        ["gram"] = (1, 5_000, 0),
        ["pound"] = (0.2m, 400, 2),
        ["ounce"] = (0.1m, 100, 2),
        ["centimeter"] = (1, 250, 1),
        ["millimeter"] = (1, 2_500, 0),
        ["meter"] = (1, 1_000, 2),
        ["kilometer"] = (1, 1_000, 1),
        ["mile"] = (1, 600, 1),
        ["foot"] = (1, 1_000, 1),
        ["inch"] = (1, 100, 1),
        ["millisecond"] = (1, 60_000, 0),
        ["second"] = (1, 3_600, 0),
        ["minute"] = (1, 1_440, 0),
        ["hour"] = (1, 168, 0),
        ["day"] = (1, 365, 0),
        ["week"] = (1, 52, 0),
        ["month"] = (1, 24, 0),
        ["year"] = (1, 30, 0),
        ["byte"] = (1, 10_485_760, 0),
        ["kilobyte"] = (1, 102_400, 0),
        ["megabyte"] = (1, 10_240, 0),
        ["gigabyte"] = (1, 1_024, 0),
        ["cent"] = (1, 100_000, 0),
    };

    /// <summary>The method of each pattern that a string has, and the arguments after the context.</summary>
    private static readonly Dictionary<string, (string Method, string Arguments)> s_strings = new(StringComparer.Ordinal)
    {
        ["first-name"] = ("FirstName", ""),
        ["last-name"] = ("LastName", ""),
        ["full-name"] = ("FullName", ""),
        ["initials"] = ("Initials", ""),
        ["username"] = ("Username", ""),
        ["password"] = ("Password", ""),
        ["salutation"] = ("Salutation", ""),
        ["gender"] = ("Gender", ""),
        ["email"] = ("Email", ""),
        ["phone"] = ("Phone", ""),
        ["address"] = ("Address", ""),
        ["street"] = ("Street", ""),
        ["secondary-address"] = ("SecondaryAddress", ""),
        ["city"] = ("City", ""),
        ["state"] = ("State", ""),
        ["county"] = ("County", ""),
        ["postal-code"] = ("PostalCode", ""),
        ["country"] = ("Country", ""),
        ["country-code"] = ("CountryCode", ""),
        ["company"] = ("Company", ""),
        ["department"] = ("Department", ""),
        ["job-title"] = ("JobTitle", ""),
        ["product-name"] = ("ProductName", ""),
        ["sku"] = ("Sku", ""),
        ["category"] = ("Category", ""),
        ["color"] = ("Color", ""),
        ["material"] = ("Material", ""),
        ["size"] = ("Size", ""),
        ["currency"] = ("Currency", ""),
        ["version"] = ("Version", ""),
        ["id"] = ("UuidText", ""),
        ["guid"] = ("UuidText", ""),
        ["key"] = ("Hex", ", 32"),
        ["hash"] = ("Hex", ", 64"),
        ["token"] = ("Hex", ", 40"),
        ["code"] = ("Code", ""),
        ["reference"] = ("Reference", ""),
        ["serial"] = ("Serial", ""),
        ["isbn"] = ("Isbn", ""),
        ["ean"] = ("Ean", ""),
        ["iban"] = ("Iban", ""),
        ["bic"] = ("Bic", ""),
        ["card-number"] = ("CardNumber", ""),
        ["cvv"] = ("Cvv", ""),
        ["url"] = ("Url", ""),
        ["domain"] = ("Domain", ""),
        ["ip-address"] = ("IpAddress", ""),
        ["ipv6-address"] = ("Ipv6Address", ""),
        ["mac-address"] = ("MacAddress", ""),
        ["user-agent"] = ("UserAgent", ""),
        ["slug"] = ("Slug", ""),
        ["image-url"] = ("ImageUrl", ""),
        ["language"] = ("Language", ""),
        ["culture"] = ("Culture", ""),
        ["time-zone"] = ("TimeZone", ""),
        ["mime-type"] = ("MimeType", ""),
        ["file-extension"] = ("FileExtension", ""),
        ["file-name"] = ("FileName", ""),
        ["path"] = ("FilePath", ""),
    };

    /// <summary>The words and sentences of each pattern of text: the fewest and most words, or sentences with <c>Sentences</c>.</summary>
    private static readonly Dictionary<string, (string Method, int Min, int Max)> s_text = new(StringComparer.Ordinal)
    {
        ["description"] = ("Sentences", 1, 3),
        ["summary"] = ("Sentences", 1, 2),
        ["note"] = ("Sentences", 1, 2),
        ["comment"] = ("Sentences", 1, 2),
        ["body"] = ("Sentences", 2, 5),
        ["text"] = ("Sentences", 1, 3),
        ["message"] = ("Sentences", 1, 3),
        ["caption"] = ("Sentences", 1, 1),
        ["title"] = ("Title", 2, 5),
        ["subject"] = ("Title", 3, 7),
        ["word"] = ("Words", 1, 1),
        ["tag"] = ("Words", 1, 1),
        ["folder"] = ("Words", 1, 1),
    };

    /// <summary>
    /// The <c>Values</c> method and arguments that draw <paramref name="candidate"/> for <paramref name="plain"/>, or
    /// null when it does not fit. A number with <paramref name="multiple"/> is a multiple of it inside its range.
    /// </summary>
    public static (string Method, string Arguments)? Use(Candidate candidate, string plain, (int Min, int Max)? length, (decimal Min, decimal Max)? bounds, decimal? multiple = null, IReadOnlyList<string>? extensions = null)
    {
        var pattern = candidate.Pattern;
        switch (plain)
        {
            case "Boolean":
                return pattern == "bool" ? ("Boolean", "") : null;
            case "Guid":
                return pattern is "guid" or "id" or "key" or "reference" or "token" or "serial" ? ("UuidV7", "") : null;
            case "TimeOnly":
                return pattern is "date" or "date-time" or "time" ? ("TimeOfDay_TimeOnly", "") : null;
            case "TimeSpan":
                return pattern switch
                {
                    "duration" => ("Duration_TimeSpan", ""),
                    "time" => ("TimeOfDay_TimeSpan", ""),
                    _ => null,
                };
            case "Char":
                return null;
        }

        if (s_dates.Contains(plain))
        {
            return pattern switch
            {
                "date" or "date-time" or "time" => ("Past_" + plain, ""),
                "future-date" => ("Future_" + plain, ""),
                "birth-date" => ("BirthDate_" + plain, ""),
                _ => null,
            };
        }

        if (plain == "String")
        {
            if (pattern == "base64")
            {
                var fit = length ?? (1, int.MaxValue);
                return ("Base64", $", {fit.Min.ToString(CultureInfo.InvariantCulture)}, {fit.Max.ToString(CultureInfo.InvariantCulture)}");
            }

            if (pattern == "file-extensions" && extensions is { Count: > 0 })
            {
                return ("FileNameOf", string.Concat(extensions.Select(extension => ", " + SymbolDisplay.FormatLiteral(extension, quote: true))));
            }

            if (s_strings.TryGetValue(pattern, out var method))
            {
                return method;
            }

            if (s_text.TryGetValue(pattern, out var text))
            {
                return (text.Method, Arguments(text.Min, text.Max, length));
            }
        }

        // The namespace of the root picks a rate at run time: an hourly wage in payroll, money in billing, a percent otherwise.
        if (pattern == "rate" && bounds is null && plain is "Decimal" or "Double")
        {
            return ("Rate_" + plain, "");
        }

        if (pattern == Year && bounds is null)
        {
            return plain is "Byte" or "SByte" || !s_integers.Contains(plain) && plain != "String"
                ? null
                : (plain == "String" ? "NumberText" : "Int_" + plain, ", {context}.Reference.Year - 80, {context}.Reference.Year");
        }

        var unit = candidate.Unit is { } named && s_units.TryGetValue(named, out var inUnit) ? inUnit : ((decimal, decimal, int)?)null;
        var range = unit ?? (pattern == "money" && s_money.TryGetValue(candidate.Head, out var money) ? money
            : s_ranges.TryGetValue(pattern, out var found) ? found : ((decimal, decimal, int)?)null);
        if (bounds is { } b)
        {
            // The year range follows GenerateContext.Reference, which only the run knows, so [Range] replaces it.
            range = pattern is "range" or Year ? (b.Min, b.Max, s_reals.Contains(plain) ? 2 : 0)
                : range is { } within ? Narrow(within, b) : null;
        }

        if (range is not { } chosen)
        {
            return null;
        }

        var r = (chosen.Item1, chosen.Item2, Math.Max(chosen.Item3, Math.Max(Scale(chosen.Item1), Scale(chosen.Item2))));

        if (plain == "String")
        {
            return r.Item3 == 0 ? ("NumberText", $", {Whole(r.Item1)}, {Whole(r.Item2)}") : ("DecimalText", $", {Decimal(r.Item1)}, {Decimal(r.Item2)}, {Math.Min(r.Item3, 28).ToString(CultureInfo.InvariantCulture)}");
        }

        if (s_integers.Contains(plain))
        {
            if (pattern == "ratio")
            {
                return null;
            }

            var (low, high) = Bounds(plain);
            var min = Math.Max(Math.Ceiling(r.Item1), low);
            var max = Math.Min(Math.Floor(r.Item2), high);
            return min > max ? null
                : multiple is { } divisor ? Multiple(plain, (min, max), divisor)
                : ("Int_" + plain, $", {Whole(min)}, {Whole(max)}");
        }

        if (s_reals.Contains(plain))
        {
            if (multiple is { } divisor)
            {
                return Multiple(plain, (r.Item1, r.Item2), divisor);
            }

            // Money leans to small amounts, so its draw is its own.
            var scale = Math.Min(r.Item3, plain == "Decimal" ? 28 : 15).ToString(CultureInfo.InvariantCulture);
            var real = pattern == "money" ? "Amount_" : "Real_";
            return plain == "Decimal"
                ? (real + "Decimal", $", {Decimal(r.Item1)}, {Decimal(r.Item2)}, {scale}")
                : (real + plain, $", {Real(r.Item1)}, {Real(r.Item2)}, {scale}");
        }

        return null;
    }

    /// <summary>
    /// The <c>Values</c> method and the arguments after the start that draw a value of <paramref name="plain"/> at or
    /// after a start, for a member whose own draw is <paramref name="own"/>, or null when there is none. A date is
    /// after the start and no later than the reference date when the start is before it, and otherwise up to a year
    /// after the start. A number is drawn from its own range, raised to the start.
    /// </summary>
    public static (string Method, string Arguments)? AtOrAfter(string plain, ValueShape own)
    {
        if (s_dates.Contains(plain) || plain == "TimeOnly")
        {
            return ("After_" + plain, "");
        }

        if (s_integers.Contains(plain))
        {
            var (low, high) = Bounds(plain);
            return own.Target == "Int_" + plain ? ("AtLeast_" + plain, own.Arguments)
                : own.Target == plain ? ("AtLeast_" + plain, $", {Whole(low)}, {Whole(high)}")
                : null;
        }

        return s_reals.Contains(plain) && (own.Target == "Real_" + plain || own.Target == "Amount_" + plain) ? ("AtLeast_" + plain, own.Arguments) : null;
    }

    /// <summary>
    /// The <c>Values</c> method and arguments that draw a multiple of <paramref name="divisor"/> inside
    /// <paramref name="range"/>, or inside the range of a whole type or a million either side of zero for a real one.
    /// Null when no multiple is inside, or a whole type has a divisor that is not whole.
    /// </summary>
    public static (string Method, string Arguments)? Multiple(string plain, (decimal Min, decimal Max)? range, decimal divisor)
    {
        var whole = s_integers.Contains(plain);
        if (!whole && !s_reals.Contains(plain) || divisor <= 0 || whole && divisor != Math.Floor(divisor))
        {
            return null;
        }

        var (low, high) = range ?? (whole ? Bounds(plain) : (-1_000_000m, 1_000_000m));
        if (whole)
        {
            var (least, most) = Bounds(plain);
            (low, high) = (Math.Max(low, least), Math.Min(high, most));
        }

        var first = Math.Ceiling(low / divisor);
        var last = Math.Floor(high / divisor);
        if (first > last || first < long.MinValue || last > long.MaxValue)
        {
            return null;
        }

        return ("MultipleOf_" + plain, $", {Whole(first)}L, {Whole(last)}L, {Decimal(divisor)}");
    }

    /// <summary>
    /// The <c>Values</c> methods whose strings are free text, with no form that a naughty string or a length at an edge
    /// would break. A plain string drawn by one of them is made through <c>Values.Text</c>, which the boundary and
    /// hostile profiles change. A name, a username or a street of a shape is not, because another member is built from
    /// it by an inferred rule, such as an email from the names.
    /// </summary>
    private static readonly HashSet<string> s_freeText = new(StringComparer.Ordinal)
    {
        "FirstName", "LastName", "FullName", "Username", "Company", "Department", "JobTitle", "ProductName", "Category",
        "Material", "City", "County", "Street", "Words", "Title", "Sentences",
    };

    /// <summary>True when the <c>Values</c> method <paramref name="method"/> draws free text, as <see cref="s_freeText"/> lists.</summary>
    public static bool IsFreeText(string method) => s_freeText.Contains(method);

    /// <summary>True when <paramref name="pattern"/> is a number, so <c>[Range]</c> narrows it.</summary>
    public static bool IsNumber(string pattern, string? unit) =>
        pattern == Year || s_ranges.ContainsKey(pattern) || pattern == "measure" || unit is not null && s_units.ContainsKey(unit);

    /// <summary>The digits after the decimal point that <paramref name="value"/> needs, so <c>0.10</c> needs 1.</summary>
    private static int Scale(decimal value)
    {
        var normal = value / 1.0000000000000000000000000000m;
        return (decimal.GetBits(normal)[3] >> 16) & 0xFF;
    }

    /// <summary>The part of <paramref name="range"/> inside <paramref name="bounds"/>, or the bounds when they do not overlap.</summary>
    private static (decimal Min, decimal Max, int Scale) Narrow((decimal Min, decimal Max, int Scale) range, (decimal Min, decimal Max) bounds)
    {
        var min = Math.Max(range.Min, bounds.Min);
        var max = Math.Min(range.Max, bounds.Max);
        return min <= max ? (min, max, range.Scale) : (bounds.Min, bounds.Max, range.Scale);
    }

    /// <summary>The lorem words of a string that no pattern fills, 1 to 3 of them, cut or padded to <paramref name="length"/>.</summary>
    public static (string Method, string Arguments) Lorem((int Min, int Max)? length) => ("Words", Arguments(1, 3, length));

    private static string Arguments(int min, int max, (int Min, int Max)? length) =>
        $", {min.ToString(CultureInfo.InvariantCulture)}, {max.ToString(CultureInfo.InvariantCulture)}" +
        (length is { } fit ? $", {fit.Min.ToString(CultureInfo.InvariantCulture)}, {fit.Max.ToString(CultureInfo.InvariantCulture)}" : "");

    private static (decimal Low, decimal High) Bounds(string plain) => plain switch
    {
        "Byte" => (byte.MinValue, byte.MaxValue),
        "SByte" => (sbyte.MinValue, sbyte.MaxValue),
        "Int16" => (short.MinValue, short.MaxValue),
        "UInt16" => (ushort.MinValue, ushort.MaxValue),
        "Int32" => (int.MinValue, int.MaxValue),
        "UInt32" => (uint.MinValue, uint.MaxValue),
        "UInt64" => (0, long.MaxValue),
        _ => (long.MinValue, long.MaxValue),
    };

    private static string Whole(decimal value) => decimal.Truncate(value).ToString(CultureInfo.InvariantCulture);

    private static string Decimal(decimal value) => value.ToString(CultureInfo.InvariantCulture) + "m";

    private static string Real(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>The names of the <c>Values</c> members that the member <paramref name="name"/> uses.</summary>
    public static IEnumerable<string> Dependencies(string name)
    {
        if (name.StartsWith("Address_Zip_", StringComparison.Ordinal))
        {
            yield return "Place";
            yield break;
        }

        if (!s_declarations.TryGetValue(name, out var declaration))
        {
            yield break;
        }

        foreach (var dependency in declaration.Uses)
        {
            yield return dependency;
        }
    }

    /// <summary>The declaration of the <c>Values</c> member <paramref name="name"/>, or null when <see cref="PlainValues"/> declares it.</summary>
    public static string? Declaration(string name)
    {
        if (name.StartsWith("Int_", StringComparison.Ordinal))
        {
            var plain = name.Substring(4);
            var type = plain switch
            {
                "Byte" => "byte",
                "SByte" => "sbyte",
                "Int16" => "short",
                "UInt16" => "ushort",
                "Int32" => "int",
                "UInt32" => "uint",
                "Int64" => "long",
                _ => "ulong",
            };
            var draw = $"ProfileValues.Long(context, min, max)";
            return $"public static {type} {name}(GenerateContext context, long min, long max) => {(type == "long" ? draw : $"({type}){draw}")};";
        }

        if (name.StartsWith("AtLeast_", StringComparison.Ordinal) && TypeOf(name.Substring(8)) is { } integer)
        {
            return $"public static {integer} {name}(GenerateContext context, {integer} start, long min, long max)\n" +
                "{\n" +
                "    var low = global::System.Math.Max((long)start, min);\n" +
                $"    return ({integer})ProfileValues.Long(context, low, global::System.Math.Max(low, max));\n" +
                "}";
        }

        if (name.StartsWith("MultipleOf_", StringComparison.Ordinal) && (TypeOf(name.Substring(11)) ?? RealOf(name.Substring(11))) is { } number)
        {
            return $"public static {number} {name}(GenerateContext context, long first, long last, decimal divisor) => ({number})(ProfileValues.Long(context, first, last) * divisor);";
        }

        if (name.StartsWith("Address_Zip_", StringComparison.Ordinal) && TypeOf(name.Substring(12)) is { } zip)
        {
            return $"public static {zip} {name}(GenerateContext context) => {zip}.Parse(Place(context).PostalCode, {Invariant});";
        }

        return s_declarations.TryGetValue(name, out var declaration) ? declaration.Text : null;
    }

    private static string? RealOf(string plain) => plain switch
    {
        "Single" => "float",
        "Double" => "double",
        "Decimal" => "decimal",
        _ => null,
    };

    private static string? TypeOf(string plain) => plain switch
    {
        "Byte" => "byte",
        "SByte" => "sbyte",
        "Int16" => "short",
        "UInt16" => "ushort",
        "Int32" => "int",
        "UInt32" => "uint",
        "Int64" => "long",
        "UInt64" => "ulong",
        _ => null,
    };

    private static readonly Dictionary<string, (string Text, string[] Uses)> s_declarations = Build();

    private static Dictionary<string, (string Text, string[] Uses)> Build()
    {
        var all = new Dictionary<string, (string, string[])>(StringComparer.Ordinal);
        void Add(string name, string text, params string[] uses) => all.Add(name, (text, uses));
        void English(string name, string expression) =>
            Add(name, $"public static string {name}(GenerateContext context) => {expression};", "English");
        void Pick(string name, string list, params string[] values) => Add(
            name,
            $"private static readonly string[] {list} = {{ {string.Join(", ", Array.ConvertAll(values, value => "\"" + value + "\""))} }};\n\n" +
            $"public static string {name}(GenerateContext context) => {Source}.Pick({list});");

        Add("English", "private static EnglishData English(GenerateContext context) => global::VerificationGlue.Data.Locales.For(context);");
        Add("HexDigits", "private static readonly CharSet HexDigits = new(\"0123456789abcdef\");");
        Add("CodeCharacters", "private static readonly CharSet CodeCharacters = new(\"ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789\");");

        English("FirstName", $"English(context).FirstNames.Pick({Source})");
        English("LastName", $"English(context).LastNames.Pick({Source})");
        English("FullName", $"English(context).FullName({Source})");
        English("Username", $"English(context).Username({Source})");
        English("Email", $"English(context).Email({Source})");
        English("Phone", $"English(context).PhoneNumber({Source})");
        English("Street", $"English(context).Street({Source})");
        English("SecondaryAddress", $"English(context).SecondaryAddress({Source})");
        English("City", $"English(context).City({Source})");
        English("County", $"English(context).County({Source})");
        English("PostalCode", $"English(context).PostalCode({Source})");
        English("Country", $"English(context).Countries.Pick({Source})");
        Add("CountryCode", $"public static string CountryCode(GenerateContext context)\n{{\n    var countries = English(context).Countries;\n    return countries.Field(countries.PickIndex({Source}), 1);\n}}", "English");
        Add("State", $"public static string State(GenerateContext context)\n{{\n    var states = English(context).UsStates;\n    return states.Field(states.PickIndex({Source}), 1);\n}}", "English");
        English("Company", $"English(context).Company({Source})");
        English("Department", $"English(context).Departments.Pick({Source})");
        English("JobTitle", $"English(context).JobTitle({Source})");
        English("ProductName", $"English(context).ProductName({Source})");
        English("Sku", $"English(context).Sku({Source})");
        English("Category", $"English(context).ProductNouns.Pick({Source})");
        English("Material", $"English(context).ProductMaterials.Pick({Source})");
        English("Currency", $"English(context).Currencies.Pick({Source})");
        English("Domain", $"English(context).EmailDomains.Pick({Source})");
        English("Address", $"English(context).AddressText({Source})");

        Add("Initials", $"public static string Initials(GenerateContext context) => new Template(\"??\").Fill({Source});");
        Add("Password", $"public static string Password(GenerateContext context) => Computed.Password({Source});");
        Add("Reference", $"public static string Reference(GenerateContext context) => new Template(\"??-######\").Fill({Source});");
        Add("Serial", $"public static string Serial(GenerateContext context) => new Template(\"SN-########\").Fill({Source});");
        Add("Cvv", $"public static string Cvv(GenerateContext context) => new Template(\"###\").Fill({Source});");
        Add("Bic", $"public static string Bic(GenerateContext context) => new Template(\"????US##\").Fill({Source});");
        Add("Isbn", $"public static string Isbn(GenerateContext context) => Computed.Isbn13({Source});");
        Add("Ean", $"public static string Ean(GenerateContext context) => Computed.Ean13({Source});");
        Add("Iban", $"public static string Iban(GenerateContext context) => Computed.Iban({Source});");
        Add("CardNumber", $"public static string CardNumber(GenerateContext context) => Computed.CardNumber({Source});");
        Add("IpAddress", $"public static string IpAddress(GenerateContext context) => Computed.DocumentationIPv4({Source}).ToString();");
        Add("Ipv6Address", $"public static string Ipv6Address(GenerateContext context) => Computed.DocumentationIPv6({Source}).ToString();");
        Add("UuidV7", $"public static global::System.Guid UuidV7(GenerateContext context) => Computed.UuidV7({Source}, context.Reference);");
        Add("UuidText", $"public static string UuidText(GenerateContext context) => Computed.UuidV7({Source}, context.Reference).ToString();");
        Add("Hex", $"public static string Hex(GenerateContext context, int length) => {Source}.String(length, length, HexDigits);", "HexDigits");
        Add("Code", $"public static string Code(GenerateContext context) => {Source}.String(4, 8, CodeCharacters);", "CodeCharacters");
        Add("Color", $"public static string Color(GenerateContext context) => \"#\" + {Source}.Int(0, 0xFFFFFF).ToString(\"x6\", {Invariant});");
        Add(
            "MacAddress",
            $"public static string MacAddress(GenerateContext context) => \"02:\" + string.Join(\":\", Hex(context, 2), Hex(context, 2), Hex(context, 2), Hex(context, 2), Hex(context, 2));",
            "Hex");
        Add(
            "Version",
            "public static string Version(GenerateContext context)\n" +
            "{\n" +
            $"    var major = {Source}.Int(0, 9);\n" +
            $"    var minor = {Source}.Int(0, 20);\n" +
            $"    return string.Join(\".\", major.ToString({Invariant}), minor.ToString({Invariant}), {Source}.Int(0, 50).ToString({Invariant}));\n" +
            "}");
        Add(
            "Url",
            $"public static string Url(GenerateContext context)\n{{\n    var domain = English(context).EmailDomains.Pick({Source});\n    return \"https://\" + domain + \"/\" + Slug(context);\n}}",
            "English", "Slug");
        Add(
            "ImageUrl",
            $"public static string ImageUrl(GenerateContext context)\n{{\n    var domain = English(context).EmailDomains.Pick({Source});\n    return \"https://\" + domain + \"/images/\" + Slug(context) + \".png\";\n}}",
            "English", "Slug");
        Add(
            "Slug",
            "public static string Slug(GenerateContext context)\n" +
            "{\n" +
            $"    var count = {Source}.Int(2, 3);\n" +
            "    var words = new string[count];\n" +
            "    for (var i = 0; i < count; i++)\n" +
            "    {\n" +
            $"        words[i] = English(context).LoremWords.Pick({Source});\n" +
            "    }\n\n" +
            "    return string.Join(\"-\", words);\n" +
            "}",
            "English");
        Add(
            "FileName",
            $"public static string FileName(GenerateContext context)\n{{\n    var name = English(context).LoremWords.Pick({Source});\n    return name + \".\" + {Source}.Pick(FileExtensions);\n}}",
            "English", "FileExtension");
        Add(
            "FilePath",
            "public static string FilePath(GenerateContext context)\n" +
            "{\n" +
            $"    var folder = English(context).LoremWords.Pick({Source});\n" +
            "    return \"/\" + folder + \"/\" + FileName(context);\n" +
            "}",
            "English", "FileName");

        Pick("Salutation", "Salutations", "Mr", "Ms", "Mrs", "Dr", "Mx");
        Pick("Gender", "Genders", "Female", "Male", "Nonbinary");
        Pick("Size", "Sizes", "XS", "S", "M", "L", "XL");
        Pick("Language", "Languages", "en", "de", "fr", "es", "it", "nl", "pt", "ja", "zh", "sv");
        Pick("Culture", "Cultures", "en-US", "en-GB", "de-DE", "fr-FR", "es-ES", "it-IT", "nl-NL", "pt-BR", "ja-JP", "sv-SE");
        Pick("TimeZone", "TimeZones", "America/New_York", "America/Chicago", "America/Denver", "America/Los_Angeles", "Europe/London", "Europe/Berlin", "Europe/Paris", "Asia/Tokyo", "Australia/Sydney", "UTC");
        Pick("MimeType", "MimeTypes", "application/pdf", "application/json", "image/png", "image/jpeg", "text/plain", "text/csv");
        Pick("FileExtension", "FileExtensions", "pdf", "png", "jpg", "txt", "csv", "json");
        Pick("UserAgent", "UserAgents", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Example/1.0", "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) Example/1.0", "Mozilla/5.0 (X11; Linux x86_64) Example/1.0");

        Add(
            "Words",
            "public static string Words(GenerateContext context, int minWords, int maxWords, int minLength = 1, int maxLength = int.MaxValue)\n" +
            "{\n" +
            $"    var count = {Source}.Int(minWords, maxWords);\n" +
            "    var words = new string[count];\n" +
            "    for (var i = 0; i < count; i++)\n" +
            "    {\n" +
            $"        words[i] = English(context).LoremWords.Pick({Source});\n" +
            "    }\n\n" +
            "    return Fit(context, string.Join(\" \", words), minLength, maxLength);\n" +
            "}",
            "English", "Fit");
        Add(
            "Title",
            "public static string Title(GenerateContext context, int minWords, int maxWords, int minLength = 1, int maxLength = int.MaxValue)\n" +
            "{\n" +
            $"    var count = {Source}.Int(minWords, maxWords);\n" +
            "    var words = new string[count];\n" +
            "    for (var i = 0; i < count; i++)\n" +
            "    {\n" +
            $"        var word = English(context).LoremWords.Pick({Source});\n" +
            "        words[i] = char.ToUpperInvariant(word[0]) + word.Substring(1);\n" +
            "    }\n\n" +
            "    return Fit(context, string.Join(\" \", words), minLength, maxLength);\n" +
            "}",
            "English", "Fit");
        Add(
            "Sentences",
            "public static string Sentences(GenerateContext context, int minSentences, int maxSentences, int minLength = 1, int maxLength = int.MaxValue)\n" +
            "{\n" +
            $"    var count = {Source}.Int(minSentences, maxSentences);\n" +
            "    var text = new global::System.Text.StringBuilder();\n" +
            "    for (var i = 0; i < count; i++)\n" +
            "    {\n" +
            "        if (i > 0)\n" +
            "        {\n" +
            "            text.Append(' ');\n" +
            "        }\n\n" +
            $"        var words = {Source}.Int(4, 10);\n" +
            "        for (var j = 0; j < words; j++)\n" +
            "        {\n" +
            $"            var word = English(context).LoremWords.Pick({Source});\n" +
            "            text.Append(j == 0 ? char.ToUpperInvariant(word[0]) + word.Substring(1) : \" \" + word);\n" +
            "        }\n\n" +
            "        text.Append('.');\n" +
            "    }\n\n" +
            "    return Fit(context, text.ToString(), minLength, maxLength);\n" +
            "}",
            "English", "Fit");
        Add(
            "Fit",
            "private static string Fit(GenerateContext context, string text, int minLength, int maxLength)\n" +
            "{\n" +
            "    while (text.Length < minLength)\n" +
            "    {\n" +
            $"        text += \" \" + English(context).LoremWords.Pick({Source});\n" +
            "    }\n\n" +
            "    if (text.Length > maxLength)\n" +
            "    {\n" +
            "        text = text.Substring(0, maxLength).TrimEnd();\n" +
            "    }\n\n" +
            "    return text.Length < minLength ? text.PadRight(minLength, 'a') : text;\n" +
            "}",
            "English");

        Add("Real_Decimal", $"public static decimal Real_Decimal(GenerateContext context, decimal min, decimal max, int scale) => ProfileValues.Decimal(context, min, max, scale);");
        Add("Real_Double", $"public static double Real_Double(GenerateContext context, double min, double max, int scale) => global::System.Math.Clamp(global::System.Math.Round(ProfileValues.Double(context, min, max), scale), min, max);");
        Add("Real_Single", $"public static float Real_Single(GenerateContext context, double min, double max, int scale) => (float)global::System.Math.Clamp(global::System.Math.Round(ProfileValues.Double(context, min, max), scale), min, max);");
        Add("Amount_Decimal", $"public static decimal Amount_Decimal(GenerateContext context, decimal min, decimal max, int scale) => ProfileValues.Amount(context, min, max, scale);");
        Add("Amount_Double", $"public static double Amount_Double(GenerateContext context, double min, double max, int scale) => global::System.Math.Clamp(global::System.Math.Round(ProfileValues.Amount(context, min, max), scale), min, max);");
        Add("Amount_Single", $"public static float Amount_Single(GenerateContext context, double min, double max, int scale) => (float)global::System.Math.Clamp(global::System.Math.Round(ProfileValues.Amount(context, min, max), scale), min, max);");
        Add("NumberText", $"public static string NumberText(GenerateContext context, long min, long max) => ProfileValues.Long(context, min, max).ToString({Invariant});");
        Add("DecimalText", $"public static string DecimalText(GenerateContext context, decimal min, decimal max, int scale) => ProfileValues.Decimal(context, min, max, scale).ToString({Invariant});");

        foreach (var (prefix, call, uses) in new[] { ("Past", $"Dates.Past({Source}, reference: context.Reference)", ""), ("Future", $"Dates.Future({Source}, reference: context.Reference)", ""), ("BirthDate", "BirthDate(context)", "BirthDate") })
        {
            var each = uses.Length == 0 ? Array.Empty<string>() : new[] { uses };
            Add($"{prefix}_DateTime", $"public static global::System.DateTime {prefix}_DateTime(GenerateContext context) => {call};", each);
            Add($"{prefix}_DateTimeOffset", $"public static global::System.DateTimeOffset {prefix}_DateTimeOffset(GenerateContext context) => new({call});", each);
            Add($"{prefix}_DateOnly", $"public static global::System.DateOnly {prefix}_DateOnly(GenerateContext context) => global::System.DateOnly.FromDateTime({call});", each);
        }

        Shapes(Add);

        Add("Between_DateTime", $"public static global::System.DateTime Between_DateTime(GenerateContext context, long min, long max) => new(ProfileValues.Long(context, min, max));");
        Add("Between_DateTimeOffset", $"public static global::System.DateTimeOffset Between_DateTimeOffset(GenerateContext context, long min, long max) => new(ProfileValues.Long(context, min, max), global::System.TimeSpan.Zero);");
        Add("Between_DateOnly", $"public static global::System.DateOnly Between_DateOnly(GenerateContext context, long min, long max) => global::System.DateOnly.FromDateTime(new global::System.DateTime(ProfileValues.Long(context, min, max)));");
        Add("Between_TimeOnly", $"public static global::System.TimeOnly Between_TimeOnly(GenerateContext context, long min, long max) => new(ProfileValues.Long(context, min, max));");
        Add("Between_TimeSpan", $"public static global::System.TimeSpan Between_TimeSpan(GenerateContext context, long min, long max) => new(ProfileValues.Long(context, min, max));");
        Add(
            "Base64",
            "public static string Base64(GenerateContext context, int minLength, int maxLength)\n" +
            "{\n" +
            "    if (maxLength < 4)\n" +
            "    {\n" +
            "        return \"\";\n" +
            "    }\n\n" +
            "    var low = global::System.Math.Max(1, (minLength + 3) / 4);\n" +
            "    var high = global::System.Math.Max(low, global::System.Math.Min(maxLength / 4, low + 8));\n" +
            $"    var bytes = new byte[{Source}.Int(low, high) * 3];\n" +
            "    for (var i = 0; i < bytes.Length; i++)\n" +
            "    {\n" +
            $"        bytes[i] = (byte){Source}.Int(0, 255);\n" +
            "    }\n\n" +
            "    return global::System.Convert.ToBase64String(bytes);\n" +
            "}");
        Add(
            "FileNameOf",
            $"public static string FileNameOf(GenerateContext context, params string[] extensions) => English(context).LoremWords.Pick({Source}) + \".\" + {Source}.Pick(extensions);",
            "English");
        Add(
            "Text",
            "public static string Text(GenerateContext context, global::System.Func<GenerateContext, string> make, int minLength, int maxLength)\n" +
            "{\n" +
            "    if (ProfileValues.Hostile(context, minLength, maxLength) is { } hostile)\n" +
            "    {\n" +
            "        return hostile;\n" +
            "    }\n\n" +
            "    return ProfileValues.Length(context, minLength, maxLength) is { } length ? AtLength(context, make(context), length) : Fitted(context, make, minLength, maxLength);\n" +
            "}",
            "Fitted", "AtLength");
        Add(
            "AtLength",
            "private static string AtLength(GenerateContext context, string text, int length)\n" +
            "{\n" +
            "    var sized = new global::System.Text.StringBuilder(text, global::System.Math.Max(length, text.Length));\n" +
            "    while (sized.Length < length)\n" +
            "    {\n" +
            $"        sized.Append(' ').Append(English(context).LoremWords.Pick({Source}));\n" +
            "    }\n\n" +
            "    sized.Length = length;\n" +
            "    if (length > 0 && sized[length - 1] == ' ')\n" +
            "    {\n" +
            "        sized[length - 1] = 'a';\n" +
            "    }\n\n" +
            "    return sized.ToString();\n" +
            "}",
            "English");
        Add(
            "Fitted",
            "public static string Fitted(GenerateContext context, global::System.Func<GenerateContext, string> make, int minLength, int maxLength)\n" +
            "{\n" +
            "    var text = make(context);\n" +
            "    for (var i = 0; i < 8 && (text.Length < minLength || text.Length > maxLength); i++)\n" +
            "    {\n" +
            "        text = make(context);\n" +
            "    }\n\n" +
            "    return Fit(context, text, minLength, maxLength);\n" +
            "}",
            "Fit");

        Add("TimeOfDay_TimeOnly", $"public static global::System.TimeOnly TimeOfDay_TimeOnly(GenerateContext context) => new(ProfileValues.Long(context, 0, 86_399) * global::System.TimeSpan.TicksPerSecond);");
        Add("TimeOfDay_TimeSpan", $"public static global::System.TimeSpan TimeOfDay_TimeSpan(GenerateContext context) => new(ProfileValues.Long(context, 0, 86_399) * global::System.TimeSpan.TicksPerSecond);");
        Add("Duration_TimeSpan", $"public static global::System.TimeSpan Duration_TimeSpan(GenerateContext context) => new(ProfileValues.Long(context, 1, 3_600) * global::System.TimeSpan.TicksPerSecond);");
        return all;
    }
}
