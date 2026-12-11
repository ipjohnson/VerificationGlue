using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VerificationGlue.Data;

/// <summary>One override of a path. A fill sets <see cref="Read"/> when it uses it.</summary>
internal abstract class Override
{
    public bool Read { get; set; }
}

/// <summary>An override that gives the value at its path from the context of that path.</summary>
internal abstract class ValueOverride : Override
{
    public abstract Type ValueType { get; }

    public abstract object? MakeObject(GenerateContext context);
}

internal sealed class ValueOverride<TValue>(Func<GenerateContext, TValue> make) : ValueOverride
{
    public override Type ValueType => typeof(TValue);

    public TValue Make(GenerateContext context) => make(context);

    public override object? MakeObject(GenerateContext context) => make(context);
}

/// <summary>An override of the number of items of the collection at its path.</summary>
internal sealed class CountOverride(int min, int max) : Override
{
    public int Draw(GenerateSource source) => min == max ? min : source.Count(min, max);
}

/// <summary>
/// The overrides of one <see cref="Generate"/> call, by path. Paths compare ignoring case, so a constructor
/// parameter takes the override of the property of its name. The root context holds the table, and each context
/// below it finds its own entry when it is made.
/// </summary>
internal sealed class OverrideTable
{
    private readonly Dictionary<string, Override> _entries;

    // Each path that has an entry below it, with the number of items that an index below it needs.
    private readonly Dictionary<string, int> _below = new(StringComparer.OrdinalIgnoreCase);

    public OverrideTable(Dictionary<string, Override> entries)
    {
        _entries = entries;
        foreach (var (path, entry) in entries)
        {
            if (entry is CountOverride)
            {
                Below(path, 0);
            }

            for (var at = 0; at < path.Length; at++)
            {
                if (path[at] == '.')
                {
                    Below(path[..at], 0);
                }
                else if (path[at] == '[')
                {
                    var end = path.IndexOf(']', at);
                    var index = int.Parse(path.AsSpan(at + 1, end - at - 1), NumberStyles.None, CultureInfo.InvariantCulture);
                    Below(path[..at], index + 1);
                }
            }
        }
    }

    public Override? Find(string path) => _entries.GetValueOrDefault(path);

    /// <summary>The path of each entry, in the order the overrides set them.</summary>
    public IReadOnlyCollection<string> Paths => _entries.Keys;

    public bool IsBelow(string path) => _below.ContainsKey(path);

    /// <summary>The number of items that the highest index below <paramref name="path"/> needs, or 0.</summary>
    public int Needs(string path) => _below.GetValueOrDefault(path);

    /// <exception cref="InvalidOperationException">An entry was not read.</exception>
    public void ThrowIfUnread(string call)
    {
        var unread = _entries.Where(entry => !entry.Value.Read).Select(entry => $"'{entry.Key}'").ToList();
        if (unread.Count == 0)
        {
            return;
        }

        var paths = unread.Count == 1 ? unread[0] : string.Join(", ", unread.Take(unread.Count - 1)) + " and " + unread[^1];
        var those = unread.Count == 1 ? "that path" : "those paths";
        throw new InvalidOperationException(
            $"{call} overrides {paths}, and no plan made a value at {those}. A plan makes no value below a value that an override sets, below a member that [DoNotGenerate] leaves alone, a back reference or a cycle that stops. A set or a dictionary can draw fewer items than an index needs, and Count applies only to a collection.");
    }

    private void Below(string path, int needs) =>
        _below[path] = Math.Max(needs, _below.GetValueOrDefault(path));
}
