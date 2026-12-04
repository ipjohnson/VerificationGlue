using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading;

namespace VerificationGlue.Tests;

/// <summary>
/// The values one test attempt tracked with <c>Track</c> and <c>TrackFully</c>. It hears each of our checks
/// through <see cref="CheckReports"/>, and takes a snapshot of each <c>TrackFully</c> value when one runs.
/// </summary>
internal sealed class Tracker : ICheckListener
{
    /// <summary>The snapshots kept for one value: the first and the latest 19.</summary>
    public const int SnapshotLimit = 20;

    private readonly object _gate = new();
    private readonly List<TrackedValue> _values = [];
    private int _fully;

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

    /// <summary>
    /// Tracks <paramref name="value"/> under <paramref name="expression"/>. The same reference, or a value type,
    /// tracked again under the same text keeps one entry with the latest line.
    /// </summary>
    public void Add<T>(T value, string expression, int line, bool fully)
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
            if (fully)
            {
                if (!entry.Fully)
                {
                    entry.Fully = true;
                    Interlocked.Increment(ref _fully);
                }

                entry.TakeSnapshot(line);
            }
        }
    }

    /// <summary>Takes a snapshot of each <c>TrackFully</c> value after a check at <paramref name="line"/>.</summary>
    public void CheckRan(string? file, int line)
    {
        if (Volatile.Read(ref _fully) == 0)
        {
            return;
        }

        lock (_gate)
        {
            foreach (var entry in _values)
            {
                if (entry.Fully)
                {
                    entry.TakeSnapshot(line);
                }
            }
        }
    }
}

/// <summary>One tracked value, its source text and the line that tracked it last.</summary>
internal abstract class TrackedValue(string expression)
{
    private readonly List<TrackSnapshot> _snapshots = [];

    public string Expression { get; } = expression;

    public int Line { get; set; }

    /// <summary>True once <c>TrackFully</c> tracked the value.</summary>
    public bool Fully { get; set; }

    /// <summary>The kept snapshots, oldest first. A snapshot equal to the one before it is not kept.</summary>
    public IReadOnlyList<TrackSnapshot> Snapshots => _snapshots;

    /// <summary>True when <paramref name="value"/> is the value this entry holds: the same reference, or any value of a value type.</summary>
    public abstract bool Holds<TOther>(TOther value);

    /// <summary>Holds <paramref name="value"/> in place of the value this entry held.</summary>
    public abstract void Replace<TOther>(TOther value);

    /// <summary>The value as the record writes it, with the writer for its declared type.</summary>
    public abstract IReadOnlyList<string> Lines(RecordValues values, int width);

    /// <summary>Writes the value now as JSON, and keeps the snapshot when it differs from the last one kept.</summary>
    public void TakeSnapshot(int line)
    {
        TrackSnapshot snapshot;
        try
        {
            snapshot = new TrackSnapshot(line, Flatten(Write()));
        }
        catch (Exception thrown)
        {
            snapshot = new TrackSnapshot(line, [(Expression, "{ \"$threw\": \"" + thrown.GetType().Name + "\" }", false)]);
        }

        if (_snapshots.Count > 0 && _snapshots[^1].SameAs(snapshot))
        {
            return;
        }

        _snapshots.Add(snapshot);
        if (_snapshots.Count > Tracker.SnapshotLimit)
        {
            _snapshots.RemoveAt(1);
        }
    }

    /// <summary>The value as compact JSON with the console limits.</summary>
    protected abstract byte[] Write();

    /// <summary>
    /// The leaves of the written value by path, in the order they were written: <c>order.Total</c> for a member,
    /// <c>order.Lines[0]</c> for an item. Each leaf knows whether it is a member, whose absence means null or default.
    /// </summary>
    private List<(string Path, string Json, bool Member)> Flatten(byte[] json)
    {
        var leaves = new List<(string, string, bool)>();
        using var document = JsonDocument.Parse(json);
        Add(document.RootElement, Expression, false);
        return leaves;

        void Add(JsonElement element, string path, bool member)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object when element.EnumerateObject().GetEnumerator().MoveNext() && !IsMarker(element):
                    foreach (var property in element.EnumerateObject())
                    {
                        Add(property.Value, path + "." + property.Name, true);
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

    protected static byte[] WriteJson<T>(T value, string path)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, ValueWriters.WriterOptions))
        {
            new ValueWriteContext(ValueWriteLimits.Console).WriteRoot(writer, path, value);
        }

        return buffer.WrittenSpan.ToArray();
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

    public override IReadOnlyList<string> Lines(RecordValues values, int width) => values.Lines(_value, width, Expression);

    protected override byte[] Write() => WriteJson(_value, Expression);
}

/// <summary>One snapshot of a <c>TrackFully</c> value: the line that took it and the leaves of the written JSON.</summary>
internal sealed class TrackSnapshot(int line, List<(string Path, string Json, bool Member)> leaves)
{
    public int Line { get; } = line;

    public IReadOnlyList<(string Path, string Json, bool Member)> Leaves { get; } = leaves;

    public bool SameAs(TrackSnapshot other)
    {
        if (Leaves.Count != other.Leaves.Count)
        {
            return false;
        }

        for (var i = 0; i < Leaves.Count; i++)
        {
            if (Leaves[i].Path != other.Leaves[i].Path || Leaves[i].Json != other.Leaves[i].Json)
            {
                return false;
            }
        }

        return true;
    }
}
