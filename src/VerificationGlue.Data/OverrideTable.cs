using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VerificationGlue.Data;

/// <summary>One override of a path. A fill sets <see cref="Read"/> when it uses it.</summary>
internal abstract class Override
{
    public bool Read { get; set; }

    /// <summary>The rule that the entry breaks, for an entry of a <see cref="Validity.Invalid"/> value, or null.</summary>
    public GenerateRule? Broken { get; init; }

    /// <summary>True when a plan does not make the value at the entry's path null, so the entry has a value to reach.</summary>
    public virtual bool KeepsPath => false;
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

/// <summary>
/// An override of the number of items of the collection at its path: from <paramref name="min"/> to
/// <paramref name="max"/>, or one of <paramref name="counts"/> when it is given.
/// </summary>
internal sealed class CountOverride(int min, int max, int[]? counts = null) : Override
{
    public override bool KeepsPath => true;

    public int Draw(GenerateSource source) =>
        counts is not null ? counts.Length == 1 ? counts[0] : source.Pick(counts)
        : min == max ? min
        : source.Count(min, max);
}

/// <summary>
/// The rule that <see cref="Member{T, TValue}.Invalid"/> or <see cref="Member{T, TValue}.Breaks"/> asks to break at
/// its path: one of the member's declared rules when <see cref="Rule"/> is null. The call replaces it with the entry
/// that breaks the rule before the value is made.
/// </summary>
internal sealed class BreakMark(Rule? rule) : Override
{
    public Rule? Rule { get; } = rule;
}

/// <summary>
/// A rule that the plan breaks itself at its path, because the value comes from another member's value, as
/// <see cref="GenerateContext.BreaksRule"/> says.
/// </summary>
internal sealed class PlannedBreak : Override
{
    public override bool KeepsPath => true;
}

/// <summary>
/// A path whose value a broken rule reads, such as the start of a range whose end breaks it, so the plan does not
/// make it null. Nothing reads the entry itself.
/// </summary>
internal sealed class KeepOverride : Override
{
    public KeepOverride()
    {
        Read = true;
    }

    public override bool KeepsPath => true;
}

/// <summary>
/// The class that a case of <see cref="Generate.Pairwise{T}"/> gives the member at its path. The draws of
/// <see cref="ProfileValues"/> and <see cref="GenerateContext.Count(int, int, int)"/> read it.
/// </summary>
internal sealed class ClassOverride(ValueClass value) : Override
{
    public ValueClass Class { get; } = value;
}

/// <summary>
/// The classes that the draws of one value offer at each path, in the order the value first reached each path. Only a
/// path with index 0 for each item of a collection is kept, as <see cref="GenerateRule.Path"/> names an item.
/// </summary>
internal sealed class ClassProbe
{
    private readonly Dictionary<string, int> _index = new(StringComparer.OrdinalIgnoreCase);

    public List<(string Path, int Classes)> Paths { get; } = [];

    public void Offer(string path, int classes)
    {
        if (classes == 0 || !string.Equals(GenerateRule.Shape(path), path, StringComparison.Ordinal))
        {
            return;
        }

        if (_index.TryGetValue(path, out var at))
        {
            Paths[at] = (Paths[at].Path, Paths[at].Classes | classes);
            return;
        }

        _index.Add(path, Paths.Count);
        Paths.Add((path, classes));
    }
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
        Index();
    }

    /// <summary>A table with no entries, which a <see cref="Validity.Invalid"/> value puts its broken rule in.</summary>
    public static OverrideTable Empty() => new(new Dictionary<string, Override>(StringComparer.OrdinalIgnoreCase));

    /// <summary>The table of a case of <see cref="Generate.Pairwise{T}"/>, with the class of each path.</summary>
    public static OverrideTable ForClasses(IEnumerable<KeyValuePair<string, ValueClass>> classes)
    {
        var entries = new Dictionary<string, Override>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, value) in classes)
        {
            entries.Add(path, new ClassOverride(value));
        }

        return new OverrideTable(entries) { IsPairwise = true };
    }

    /// <summary>The table of the value that finds the classes of a plan for <see cref="Generate.Pairwise{T}"/>.</summary>
    public static OverrideTable ForProbe(ClassProbe probe) => new(new Dictionary<string, Override>(StringComparer.OrdinalIgnoreCase)) { Probe = probe, IsPairwise = true };

    /// <summary>
    /// True for the table of a case of <see cref="Generate.Pairwise{T}"/> or of its probe. Such a value draws no
    /// features for swarm testing to turn off, so each member has the class that the case gives it.
    /// </summary>
    public bool IsPairwise { get; private init; }

    /// <summary>The recorder of the classes that each draw offers, for the probe of <see cref="Generate.Pairwise{T}"/>, or null.</summary>
    public ClassProbe? Probe { get; private init; }

    /// <summary>The rule that a <see cref="Validity.Invalid"/> value breaks, or null.</summary>
    public GenerateRule? Broken { get; private set; }

    /// <summary>Sets the entry of <paramref name="path"/>, or removes it when <paramref name="entry"/> is null.</summary>
    public void Set(string path, Override? entry)
    {
        _entries.Remove(path);
        if (entry is not null)
        {
            _entries.Add(path, entry);
            Broken = entry.Broken ?? Broken;
        }

        _below.Clear();
        Index();
    }

    /// <summary>The path and entry of each entry.</summary>
    public IEnumerable<(string Path, Override Entry)> Entries() => _entries.Select(entry => (entry.Key, entry.Value));

    /// <summary>The path and entry of each mark of <see cref="Member{T, TValue}.Invalid"/> and <see cref="Member{T, TValue}.Breaks"/>.</summary>
    public List<(string Path, BreakMark Mark)> Marks() =>
        _entries.Where(entry => entry.Value is BreakMark).Select(entry => (entry.Key, (BreakMark)entry.Value)).ToList();

    private void Index()
    {
        foreach (var (path, entry) in _entries)
        {
            if (entry.KeepsPath)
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

    /// <summary>
    /// The path of each override that the call set, in the order the overrides set them. The entries of a broken rule
    /// and the classes of a case of <see cref="Generate.Pairwise{T}"/> are not listed.
    /// </summary>
    public IReadOnlyCollection<string> Paths =>
        _entries.Where(entry => entry.Value.Broken is null && entry.Value is not (KeepOverride or ClassOverride)).Select(entry => entry.Key).ToList();

    public bool IsBelow(string path) => _below.ContainsKey(path);

    /// <summary>The number of items that the highest index below <paramref name="path"/> needs, or 0.</summary>
    public int Needs(string path) => _below.GetValueOrDefault(path);

    /// <exception cref="InvalidOperationException">An entry was not read.</exception>
    public void ThrowIfUnread(string call)
    {
        if (_entries.FirstOrDefault(entry => !entry.Value.Read && entry.Value.Broken is not null) is { Value.Broken: { } broken } missed)
        {
            throw new InvalidOperationException(
                $"{call} breaks {broken.Display} at '{missed.Key}', and no plan made a value at that path. A plan makes no value below a value that an override sets, a back reference or a cycle that stops, and a set can draw fewer items than an index needs. Break a rule of another member with Where(...).Invalid().");
        }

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
