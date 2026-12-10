using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VerificationGlue.Data.Generator;

/// <summary>What a plan knows about a value when it guesses its pattern.</summary>
/// <param name="Name">The member's name, or empty for a value that no member holds, such as a dictionary key.</param>
/// <param name="JsonName">The name in the member's <c>[JsonPropertyName]</c>, or null.</param>
/// <param name="TypeName">The name of the planned type that holds the member, such as <c>Customer</c>.</param>
/// <param name="DeclaringTypeName">The name of the base type that declares an inherited member, or null.</param>
/// <param name="Plain">The <see cref="PlainValues"/> method of the member's type, such as <c>Int32</c>.</param>
/// <param name="Picks">The patterns that the member's attributes and validator rules pick, such as <c>email</c>, with the attribute, such as <c>[EmailAddress]</c>, or the rule, such as <c>OrderValidator.EmailAddress</c>.</param>
/// <param name="Length">The length that <c>[StringLength]</c>, <c>[MinLength]</c>, <c>[MaxLength]</c> or <c>[Length]</c> gives a string, or null.</param>
/// <param name="Range">The inclusive bounds of the member's declared range, or null.</param>
/// <param name="RangeFrom">What gives the range, such as <c>attribute [Range]</c>, for the reason.</param>
/// <param name="Multiple">The divisor of a declared <c>MultipleOf</c>, or null.</param>
/// <param name="Extensions">The extensions of <c>[FileExtensions]</c>, or null.</param>
internal sealed record GuessInput(
    string Name,
    string? JsonName,
    string TypeName,
    string? DeclaringTypeName,
    string Plain,
    IReadOnlyList<(string Pattern, string Label)> Picks,
    (int Min, int Max)? Length,
    (decimal Min, decimal Max)? Range = null,
    string RangeFrom = "attribute [Range]",
    decimal? Multiple = null,
    IReadOnlyList<string>? Extensions = null);

/// <summary>A pattern that could fill a member, with its score and the reason for it.</summary>
/// <param name="Head">The token that picked the pattern, as an alias stands for it, such as <c>salary</c>.</param>
/// <param name="Unit">The unit a token names, such as <c>millisecond</c>, or null.</param>
internal sealed record Candidate(string Pattern, int Score, string Reason, string Head = "", string? Unit = null);

/// <summary>
/// Picks the pattern of a member at build time, from the tokens of its name and its <c>[JsonPropertyName]</c>, the
/// type that holds it, its own type and its attributes. Each candidate gets a score. The highest that fits the
/// member's type and scores <see cref="Threshold"/> or more wins. Otherwise a string gets lorem words that fit its
/// length, and any other type a plain draw over its range.
/// </summary>
internal static class PatternGuesser
{
    /// <summary>The least score a pattern needs. A weaker guess is not used, because a wrong guess looks like a decision.</summary>
    public const int Threshold = 40;

    private const int AttributeScore = 100;
    private const int StrongScore = 70;
    private const int TokenScore = 60;
    private const int AuditScore = 50;
    private const int TypeScore = 40;
    private const int WeakScore = 30;

    /// <summary>Tokens whose pattern depends on the type that holds them, such as <c>Name</c>.</summary>
    private static readonly HashSet<string> s_weak = new(StringComparer.Ordinal) { "name", "state" };

    /// <summary>The patterns a type named for them gives its <c>Name</c>, such as <c>Country.Name</c>.</summary>
    private static readonly HashSet<string> s_named = new(StringComparer.Ordinal)
    {
        "company", "department", "city", "country", "state", "county", "street", "language", "product-name", "category",
        "tag", "material", "color", "file-name",
    };

    /// <summary>The pattern of the value <paramref name="input"/> describes, how a plan draws it, and why.</summary>
    public static ValueShape Guess(ValueShape shape, GuessInput input)
    {
        var candidates = new List<Candidate>();
        foreach (var (pattern, label) in input.Picks)
        {
            candidates.Add(new Candidate(pattern, AttributeScore, label.StartsWith("[", StringComparison.Ordinal) ? $"attribute {label}" : label));
        }

        if (input.Extensions is not null && input.Plain == "String")
        {
            candidates.Add(new Candidate("file-extensions", AttributeScore, "attribute [FileExtensions] " + string.Join(", ", input.Extensions)));
        }

        if (input.Name.Length > 0)
        {
            candidates.AddRange(FromName(input.Name, input, ""));
        }

        if (input.JsonName is { Length: > 0 } json && !Same(json, input.Name))
        {
            candidates.AddRange(FromName(json, input, $"JSON name \"{json}\", "));
        }

        if (input.Range is { } bounds)
        {
            candidates.Add(new Candidate("range", TypeScore, $"{input.RangeFrom} {Number(bounds.Min)} to {Number(bounds.Max)}"));
        }

        switch (input.Plain)
        {
            case "Guid":
                candidates.Add(new Candidate("guid", TypeScore, "type Guid"));
                break;
            case "Boolean":
                candidates.Add(new Candidate("bool", TypeScore, "type bool"));
                break;
        }

        var ordered = candidates.Select((candidate, index) => (candidate, index))
            .OrderByDescending(pair => pair.candidate.Score)
            .ThenBy(pair => pair.index)
            .Select(pair => pair.candidate)
            .ToList();

        string? missed = null;
        foreach (var candidate in ordered)
        {
            if (candidate.Score < Threshold)
            {
                missed ??= $"{candidate.Reason} scores {candidate.Score.ToString(CultureInfo.InvariantCulture)}, below {Threshold.ToString(CultureInfo.InvariantCulture)}";
                continue;
            }

            var use = PatternValues.Use(candidate, input.Plain, input.Length, input.Range, input.Multiple, input.Extensions);
            if (use is null)
            {
                missed ??= $"{candidate.Reason} does not fit {TypeLabel(input.Plain)}";
                continue;
            }

            var reason = candidate.Pattern != "range" && input.Range is { } range && PatternValues.IsNumber(candidate.Pattern, candidate.Unit)
                ? $"{candidate.Reason}, inside {input.RangeFrom.Replace("attribute ", "")} {Number(range.Min)} to {Number(range.Max)}"
                : candidate.Reason;
            if (input.Multiple is { } divisor && use.Value.Method.StartsWith("MultipleOf_", StringComparison.Ordinal))
            {
                reason += $", a multiple of {Number(divisor)}";
            }

            return shape with { Target = use.Value.Method, Arguments = use.Value.Arguments, Pattern = candidate.Pattern, Reason = reason };
        }

        var fallback = missed ?? (input.Name.Length == 0 ? "no name" : "no token names a pattern");
        if (input.Plain == "String")
        {
            var (method, arguments) = PatternValues.Lorem(input.Length);
            if (input.Length is { } length)
            {
                fallback += length.Max == int.MaxValue
                    ? $", length {length.Min.ToString(CultureInfo.InvariantCulture)} or more"
                    : $", length {length.Min.ToString(CultureInfo.InvariantCulture)} to {length.Max.ToString(CultureInfo.InvariantCulture)}";
            }

            return shape with { Target = method, Arguments = arguments, Pattern = "lorem", Reason = fallback };
        }

        if (input.Multiple is { } multiple && PatternValues.Multiple(input.Plain, null, multiple) is { } multipleOf)
        {
            return shape with { Target = multipleOf.Method, Arguments = multipleOf.Arguments, Pattern = "plain", Reason = $"{fallback}, a multiple of {Number(multiple)}" };
        }

        return shape with { Target = input.Plain, Pattern = "plain", Reason = fallback };
    }

    /// <summary>The candidate that the tokens of <paramref name="name"/> give, if any.</summary>
    private static IEnumerable<Candidate> FromName(string name, GuessInput input, string from)
    {
        var tokens = NameTokens.Split(name);
        for (var i = 0; i < tokens.Count; i++)
        {
            // At and On end a date. Anywhere else they are words such as the On of AddOn.
            if (tokens[i].Word is "at" or "on" && (i != tokens.Count - 1 || tokens.Count == 1))
            {
                tokens[i] = tokens[i] with { Kind = TokenKind.None, Meaning = "" };
            }
        }

        if (tokens.Count == 0)
        {
            yield break;
        }

        if (tokens[0].Kind == TokenKind.Prefix && tokens.Count > 1)
        {
            yield return new Candidate("bool", StrongScore, $"{from}prefix {tokens[0].Quoted}");
            yield break;
        }

        var unit = tokens.FindLastIndex(token => token.Kind == TokenKind.Unit);
        var unitToken = unit >= 0 ? tokens[unit] : (Token?)null;
        var unitReason = unitToken is { } named ? $", unit {named.Quoted}" : "";
        var h = tokens.FindLastIndex(token => token.Kind == TokenKind.Pattern);
        if (h < 0)
        {
            if (unitToken is { } only)
            {
                yield return new Candidate("measure", TokenScore, $"{from}unit {only.Quoted}", only.Word, only.Meaning);
            }
            else if (tokens.LastOrDefault(token => token is { Kind: TokenKind.Modifier, Meaning: "audit" }) is { Text.Length: > 0 } audit)
            {
                yield return new Candidate("date-time", AuditScore, $"{from}token {audit.Quoted}", audit.Word);
            }

            yield break;
        }

        var head = tokens[h];
        var pattern = head.Meaning;
        var score = s_weak.Contains(pattern) ? WeakScore : TokenScore;
        var reason = $"token {head.Quoted}";

        var earlier = tokens.Take(h).LastOrDefault(token => token.Kind == TokenKind.Pattern);
        if (earlier.Text is not null && Combine(earlier.Meaning, pattern) is { } combined)
        {
            pattern = combined;
            score = StrongScore;
            reason = $"tokens {earlier.Quoted} and {head.Quoted}";
        }

        foreach (var modifier in tokens.Take(h).Where(token => token.Kind == TokenKind.Modifier).Reverse())
        {
            if (Modify(modifier, pattern) is { } modified)
            {
                pattern = modified;
                score = StrongScore;
                reason = $"tokens {modifier.Quoted} and {head.Quoted}";
                break;
            }
        }

        var line = tokens.FindIndex(h + 1, token => token.Word == "line");
        if (pattern is "address" or "street" && line > h)
        {
            var number = line + 1 < tokens.Count && int.TryParse(tokens[line + 1].Text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 1;
            pattern = number > 1 ? "secondary-address" : "street";
            score = StrongScore;
            reason = line + 1 < tokens.Count
                ? $"tokens {head.Quoted}, {tokens[line].Quoted} and \"{tokens[line + 1].Text}\""
                : $"tokens {head.Quoted} and {tokens[line].Quoted}";
        }

        if (pattern is "name" or "title" or "code" or "state" && Placed(pattern, input) is { } placed)
        {
            pattern = placed.Pattern;
            score = StrongScore;
            reason += placed.Reason;
        }

        yield return new Candidate(pattern, score, from + reason + unitReason, head.Word, unitToken?.Meaning);
    }

    /// <summary>The pattern that an earlier pattern token gives a generic last token, as <c>Phone</c> does <c>Number</c>.</summary>
    private static string? Combine(string earlier, string last) => last switch
    {
        "address" when earlier is "email" or "ip-address" or "ipv6-address" or "mac-address" or "url" or "street" => earlier,
        "number" when earlier is "phone" or "card-number" or "isbn" or "ean" or "iban" or "serial" or "reference" or "sku" or "postal-code" or "bic" or "cvv" or "version" => earlier,
        "code" => earlier switch
        {
            "country" => "country-code",
            "currency" or "language" or "postal-code" or "state" or "sku" or "color" => earlier,
            "product-name" => "sku",
            _ => null,
        },
        "name" when s_named.Contains(earlier) => earlier,
        "date" or "time" or "date-time" when earlier is "birth-date" or "future-date" => earlier,
        "url" when earlier == "image-url" => earlier,
        _ => null,
    };

    /// <summary>The pattern that a modifier before the last token gives, as <c>Given</c> does <c>Name</c>.</summary>
    private static string? Modify(Token modifier, string pattern) => (modifier.Meaning, pattern) switch
    {
        ("name-part", "name") => modifier.Word switch
        {
            "first" or "given" or "middle" => "first-name",
            "last" or "family" => "last-name",
            _ => "full-name",
        },
        ("work", "title") => "job-title",
        ("relative", "date" or "date-time") when modifier.Word == "next" => "future-date",
        _ => null,
    };

    /// <summary>
    /// The pattern that the type holding the member gives a token such as <c>name</c>, and the reason, or null. The
    /// planned type is read first, then the base type that declares an inherited member.
    /// </summary>
    private static (string Pattern, string Reason)? Placed(string pattern, GuessInput input)
    {
        foreach (var typeName in new[] { input.TypeName, input.DeclaringTypeName })
        {
            if (Context(typeName) is { } context && InContext(pattern, context) is { } placed)
            {
                return (placed, $", declaring type \"{typeName}\"" + context.Kind switch
                {
                    "person" => " is a person",
                    "organization" => " is an organization",
                    "product" => " is a product",
                    "address" => " is an address",
                    _ => "",
                });
            }
        }

        return null;
    }

    /// <summary>
    /// The domain that the tokens of a type's name set: a context token such as <c>customer</c>, or the pattern of a
    /// type named for one, such as <c>Country</c>.
    /// </summary>
    private static (string? Kind, string Pattern)? Context(string? typeName)
    {
        if (typeName is null)
        {
            return null;
        }

        foreach (var token in Enumerable.Reverse(NameTokens.Split(typeName)))
        {
            switch (token.Kind)
            {
                case TokenKind.Context:
                    return (token.Meaning, "");
                case TokenKind.Pattern when token.Meaning is "company" or "organization":
                    return ("organization", "");
                case TokenKind.Pattern when token.Meaning is "product-name":
                    return ("product", "");
                case TokenKind.Pattern when token.Meaning is "address" or "street" or "city":
                    return ("address", "");
                case TokenKind.Pattern:
                    return ("pattern", token.Meaning);
            }
        }

        return null;
    }

    private static string? InContext(string pattern, (string? Kind, string Pattern) context) => (pattern, context.Kind) switch
    {
        ("name", "person") => "full-name",
        ("name", "organization") => "company",
        ("name", "product") => "product-name",
        ("name", "pattern") when context.Pattern is "category" or "tag" or "word" => "word",
        ("name", "pattern") when s_named.Contains(context.Pattern) => context.Pattern,
        ("title", "person") => "job-title",
        ("title", "product") => "product-name",
        ("code", "product") => "sku",
        ("code", "pattern") => context.Pattern switch
        {
            "country" => "country-code",
            "currency" or "language" or "state" => context.Pattern,
            _ => null,
        },
        ("state", "address" or "person") => "state",
        _ => null,
    };

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool Same(string a, string b) =>
        string.Equals(Flat(a), Flat(b), StringComparison.Ordinal);

    private static string Flat(string name) =>
        new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static string TypeLabel(string plain) => plain switch
    {
        "String" => "string",
        "Boolean" => "bool",
        "Char" => "char",
        "Byte" => "byte",
        "SByte" => "sbyte",
        "Int16" => "short",
        "UInt16" => "ushort",
        "Int32" => "int",
        "UInt32" => "uint",
        "Int64" => "long",
        "UInt64" => "ulong",
        "Single" => "float",
        "Double" => "double",
        "Decimal" => "decimal",
        _ => plain,
    };
}
