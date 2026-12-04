using System;
using System.Collections.Generic;
using System.Linq;

namespace VerificationGlue.Tests;

/// <summary>The <c>history</c>, <c>tracked</c> and <c>class</c> sections, which the runner reads before it disposes the test class.</summary>
internal static partial class FailureRecord
{
    /// <summary>
    /// Reads the tracked values and the state of <paramref name="instance"/> for the record, in each form. The runner
    /// calls it when the test body failed, after the test's own <c>finally</c> blocks ran and before it disposes the class.
    /// A section that throws holds <c>{ "$notRead": "&lt;type&gt;: &lt;message&gt;" }</c>.
    /// </summary>
    public static TestState ReadState(TestContext context, object? instance)
    {
        var state = new TestState();
        var tracked = context.Tracker.Values;
        foreach (var form in state.Forms)
        {
            Guarded(form, "history", () => History(tracked, form));
            Guarded(form, "tracked", () => Tracked(tracked, form));
            Guarded(form, "class", () => ClassState(context.Test, instance, state, form));
        }

        return state;
    }

    private static void Guarded(RecordForm form, string name, Func<RecordNode?> read)
    {
        RecordNode? section;
        try
        {
            section = read();
        }
        catch (Exception thrown)
        {
            section = RecordNode.Object().Add("$notRead", Describe(thrown));
        }

        if (section is not null)
        {
            form.Add(name, section);
        }
    }

    /// <summary>
    /// The <c>history</c> section: for each <c>TrackFully</c> value, each path whose value changed between its kept
    /// snapshots, with the value and the line of each snapshot. A value that a snapshot does not have is left out.
    /// </summary>
    private static RecordNode? History(IReadOnlyList<TrackedValue> tracked, RecordForm form)
    {
        var changed = new List<RecordNode>();
        foreach (var entry in tracked)
        {
            if (entry.Fully && entry.Snapshots.Count > 1)
            {
                changed.AddRange(Changes(entry.Expression, entry.Snapshots));
            }
        }

        return changed.Count == 0 ? null : Limited(changed, form.Limits.History, form, "history");
    }

    /// <summary>
    /// The paths whose value is not the same in every snapshot, in the order they were first written. A member that a
    /// snapshot left out because it was null or default is shown as the default of the kind of its other values.
    /// </summary>
    private static IEnumerable<RecordNode> Changes(string expression, IReadOnlyList<TrackSnapshot> snapshots)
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
            var missing = member ? DefaultLike(values) : null;
            var shown = values.Select(value => value ?? missing).ToArray();
            if (shown.Distinct(StringComparer.Ordinal).Count() < 2)
            {
                continue;
            }

            var list = RecordNode.Array();
            for (var s = 0; s < shown.Length; s++)
            {
                var item = RecordNode.Object().Add("line", snapshots[s].Line);
                if (shown[s] is { } json)
                {
                    item.Add("value", RecordNode.Parse(System.Text.Encoding.UTF8.GetBytes(json)));
                }

                list.Add(item);
            }

            var rest = path.StartsWith(expression, StringComparison.Ordinal) ? path.Substring(expression.Length).TrimStart('.') : path;
            yield return RecordNode.Object().Add("object", expression).Add("path", rest).Add("values", list);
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
    private static RecordNode? Tracked(IReadOnlyList<TrackedValue> tracked, RecordForm form)
    {
        if (tracked.Count == 0)
        {
            return null;
        }

        var entries = tracked.Take(form.Limits.Tracked)
            .Select(entry => RecordNode.Object().Add("expression", entry.Expression).Add("line", entry.Line).Add("value", entry.Write(form.Values)))
            .ToList();
        return Limited(entries, form.Limits.Tracked, form, "tracked", tracked.Count);
    }

    /// <summary>
    /// The <c>class</c> section: each field and auto-property of the test class with a value, then its static ones
    /// under <c>$shared</c>, then <c>$cut</c> with the count of those left out, <c>$null</c> with the names of those
    /// that are null or default, and <c>$notReadable</c> with those that generated code cannot read.
    /// </summary>
    private static RecordNode? ClassState(TestDescriptor test, object? instance, TestState state, RecordForm form)
    {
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
            return null;
        }

        if (form == state.Console)
        {
            state.Mocks.AddRange(fields.Mocks);
        }

        var section = RecordNode.Object();
        var shared = RecordNode.Object();
        var members = fields.Members;
        for (var i = 0; i < members.Count && i < form.Limits.Fields; i++)
        {
            var member = members[i];
            var value = member.IsMock ? RecordNode.Object().Add("$mock", member.TypeName) : member.Write(form.Values);
            (member.IsShared ? shared : section).Add(member.Name, value);
        }

        if (shared.Members.Count > 0)
        {
            section.Add("$shared", shared);
        }

        if (members.Count > form.Limits.Fields)
        {
            section.Add("$cut", members.Count - form.Limits.Fields);
            form.LeftOut("class", members.Count - form.Limits.Fields);
        }

        if (fields.Defaults.Count > 0)
        {
            section.Add("$null", Strings(fields.Defaults));
        }

        if (fields.NotReadable.Count > 0)
        {
            section.Add("$notReadable", Strings(fields.NotReadable));
        }

        return section.Members.Count == 0 ? null : section;
    }

    /// <summary>
    /// The first <paramref name="limit"/> of <paramref name="entries"/> as an array, with a last item <c>{ "$cut": n }</c>
    /// when <paramref name="total"/> is more, and the count added to the form's <c>cut</c>.
    /// </summary>
    private static RecordNode Limited(IReadOnlyList<RecordNode> entries, int limit, RecordForm form, string section, int? total = null)
    {
        var array = RecordNode.Array();
        foreach (var entry in entries.Take(limit))
        {
            array.Add(entry);
        }

        var count = total ?? entries.Count;
        if (count > limit)
        {
            array.Add(RecordNode.CutMarker(count - limit));
            form.LeftOut(section, count - limit);
        }

        return array;
    }
}
