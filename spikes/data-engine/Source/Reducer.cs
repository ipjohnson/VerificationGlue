namespace DataEngine;

/// <summary>The smallest failing choice sequence the reducer found, and how many runs it took.</summary>
public sealed record Reduction(IReadOnlyList<ulong> Choices, int Runs);

/// <summary>
/// Reduces a failing choice sequence with no knowledge of the values it makes. It deletes marked parts, deletes
/// blocks of numbers, sets blocks to 0, lowers each number toward 0, and lowers equal numbers together, and
/// replays each candidate. A candidate is kept when it
/// still fails and its sequence is smaller: shorter, or the same length and lower at the first difference.
/// </summary>
public static class Reducer
{
    public static Reduction Reduce(ChoiceSource failing, Func<ChoiceSource, bool> fails, int maxRuns = 5_000)
    {
        var current = failing.Choices.ToList();
        var spans = failing.Spans.ToList();
        var runs = 0;
        var tried = new HashSet<string>();

        bool Try(List<ulong> candidate)
        {
            if (runs >= maxRuns || !tried.Add(string.Join(',', candidate)))
            {
                return false;
            }

            runs++;
            var source = new ChoiceSource(candidate);
            if (!fails(source) || !Smaller(source.Choices, current))
            {
                return false;
            }

            current = source.Choices;
            spans = [.. source.Spans];
            return true;
        }

        var changed = true;
        while (changed && runs < maxRuns)
        {
            changed = false;

            for (var i = 0; i < spans.Count;)
            {
                var (start, end) = spans.OrderByDescending(span => span.End - span.Start).ElementAt(i);
                if (end > start && Try([.. current.Take(start), .. current.Skip(end)]))
                {
                    changed = true;
                    i = 0;
                }
                else
                {
                    i++;
                }
            }

            foreach (var size in (int[])[8, 4, 2, 1])
            {
                for (var start = current.Count - size; start >= 0; start--)
                {
                    if (start + size <= current.Count && Try([.. current.Take(start), .. current.Skip(start + size)]))
                    {
                        changed = true;
                    }
                }
            }

            foreach (var size in (int[])[8, 4, 2])
            {
                for (var start = current.Count - size; start >= 0; start--)
                {
                    if (start + size <= current.Count && current.Skip(start).Take(size).Any(value => value != 0)
                        && Try([.. current.Take(start), .. Enumerable.Repeat(0UL, size), .. current.Skip(start + size)]))
                    {
                        changed = true;
                    }
                }
            }

            for (var i = 0; i < current.Count; i++)
            {
                if (current[i] == 0)
                {
                    continue;
                }

                if (Try(With(current, i, 0)))
                {
                    changed = true;
                    continue;
                }

                var low = 1UL;
                var high = current[i];
                while (low < high && i < current.Count)
                {
                    var middle = low + ((high - low) / 2);
                    if (Try(With(current, i, middle)))
                    {
                        changed = true;
                        high = middle;
                    }
                    else
                    {
                        low = middle + 1;
                    }
                }
            }

            foreach (var value in current.Where(value => value != 0).GroupBy(value => value).Where(group => group.Count() > 1).Select(group => group.Key).ToList())
            {
                var low = 0UL;
                var high = value;
                while (low < high)
                {
                    var middle = low + ((high - low) / 2);
                    if (Try([.. current.Select(choice => choice == high ? middle : choice)]))
                    {
                        changed = true;
                        high = middle;
                    }
                    else
                    {
                        low = middle + 1;
                    }
                }
            }
        }

        return new Reduction(current, runs);
    }

    private static List<ulong> With(List<ulong> choices, int index, ulong value)
    {
        var copy = choices.ToList();
        copy[index] = value;
        return copy;
    }

    private static bool Smaller(List<ulong> candidate, List<ulong> current)
    {
        if (candidate.Count != current.Count)
        {
            return candidate.Count < current.Count;
        }

        for (var i = 0; i < candidate.Count; i++)
        {
            if (candidate[i] != current[i])
            {
                return candidate[i] < current[i];
            }
        }

        return false;
    }
}
