using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace VerificationGlue.Tests;

/// <summary>
/// Writes a failure record's model as the text the console shows: the labels <c>FAILED</c>, <c>check</c>,
/// <c>message</c> or <c>error</c>, <c>history</c>, <c>tracked</c>, <c>class</c>, <c>params</c>, <c>generated</c>,
/// <c>mocks</c>, <c>fakes</c>, <c>http</c>, <c>cut</c>, <c>data</c>, <c>rerun</c> and <c>hint</c>, in that order. A long value moves to
/// indented lines below its label.
/// </summary>
internal static class RecordText
{
    /// <summary>The width past which a value moves to indented lines below its label.</summary>
    public const int LineWidth = 100;

    private const string Indent = "            ";
    private const string CallIndent = "              ";

    private static readonly List<string> SectionOrder = ["check", "error", "state", "history", "tracked", "class", "params", "generated", "mocks", "fakes", "http"];

    /// <summary>
    /// The text of <paramref name="record"/>. With a <paramref name="lineLimit"/>, a record that reaches it names
    /// the sections it left out in a <c>cut</c> line, and a record with anything cut ends with the hint that names
    /// <c>--show-failure</c>. With none, the text is the whole record, as <c>--show-failure</c> prints it.
    /// </summary>
    public static string Write(RecordNode record, int? lineLimit)
    {
        if (record.StringOf("notBuilt") is { } notBuilt)
        {
            return "record    not built: " + notBuilt;
        }

        var test = record["test"]!;
        var header = new StringBuilder(test.IsTrue("superseded") ? "RETRIED " : "FAILED  ").Append(test.StringOf("name"));
        if (test.NumberOf("maxAttempts") is > 1 and var max)
        {
            header.Append("  attempt ").Append(test.NumberOf("attempt") ?? 1).Append(" of ").Append(max);
        }

        if (test.IsTrue("stillRunning"))
        {
            header.Append("  state read while the test still ran");
        }

        var sections = new List<Section>
        {
            Checks(record["checks"]),
            Exceptions(record["exceptions"], record.IsTrue("framesHaveNoLines")),
            Single("state", record.StringOf("state")),
            History(record["history"]),
            Tracked(record["tracked"]),
            Class(record["class"]),
            Parameters(record["params"]),
            Generated(record["generated"]),
            Mocks(record["mocks"]),
            Fakes(record["fakes"]),
            Http(record["http"]),
        };

        var lines = new List<string> { header.ToString() };
        var dropped = new List<string>();
        foreach (var section in sections)
        {
            if (section.Lines.Count == 0)
            {
                continue;
            }

            // The cut line, data, rerun and hint always follow. A section that reaches the limit keeps the
            // lines that fit and is named in the cut line with the sections after it.
            var room = (lineLimit ?? int.MaxValue) - (record["data"] is null ? 3 : 4) - lines.Count;
            if (dropped.Count == 0 && section.Lines.Count <= room)
            {
                lines.AddRange(section.Lines);
                continue;
            }

            if (dropped.Count == 0)
            {
                lines.AddRange(section.Lines.Take(room));
            }

            dropped.Add(section.Name);
        }

        if (record.StringOf("readFailure") is { } readFailure)
        {
            lines.Add(Label("record") + "not read: " + readFailure);
        }

        // The JSON file names a section it dropped at its byte limit as "dropped", by its JSON name.
        var cut = record["cut"];
        var droppedFromFile = (cut?.Members ?? [])
            .Where(member => member.Value.Kind == JsonValueKind.String && member.Value.Text == "dropped")
            .Select(member => member.Key switch { "checks" => "check", "exceptions" => "error", _ => member.Key })
            .OrderBy(name => SectionOrder.IndexOf(name));
        dropped.AddRange(droppedFromFile);

        if (dropped.Count > 0)
        {
            lines.Add(Label("cut") + string.Join(", ", dropped));
        }

        if (record["data"] is { } data)
        {
            var source = data.IsTrue("fixed") ? "[Seed]" : "run seed " + Number(data.NumberOf("runSeed") ?? 0);
            lines.Add(Label("data") + "seed " + Number(data.NumberOf("seed") ?? 0) + " from " + source + ", " + data.StringOf("culture") + ", VerificationGlue.Data " + data.StringOf("version"));
        }

        var rerun = record.StringOf("rerun") ?? "";
        lines.Add(Label("rerun") + rerun);
        if (lineLimit is not null && (dropped.Count > 0 || cut is { Members.Count: > 0 }))
        {
            lines.Add(Label("hint") + "print the full record: " + rerun.Replace(" -- --filter-uid ", " -- --show-failure "));
        }
        else if (!sections.Exists(section => section.Name is "tracked" or "class" && section.Lines.Count > 0))
        {
            lines.Add(Label("hint") + "add Track(...) for a local you want to see here");
        }

        return string.Join("\n", lines);
    }

    /// <summary>The <c>check</c> section: each failure of our checks, numbered when there are more than one.</summary>
    private static Section Checks(RecordNode? checks)
    {
        var section = new Section("check");
        var (items, cut) = Split(checks);
        var total = items.Count + cut;
        for (var i = 0; i < items.Count; i++)
        {
            var check = items[i];
            Add(section.Lines, total == 1 ? "check" : $"check {i + 1} of {total}", check.StringOf("text") ?? "");
            if (check.StringOf("file") is { } file)
            {
                section.Lines.Add(Label("at") + file + ":" + Number(check.NumberOf("line") ?? 0));
            }

            if (check.StringOf("actual") is { } actual)
            {
                Add(section.Lines, "actual", check.StringOf("subject") is { } subject && subject != actual ? subject + " = " + actual : actual);
            }

            if (check.StringOf("expected") is { } expected)
            {
                Add(section.Lines, "expected", expected);
            }

            if (check.StringOf("because") is { } because)
            {
                Add(section.Lines, "because", because);
            }

            if (check["detail"] is { Items.Count: > 0 } detail)
            {
                Add(section.Lines, "detail", string.Join("\n", detail.Items.Select(line => line.Text)));
            }
        }

        AddCut(section, cut, "check", "checks");
        return section;
    }

    /// <summary>The <c>message</c> or <c>error</c> section, named by its first exception.</summary>
    private static Section Exceptions(RecordNode? exceptions, bool noLines)
    {
        var section = new Section("error");
        foreach (var exception in exceptions?.Items ?? [])
        {
            var kind = exception.StringOf("kind") ?? "error";
            if (section.Lines.Count == 0)
            {
                section.Name = kind;
            }

            Add(section.Lines, kind, exception.StringOf("type") + ": " + exception.StringOf("message"));
            AddFrames(section, exception["frames"]);
            foreach (var inner in exception["inner"]?.Items ?? [])
            {
                Add(section.Lines, "inner", inner.StringOf("type") + ": " + inner.StringOf("message"));
                AddFrames(section, inner["frames"]);
            }
        }

        if (noLines)
        {
            section.Lines.Add(Label("frames") + "have no file and line under Native AOT");
        }

        return section;
    }

    private static void AddFrames(Section section, RecordNode? frames)
    {
        var (items, cut) = Split(frames);
        foreach (var frame in items)
        {
            var method = frame.StringOf("method");
            section.Lines.Add(Label("at") + (frame.StringOf("file") is { } file ? file + ":" + Number(frame.NumberOf("line") ?? 0) + "  " + method : method));
        }

        AddCut(section, cut, "frame", "frames");
    }

    private static Section Single(string name, string? text)
    {
        var section = new Section(name);
        if (text is not null)
        {
            section.Lines.Add(Label(name) + text);
        }

        return section;
    }

    /// <summary>The <c>history</c> section: each path that changed, with the value and the line of each snapshot.</summary>
    private static Section History(RecordNode? history)
    {
        if (NotRead("history", history) is { } notRead)
        {
            return notRead;
        }

        var section = new Section("history");
        var (items, cut) = Split(history);
        var paths = items.Select(item => FullPath(item.StringOf("object") ?? "", item.StringOf("path") ?? "")).ToList();
        var width = paths.Select(path => path.Length).DefaultIfEmpty().Max();
        for (var i = 0; i < items.Count; i++)
        {
            var values = items[i]["values"]?.Items ?? [];
            var shown = values.Select(value => (value["value"] is { } written ? Compact(written) : "(none)") + " at line " + Number(value.NumberOf("line") ?? 0));
            section.Lines.Add(Label(i == 0 ? "history" : "") + paths[i].PadRight(width) + "  " + string.Join(", ", shown));
        }

        AddCut(section, cut, "changed path", "changed paths");
        return section;
    }

    private static string FullPath(string expression, string path) =>
        path.Length == 0 ? expression : path[0] == '[' ? expression + path : expression + "." + path;

    /// <summary>The <c>tracked</c> section: each tracked value, after the line that tracked it.</summary>
    private static Section Tracked(RecordNode? tracked)
    {
        if (NotRead("tracked", tracked) is { } notRead)
        {
            return notRead;
        }

        var section = new Section("tracked");
        var (items, cut) = Split(tracked);
        for (var i = 0; i < items.Count; i++)
        {
            var entry = items[i];
            var prefix = entry.StringOf("expression") + " (line " + Number(entry.NumberOf("line") ?? 0) + ") = ";
            AddValue(section.Lines, i == 0 ? "tracked" : "", prefix, entry["value"]);
        }

        AddCut(section, cut, "tracked object", "tracked objects");
        return section;
    }

    /// <summary>
    /// The <c>class</c> section: each field with a value, then each static one marked as shared, then the line that
    /// names those that are null or default, and the one that names those generated code cannot read.
    /// </summary>
    private static Section Class(RecordNode? state)
    {
        if (NotRead("class", state) is { } notRead)
        {
            return notRead;
        }

        var section = new Section("class");
        if (state is null)
        {
            return section;
        }

        var members = state.Members.Where(member => !member.Key.StartsWith('$')).Select(member => (member.Key, member.Value))
            .Concat((state["$shared"]?.Members ?? []).Select(member => (member.Key + " (shared)", member.Value)))
            .ToList();
        for (var i = 0; i < members.Count; i++)
        {
            var (shown, value) = members[i];
            var label = i == 0 ? "class" : "";
            if (value.Kind == JsonValueKind.Object && value.Members.Count == 1 && value.StringOf("$mock") is { } mock)
            {
                section.Lines.Add(Label(label) + shown + " = mock of " + mock);
                continue;
            }

            AddValue(section.Lines, label, shown + " = ", value);
        }

        AddCut(section, state.NumberOf("$cut") ?? 0, "field", "fields");
        if (state["$null"] is { Items.Count: > 0 } defaults)
        {
            section.Lines.Add(Label("null") + string.Join(", ", defaults.Items.Select(name => name.Text)));
        }

        if (state["$notReadable"] is { Items.Count: > 0 } notReadable)
        {
            section.Lines.Add(Label(section.Lines.Count == 0 ? "class" : "") + "not readable: " + string.Join(", ", notReadable.Items.Select(name => name.Text)));
        }

        return section;
    }

    /// <summary>The <c>params</c> section: each parameter by name, with its value or what supplied it.</summary>
    private static Section Parameters(RecordNode? parameters)
    {
        var section = new Section("params");
        foreach (var parameter in parameters?.Items ?? [])
        {
            var label = section.Lines.Count == 0 ? "params" : "";
            var name = parameter.StringOf("name");
            if (parameter.IsTrue("generated"))
            {
                AddGenerated(section.Lines, label, name + " (generated) = ", parameter, name ?? "value");
                continue;
            }

            var text =
                parameter.StringOf("mock") is { } mock ? "mock of " + mock
                : parameter.StringOf("fake") is { } fake ? "fake of " + fake
                : parameter.IsTrue("notSupplied") ? "not supplied"
                : parameter.IsTrue("underTest") ? parameter.StringOf("type") + " (under test)    project " + parameter.StringOf("project")
                : null;
            if (text is null)
            {
                AddValue(section.Lines, label, name + " = ", parameter["value"]);
            }
            else
            {
                section.Lines.Add(Label(label) + name + " = " + text);
            }
        }

        return section;
    }

    /// <summary>The <c>generated</c> section: each value of a <c>Generate</c> call, after its call and the name and line of its file.</summary>
    private static Section Generated(RecordNode? generated)
    {
        var section = new Section("generated");
        var (items, cut) = Split(generated);
        for (var i = 0; i < items.Count; i++)
        {
            var entry = items[i];
            var at = entry.StringOf("file") is { } file ? " at " + System.IO.Path.GetFileName(file) + ":" + Number(entry.NumberOf("line") ?? 0) : "";
            var now = entry.IsTrue("filled") ? ", as it is now" : "";
            AddGenerated(section.Lines, i == 0 ? "generated" : "", entry.StringOf("call") + at + now + " = ", entry, "value");
        }

        AddCut(section, cut, "generated value", "generated values");
        return section;
    }

    /// <summary>
    /// Adds a generated value, or why its replay failed. An invalid value adds an <c>invalid</c> line with the path and
    /// the rule it breaks, or <paramref name="name"/> for a rule of the value itself.
    /// </summary>
    private static void AddGenerated(List<string> lines, string label, string prefix, RecordNode entry, string name)
    {
        if (entry.StringOf("notReplayed") is { } reason)
        {
            lines.Add(Label(label) + prefix + "not replayed: " + reason);
            return;
        }

        AddValue(lines, label, prefix, entry["value"]);
        if (entry["broken"] is { } broken)
        {
            var path = broken.StringOf("path") is { Length: > 0 } at ? at : name;
            lines.Add(Label("invalid") + path + " breaks " + broken.StringOf("from"));
        }
    }

    /// <summary>The <c>mocks</c> section: each member each mock received calls on, and each call.</summary>
    private static Section Mocks(RecordNode? mocks)
    {
        var section = new Section("mocks");
        var (items, cut) = Split(mocks);
        foreach (var mock in items)
        {
            var name = mock.StringOf("name");
            var type = mock.StringOf("type");
            var (members, membersCut) = Split(mock["members"]);
            if (members.Count == 0 && membersCut == 0)
            {
                section.Lines.Add(Label(section.Lines.Count == 0 ? "mocks" : "") + name + "  " + type + "  no calls");
                continue;
            }

            foreach (var member in members)
            {
                section.Lines.Add(Label(section.Lines.Count == 0 ? "mocks" : "") + name + "  " + type + "." + member.StringOf("member") + "  " + FailureRecord.More(member.NumberOf("calls") ?? 0, "call", "calls"));
                foreach (var call in member["received"]?.Items ?? [])
                {
                    section.Lines.Add(CallIndent + (call.CutCount is { } calls ? "... " + MoreLeftOut(calls, "call", "calls") : Number(call.NumberOf("call") ?? 0) + "  " + Call(call)));
                }
            }

            if (membersCut > 0)
            {
                section.Lines.Add(Indent + "... " + MoreLeftOut(membersCut, "member", "members") + " of " + name);
            }
        }

        AddCut(section, cut, "mock", "mocks");
        return section;
    }

    /// <summary>One call: its arguments by parameter name, then what it returned or threw.</summary>
    private static string Call(RecordNode call)
    {
        var parts = (call["arguments"]?.Items ?? []).Select(argument => (argument.StringOf("name") is { } name ? name + " = " : "") + Compact(argument["value"]));
        var text = string.Join(", ", parts);
        var outcome = call.StringOf("threw") is { } threw ? "threw " + threw : call["returned"] is { } returned ? "returned " + Compact(returned) : "";
        return text.Length == 0 && outcome.Length == 0 ? "called" : text.Length == 0 ? outcome : outcome.Length == 0 ? text : text + "  " + outcome;
    }

    /// <summary>The <c>fakes</c> section: each service a fake replaced, with its state.</summary>
    private static Section Fakes(RecordNode? fakes)
    {
        var section = new Section("fakes");
        foreach (var fake in fakes?.Items ?? [])
        {
            AddValue(section.Lines, section.Lines.Count == 0 ? "fakes" : "", fake.StringOf("name") + "  " + fake.StringOf("type") + " = ", fake["value"]);
        }

        return section;
    }

    /// <summary>The <c>http</c> section: each request with its status, then its content type and the start of each body.</summary>
    private static Section Http(RecordNode? http)
    {
        var section = new Section("http");
        foreach (var exchange in http?.Items ?? [])
        {
            if (exchange.CutCount is { } earlier)
            {
                section.Lines.Add(Label("http") + "... " + FailureRecord.More(earlier, "earlier request", "earlier requests"));
                continue;
            }

            var outcome = exchange.NumberOf("status") is { } status ? Number(status) + " " + exchange.StringOf("reason")
                : exchange.StringOf("threw") is { } threw ? "threw " + threw
                : "no response";
            Add(section.Lines, section.Lines.Count == 0 ? "http" : "", Number(exchange.NumberOf("number") ?? 0) + "  " + exchange.StringOf("method") + " " + exchange.StringOf("path") + "  " + outcome);
            AddBody(section, "request", exchange["request"]);
            AddBody(section, "response", exchange["response"]);
        }

        return section;
    }

    private static void AddBody(Section section, string label, RecordNode? body)
    {
        if (body is null)
        {
            return;
        }

        var type = body.StringOf("contentType");
        var text = body.StringOf("text") is { } written ? Escape(written) : "(" + body.StringOf("note") + ")";
        section.Lines.Add(CallIndent + label.PadRight(10) + (type is null ? "" : type + "  ") + text);
    }

    /// <summary>A section that could not be read: one line that says why.</summary>
    private static Section? NotRead(string name, RecordNode? node)
    {
        if (node is { Kind: JsonValueKind.Object } && node.StringOf("$notRead") is { } reason)
        {
            var section = new Section(name);
            section.Lines.Add(Label(name) + "not read: " + reason);
            return section;
        }

        return null;
    }

    /// <summary>The entries of a list, and the count of its <c>{ "$cut": n }</c> items.</summary>
    private static (List<RecordNode> Items, long Cut) Split(RecordNode? list)
    {
        var items = new List<RecordNode>();
        long cut = 0;
        foreach (var item in list?.Items ?? [])
        {
            if (item.CutCount is { } count)
            {
                cut += count;
            }
            else
            {
                items.Add(item);
            }
        }

        return (items, cut);
    }

    private static void AddCut(Section section, long count, string one, string many)
    {
        if (count > 0)
        {
            section.Lines.Add(Indent + "... " + MoreLeftOut(count, one, many));
        }
    }

    /// <summary>Adds <paramref name="prefix"/> and a value, on the same line or, when it is long, on indented lines below.</summary>
    private static void AddValue(List<string> lines, string label, string prefix, RecordNode? value)
    {
        var compact = Compact(value);
        var written = compact.Length <= LineWidth - Indent.Length - prefix.Length || IsTypeName(value)
            ? [compact]
            : Indented(value!).Split('\n');
        if (written.Length == 1)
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

    /// <summary>Adds a labelled value whose later lines are indented under the first.</summary>
    private static void Add(List<string> lines, string label, string value)
    {
        var parts = value.Replace("\r\n", "\n").Split('\n');
        lines.Add(Label(label) + parts[0]);
        for (var i = 1; i < parts.Length; i++)
        {
            lines.Add(Indent + parts[i]);
        }
    }

    /// <summary>A label padded to ten columns after the two-space indent. A longer label is followed by two spaces.</summary>
    private static string Label(string label) => "  " + (label.Length < 10 ? label.PadRight(10) : label + "  ");

    /// <summary>The count of the entries a section left out, such as <c>3 more calls</c>.</summary>
    private static string MoreLeftOut(long count, string one, string many) =>
        count.ToString("N0", CultureInfo.InvariantCulture) + " more " + (count == 1 ? one : many);

    private static string Number(long number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>A value written as its bare type name, which the console shows without quotes.</summary>
    private static bool IsTypeName(RecordNode? value) =>
        value is { Kind: JsonValueKind.Object, Members.Count: 1 } && value.Members[0].Key == "$type" && value.Members[0].Value.Kind == JsonValueKind.String;

    /// <summary>The value as compact JSON on one line, with a space inside each bracket and after each comma.</summary>
    public static string Compact(RecordNode? value) => IsTypeName(value) ? value!.Members[0].Value.Text! : Render(value ?? RecordNode.Null(), null);

    /// <summary>The value as indented JSON, two spaces for each level, with no indent on its first line.</summary>
    private static string Indented(RecordNode value) => IsTypeName(value) ? value.Members[0].Value.Text! : Render(value, "");

    private static string Render(RecordNode node, string? indent)
    {
        var text = new StringBuilder();
        Render(node, indent, text);
        return text.ToString();
    }

    private static void Render(RecordNode node, string? indent, StringBuilder text)
    {
        switch (node.Kind)
        {
            case JsonValueKind.String:
                text.Append(Quote(node.Text!));
                return;
            case JsonValueKind.Array when node.Items.Count == 0:
                text.Append("[]");
                return;
            case JsonValueKind.Object when node.Members.Count == 0:
                text.Append("{}");
                return;
            case not (JsonValueKind.Array or JsonValueKind.Object):
                text.Append(node.Text);
                return;
        }

        var isArray = node.Kind == JsonValueKind.Array;
        var inner = indent is null ? null : indent + "  ";
        text.Append(isArray ? '[' : '{');
        var count = isArray ? node.Items.Count : node.Members.Count;
        for (var i = 0; i < count; i++)
        {
            text.Append(i == 0 ? "" : ",").Append(inner is null ? " " : "\n" + inner);
            if (isArray)
            {
                Render(node.Items[i], inner, text);
            }
            else
            {
                var (name, value) = node.Members[i];
                text.Append(Quote(name)).Append(": ");
                Render(value, inner, text);
            }
        }

        text.Append(indent is null ? " " : "\n" + indent).Append(isArray ? ']' : '}');
    }

    /// <summary>A JSON string with the escapes the console record uses. The writers already cut it to its limit.</summary>
    private static string Quote(string text)
    {
        var quoted = new StringBuilder("\"");
        foreach (var character in text)
        {
            _ = character switch
            {
                '"' => quoted.Append("\\\""),
                '\\' => quoted.Append("\\\\"),
                '\n' => quoted.Append("\\n"),
                '\r' => quoted.Append("\\r"),
                '\t' => quoted.Append("\\t"),
                < ' ' => quoted.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture)),
                _ => quoted.Append(character),
            };
        }

        return quoted.Append('"').ToString();
    }

    /// <summary>A body on one line, with its control characters escaped.</summary>
    private static string Escape(string text)
    {
        var written = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            _ = character switch
            {
                '\n' => written.Append("\\n"),
                '\r' => written.Append("\\r"),
                '\t' => written.Append("\\t"),
                < ' ' => written.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture)),
                _ => written.Append(character),
            };
        }

        return written.ToString();
    }

    /// <summary>One section of the text: its console label and its lines.</summary>
    private sealed class Section(string name)
    {
        public string Name { get; set; } = name;

        public List<string> Lines { get; } = [];
    }
}
