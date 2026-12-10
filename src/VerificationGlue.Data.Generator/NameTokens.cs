using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VerificationGlue.Data.Generator;

/// <summary>What a token of a name does, from field 1 of <c>name-tokens.txt</c>.</summary>
internal enum TokenKind
{
    /// <summary>A token the list does not hold, such as a digit or <c>hired</c>.</summary>
    None,

    /// <summary>Names the pattern in its meaning, such as <c>email</c>.</summary>
    Pattern,

    /// <summary>Starts a <c>bool</c>, such as <c>is</c>.</summary>
    Prefix,

    /// <summary>Narrows the token after it. Its meaning is its group, such as <c>name-part</c>.</summary>
    Modifier,

    /// <summary>Names the unit of a number, such as <c>millisecond</c> for <c>ms</c>.</summary>
    Unit,

    /// <summary>A type or path name that sets the domain, such as <c>person</c> for <c>customer</c>.</summary>
    Context,
}

/// <summary>One token of a name.</summary>
/// <param name="Text">The token in lower case as the name spells it, such as <c>qty</c>.</param>
/// <param name="Word">The token an alias stands for, such as <c>quantity</c>, or <see cref="Text"/>.</param>
/// <param name="Meaning">Field 2 of the list, such as the pattern <c>quantity</c>, or empty for <see cref="TokenKind.None"/>.</param>
internal readonly record struct Token(string Text, string Word, TokenKind Kind, string Meaning)
{
    /// <summary>How a reason quotes the token: <c>"qty" for "quantity"</c>, or <c>"email"</c>.</summary>
    public string Quoted => Text == Word ? $"\"{Text}\"" : $"\"{Text}\" for \"{Word}\"";
}

/// <summary>
/// The tokens of member and type names, read from <c>name-tokens.txt</c> of <c>VerificationGlue.Data</c>, which the
/// generator embeds.
/// </summary>
internal static class NameTokens
{
    private static readonly Dictionary<string, (TokenKind Kind, string Meaning)> s_tokens = Load();

    /// <summary>
    /// The tokens of <paramref name="name"/>. Camel case, snake case, kebab case and digits split it, so
    /// <c>ShippingAddressLine1</c> gives <c>shipping</c>, <c>address</c>, <c>line</c> and <c>1</c>. Two or three
    /// neighbours that join into a pattern or an alias of the list are one token, so <c>FirstName</c> gives
    /// <c>firstname</c>. A plural the list does not hold is read as its singular.
    /// </summary>
    public static List<Token> Split(string name)
    {
        var words = Words(name);
        var tokens = new List<Token>(words.Count);
        for (var i = 0; i < words.Count; i++)
        {
            var joined = false;
            for (var length = Math.Min(3, words.Count - i); length >= 2 && !joined; length--)
            {
                var word = string.Concat(words.GetRange(i, length));
                if (Lookup(word) is { Kind: TokenKind.Pattern } token && !string.IsNullOrEmpty(token.Meaning))
                {
                    tokens.Add(token);
                    i += length - 1;
                    joined = true;
                }
            }

            if (!joined)
            {
                tokens.Add(Lookup(words[i]) ?? new Token(words[i], words[i], TokenKind.None, ""));
            }
        }

        return tokens;
    }

    /// <summary>
    /// The token of <paramref name="word"/> with its aliases followed, or of its singular when the list does not hold
    /// it, or null.
    /// </summary>
    private static Token? Lookup(string word)
    {
        foreach (var form in Forms(word))
        {
            if (!s_tokens.TryGetValue(form, out var entry))
            {
                continue;
            }

            var target = form;
            for (var hops = 0; hops < 4 && entry.Kind == TokenKind.None && s_tokens.TryGetValue(entry.Meaning, out var next); hops++)
            {
                target = entry.Meaning;
                entry = next;
            }

            return entry.Kind == TokenKind.None ? null : new Token(word, target, entry.Kind, entry.Meaning);
        }

        return null;
    }

    private static IEnumerable<string> Forms(string word)
    {
        yield return word;
        if (word.Length > 4 && word.EndsWith("ies", StringComparison.Ordinal))
        {
            yield return word.Substring(0, word.Length - 3) + "y";
        }

        if (word.Length > 4 && (word.EndsWith("ses", StringComparison.Ordinal) || word.EndsWith("xes", StringComparison.Ordinal) || word.EndsWith("ches", StringComparison.Ordinal) || word.EndsWith("shes", StringComparison.Ordinal)))
        {
            yield return word.Substring(0, word.Length - 2);
        }

        if (word.Length > 3 && word[word.Length - 1] == 's' && word[word.Length - 2] != 's')
        {
            yield return word.Substring(0, word.Length - 1);
        }
    }

    /// <summary>The words of a name in lower case, split at case changes, digits and anything that is not a letter or digit.</summary>
    private static List<string> Words(string name)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (!char.IsLetterOrDigit(c))
            {
                Flush();
                continue;
            }

            if (word.Length > 0)
            {
                var previous = name[i - 1];
                var startsWord =
                    (char.IsUpper(c) && (char.IsLower(previous) || char.IsDigit(previous))) ||
                    (char.IsUpper(c) && char.IsUpper(previous) && i + 1 < name.Length && char.IsLower(name[i + 1])) ||
                    (char.IsDigit(c) != char.IsDigit(previous));
                if (startsWord)
                {
                    Flush();
                }
            }

            word.Append(char.ToLowerInvariant(c));
        }

        Flush();
        return words;

        void Flush()
        {
            if (word.Length > 0)
            {
                words.Add(word.ToString());
                word.Clear();
            }
        }
    }

    /// <summary>Each token with its kind and meaning. An alias has the kind <see cref="TokenKind.None"/> and the token it stands for as its meaning.</summary>
    private static Dictionary<string, (TokenKind Kind, string Meaning)> Load()
    {
        using var stream = typeof(NameTokens).Assembly.GetManifestResourceStream("name-tokens.txt")
            ?? throw new InvalidOperationException("The generator has no name-tokens.txt.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var tokens = new Dictionary<string, (TokenKind, string)>(StringComparer.Ordinal);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var fields = line.Split('\t');
            if (fields.Length != 3)
            {
                continue;
            }

            var kind = fields[1] switch
            {
                "pattern" => TokenKind.Pattern,
                "prefix" => TokenKind.Prefix,
                "modifier" => TokenKind.Modifier,
                "unit" => TokenKind.Unit,
                "context" => TokenKind.Context,
                _ => TokenKind.None,
            };
            tokens[fields[0]] = (kind, fields[2]);
        }

        return tokens;
    }
}
