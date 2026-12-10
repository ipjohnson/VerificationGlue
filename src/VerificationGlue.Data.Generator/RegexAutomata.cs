using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace VerificationGlue.Data.Generator;

/// <summary>The regular expression of a declared rule.</summary>
/// <param name="Options">The <c>RegexOptions</c> as a number, such as 1 for <c>IgnoreCase</c>.</param>
/// <param name="FirstMatch">
/// True for <c>[RegularExpression]</c> of DataAnnotations, which passes a value only when the first match starts at
/// its start and ends at its end. Every other rule passes a value that holds a match anywhere.
/// </param>
internal sealed record RegexPattern(string Pattern, int Options, bool FirstMatch);

/// <summary>The automaton that the patterns of a member give, and each pattern the generator cannot draw with the reason.</summary>
/// <param name="Code">The <c>new RegexAutomaton(...)</c> expression, or null when no pattern can be drawn.</param>
internal sealed record RegexBuild(string? Code, IReadOnlyList<(RegexPattern Pattern, string Reason)> Unsupported);

/// <summary>
/// Turns the regular expressions of a member into the automaton that <c>RegexAutomaton</c> walks at run time, as Fare
/// does at run time. The automaton has a state for each character that the pattern reads and a start state, and each
/// path from the start to an accepting state spells a string that the pattern matches from its start to its end. It
/// reads a subset of .NET's syntax: characters and escapes, <c>.</c>, sets with ranges, negation and subtraction,
/// <c>\d \w \s</c> and their negations, <c>\p{L} \p{Lu} \p{Ll} \p{N} \p{Nd}</c>, groups of every kind that only
/// group, alternation, the quantifiers and their lazy forms, <c>^ $ \A \z \Z</c> at the start and end of the
/// pattern, and the options <c>i m n s x</c>. A set that a negation or a class gives is drawn from printable ASCII, so
/// <c>.</c> draws from U+0020 to U+007E. Several patterns of one member join into one automaton that matches them all.
/// </summary>
internal static class RegexAutomata
{
    /// <summary>The most states that the automaton of one pattern, or of the patterns of a member joined, may have.</summary>
    public const int MaxStates = 1000;

    private const int MaxTransitions = 20_000;
    private const int MaxRepeat = 1000;

    private const int IgnoreCase = 1;
    private const int Multiline = 2;
    private const int ExplicitCapture = 4;
    private const int Singleline = 16;
    private const int IgnorePatternWhitespace = 32;
    private const int RightToLeft = 64;

    /// <summary>
    /// The automaton of the patterns that can be drawn, joined, and each pattern that cannot, with the reason as a
    /// clause such as <c>uses a lookahead at index 3</c>. With <paramref name="pad"/>, each side of a pattern that
    /// <c>IsMatch</c> applies with no anchor on it takes any printable characters, as <c>IsMatch</c> allows, so
    /// <c>[0-9]</c> joins with <c>[a-z]</c> or with a least length.
    /// </summary>
    public static RegexBuild Build(IReadOnlyList<RegexPattern> patterns, bool pad)
    {
        var unsupported = new List<(RegexPattern, string)>();
        Automaton? joined = null;
        var used = new List<RegexPattern>();
        foreach (var pattern in patterns)
        {
            try
            {
                var automaton = Of(pattern, pad && !pattern.FirstMatch);
                joined = joined is null ? automaton : Join(joined, automaton);
                used.Add(pattern);
            }
            catch (NotDrawn reason)
            {
                unsupported.Add((pattern, reason.Message));
            }
        }

        return new RegexBuild(joined is null ? null : Render(joined, used.Where(pattern => pattern.FirstMatch).Select(pattern => pattern.Pattern).Distinct().ToList()), unsupported);
    }

    /// <summary>
    /// The automaton of one pattern. With <paramref name="pad"/>, a pattern with no start anchor gets any printable
    /// characters before it, and one with no end anchor gets them after it.
    /// </summary>
    /// <exception cref="NotDrawn">The pattern uses a construct the generator cannot draw.</exception>
    internal static Automaton Of(RegexPattern pattern, bool pad = false)
    {
        if ((pattern.Options & RightToLeft) != 0)
        {
            throw new NotDrawn("uses RegexOptions.RightToLeft");
        }

        var root = new Parser(pattern.Pattern, pattern.Options).Parse();
        Anchors(root, startOnly: true, endOnly: true);
        if (pad)
        {
            var any = new Repeat(new Leaf(CharRanges.Printable), 0, -1);
            var items = new List<Node>();
            if (!HasAnchor(root, start: true))
            {
                items.Add(any);
            }

            items.Add(root);
            if (!HasAnchor(root, start: false))
            {
                items.Add(any);
            }

            root = new Sequence(items);
        }

        var builder = new Builder();
        var fragment = builder.Build(root);
        var accepting = new HashSet<int>(fragment.Last);
        if (fragment.Nullable)
        {
            accepting.Add(0);
        }

        builder.Link(new[] { 0 }, fragment.First);
        return Prune(new Automaton(builder.Sets, builder.Next, accepting), "matches no string");
    }

    /// <summary>The arguments of <c>RegexAutomaton</c> for <paramref name="automaton"/>: each distinct set as pairs, the set of each state, the next states and the accepting states.</summary>
    internal static (string[] Sets, int[] States, int[][] Next, int[] Accepting) Tables(Automaton automaton)
    {
        var sets = new List<string>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var states = new List<int> { -1 };
        for (var state = 1; state < automaton.Sets.Count; state++)
        {
            var pairs = automaton.Sets[state]!.Pairs();
            if (!index.TryGetValue(pairs, out var set))
            {
                index[pairs] = set = sets.Count;
                sets.Add(pairs);
            }

            states.Add(set);
        }

        return ([.. sets], [.. states], automaton.Next.Select(next => next.ToArray()).ToArray(), automaton.Accepting.OrderBy(state => state).ToArray());
    }

    /// <summary>The <c>new RegexAutomaton(...)</c> expression of <paramref name="automaton"/>, with a check of the first match of each of <paramref name="firstMatch"/>.</summary>
    internal static string Render(Automaton automaton, IReadOnlyList<string> firstMatch)
    {
        var (sets, states, next, accepting) = Tables(automaton);
        var text = new StringBuilder("new global::VerificationGlue.Data.RegexAutomaton(")
            .Append("new string[] { ").Append(string.Join(", ", sets.Select(set => SymbolDisplay.FormatLiteral(set, quote: true)))).Append(" }, ")
            .Append("new int[] { ").Append(string.Join(", ", states.Select(Number))).Append(" }, ")
            .Append("new int[][] { ").Append(string.Join(", ", next.Select(targets => targets.Length == 0 ? "new int[0]" : "new int[] { " + string.Join(", ", targets.Select(Number)) + " }"))).Append(" }, ")
            .Append("new int[] { ").Append(string.Join(", ", accepting.Select(Number))).Append(" }");
        if (firstMatch.Count > 0)
        {
            text.Append(", static value => ")
                .Append(string.Join(" && ", firstMatch.Select(pattern => $"Values.FirstMatchSpans(value, {SymbolDisplay.FormatLiteral(pattern, quote: true)})")));
        }

        return text.Append(')').ToString();
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The automaton that matches what both match: a state for each pair of states that the two reach on the same
    /// characters, which reads the characters both read.
    /// </summary>
    internal static Automaton Join(Automaton left, Automaton right)
    {
        var sets = new List<CharRanges?> { null };
        var next = new List<List<int>> { new() };
        var accepting = new HashSet<int>();
        var pairs = new Dictionary<(int, int), int> { [(0, 0)] = 0 };
        var pending = new Queue<(int Left, int Right)>();
        pending.Enqueue((0, 0));
        var transitions = 0;
        while (pending.Count > 0)
        {
            var (a, b) = pending.Dequeue();
            var state = pairs[(a, b)];
            if (left.Accepting.Contains(a) && right.Accepting.Contains(b))
            {
                accepting.Add(state);
            }

            foreach (var x in left.Next[a])
            {
                foreach (var y in right.Next[b])
                {
                    var both = left.Sets[x]!.Intersect(right.Sets[y]!);
                    if (both.IsEmpty)
                    {
                        continue;
                    }

                    if (!pairs.TryGetValue((x, y), out var target))
                    {
                        if (sets.Count >= MaxStates)
                        {
                            throw new NotDrawn($"gives more than {MaxStates} states when joined with the other patterns of the member");
                        }

                        pairs[(x, y)] = target = sets.Count;
                        sets.Add(both);
                        next.Add([]);
                        pending.Enqueue((x, y));
                    }

                    next[state].Add(target);
                    if (++transitions > MaxTransitions)
                    {
                        throw new NotDrawn($"gives more than {MaxTransitions} transitions when joined with the other patterns of the member");
                    }
                }
            }
        }

        return Prune(new Automaton(sets, next, accepting), "matches no string that the other patterns of the member match");
    }

    /// <summary>The automaton with only the states that the start reaches and that reach an accepting state, numbered in the order the start reaches them.</summary>
    private static Automaton Prune(Automaton automaton, string empty)
    {
        var count = automaton.Sets.Count;
        var before = Enumerable.Range(0, count).Select(_ => new List<int>()).ToList();
        for (var state = 0; state < count; state++)
        {
            foreach (var target in automaton.Next[state])
            {
                before[target].Add(state);
            }
        }

        var live = new bool[count];
        var pending = new Queue<int>(automaton.Accepting);
        foreach (var state in automaton.Accepting)
        {
            live[state] = true;
        }

        while (pending.Count > 0)
        {
            foreach (var previous in before[pending.Dequeue()])
            {
                if (!live[previous])
                {
                    live[previous] = true;
                    pending.Enqueue(previous);
                }
            }
        }

        if (!live[0])
        {
            throw new NotDrawn(empty);
        }

        var numbers = new Dictionary<int, int> { [0] = 0 };
        var order = new List<int> { 0 };
        for (var i = 0; i < order.Count; i++)
        {
            foreach (var target in automaton.Next[order[i]])
            {
                if (live[target] && !numbers.ContainsKey(target))
                {
                    numbers[target] = order.Count;
                    order.Add(target);
                }
            }
        }

        return new Automaton(
            order.Select(state => automaton.Sets[state]).ToList(),
            order.Select(state => automaton.Next[state].Where(target => live[target]).Select(target => numbers[target]).Distinct().ToList()).ToList(),
            new HashSet<int>(automaton.Accepting.Where(numbers.ContainsKey).Select(state => numbers[state])));
    }

    /// <summary>
    /// Checks that each anchor is at the start or the end of every match, where a string that the automaton spells
    /// always meets it, so the automaton leaves it out. <paramref name="startOnly"/> is true when nothing before
    /// <paramref name="node"/> can read a character, and <paramref name="endOnly"/> when nothing after it can.
    /// </summary>
    private static void Anchors(Node node, bool startOnly, bool endOnly)
    {
        switch (node)
        {
            case Anchor anchor when anchor.Start && !startOnly:
                throw new NotDrawn($"puts {anchor.Text} at index {anchor.Index}, which is not the start of the pattern");
            case Anchor anchor when !anchor.Start && !endOnly:
                throw new NotDrawn($"puts {anchor.Text} at index {anchor.Index}, which is not the end of the pattern");
            case Sequence sequence:
                for (var i = 0; i < sequence.Items.Count; i++)
                {
                    Anchors(
                        sequence.Items[i],
                        startOnly && sequence.Items.Take(i).All(Silent),
                        endOnly && sequence.Items.Skip(i + 1).All(Silent));
                }

                break;
            case Alternation alternation:
                foreach (var branch in alternation.Branches)
                {
                    Anchors(branch, startOnly, endOnly);
                }

                break;
            case Repeat repeat:
                var once = repeat.Max is 0 or 1 || Silent(repeat.Body);
                Anchors(repeat.Body, startOnly && once, endOnly && once);
                break;
        }
    }

    private static bool HasAnchor(Node node, bool start) => node switch
    {
        Anchor anchor => anchor.Start == start,
        Sequence sequence => sequence.Items.Any(item => HasAnchor(item, start)),
        Alternation alternation => alternation.Branches.Any(branch => HasAnchor(branch, start)),
        Repeat repeat => HasAnchor(repeat.Body, start),
        _ => false,
    };

    /// <summary>True when the node reads no character on any path.</summary>
    private static bool Silent(Node node) => node switch
    {
        Leaf => false,
        Sequence sequence => sequence.Items.All(Silent),
        Alternation alternation => alternation.Branches.All(Silent),
        Repeat repeat => repeat.Max == 0 || Silent(repeat.Body),
        _ => true,
    };

    /// <summary>The automaton of a pattern: the set each state reads, with null for the start, the states each goes to, and the accepting states.</summary>
    internal sealed record Automaton(List<CharRanges?> Sets, List<List<int>> Next, HashSet<int> Accepting);

    /// <summary>A construct the generator cannot draw. The message is a clause, such as <c>uses a lookahead at index 3</c>.</summary>
    internal sealed class NotDrawn(string reason) : Exception(reason);

    internal abstract class Node;

    private sealed class Leaf(CharRanges set) : Node
    {
        public CharRanges Set { get; } = set;
    }

    private sealed class Empty : Node;

    private sealed class Anchor(bool isStart, int index, string text) : Node
    {
        public bool Start { get; } = isStart;

        public int Index { get; } = index;

        public string Text { get; } = text;
    }

    private sealed class Sequence(List<Node> items) : Node
    {
        public List<Node> Items { get; } = items;
    }

    private sealed class Alternation(List<Node> branches) : Node
    {
        public List<Node> Branches { get; } = branches;
    }

    /// <summary>A quantifier. <see cref="Max"/> is -1 when there is no maximum.</summary>
    private sealed class Repeat(Node body, int min, int max) : Node
    {
        public Node Body { get; } = body;

        public int Min { get; } = min;

        public int Max { get; } = max;
    }

    /// <summary>What a pattern can or cannot read and match from its start, its end, and the states between.</summary>
    private sealed record Fragment(bool Nullable, List<int> First, List<int> Last)
    {
        public static Fragment Empty => new(true, [], []);
    }

    /// <summary>Builds the position automaton: each character that the pattern reads is a state, and a state goes to each state that can read the next character.</summary>
    private sealed class Builder
    {
        private readonly HashSet<(int, int)> _links = [];

        public List<CharRanges?> Sets { get; } = [null];

        public List<List<int>> Next { get; } = [[]];

        public Fragment Build(Node node)
        {
            switch (node)
            {
                case Leaf leaf:
                    if (Sets.Count > MaxStates)
                    {
                        throw new NotDrawn($"gives more than {MaxStates} states");
                    }

                    Sets.Add(leaf.Set);
                    Next.Add([]);
                    var state = Sets.Count - 1;
                    return new Fragment(false, [state], [state]);
                case Sequence sequence:
                    return sequence.Items.Aggregate(Fragment.Empty, (fragment, item) => Then(fragment, Build(item)));
                case Alternation alternation:
                    var branches = alternation.Branches.Select(Build).ToList();
                    return new Fragment(
                        branches.Any(branch => branch.Nullable),
                        branches.SelectMany(branch => branch.First).Distinct().ToList(),
                        branches.SelectMany(branch => branch.Last).Distinct().ToList());
                case Repeat repeat:
                    return Repeat(repeat);
                default:
                    return Fragment.Empty;
            }
        }

        private Fragment Repeat(Repeat repeat)
        {
            if (repeat.Max == 0 || Silent(repeat.Body))
            {
                return Fragment.Empty;
            }

            var result = Fragment.Empty;
            if (repeat.Max == -1)
            {
                for (var i = 0; i < repeat.Min - 1; i++)
                {
                    result = Then(result, Build(repeat.Body));
                }

                var loop = Build(repeat.Body);
                Link(loop.Last, loop.First);
                return Then(result, repeat.Min == 0 ? loop with { Nullable = true } : loop);
            }

            for (var i = 0; i < repeat.Min; i++)
            {
                result = Then(result, Build(repeat.Body));
            }

            // x{0,3} is (x(x(x)?)?)?, so each copy goes on to the next or ends, and the links grow with the count.
            var copies = Enumerable.Range(0, repeat.Max - repeat.Min).Select(_ => Build(repeat.Body)).ToList();
            Fragment? tail = null;
            for (var i = copies.Count - 1; i >= 0; i--)
            {
                tail = (tail is null ? copies[i] : Then(copies[i], tail)) with { Nullable = true };
            }

            return tail is null ? result : Then(result, tail);
        }

        private Fragment Then(Fragment left, Fragment right)
        {
            Link(left.Last, right.First);
            return new Fragment(
                left.Nullable && right.Nullable,
                left.Nullable ? left.First.Concat(right.First).Distinct().ToList() : left.First,
                right.Nullable ? right.Last.Concat(left.Last).Distinct().ToList() : right.Last);
        }

        public void Link(IEnumerable<int> from, List<int> to)
        {
            foreach (var source in from)
            {
                foreach (var target in to)
                {
                    if (_links.Add((source, target)))
                    {
                        Next[source].Add(target);
                        if (_links.Count > MaxTransitions)
                        {
                            throw new NotDrawn($"gives more than {MaxTransitions} transitions");
                        }
                    }
                }
            }
        }
    }

    /// <summary>A recursive descent parser of the subset of .NET's syntax that <see cref="RegexAutomata"/> reads.</summary>
    private sealed class Parser(string text, int options)
    {
        private int _position;
        private int _options = options;

        public Node Parse()
        {
            var node = Alternatives();
            if (_position < text.Length)
            {
                throw Invalid("has a ) with no ( before it");
            }

            return node;
        }

        private bool IgnoringCase => (_options & IgnoreCase) != 0;

        private bool AtEnd => _position >= text.Length;

        private char Current => text[_position];

        private Node Alternatives()
        {
            var branches = new List<Node> { Items() };
            while (!AtEnd && Current == '|')
            {
                _position++;
                branches.Add(Items());
            }

            return branches.Count == 1 ? branches[0] : new Alternation(branches);
        }

        private Node Items()
        {
            var items = new List<Node>();
            while (true)
            {
                SkipIgnored();
                if (AtEnd || Current is '|' or ')')
                {
                    break;
                }

                if (Atom() is not { } atom)
                {
                    continue;
                }

                SkipIgnored();
                items.Add(Quantified(atom));
            }

            return items.Count switch
            {
                0 => new Empty(),
                1 => items[0],
                _ => new Sequence(items),
            };
        }

        private Node Quantified(Node atom)
        {
            var start = _position;
            if (Quantifier(consume: true) is not { } bounds)
            {
                return atom;
            }

            if (atom is Anchor anchor)
            {
                throw Invalid($"has a quantifier on {anchor.Text}", start);
            }

            if (!AtEnd && Current == '?')
            {
                _position++;
            }

            SkipIgnored();
            if (Quantifier(consume: false) is not null)
            {
                throw Invalid("has a nested quantifier");
            }

            return new Repeat(atom, bounds.Min, bounds.Max);
        }

        /// <summary>The bounds of the quantifier at the position, or null when there is none. A <c>{</c> that starts no quantifier is a literal.</summary>
        private (int Min, int Max)? Quantifier(bool consume)
        {
            if (AtEnd)
            {
                return null;
            }

            (int, int)? bounds;
            var end = _position + 1;
            switch (Current)
            {
                case '*':
                    bounds = (0, -1);
                    break;
                case '+':
                    bounds = (1, -1);
                    break;
                case '?':
                    bounds = (0, 1);
                    break;
                case '{':
                    var min = Digits(ref end);
                    if (min is null)
                    {
                        return null;
                    }

                    long? max = min;
                    if (end < text.Length && text[end] == ',')
                    {
                        end++;
                        max = Digits(ref end) ?? -1;
                    }

                    if (end >= text.Length || text[end] != '}')
                    {
                        return null;
                    }

                    end++;
                    if (max != -1 && max < min)
                    {
                        throw Invalid("has a quantifier whose range is in reverse order");
                    }

                    if (min > MaxRepeat || max > MaxRepeat)
                    {
                        throw new NotDrawn($"repeats a part more than {MaxRepeat} times at index {_position}");
                    }

                    bounds = ((int)min.Value, (int)max.Value);
                    break;
                default:
                    return null;
            }

            if (consume)
            {
                _position = end;
            }

            return bounds;
        }

        private long? Digits(ref int end)
        {
            var start = end;
            long value = 0;
            while (end < text.Length && text[end] is >= '0' and <= '9')
            {
                value = Math.Min(value * 10 + (text[end] - '0'), int.MaxValue);
                end++;
            }

            return end == start ? null : value;
        }

        /// <summary>The node at the position, or null for an inline option or a comment, which match nothing.</summary>
        private Node? Atom()
        {
            var start = _position;
            switch (Current)
            {
                case '(':
                    return Group();
                case '[':
                    return Leaf(Set(), start);
                case '.':
                    _position++;
                    return Leaf(CharRanges.Printable, start);
                case '^':
                    _position++;
                    return new Anchor(isStart: true, start, "^");
                case '$':
                    _position++;
                    return new Anchor(isStart: false, start, "$");
                case '\\':
                    var item = Escape(inSet: false);
                    return (Node?)item.Anchor ?? Leaf(item.Set ?? CharRanges.Of(item.Char!.Value, item.Char.Value), start);
                case '*' or '+' or '?':
                    throw Invalid("has a quantifier that follows nothing");
                case '{' when Quantifier(consume: false) is not null:
                    throw Invalid("has a quantifier that follows nothing");
                default:
                    var literal = Literal();
                    return Leaf(CharRanges.Of(literal, literal), start);
            }
        }

        private int Literal()
        {
            if (char.IsSurrogate(Current))
            {
                throw new NotDrawn($"uses a character outside the Basic Multilingual Plane at index {_position}");
            }

            return text[_position++];
        }

        private Leaf Leaf(CharRanges set, int start)
        {
            if (set.IsEmpty)
            {
                throw new NotDrawn($"has a set at index {start} with no character the generator draws");
            }

            return new Leaf(set);
        }

        private Node? Group()
        {
            var start = _position;
            _position++;
            var saved = _options;
            if (!AtEnd && Current == '?')
            {
                _position++;
                if (AtEnd)
                {
                    throw Invalid("has a ( with no ) after it", start);
                }

                switch (Current)
                {
                    case ':':
                        _position++;
                        break;
                    case '=' or '!':
                        throw new NotDrawn($"uses a lookahead at index {start}");
                    case '>':
                        throw new NotDrawn($"uses an atomic group at index {start}");
                    case '(':
                        throw new NotDrawn($"uses a conditional at index {start}");
                    case '#':
                        var close = text.IndexOf(')', _position);
                        if (close < 0)
                        {
                            throw Invalid("has a comment with no ) after it", start);
                        }

                        _position = close + 1;
                        return null;
                    case '<' or '\'':
                        Name(start);
                        break;
                    default:
                        if (Options(start))
                        {
                            return null;
                        }

                        break;
                }
            }

            var body = Alternatives();
            if (AtEnd || Current != ')')
            {
                throw Invalid("has a ( with no ) after it", start);
            }

            _position++;
            _options = saved;
            return body;
        }

        private void Name(int start)
        {
            var close = Current == '<' ? '>' : '\'';
            _position++;
            if (close == '>' && !AtEnd && Current is '=' or '!')
            {
                throw new NotDrawn($"uses a lookbehind at index {start}");
            }

            var end = text.IndexOf(close, _position);
            if (end <= _position)
            {
                throw Invalid("has a group name with no end", start);
            }

            if (text.Substring(_position, end - _position).IndexOf('-') >= 0)
            {
                throw new NotDrawn($"uses a balancing group at index {start}");
            }

            _position = end + 1;
        }

        /// <summary>Reads <c>(?imnsx-imnsx)</c> or the start of <c>(?imnsx-imnsx:</c>, and true for the first, whose options last to the end of the group around it.</summary>
        private bool Options(int start)
        {
            var on = true;
            while (!AtEnd && Current is 'i' or 'm' or 'n' or 's' or 'x' or '-')
            {
                var flag = Current switch
                {
                    'i' => IgnoreCase,
                    'm' => Multiline,
                    'n' => ExplicitCapture,
                    's' => Singleline,
                    'x' => IgnorePatternWhitespace,
                    _ => 0,
                };
                if (flag == 0)
                {
                    on = false;
                }
                else
                {
                    _options = on ? _options | flag : _options & ~flag;
                }

                _position++;
            }

            if (!AtEnd && Current == ')')
            {
                _position++;
                return true;
            }

            if (!AtEnd && Current == ':')
            {
                _position++;
                return false;
            }

            throw Invalid("has a grouping construct that .NET does not know", start);
        }

        private CharRanges Set()
        {
            var start = _position;
            _position++;
            var negate = !AtEnd && Current == '^';
            if (negate)
            {
                _position++;
            }

            var set = CharRanges.None;
            CharRanges? subtract = null;
            var first = true;
            while (true)
            {
                if (AtEnd)
                {
                    throw Invalid("has a [ with no ] after it", start);
                }

                if (Current == ']' && !first)
                {
                    _position++;
                    break;
                }

                if (Current == '-' && !first && _position + 1 < text.Length && text[_position + 1] == '[')
                {
                    _position++;
                    subtract = Set();
                    if (AtEnd || Current != ']')
                    {
                        throw Invalid("has a subtraction that is not the last part of its set", start);
                    }

                    _position++;
                    break;
                }

                first = false;
                var item = Current == '\\' ? Escape(inSet: true) : new Item(Literal(), null, null);
                if (item.Char is { } low && !AtEnd && Current == '-' && _position + 1 < text.Length && text[_position + 1] is not (']' or '['))
                {
                    _position++;
                    var high = Current == '\\' ? Escape(inSet: true) : new Item(Literal(), null, null);
                    if (high.Char is not { } last)
                    {
                        throw Invalid("has a range that ends in a class", start);
                    }

                    if (last < low)
                    {
                        throw Invalid("has a range in reverse order", start);
                    }

                    set = set.Union(CharRanges.Of(low, last));
                }
                else
                {
                    set = set.Union(item.Set ?? CharRanges.Of(item.Char!.Value, item.Char.Value));
                }
            }

            if (negate)
            {
                set = (IgnoringCase ? set.WithOtherCase() : set).Complement();
            }

            return subtract is null ? set : set.Subtract(subtract);
        }

        private Item Escape(bool inSet)
        {
            var start = _position;
            _position++;
            if (AtEnd)
            {
                throw Invalid("ends in \\", start);
            }

            var c = text[_position++];
            switch (c)
            {
                case 'd':
                    return new Item(null, CharRanges.Digits, null);
                case 'D':
                    return new Item(null, CharRanges.Digits.Complement(), null);
                case 'w':
                    return new Item(null, CharRanges.Word, null);
                case 'W':
                    return new Item(null, CharRanges.Word.Complement(), null);
                case 's':
                    return new Item(null, CharRanges.Space, null);
                case 'S':
                    return new Item(null, CharRanges.Space.Complement(), null);
                case 'p' or 'P':
                    return new Item(null, Category(c == 'P', start), null);
                case 'b' when inSet:
                    return new Item(8, null, null);
                case 'b' or 'B':
                    throw new NotDrawn($"uses \\{c} at index {start}");
                case 'A' or 'z' or 'Z' when !inSet:
                    return new Item(null, null, new Anchor(isStart: c == 'A', start, "\\" + c));
                case 'G':
                    throw new NotDrawn($"uses \\G at index {start}");
                case >= '1' and <= '9' or 'k':
                    throw new NotDrawn($"uses a backreference at index {start}");
                case '0':
                    var octal = 0;
                    for (var i = 0; i < 2 && !AtEnd && Current is >= '0' and <= '7'; i++)
                    {
                        octal = (octal * 8) + (text[_position++] - '0');
                    }

                    return new Item(octal, null, null);
                case 't':
                    return new Item('\t', null, null);
                case 'n':
                    return new Item('\n', null, null);
                case 'r':
                    return new Item('\r', null, null);
                case 'f':
                    return new Item('\f', null, null);
                case 'v':
                    return new Item('\v', null, null);
                case 'e':
                    return new Item(0x1B, null, null);
                case 'a':
                    return new Item(0x07, null, null);
                case 'x':
                    return new Item(Hex(2, start), null, null);
                case 'u':
                    var unit = Hex(4, start);
                    if (unit is >= 0xD800 and <= 0xDFFF)
                    {
                        throw new NotDrawn($"uses a character outside the Basic Multilingual Plane at index {start}");
                    }

                    return new Item(unit, null, null);
                case 'c':
                    if (AtEnd || !char.IsLetter(Current) || Current > 'z')
                    {
                        throw Invalid("has \\c with no letter after it", start);
                    }

                    return new Item(text[_position++] & 0x1F, null, null);
                default:
                    if (char.IsLetterOrDigit(c))
                    {
                        throw Invalid($"has the escape \\{c}, which .NET does not know", start);
                    }

                    if (char.IsSurrogate(c))
                    {
                        throw new NotDrawn($"uses a character outside the Basic Multilingual Plane at index {start}");
                    }

                    return new Item(c, null, null);
            }
        }

        private int Hex(int digits, int start)
        {
            if (_position + digits > text.Length ||
                !int.TryParse(text.Substring(_position, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
            {
                throw Invalid($"has an escape that needs {digits} hex digits", start);
            }

            _position += digits;
            return value;
        }

        private CharRanges Category(bool negate, int start)
        {
            var close = AtEnd || Current != '{' ? -1 : text.IndexOf('}', _position);
            if (close < 0)
            {
                throw Invalid("has \\p with no {name} after it", start);
            }

            var name = text.Substring(_position + 1, close - _position - 1);
            _position = close + 1;
            var set = name switch
            {
                "L" => CharRanges.Of('A', 'Z').Union(CharRanges.Of('a', 'z')),
                "Lu" => CharRanges.Of('A', 'Z'),
                "Ll" => CharRanges.Of('a', 'z'),
                "N" or "Nd" => CharRanges.Digits,
                _ => throw new NotDrawn($"uses the Unicode category \\{(negate ? 'P' : 'p')}{{{name}}} at index {start}"),
            };
            return negate ? (IgnoringCase ? set.WithOtherCase() : set).Complement() : set;
        }

        /// <summary>Skips white space and comments under <c>IgnorePatternWhitespace</c>.</summary>
        private void SkipIgnored()
        {
            if ((_options & IgnorePatternWhitespace) == 0)
            {
                return;
            }

            while (!AtEnd)
            {
                if (Current is ' ' or '\t' or '\n' or '\r' or '\f' or '\v')
                {
                    _position++;
                }
                else if (Current == '#')
                {
                    var end = text.IndexOf('\n', _position);
                    _position = end < 0 ? text.Length : end + 1;
                }
                else
                {
                    return;
                }
            }
        }

        private NotDrawn Invalid(string reason, int? at = null) =>
            new($"is not a pattern .NET can parse: it {reason} at index {(at ?? _position).ToString(CultureInfo.InvariantCulture)}");

        /// <summary>A character, a set or an anchor that an escape gives.</summary>
        private readonly record struct Item(int? Char, CharRanges? Set, Anchor? Anchor);
    }
}

/// <summary>
/// A set of UTF-16 code units as sorted ranges that do not touch. A negation takes the complement in printable ASCII,
/// from U+0020 to U+007E, and so does every class: <c>\w</c> is <c>[0-9A-Za-z_]</c> and <c>\s</c> is a space. Each
/// class is exact in printable ASCII, so a complement of it is too, and every character the set holds matches.
/// </summary>
internal sealed class CharRanges
{
    private const int First = 0x20;
    private const int Last = 0x7E;

    private readonly List<(int Low, int High)> _ranges;

    private CharRanges(List<(int, int)> ranges) => _ranges = ranges;

    public static CharRanges None { get; } = new([]);

    public static CharRanges Printable { get; } = Of(First, Last);

    public static CharRanges Digits { get; } = Of('0', '9');

    public static CharRanges Word { get; } = Of('0', '9').Union(Of('A', 'Z')).Union(Of('_', '_')).Union(Of('a', 'z'));

    public static CharRanges Space { get; } = Of(' ', ' ');

    public bool IsEmpty => _ranges.Count == 0;

    /// <summary>The characters from <paramref name="low"/> to <paramref name="high"/>, without the halves of surrogate pairs.</summary>
    public static CharRanges Of(int low, int high) =>
        new CharRanges([(low, high)]).Subtract(new CharRanges([(0xD800, 0xDFFF)]));

    public CharRanges Union(CharRanges other) => Normal(_ranges.Concat(other._ranges));

    public CharRanges Intersect(CharRanges other)
    {
        var result = new List<(int, int)>();
        foreach (var (low, high) in _ranges)
        {
            foreach (var (otherLow, otherHigh) in other._ranges)
            {
                var from = Math.Max(low, otherLow);
                var to = Math.Min(high, otherHigh);
                if (from <= to)
                {
                    result.Add((from, to));
                }
            }
        }

        return Normal(result);
    }

    public CharRanges Subtract(CharRanges other)
    {
        var result = new List<(int, int)>();
        foreach (var (low, high) in _ranges)
        {
            var from = low;
            foreach (var (otherLow, otherHigh) in other._ranges)
            {
                if (otherHigh < from || otherLow > high)
                {
                    continue;
                }

                if (otherLow > from)
                {
                    result.Add((from, otherLow - 1));
                }

                from = Math.Max(from, otherHigh + 1);
            }

            if (from <= high)
            {
                result.Add((from, high));
            }
        }

        return Normal(result);
    }

    /// <summary>The printable ASCII characters that the set does not hold.</summary>
    public CharRanges Complement() => Printable.Subtract(this);

    /// <summary>The set with the other case of each ASCII letter it holds, so a negation under <c>IgnoreCase</c> leaves out both.</summary>
    public CharRanges WithOtherCase()
    {
        var upper = Intersect(Of('a', 'z'))._ranges.Select(range => (range.Low - 32, range.High - 32));
        var lower = Intersect(Of('A', 'Z'))._ranges.Select(range => (range.Low + 32, range.High + 32));
        return Normal(_ranges.Concat(upper).Concat(lower));
    }

    /// <summary>
    /// The set as pairs of a first and a last character, as <c>RegexAutomaton</c> reads it: the digits, upper case and
    /// lower case letters first, so a draw of 0 gives a letter or digit when the set holds one, then the rest in order.
    /// </summary>
    public string Pairs()
    {
        var pieces = new List<(int Low, int High)>();
        foreach (var range in _ranges)
        {
            var from = range.Low;
            foreach (var bound in new[] { '0' - 1, '9', 'A' - 1, 'Z', 'a' - 1, 'z' })
            {
                if (bound >= from && bound < range.High)
                {
                    pieces.Add((from, bound));
                    from = bound + 1;
                }
            }

            pieces.Add((from, range.High));
        }

        static bool Plain(int c) => c is >= '0' and <= '9' or >= 'A' and <= 'Z' or >= 'a' and <= 'z';
        var text = new StringBuilder();
        foreach (var (low, high) in pieces.Where(piece => Plain(piece.Low)).Concat(pieces.Where(piece => !Plain(piece.Low))))
        {
            text.Append((char)low).Append((char)high);
        }

        return text.ToString();
    }

    private static CharRanges Normal(IEnumerable<(int Low, int High)> ranges)
    {
        var result = new List<(int, int)>();
        foreach (var (low, high) in ranges.OrderBy(range => range.Low))
        {
            if (result.Count > 0 && low <= result[result.Count - 1].Item2 + 1)
            {
                var last = result[result.Count - 1];
                result[result.Count - 1] = (last.Item1, Math.Max(last.Item2, high));
            }
            else
            {
                result.Add((low, high));
            }
        }

        return new CharRanges(result);
    }
}
