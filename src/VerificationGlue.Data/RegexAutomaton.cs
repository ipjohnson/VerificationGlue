using System;
using System.Collections.Generic;
using System.Text;

namespace VerificationGlue.Data;

/// <summary>
/// The automaton of a regular expression, which the generator builds at build time from a pattern of a declared rule,
/// such as <c>[RegularExpression("^[A-Z]{2}-\d{4}$")]</c>. Each state after the start reads one character of its set,
/// so every path from the start to an accepting state spells a string that the pattern matches. <see cref="Draw"/>
/// draws such a path from a <see cref="GenerateSource"/>, so a seed replays the same string, and a replay whose
/// choices are lowered gives a shorter string with earlier characters of each set.
/// </summary>
/// <remarks>An automaton is not changed after it is made, so threads may share one.</remarks>
public sealed class RegexAutomaton
{
    /// <summary>How many characters past the shortest match or the minimum length a draw may go when no maximum stops it.</summary>
    internal const int Spread = 32;

    /// <summary>How many paths <see cref="Draw"/> walks before it gives the shortest one when <c>accepts</c> rejects each.</summary>
    internal const int MaxAttempts = 16;

    private const int Unbounded = int.MaxValue;

    private readonly (char First, int Count)[][] _ranges;
    private readonly int[] _sizes;
    private readonly int[] _states;
    private readonly int[][] _next;
    private readonly bool[] _accepting;
    private readonly int[] _shortest;
    private readonly int[] _longest;
    private readonly Func<string, bool>? _accepts;

    /// <summary>
    /// An automaton with <paramref name="states"/>.Length states, of which state 0 is the start.
    /// </summary>
    /// <param name="charSets">Each character set as pairs of a first and a last character, such as <c>"AZaz"</c>.</param>
    /// <param name="states">The index in <paramref name="charSets"/> of the character that each state reads, and -1 for the start.</param>
    /// <param name="next">The states that each state can go to, in order.</param>
    /// <param name="accepting">The states at which a string may end.</param>
    /// <param name="accepts">
    /// Null, or a check that a drawn string must pass as well, such as the first match of <c>[RegularExpression]</c>
    /// spanning the whole string. A string that fails it is drawn again.
    /// </param>
    /// <exception cref="ArgumentException">A set is empty, holds half of a surrogate pair or a pair whose last character comes before its first, or a state or set index is out of range.</exception>
    public RegexAutomaton(string[] charSets, int[] states, int[][] next, int[] accepting, Func<string, bool>? accepts = null)
    {
        ArgumentNullException.ThrowIfNull(charSets);
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(accepting);
        if (states.Length == 0 || states[0] != -1)
        {
            throw new ArgumentException("State 0 is the start, and reads no character, so its set is -1.", nameof(states));
        }

        if (next.Length != states.Length)
        {
            throw new ArgumentException($"There are {states.Length} states and {next.Length} lists of next states.", nameof(next));
        }

        _ranges = new (char, int)[charSets.Length][];
        _sizes = new int[charSets.Length];
        for (var set = 0; set < charSets.Length; set++)
        {
            (_ranges[set], _sizes[set]) = Ranges(charSets[set], set);
        }

        for (var state = 1; state < states.Length; state++)
        {
            if (states[state] < 0 || states[state] >= charSets.Length)
            {
                throw new ArgumentException($"State {state} reads set {states[state]}, and there are {charSets.Length} sets.", nameof(states));
            }
        }

        _accepting = new bool[states.Length];
        foreach (var state in accepting)
        {
            CheckState(state, states.Length, nameof(accepting));
            _accepting[state] = true;
        }

        foreach (var targets in next)
        {
            ArgumentNullException.ThrowIfNull(targets, nameof(next));
            foreach (var target in targets)
            {
                CheckState(target, states.Length, nameof(next));
                if (target == 0)
                {
                    throw new ArgumentException("No state goes back to the start, because the start reads no character.", nameof(next));
                }
            }
        }

        _states = states;
        _accepts = accepts;
        _shortest = Shortest(next, _accepting);
        _longest = Longest(next, _accepting, _shortest);
        _next = new int[next.Length][];
        for (var state = 0; state < next.Length; state++)
        {
            var live = new List<int>();
            foreach (var target in next[state])
            {
                if (_shortest[target] != Unbounded)
                {
                    live.Add(target);
                }
            }

            // A stable sort, so of two states equally near an accepting state the one listed first comes first.
            var ordered = live.ToArray();
            var keys = new long[ordered.Length];
            for (var i = 0; i < ordered.Length; i++)
            {
                keys[i] = ((long)_shortest[ordered[i]] << 32) | (uint)i;
            }

            Array.Sort(keys, ordered);
            _next[state] = ordered;
        }

        if (_shortest[0] == Unbounded)
        {
            throw new ArgumentException("No path from the start reaches an accepting state, so the automaton matches no string.", nameof(accepting));
        }
    }

    /// <summary>The fewest characters of a string the automaton matches.</summary>
    public int MinLength => _shortest[0];

    /// <summary>
    /// A string that the automaton matches, of <paramref name="minLength"/> to <paramref name="maxLength"/> characters
    /// when it has a path of such a length. At each state the draw picks among ending the string, when the state is
    /// accepting, and each next state that can still end within the length, so choice 0 ends the string or goes the
    /// shortest way. A next state is one draw and its character another, and a choice with one option draws nothing.
    /// With no maximum, the string has at most 32 characters more than the longer of the shortest match and the
    /// minimum. When no path fits the length, the draw goes the shortest way and the string may not fit it. When
    /// <c>accepts</c> rejects the string, the draw walks again, up to 16 times in all, and then gives the shortest path.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minLength"/> is negative or above <paramref name="maxLength"/>.</exception>
    public string Draw(GenerateSource source, int minLength = 0, int maxLength = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(minLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minLength, maxLength);
        if (_accepts is null)
        {
            return Walk(source, minLength, maxLength);
        }

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var text = Walk(source, minLength, maxLength);
            if (_accepts(text))
            {
                return text;
            }
        }

        return Walk(source: null, minLength, maxLength);
    }

    /// <summary>A path from the start, with each choice drawn from <paramref name="source"/>, or choice 0 each time when it is null.</summary>
    private string Walk(GenerateSource? source, int minLength, int maxLength)
    {
        var limit = Math.Min((long)maxLength, (long)Math.Max(minLength, _shortest[0]) + Spread);
        var text = new StringBuilder();
        var options = new List<int>();
        var state = 0;
        while (true)
        {
            var length = (long)text.Length;
            options.Clear();
            if (_accepting[state] && length >= minLength)
            {
                options.Add(-1);
            }

            foreach (var target in _next[state])
            {
                if (length + 1 + _shortest[target] <= limit && (_longest[target] == Unbounded || length + 1 + _longest[target] >= minLength))
                {
                    options.Add(target);
                }
            }

            int chosen;
            if (options.Count == 0)
            {
                if (_accepting[state] || _next[state].Length == 0)
                {
                    break;
                }

                chosen = _next[state][0];
            }
            else
            {
                chosen = options.Count == 1 || source is null ? options[0] : options[(int)source.Draw((ulong)(options.Count - 1))];
            }

            if (chosen == -1)
            {
                break;
            }

            text.Append(Character(source, _states[chosen]));
            state = chosen;
        }

        return text.ToString();
    }

    private char Character(GenerateSource? source, int set)
    {
        var index = _sizes[set] == 1 || source is null ? 0 : (int)source.Draw((ulong)(_sizes[set] - 1));
        foreach (var (first, count) in _ranges[set])
        {
            if (index < count)
            {
                return (char)(first + index);
            }

            index -= count;
        }

        throw new InvalidOperationException("A drawn index is past the end of its set.");
    }

    private static ((char First, int Count)[] Ranges, int Size) Ranges(string pairs, int set)
    {
        ArgumentNullException.ThrowIfNull(pairs, "charSets");
        if (pairs.Length == 0 || pairs.Length % 2 != 0)
        {
            throw new ArgumentException($"Set {set} must be pairs of a first and a last character, and has {pairs.Length} characters.", "charSets");
        }

        var ranges = new (char, int)[pairs.Length / 2];
        var size = 0;
        for (var i = 0; i < pairs.Length; i += 2)
        {
            var (first, last) = (pairs[i], pairs[i + 1]);
            if (last < first)
            {
                throw new ArgumentException($"Set {set} has the pair U+{(int)first:X4} to U+{(int)last:X4}, whose last character comes before its first.", "charSets");
            }

            if (first <= 0xDFFF && last >= 0xD800)
            {
                throw new ArgumentException($"Set {set} holds half of a surrogate pair, and a string drawn from it would not be valid UTF-16.", "charSets");
            }

            ranges[i / 2] = (first, last - first + 1);
            size += last - first + 1;
        }

        return (ranges, size);
    }

    private static void CheckState(int state, int count, string parameter)
    {
        if (state < 0 || state >= count)
        {
            throw new ArgumentException($"State {state} is out of range, and there are {count} states.", parameter);
        }
    }

    /// <summary>The fewest characters from each state to the end of a match, or <see cref="Unbounded"/> when it reaches no accepting state.</summary>
    private static int[] Shortest(int[][] next, bool[] accepting)
    {
        var shortest = new int[next.Length];
        var before = new List<int>[next.Length];
        var pending = new Queue<int>();
        for (var state = 0; state < next.Length; state++)
        {
            before[state] = [];
            shortest[state] = accepting[state] ? 0 : Unbounded;
            if (accepting[state])
            {
                pending.Enqueue(state);
            }
        }

        for (var state = 0; state < next.Length; state++)
        {
            foreach (var target in next[state])
            {
                before[target].Add(state);
            }
        }

        while (pending.Count > 0)
        {
            var state = pending.Dequeue();
            foreach (var previous in before[state])
            {
                if (shortest[previous] == Unbounded)
                {
                    shortest[previous] = shortest[state] + 1;
                    pending.Enqueue(previous);
                }
            }
        }

        return shortest;
    }

    /// <summary>
    /// The most characters from each state that reaches an accepting state to the end of a match, or
    /// <see cref="Unbounded"/> when a loop on the way lets it grow without end.
    /// </summary>
    private static int[] Longest(int[][] next, bool[] accepting, int[] shortest)
    {
        const int Open = -2;
        const int Unknown = -1;
        var longest = new int[next.Length];
        Array.Fill(longest, Unknown);
        var stack = new Stack<(int State, int Index)>();
        for (var root = 0; root < next.Length; root++)
        {
            if (longest[root] != Unknown || shortest[root] == Unbounded)
            {
                continue;
            }

            longest[root] = Open;
            stack.Push((root, 0));
            while (stack.Count > 0)
            {
                var (state, index) = stack.Pop();
                var targets = next[state];
                while (index < targets.Length && (shortest[targets[index]] == Unbounded || longest[targets[index]] >= 0 || longest[targets[index]] == Unbounded))
                {
                    index++;
                }

                if (index < targets.Length)
                {
                    var target = targets[index];
                    if (longest[target] == Open)
                    {
                        longest[target] = Unbounded;
                        stack.Push((state, index + 1));
                        continue;
                    }

                    stack.Push((state, index));
                    longest[target] = Open;
                    stack.Push((target, 0));
                    continue;
                }

                var most = accepting[state] ? 0 : Unknown;
                var unbounded = longest[state] == Unbounded;
                foreach (var target in targets)
                {
                    if (shortest[target] == Unbounded)
                    {
                        continue;
                    }

                    if (longest[target] == Unbounded)
                    {
                        unbounded = true;
                    }
                    else
                    {
                        most = Math.Max(most, longest[target] + 1);
                    }
                }

                longest[state] = unbounded ? Unbounded : most;
            }
        }

        return longest;
    }
}
