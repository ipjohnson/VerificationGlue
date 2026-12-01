using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace VerificationGlue.Tests;

/// <summary>
/// The expression that <c>--filter</c> takes, in the VSTest filter syntax. A condition is a property, an
/// operator (<c>=</c>, <c>!=</c>, <c>~</c> or <c>!~</c>) and a value, and a value alone means
/// <c>FullyQualifiedName~value</c>. <c>&amp;</c> joins conditions that must all match and applies before
/// <c>|</c>, which joins alternatives. Parentheses group, and <c>\</c> escapes one of <c>\ ( ) &amp; | = ! ~</c>.
/// Property names and values are compared without case, as xunit.v3 compares them.
/// </summary>
internal sealed class VsTestFilter
{
    public const string OptionName = "filter";

    private const string Escapable = "\\()&|=!~";

    private readonly Node _root;

    private VsTestFilter(Node root) => _root = root;

    /// <summary>Parses <paramref name="expression"/>, or returns null and says why in <paramref name="error"/>.</summary>
    public static VsTestFilter? TryParse(string expression, out string error)
    {
        var root = Tokenize(expression, out error) is { } tokens ? new Parser(tokens).Parse(out error) : null;
        if (root is null)
        {
            error = $"The --{OptionName} value '{expression}' is not valid: {error}";
            return null;
        }

        error = "";
        return new VsTestFilter(root);
    }

    public bool Matches(TestDescriptor test) => _root.Matches(test);

    /// <summary>
    /// True when the expression matches <paramref name="test"/> through a condition with <c>=</c> that
    /// matches it. A <c>~</c>, <c>!=</c> or <c>!~</c> condition does not name a test. Only such a filter
    /// runs an explicit test.
    /// </summary>
    public bool Names(TestDescriptor test) => _root.Names(test);

    /// <summary>
    /// Splits <paramref name="expression"/> into <c>( ) &amp; |</c> and the text of each condition, which
    /// keeps its escapes for <see cref="Condition.TryParse"/>.
    /// </summary>
    private static List<string>? Tokenize(string expression, out string error)
    {
        var tokens = new List<string>();
        var text = new StringBuilder();
        for (var index = 0; index < expression.Length; index++)
        {
            var current = expression[index];
            if (current == '\\')
            {
                if (index + 1 == expression.Length)
                {
                    error = "it ends with '\\'. Write \\\\ for a backslash.";
                    return null;
                }

                text.Append(current).Append(expression[++index]);
            }
            else if (current is '(' or ')' or '&' or '|')
            {
                AddText();
                tokens.Add(current.ToString());
            }
            else
            {
                text.Append(current);
            }
        }

        AddText();
        error = tokens.Count == 0 ? "it has no condition. Write a condition such as FullyQualifiedName~Checkout or Category=Slow." : "";
        return tokens.Count == 0 ? null : tokens;

        void AddText()
        {
            if (!string.IsNullOrWhiteSpace(text.ToString()))
            {
                tokens.Add(text.ToString());
            }

            text.Clear();
        }
    }

    private static bool IsOperator(string token) => token is "(" or ")" or "&" or "|";

    private sealed class Parser(List<string> tokens)
    {
        private int _position;

        public Node? Parse(out string error)
        {
            var root = Or(out error);
            if (root is not null && _position < tokens.Count)
            {
                var token = tokens[_position];
                error = token == ")"
                    ? "a ')' has no matching '('."
                    : $"'{token.Trim()}' follows a condition with no & or | between them.";
                return null;
            }

            return root;
        }

        private Node? Or(out string error)
        {
            var left = And(out error);
            while (left is not null && Peek() == "|")
            {
                _position++;
                left = And(out error) is { } right ? new Any(left, right) : null;
            }

            return left;
        }

        private Node? And(out string error)
        {
            var left = Primary(out error);
            while (left is not null && Peek() == "&")
            {
                _position++;
                left = Primary(out error) is { } right ? new All(left, right) : null;
            }

            return left;
        }

        private Node? Primary(out string error)
        {
            var token = Peek();
            if (token is null)
            {
                error = "a condition is missing at the end.";
                return null;
            }

            _position++;
            if (token == "(")
            {
                var inner = Or(out error);
                if (inner is not null && Peek() != ")")
                {
                    error = "a '(' has no matching ')'.";
                    return null;
                }

                _position++;
                return inner;
            }

            if (IsOperator(token))
            {
                error = $"a condition is missing before '{token}'.";
                return null;
            }

            return Condition.TryParse(token, out error);
        }

        private string? Peek() => _position < tokens.Count ? tokens[_position] : null;
    }

    private abstract class Node
    {
        public abstract bool Matches(TestDescriptor test);

        /// <summary>True when the node matches <paramref name="test"/> and a condition with <c>=</c> in it matches the test.</summary>
        public abstract bool Names(TestDescriptor test);
    }

    private sealed class All(Node left, Node right) : Node
    {
        public override bool Matches(TestDescriptor test) => left.Matches(test) && right.Matches(test);

        public override bool Names(TestDescriptor test) =>
            Matches(test) && (left.Names(test) || right.Names(test));
    }

    private sealed class Any(Node left, Node right) : Node
    {
        public override bool Matches(TestDescriptor test) => left.Matches(test) || right.Matches(test);

        public override bool Names(TestDescriptor test) => left.Names(test) || right.Names(test);
    }

    /// <summary>
    /// One condition. <c>FullyQualifiedName</c>, <c>Name</c> and <c>DisplayName</c> read the test's names,
    /// and any other property reads the values of the test's <c>[Trait]</c> of that name. <c>=</c> and
    /// <c>~</c> match when any value matches, and <c>!=</c> and <c>!~</c> when no value does, so a test
    /// without the trait matches <c>!=</c> and <c>!~</c>.
    /// </summary>
    private sealed class Condition(string property, string operation, string value) : Node
    {
        public static Condition? TryParse(string text, out string error)
        {
            var parts = new List<string>();
            var operations = new List<string>();
            var part = new StringBuilder();
            for (var index = 0; index < text.Length; index++)
            {
                var current = text[index];
                if (current == '\\')
                {
                    var escaped = text[++index];
                    if (!Escapable.Contains(escaped))
                    {
                        error = $"the condition '{text.Trim()}' has the escape sequence '\\{escaped}'. A backslash escapes only one of \\ ( ) & | = ! ~.";
                        return null;
                    }

                    part.Append(escaped);
                }
                else if (current is '=' or '~' || (current == '!' && index + 1 < text.Length && text[index + 1] is '=' or '~'))
                {
                    var operation = current == '!' ? "!" + text[++index] : current.ToString();
                    operations.Add(operation);
                    parts.Add(part.ToString().Trim());
                    part.Clear();
                }
                else if (current == '!')
                {
                    error = $"the condition '{text.Trim()}' has a '!' that is not part of != or !~. Write \\! for the character.";
                    return null;
                }
                else
                {
                    part.Append(current);
                }
            }

            parts.Add(part.ToString().Trim());
            error = "";
            if (operations.Count == 0)
            {
                return new Condition("FullyQualifiedName", "~", parts[0]);
            }

            if (operations.Count > 1)
            {
                error = $"the condition '{text.Trim()}' has more than one operator. Write \\ before an =, ~ or ! that is part of the value.";
                return null;
            }

            if (parts[0].Length == 0)
            {
                error = $"the condition '{text.Trim()}' has no property before '{operations[0]}'.";
                return null;
            }

            if (parts[1].Length == 0)
            {
                error = $"the condition '{text.Trim()}' has no value after '{operations[0]}'.";
                return null;
            }

            return new Condition(parts[0], operations[0], parts[1]);
        }

        public override bool Names(TestDescriptor test) => operation == "=" && Matches(test);

        public override bool Matches(TestDescriptor test)
        {
            var values = Values(test);
            return operation switch
            {
                "=" => values.Any(text => string.Equals(text, value, StringComparison.OrdinalIgnoreCase)),
                "!=" => !values.Any(text => string.Equals(text, value, StringComparison.OrdinalIgnoreCase)),
                "~" => values.Any(text => text.Contains(value, StringComparison.OrdinalIgnoreCase)),
                _ => !values.Any(text => text.Contains(value, StringComparison.OrdinalIgnoreCase)),
            };
        }

        private IEnumerable<string> Values(TestDescriptor test) => property.ToUpperInvariant() switch
        {
            "FULLYQUALIFIEDNAME" => [test.FullTypeName + "." + test.MethodName],
            "NAME" => [test.MethodName],
            "DISPLAYNAME" => [test.DisplayName],
            _ => test.Traits.Where(trait => string.Equals(trait.Key, property, StringComparison.OrdinalIgnoreCase)).Select(trait => trait.Value),
        };
    }
}
