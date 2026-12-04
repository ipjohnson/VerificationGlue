using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VerificationGlue.Tests;

/// <summary>The <c>history</c>, <c>tracked</c> and <c>class</c> sections, which the runner reads before it disposes the test class.</summary>
internal static partial class FailureRecord
{
    public const int TrackedLimit = 5;
    public const int FieldLimit = 20;
    public const int HistoryLimit = 10;

    /// <summary>
    /// Reads the tracked values and the state of <paramref name="instance"/> for the record. The runner calls it
    /// when the test body failed, after the test's own <c>finally</c> blocks ran and before it disposes the class.
    /// A section that throws becomes one line that says so.
    /// </summary>
    public static TestState ReadState(TestContext context, object? instance)
    {
        var state = new TestState(new RecordValues());
        var tracked = context.Tracker.Values;
        state.Sections.Add(Guarded("history", () => History(tracked)));
        state.Sections.Add(Guarded("tracked", () => Tracked(tracked, state.Values)));
        state.Sections.Add(Guarded("class", () => ClassState(context.Test, instance, state)));
        return state;
    }

    private static Section Guarded(string name, Func<Section> read)
    {
        try
        {
            return read();
        }
        catch (Exception thrown)
        {
            var section = new Section(name);
            section.Lines.Add(Label(name) + "not read: " + Describe(thrown));
            return section;
        }
    }

    /// <summary>
    /// The <c>history</c> section: for each <c>TrackFully</c> value, each path whose value changed between its kept
    /// snapshots, with the value and the line of each snapshot.
    /// </summary>
    private static Section History(IReadOnlyList<TrackedValue> tracked)
    {
        var section = new Section("history");
        var changed = new List<(string Path, string Values)>();
        foreach (var entry in tracked)
        {
            if (entry.Fully && entry.Snapshots.Count > 1)
            {
                changed.AddRange(Changes(entry.Snapshots));
            }
        }

        var width = changed.Take(HistoryLimit).Select(change => change.Path.Length).DefaultIfEmpty().Max();
        for (var i = 0; i < changed.Count; i++)
        {
            if (i == HistoryLimit)
            {
                section.Lines.Add(Indent + "... " + MoreLeftOut(changed.Count - HistoryLimit, "changed path", "changed paths"));
                section.Cut = true;
                break;
            }

            section.Lines.Add(Label(i == 0 ? "history" : "") + changed[i].Path.PadRight(width) + "  " + changed[i].Values);
        }

        return section;
    }

    /// <summary>
    /// The paths whose value is not the same in every snapshot, in the order they were first written. A member that a
    /// snapshot left out because it was null or default is shown as the default of the kind of its other values.
    /// </summary>
    private static IEnumerable<(string Path, string Values)> Changes(IReadOnlyList<TrackSnapshot> snapshots)
    {
        var paths = new List<string>();
        var found = new Dictionary<string, (string?[] Values, bool Member)>(StringComparer.Ordinal);
        for (var s = 0; s < snapshots.Count; s++)
        {
            foreach (var (path, json, member) in snapshots[s].Leaves)
            {
                if (!found.TryGetValue(path, out var entry))
                {
                    entry = (new string?[snapshots.Count], member);
                    found[path] = entry;
                    paths.Add(path);
                }

                entry.Values[s] = json;
            }
        }

        foreach (var path in paths)
        {
            var (values, member) = found[path];
            var missing = member ? DefaultLike(values) : "(none)";
            var shown = values.Select(value => value ?? missing).ToArray();
            if (shown.Distinct(StringComparer.Ordinal).Count() < 2)
            {
                continue;
            }

            yield return (path, string.Join(", ", shown.Select((value, s) => value + " at line " + snapshots[s].Line.ToString(CultureInfo.InvariantCulture))));
        }
    }

    /// <summary>The JSON default of the kind of <paramref name="values"/>: 0 for a number, false for a boolean, and null for any other.</summary>
    private static string DefaultLike(string?[] values)
    {
        var sample = values.FirstOrDefault(value => value is not null) ?? "null";
        return sample switch
        {
            "true" or "false" => "false",
            _ when sample.Length > 0 && (char.IsDigit(sample[0]) || sample[0] == '-') => "0",
            _ => "null",
        };
    }

    /// <summary>The <c>tracked</c> section: each tracked value, with the line that tracked it, as it is now.</summary>
    private static Section Tracked(IReadOnlyList<TrackedValue> tracked, RecordValues values)
    {
        var section = new Section("tracked");
        for (var i = 0; i < tracked.Count; i++)
        {
            if (i == TrackedLimit)
            {
                section.Lines.Add(Indent + "... " + MoreLeftOut(tracked.Count - TrackedLimit, "tracked object", "tracked objects"));
                section.Cut = true;
                break;
            }

            var entry = tracked[i];
            var prefix = entry.Expression + " (line " + entry.Line.ToString(CultureInfo.InvariantCulture) + ") = ";
            AddLines(section.Lines, i == 0 ? "tracked" : "", prefix, entry.Lines(values, RecordValues.LineWidth - Indent.Length - prefix.Length));
        }

        return section;
    }

    /// <summary>
    /// The <c>class</c> section: each field and auto-property of the test class with a value, then its static ones
    /// marked as shared, then one line that names those that are null or default, and one that names those that
    /// generated code cannot read.
    /// </summary>
    private static Section ClassState(TestDescriptor test, object? instance, TestState state)
    {
        var section = new Section("class");
        var fields = new TestClassState();
        if (instance is ITestClassState own)
        {
            own.WriteState(fields);
        }
        else if (test.WriteState is { } write)
        {
            write(instance, fields);
        }
        else
        {
            return section;
        }

        state.Mocks.AddRange(fields.Mocks);
        var members = fields.Members;
        for (var i = 0; i < members.Count; i++)
        {
            if (i == FieldLimit)
            {
                section.Lines.Add(Indent + "... " + MoreLeftOut(members.Count - FieldLimit, "field", "fields"));
                section.Cut = true;
                break;
            }

            var member = members[i];
            var label = i == 0 ? "class" : "";
            if (member.IsMock)
            {
                section.Lines.Add(Label(label) + member.Shown + " = mock of " + member.TypeName);
                continue;
            }

            var prefix = member.Shown + " = ";
            AddLines(section.Lines, label, prefix, member.Lines(state.Values, RecordValues.LineWidth - Indent.Length - prefix.Length));
        }

        if (fields.Defaults.Count > 0)
        {
            section.Lines.Add(Label("null") + string.Join(", ", fields.Defaults));
        }

        if (fields.NotReadable.Count > 0)
        {
            section.Lines.Add(Label(section.Lines.Count == 0 ? "class" : "") + "not readable: " + string.Join(", ", fields.NotReadable));
        }

        return section;
    }

    /// <summary>Adds <paramref name="prefix"/> and written lines, on one line or, when there are several, on indented lines below.</summary>
    private static void AddLines(List<string> lines, string label, string prefix, IReadOnlyList<string> written)
    {
        if (written.Count == 1)
        {
            lines.Add(Label(label) + prefix + written[0]);
            return;
        }

        lines.Add(Label(label) + prefix.TrimEnd());
        foreach (var line in written)
        {
            lines.Add(CallIndent + line);
        }
    }
}
