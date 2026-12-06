using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace VerificationGlue.Tests;

/// <summary>
/// The values one test attempt tracked with <c>Track</c>, and the captures it made with <c>CaptureValue</c> with the
/// snapshot of each later <c>DiffValue</c>.
/// </summary>
internal sealed class Tracker
{
    /// <summary>The snapshots kept for one capture: the capture and the latest 19 of <c>DiffValue</c>.</summary>
    public const int SnapshotLimit = 20;

    private readonly object _gate = new();
    private readonly List<TrackedValue> _values = [];
    private readonly List<CapturedValue> _captures = [];

    /// <summary>The tracked values in the order they were first tracked.</summary>
    public IReadOnlyList<TrackedValue> Values
    {
        get
        {
            lock (_gate)
            {
                return _values.ToArray();
            }
        }
    }

    /// <summary>The label and the kept snapshots of each capture, in the order the keys were first captured.</summary>
    public IReadOnlyList<(string Label, TrackSnapshot[] Snapshots)> Captures
    {
        get
        {
            lock (_gate)
            {
                return _captures.Select(capture => (capture.Key.Label, capture.Snapshots.ToArray())).ToArray();
            }
        }
    }

    /// <summary>
    /// Tracks <paramref name="value"/> under <paramref name="expression"/>. The same reference, or a value type,
    /// tracked again under the same text keeps one entry with the latest line.
    /// </summary>
    public void Add<T>(T value, string expression, int line)
    {
        lock (_gate)
        {
            var entry = _values.Find(candidate => candidate.Expression == expression && candidate.Holds(value));
            if (entry is null)
            {
                entry = new TrackedValue<T>(value, expression);
                _values.Add(entry);
            }
            else
            {
                entry.Replace(value);
            }

            entry.Line = line;
        }
    }

    /// <summary>Writes <paramref name="value"/> now and keeps it as the capture of <paramref name="key"/>, in place of any earlier one.</summary>
    public void Capture<T>(CaptureKey key, T value, int line)
    {
        var snapshot = TrackSnapshot.Of(value, key.Label, line);
        lock (_gate)
        {
            var capture = _captures.Find(candidate => candidate.Key == key);
            if (capture is null)
            {
                _captures.Add(new CapturedValue(key, snapshot));
            }
            else
            {
                capture.Snapshots.Clear();
                capture.Snapshots.Add(snapshot);
            }
        }
    }

    /// <summary>Writes <paramref name="value"/> now, keeps the snapshot for the record, and compares it with the capture of <paramref name="key"/>.</summary>
    /// <exception cref="InvalidOperationException">The test has no capture of <paramref name="key"/>.</exception>
    public IReadOnlyList<ValueChange> Diff<T>(CaptureKey key, T value, int line)
    {
        var snapshot = TrackSnapshot.Of(value, key.Label, line);
        TrackSnapshot captured;
        lock (_gate)
        {
            var capture = _captures.Find(candidate => candidate.Key == key) ??
                throw new InvalidOperationException($"{key.Call("DiffValue")} found no {key.Call("CaptureValue")} in this test.");
            captured = capture.Snapshots[0];
            capture.Snapshots.Add(snapshot);
            if (capture.Snapshots.Count > SnapshotLimit)
            {
                capture.Snapshots.RemoveAt(1);
            }
        }

        var changes = TrackSnapshot.Changes([captured, snapshot]);
        return changes.Count == 0
            ? Array.Empty<ValueChange>()
            : changes.Select(change => new ValueChange(change.Path, change.Values[0] ?? TrackSnapshot.None, change.Values[1] ?? TrackSnapshot.None)).ToArray();
    }

    private sealed class CapturedValue(CaptureKey key, TrackSnapshot captured)
    {
        public CaptureKey Key { get; } = key;

        /// <summary>The capture, then the kept snapshots of <c>DiffValue</c>, oldest first.</summary>
        public List<TrackSnapshot> Snapshots { get; } = [captured];
    }
}

/// <summary>
/// The key of a capture: the type argument <c>T</c>, and for a keyed call the type argument <c>TKey</c> and the key.
/// </summary>
internal readonly record struct CaptureKey(Type Type, Type? KeyType, object? Key)
{
    private static readonly Dictionary<Type, string> Keywords = new()
    {
        [typeof(bool)] = "bool",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(char)] = "char",
        [typeof(decimal)] = "decimal",
        [typeof(double)] = "double",
        [typeof(float)] = "float",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(nint)] = "nint",
        [typeof(nuint)] = "nuint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(string)] = "string",
        [typeof(object)] = "object",
    };

    public static CaptureKey Of<T>() => new(typeof(T), null, null);

    public static CaptureKey Of<T, TKey>(TKey key) => new(typeof(T), typeof(TKey), key);

    /// <summary>The C# name of the type, with the key when there is one, such as <c>Order</c> or <c>Order["before"]</c>.</summary>
    public string Label => CSharpName(Type) + (KeyType is null ? "" : "[" + KeyText(Key) + "]");

    /// <summary>The call of <paramref name="method"/> with this key, such as <c>DiffValue&lt;Order&gt;("before")</c>.</summary>
    public string Call(string method) => method + "<" + CSharpName(Type) + ">(" + (KeyType is null ? "" : KeyText(Key)) + ")";

    /// <summary>The name C# code gives <paramref name="type"/>, without its namespace, such as <c>int?</c> or <c>List&lt;Order&gt;</c>.</summary>
    internal static string CSharpName(Type type)
    {
        if (Keywords.TryGetValue(type, out var keyword))
        {
            return keyword;
        }

        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return CSharpName(underlying) + "?";
        }

        if (type.IsArray)
        {
            return CSharpName(type.GetElementType()!) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        }

        if (!type.IsGenericType)
        {
            return type.Name;
        }

        var name = type.Name;
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        return (tick < 0 ? name : name.Substring(0, tick)) + "<" + string.Join(", ", type.GetGenericArguments().Select(CSharpName)) + ">";
    }

    /// <summary>The key as a C# literal for a string, a character, a Boolean, an enum value and a number, and its <c>ToString</c> otherwise.</summary>
    private static string KeyText(object? key) =>
        key switch
        {
            null => "null",
            string text => Quoted(text, '"'),
            char character => Quoted(character.ToString(), '\''),
            bool flag => flag ? "true" : "false",
            Enum value => CSharpName(value.GetType()) + "." + value,
            long number => number.ToString(CultureInfo.InvariantCulture) + "L",
            ulong number => number.ToString(CultureInfo.InvariantCulture) + "UL",
            uint number => number.ToString(CultureInfo.InvariantCulture) + "U",
            float number => number.ToString(CultureInfo.InvariantCulture) + "F",
            double number => number.ToString(CultureInfo.InvariantCulture) + "D",
            decimal number => number.ToString(CultureInfo.InvariantCulture) + "M",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => key.ToString() ?? "",
        };

    private static string Quoted(string text, char quote) =>
        quote + text.Replace("\\", "\\\\").Replace(quote.ToString(), "\\" + quote).Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t") + quote;
}

/// <summary>One tracked value, its source text and the line that tracked it last.</summary>
internal abstract class TrackedValue(string expression)
{
    public string Expression { get; } = expression;

    public int Line { get; set; }

    /// <summary>True when <paramref name="value"/> is the value this entry holds: the same reference, or any value of a value type.</summary>
    public abstract bool Holds<TOther>(TOther value);

    /// <summary>Holds <paramref name="value"/> in place of the value this entry held.</summary>
    public abstract void Replace<TOther>(TOther value);

    /// <summary>The value as the record writes it, with the writer for its declared type.</summary>
    public abstract RecordNode Write(RecordValues values);

    /// <summary>
    /// The leaves of a written value by path in the value, in the order they were written: <c>Total</c> for a member,
    /// <c>Lines[0]</c> for an item, and an empty path for a value that is one leaf. Each leaf knows whether it is a
    /// member, whose absence means null or default.
    /// </summary>
    public static List<(string Path, string Json, bool Member)> Flatten(byte[] json)
    {
        var leaves = new List<(string, string, bool)>();
        using var document = JsonDocument.Parse(json);
        Add(document.RootElement, "", false);
        return leaves;

        void Add(JsonElement element, string path, bool member)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object when element.EnumerateObject().GetEnumerator().MoveNext() && !IsMarker(element):
                    foreach (var property in element.EnumerateObject())
                    {
                        Add(property.Value, path.Length == 0 ? property.Name : path + "." + property.Name, true);
                    }

                    return;
                case JsonValueKind.Array when element.GetArrayLength() > 0:
                    var index = 0;
                    foreach (var item in element.EnumerateArray())
                    {
                        Add(item, path + "[" + index.ToString(CultureInfo.InvariantCulture) + "]", false);
                        index++;
                    }

                    return;
                default:
                    leaves.Add((path, element.GetRawText(), member));
                    return;
            }
        }
    }

    /// <summary>A <c>$ref</c>, <c>$cut</c> or <c>$threw</c> object, which is one value and not members.</summary>
    private static bool IsMarker(JsonElement element)
    {
        foreach (var property in element.EnumerateObject())
        {
            return property.Name.StartsWith('$');
        }

        return false;
    }
}

internal sealed class TrackedValue<T>(T value, string expression) : TrackedValue(expression)
{
    private T _value = value;

    public override bool Holds<TOther>(TOther value) =>
        typeof(T).IsValueType ? typeof(TOther) == typeof(T) : ReferenceEquals(_value, value);

    public override void Replace<TOther>(TOther value)
    {
        if (value is T typed)
        {
            _value = typed;
        }
    }

    public override RecordNode Write(RecordValues values) => values.Write(_value, Expression);
}

/// <summary>One snapshot of a captured value: the line of the <c>CaptureValue</c> or <c>DiffValue</c> call and the leaves of the written JSON.</summary>
internal sealed class TrackSnapshot(int line, List<(string Path, string Json, bool Member)> leaves)
{
    /// <summary>The text of a value that one side of a comparison does not have.</summary>
    public const string None = "(none)";

    public int Line { get; } = line;

    public IReadOnlyList<(string Path, string Json, bool Member)> Leaves { get; } = leaves;

    /// <summary>Writes <paramref name="value"/> now as compact JSON with the limits of the record's JSON file.</summary>
    public static TrackSnapshot Of<T>(T value, string label, int line)
    {
        try
        {
            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, ValueWriters.WriterOptions))
            {
                new ValueWriteContext(ValueWriteLimits.File).WriteRoot(writer, label, value);
            }

            return new TrackSnapshot(line, TrackedValue.Flatten(buffer.WrittenSpan.ToArray()));
        }
        catch (Exception thrown)
        {
            return new TrackSnapshot(line, [("", "{\"$threw\":\"" + thrown.GetType().Name + "\"}", false)]);
        }
    }

    /// <summary>
    /// The paths whose value is not the same in every snapshot, in the order they were first written, with the value
    /// in each snapshot. A member that a snapshot left out because it was null or default holds the default of the
    /// kind of its other values. Any other path that a snapshot does not have, such as a member of an item that is
    /// gone, holds null.
    /// </summary>
    public static List<(string Path, string?[] Values)> Changes(IReadOnlyList<TrackSnapshot> snapshots)
    {
        var paths = new List<string>();
        var found = new Dictionary<string, (string?[] Values, bool Member)>(StringComparer.Ordinal);
        var present = new HashSet<string>[snapshots.Count];
        for (var s = 0; s < snapshots.Count; s++)
        {
            present[s] = new HashSet<string>(StringComparer.Ordinal) { "" };
            foreach (var (path, json, member) in snapshots[s].Leaves)
            {
                if (!found.TryGetValue(path, out var entry))
                {
                    entry = (new string?[snapshots.Count], member);
                    found[path] = entry;
                    paths.Add(path);
                }

                entry.Values[s] = json;
                present[s].Add(path);
                for (var i = 1; i < path.Length; i++)
                {
                    if (path[i] is '.' or '[')
                    {
                        present[s].Add(path.Substring(0, i));
                    }
                }
            }
        }

        var changes = new List<(string, string?[])>();
        foreach (var path in paths)
        {
            var (values, member) = found[path];
            var missing = member ? DefaultLike(values) : null;
            var parent = Parent(path);
            var shown = values.Select((value, s) => value ?? (present[s].Contains(parent) ? missing : null)).ToArray();
            if (shown.Distinct(StringComparer.Ordinal).Count() > 1)
            {
                changes.Add((path, shown));
            }
        }

        return changes;
    }

    /// <summary>The path of the object or collection that holds <paramref name="path"/>: <c>Lines[1]</c> for <c>Lines[1].Sku</c>, and empty for <c>Total</c>.</summary>
    private static string Parent(string path)
    {
        for (var i = path.Length - 1; i > 0; i--)
        {
            if (path[i] is '.' or '[')
            {
                return path.Substring(0, i);
            }
        }

        return "";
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
}
