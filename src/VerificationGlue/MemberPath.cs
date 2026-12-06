using System;
using System.Collections.Generic;

namespace VerificationGlue;

/// <summary>Reads the member that a member lambda of <see cref="EquivalenceOptions{T}"/> names from its source text.</summary>
internal static class MemberPath
{
    private enum Token
    {
        Start,
        Open,
        Name,
        Close,
        Suffix,
        Dot,
    }

    /// <summary>
    /// The member path of a lambda that is a chain of member accesses on its parameter, such as
    /// <c>Customer.Id</c> for <c>x =&gt; x.Customer.Id</c> and an empty string for <c>x =&gt; x</c>,
    /// or null for any other source text. Parentheses, <c>!</c>, <c>?.</c>, white space and comments may appear in the chain.
    /// </summary>
    public static string? Of(string? lambda)
    {
        var arrow = lambda?.IndexOf("=>", StringComparison.Ordinal) ?? -1;
        if (arrow < 0 || Parameter(lambda!, arrow) is not { } parameter)
        {
            return null;
        }

        var names = new List<string>();
        var previous = Token.Start;
        var depth = 0;
        var index = arrow + 2;
        while (index < lambda!.Length)
        {
            var c = lambda[index];
            if (char.IsWhiteSpace(c))
            {
                index++;
            }
            else if (c == '/' && index + 1 < lambda.Length && lambda[index + 1] == '/')
            {
                var end = lambda.IndexOf('\n', index);
                index = end < 0 ? lambda.Length : end;
            }
            else if (c == '/' && index + 1 < lambda.Length && lambda[index + 1] == '*')
            {
                var end = lambda.IndexOf("*/", index + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    return null;
                }

                index = end + 2;
            }
            else if (c == '(' && previous is Token.Start or Token.Open)
            {
                depth++;
                previous = Token.Open;
                index++;
            }
            else if (c == ')' && depth > 0 && previous is Token.Name or Token.Close or Token.Suffix)
            {
                depth--;
                previous = Token.Close;
                index++;
            }
            else if (c is '!' or '?' && previous is Token.Name or Token.Close or Token.Suffix)
            {
                previous = Token.Suffix;
                index++;
            }
            else if (c == '.' && previous is Token.Name or Token.Close or Token.Suffix)
            {
                previous = Token.Dot;
                index++;
            }
            else if (IsNameStart(c) && previous is Token.Start or Token.Open or Token.Dot)
            {
                var start = index;
                index = NameEnd(lambda, index);
                var name = lambda.Substring(start, index - start).TrimStart('@');
                if (previous == Token.Dot)
                {
                    names.Add(name);
                }
                else if (name != parameter)
                {
                    return null;
                }

                previous = Token.Name;
            }
            else
            {
                return null;
            }
        }

        return depth == 0 && previous is Token.Name or Token.Close or Token.Suffix ? string.Join(".", names) : null;
    }

    /// <summary>The name of the parameter before the arrow at <paramref name="arrow"/>, as in <c>x</c>, <c>(x)</c> or <c>(Order x)</c>, or null.</summary>
    private static string? Parameter(string lambda, int arrow)
    {
        var end = arrow;
        while (end > 0 && (char.IsWhiteSpace(lambda[end - 1]) || lambda[end - 1] == ')'))
        {
            end--;
        }

        var start = end;
        while (start > 0 && (char.IsLetterOrDigit(lambda[start - 1]) || lambda[start - 1] is '_' or '@'))
        {
            start--;
        }

        return start == end ? null : lambda.Substring(start, end - start).TrimStart('@');
    }

    private static bool IsNameStart(char c) => char.IsLetter(c) || c is '_' or '@';

    private static int NameEnd(string text, int index)
    {
        index++;
        while (index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] == '_'))
        {
            index++;
        }

        return index;
    }
}
