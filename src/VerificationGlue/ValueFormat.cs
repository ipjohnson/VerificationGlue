using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VerificationGlue;

/// <summary>Writes a value as the text a failure message shows.</summary>
internal static class ValueFormat
{
    private const int MaxStringLength = 200;

    /// <summary>The items a list of items shows before it ends with <c>…</c>.</summary>
    private const int MaxListedItems = 10;

    /// <summary>How deep collections inside collections show their items. Deeper ones show <c>[…]</c>.</summary>
    private const int MaxDepth = 3;

    private const string NotRead = "not read again, because reading it could run its code";

    internal static string Format<T>(T value) => Format(value, 0);

    private static string Format<T>(T value, int depth)
    {
        try
        {
            return value switch
            {
                null => "null",
                string text => Quote(text),
                char character => "'" + Escape(character.ToString()) + "'",
                bool flag => flag ? "true" : "false",
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                System.Collections.IEnumerable => List(value, depth) ?? Unread(value),
                _ => value.ToString() ?? value.GetType().Name,
            };
        }
        catch (Exception exception)
        {
            return FormatThrew(exception);
        }
    }

    /// <summary>The placeholder for a value whose formatting threw <paramref name="exception"/>.</summary>
    internal static string FormatThrew(Exception exception) => $"<ToString threw {exception.GetType().Name}>";

    /// <summary>
    /// The first items of a collection in brackets, or null when the value is not a collection.
    /// A collection holds its items, so reading it runs no code of the value. Covariance lets
    /// <see cref="IReadOnlyCollection{T}"/> of <see cref="object"/> match a collection of any
    /// reference type without reflection, so the check is the same under Native AOT. A
    /// <see cref="HashSet{T}"/> of a value type has neither interface, so it is matched by its type.
    /// </summary>
    private static string? List(object value, int depth)
    {
        int count;
        switch (value)
        {
            case System.Collections.ICollection collection:
                count = collection.Count;
                break;
            case IReadOnlyCollection<object> collection:
                count = collection.Count;
                break;
            case System.Collections.IEnumerable set when value.GetType() is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(HashSet<>):
                count = 0;
                foreach (var _ in set)
                {
                    count++;
                }

                break;
            default:
                return null;
        }

        var shown = new List<string>();
        if (depth < MaxDepth)
        {
            if (value is System.Collections.IDictionary dictionary)
            {
                var entries = dictionary.GetEnumerator();
                while (shown.Count < MaxListedItems && entries.MoveNext())
                {
                    shown.Add(Format(entries.Key, depth + 1) + ": " + Format(entries.Value, depth + 1));
                }

                (entries as IDisposable)?.Dispose();
            }
            else
            {
                foreach (var item in (System.Collections.IEnumerable)value)
                {
                    if (shown.Count == MaxListedItems)
                    {
                        break;
                    }

                    shown.Add(Format(item, depth + 1));
                }
            }
        }

        if (shown.Count == 0)
        {
            return count == 0 ? "[]" : "[…]";
        }

        return "[" + string.Join(", ", shown) + (count > shown.Count ? ", …" : "") + "]";
    }

    /// <summary>
    /// A sequence that is not a collection, such as the result of <c>Select</c>. It is shown by its
    /// <c>ToString</c> when the type has one, and otherwise by its type name with a note.
    /// </summary>
    private static string Unread(object value)
    {
        var text = value.ToString();
        var type = value.GetType();
        return text is null || text == type.ToString() ? VerifyFailure.TypeName(type) + " (" + NotRead + ")" : text;
    }

    private static string Quote(string text) =>
        text.Length > MaxStringLength
            ? "\"" + Escape(text.Substring(0, MaxStringLength)) + "\"… (" + text.Length.ToString(CultureInfo.InvariantCulture) + " characters)"
            : "\"" + Escape(text) + "\"";

    /// <summary>Escapes control characters, and also <c>\</c> and <c>"</c> when the text is shown in quotes.</summary>
    private static string Escape(string text)
    {
        var escaped = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            escaped.Append(character switch
            {
                '\\' => "\\\\",
                '"' => "\\\"",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                '\0' => "\\0",
                _ when char.IsControl(character) => "\\u" + ((int)character).ToString("x4", CultureInfo.InvariantCulture),
                _ => character.ToString(),
            });
        }

        return escaped.ToString();
    }
}
