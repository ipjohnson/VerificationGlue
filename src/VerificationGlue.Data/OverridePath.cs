using System;
using System.Globalization;
using System.Text;

namespace VerificationGlue.Data;

/// <summary>
/// Reads the path of a <see cref="Overrides{T}.Where{TValue}"/> selector from its text, which
/// <see cref="System.Runtime.CompilerServices.CallerArgumentExpressionAttribute"/> gives. The lambda is never called.
/// <c>t =&gt; t.Customer.Email</c> gives <c>Customer.Email</c>, and <c>t =&gt; t.Lines[0].Price</c> gives
/// <c>Lines[0].Price</c>.
/// </summary>
internal static class OverridePath
{
    /// <exception cref="ArgumentException">The text is not a lambda whose body is a member path of its parameter.</exception>
    public static string Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var arrow = text.IndexOf("=>", StringComparison.Ordinal);
        if (arrow < 0)
        {
            throw NotAPath(text, "it is not a lambda");
        }

        var parameter = Parameter(text.AsSpan(0, arrow));
        if (parameter is null)
        {
            throw NotAPath(text, "it is not a lambda of one parameter");
        }

        var body = text.AsSpan(arrow + 2);
        var at = SkipSpace(body, 0);
        if (at < body.Length && body[at] == '(')
        {
            throw NotAPath(text, "it casts or groups an expression");
        }

        var first = Identifier(body, ref at);
        if (first is null || first != parameter)
        {
            throw NotAPath(text, $"it does not start at the parameter '{parameter}'");
        }

        var path = new StringBuilder();
        while (true)
        {
            at = SkipSpace(body, at);
            if (at == body.Length)
            {
                break;
            }

            switch (body[at])
            {
                case '!':
                    at++;
                    continue;
                case '.':
                    at = SkipSpace(body, at + 1);
                    var name = Identifier(body, ref at) ?? throw NotAPath(text, "a '.' is not followed by a member name");
                    if (path.Length > 0)
                    {
                        path.Append('.');
                    }

                    path.Append(name);
                    continue;
                case '[':
                    at = SkipSpace(body, at + 1);
                    var start = at;
                    while (at < body.Length && char.IsAsciiDigit(body[at]))
                    {
                        at++;
                    }

                    var digits = body[start..at];
                    at = SkipSpace(body, at);
                    if (digits.Length == 0 || at == body.Length || body[at] != ']' ||
                        !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
                    {
                        throw NotAPath(text, "an index is not a whole-number literal");
                    }

                    at++;
                    path.Append('[').Append(index.ToString(CultureInfo.InvariantCulture)).Append(']');
                    continue;
                case '?':
                    throw NotAPath(text, "it uses '?.' or '?['");
                case '(':
                    throw NotAPath(text, "it calls a method");
                default:
                    throw NotAPath(text, $"it has '{body[at]}' after a member");
            }
        }

        if (path.Length == 0)
        {
            throw NotAPath(text, "it selects the value itself");
        }

        return path.ToString();
    }

    /// <summary>The name of the lambda's one parameter, from <c>t</c>, <c>(t)</c>, <c>(Order t)</c> or <c>static t</c>, or null.</summary>
    private static string? Parameter(ReadOnlySpan<char> head)
    {
        head = head.Trim();
        if (head.StartsWith("static", StringComparison.Ordinal) && head.Length > 6 && !IsIdentifierPart(head[6]))
        {
            head = head[6..].Trim();
        }

        if (head.Length > 1 && head[0] == '(' && head[^1] == ')')
        {
            head = head[1..^1].Trim();
        }

        if (head.Contains(',') || head.Length == 0)
        {
            return null;
        }

        var start = head.Length;
        while (start > 0 && (IsIdentifierPart(head[start - 1]) || head[start - 1] == '@'))
        {
            start--;
        }

        var at = 0;
        var name = Identifier(head[start..], ref at);
        return name is not null && at == head.Length - start ? name : null;
    }

    /// <summary>An identifier at <paramref name="at"/>, without a leading <c>@</c>, or null.</summary>
    private static string? Identifier(ReadOnlySpan<char> text, ref int at)
    {
        var start = at;
        if (at < text.Length && text[at] == '@')
        {
            at++;
        }

        if (at == text.Length || !(char.IsLetter(text[at]) || text[at] == '_'))
        {
            at = start;
            return null;
        }

        var nameStart = at;
        while (at < text.Length && IsIdentifierPart(text[at]))
        {
            at++;
        }

        return text[nameStart..at].ToString();
    }

    private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static int SkipSpace(ReadOnlySpan<char> text, int at)
    {
        while (at < text.Length && char.IsWhiteSpace(text[at]))
        {
            at++;
        }

        return at;
    }

    private static ArgumentException NotAPath(string text, string reason) =>
        new($"The selector '{text}' of Where is not a member path: {reason}. Overrides read the path from the selector's text and never call it. Select a property or field of the parameter, its members and the items of an array or list at a whole-number index, such as 't => t.Lines[0].Price'.", "member");
}
