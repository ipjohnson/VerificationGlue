using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Writes a value of a failure record as JSON with the console limits of docs/design/failure-record.md,
/// before the generated JSON writers exist: the built-in writing of a primitive, a string, a date, a
/// collection or a framework type, then <c>ToString()</c> when the type overrides it, then the type name.
/// </summary>
internal sealed class RecordValues
{
    public const int StringLimit = 200;
    public const int ItemLimit = 10;
    public const int DepthLimit = 3;

    /// <summary>The width past which a value moves to indented lines below its label.</summary>
    public const int LineWidth = 100;

    /// <summary>True once a value was cut by a limit.</summary>
    public bool Cut { get; private set; }

    /// <summary>The value as compact JSON on one line.</summary>
    public string Compact(object? value) => Render(Write(value, 1), indent: null);

    /// <summary>The value as compact JSON, or as indented lines when the compact form is longer than <paramref name="width"/>.</summary>
    public IReadOnlyList<string> Lines(object? value, int width)
    {
        var node = Write(value, 1);
        var compact = Render(node, indent: null);
        return compact.Length <= width || node.Kind == NodeKind.Text
            ? [compact]
            : Render(node, indent: "").Split('\n');
    }

    /// <summary>A completed task's status and result, as a mock's call list writes it.</summary>
    public string Task(object task, bool hasResult, object? result)
    {
        var status = task switch
        {
            Task plain => plain.Status.ToString(),
            ValueTask plain => Status(plain),
            _ => hasResult ? "RanToCompletion" : "Pending",
        };
        var members = new List<(string, Node)> { ("Status", Node.Raw(Quote(status))) };
        if (hasResult)
        {
            members.Add(("Result", Write(result, 2)));
        }

        return Render(Node.Object(members), indent: null);
    }

    private Node Write(object? value, int depth)
    {
        switch (value)
        {
            case null:
                return Node.Raw("null");
            case string written:
                return Node.Raw(Quote(written));
            case char character:
                return Node.Raw(Quote(character.ToString()));
            case bool flag:
                return Node.Raw(flag ? "true" : "false");
            case Enum:
                return Node.Raw(Quote(value.ToString()!));
            case double number:
                return double.IsFinite(number) ? Node.Raw(number.ToString("R", CultureInfo.InvariantCulture)) : Node.Raw(Quote(number.ToString(CultureInfo.InvariantCulture)));
            case float number:
                return float.IsFinite(number) ? Node.Raw(number.ToString("R", CultureInfo.InvariantCulture)) : Node.Raw(Quote(number.ToString(CultureInfo.InvariantCulture)));
            case sbyte or byte or short or ushort or int or uint or long or ulong or decimal:
                return Node.Raw(((IFormattable)value).ToString(null, CultureInfo.InvariantCulture));
            case DateTime date:
                return Node.Raw(Quote(date.ToString("O", CultureInfo.InvariantCulture)));
            case DateTimeOffset date:
                return Node.Raw(Quote(date.ToString("O", CultureInfo.InvariantCulture)));
            case DateOnly date:
                return Node.Raw(Quote(date.ToString("O", CultureInfo.InvariantCulture)));
            case TimeOnly time:
                return Node.Raw(Quote(time.ToString("O", CultureInfo.InvariantCulture)));
            case TimeSpan span:
                return Node.Raw(Quote(span.ToString("c", CultureInfo.InvariantCulture)));
            case Guid guid:
                return Node.Raw(Quote(guid.ToString("D")));
            case Uri uri:
                return Node.Raw(Quote(uri.ToString()));
            case Task task:
                return Node.Object([("Status", Node.Raw(Quote(task.Status.ToString())))]);
            case ValueTask task:
                return Node.Object([("Status", Node.Raw(Quote(Status(task))))]);            case IDictionary dictionary:
                return depth > DepthLimit ? DepthCut(value) : Dictionary(dictionary, depth);
            case ICollection collection:
                return depth > DepthLimit ? DepthCut(value) : Collection(collection, depth);
        }

        var type = value.GetType();
        string? text;
        try
        {
            text = value.ToString();
        }
        catch (Exception thrown)
        {
            return Node.Object([("$threw", Node.Raw(Quote(thrown.GetType().Name)))]);
        }

        if (text is not null && text != type.ToString())
        {
            return IsFramework(type)
                ? Node.Object([("$type", Node.Raw(Quote(type.FullName ?? type.Name))), ("$text", Node.Raw(Quote(text)))])
                : Node.Raw(Quote(text));
        }

        return Node.Text(TestRuntime.ShortName(type));
    }

    private Node Collection(ICollection collection, int depth)
    {
        var items = new List<Node>();
        foreach (var item in collection)
        {
            if (items.Count == ItemLimit)
            {
                Cut = true;
                items.Add(Node.Object([("$cut", Node.Raw((collection.Count - ItemLimit).ToString(CultureInfo.InvariantCulture)))]));
                break;
            }

            items.Add(Write(item, depth + 1));
        }

        return Node.Array(items);
    }

    private Node Dictionary(IDictionary dictionary, int depth)
    {
        var stringKeys = true;
        foreach (var key in dictionary.Keys)
        {
            stringKeys &= key is string;
        }

        var entries = new List<(string? Key, Node Value)>();
        foreach (DictionaryEntry entry in dictionary)
        {
            if (entries.Count == ItemLimit)
            {
                Cut = true;
                var more = Node.Raw((dictionary.Count - ItemLimit).ToString(CultureInfo.InvariantCulture));
                entries.Add(("$cut", stringKeys ? more : Node.Object([("$cut", more)])));
                break;
            }

            entries.Add(stringKeys
                ? ((string)entry.Key, Write(entry.Value, depth + 1))
                : (null, Node.Object([("Key", Write(entry.Key, depth + 1)), ("Value", Write(entry.Value, depth + 1))])));
        }

        if (stringKeys)
        {
            return Node.Object(entries.ConvertAll(entry => (entry.Key!, entry.Value)));
        }

        return Node.Array(entries.ConvertAll(entry => entry.Value));
    }

    private Node DepthCut(object value)
    {
        Cut = true;
        return Node.Object([("$cut", Node.Raw(Quote("depth"))), ("$type", Node.Raw(Quote(value.GetType().FullName ?? value.GetType().Name)))]);
    }

    private static string Status(ValueTask task) =>
        task.IsCompletedSuccessfully ? "RanToCompletion" : task.IsFaulted ? "Faulted" : task.IsCanceled ? "Canceled" : "Pending";

    /// <summary>The type belongs to the .NET shared framework, by the rule of <see cref="FailureFrames.IsFramework"/>.</summary>
    private static bool IsFramework(Type type) => type.Assembly.GetName().Name is { } name && FailureFrames.IsFramework(name);

    /// <summary>A JSON string, cut at <see cref="StringLimit"/> characters with the count of the rest.</summary>
    public string Quote(string text)
    {
        var rest = 0;
        if (text.Length > StringLimit)
        {
            Cut = true;
            rest = text.Length - StringLimit;
            text = text.Substring(0, StringLimit);
        }

        var quoted = new StringBuilder("\"");
        foreach (var character in text)
        {
            switch (character)
            {
                case '"':
                    quoted.Append("\\\"");
                    break;
                case '\\':
                    quoted.Append("\\\\");
                    break;
                case '\n':
                    quoted.Append("\\n");
                    break;
                case '\r':
                    quoted.Append("\\r");
                    break;
                case '\t':
                    quoted.Append("\\t");
                    break;
                case < ' ':
                    quoted.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    break;
                default:
                    quoted.Append(character);
                    break;
            }
        }

        if (rest > 0)
        {
            quoted.Append("... ").Append(rest.ToString("N0", CultureInfo.InvariantCulture)).Append(" more characters");
        }

        return quoted.Append('"').ToString();
    }

    private static string Render(Node node, string? indent)
    {
        var text = new StringBuilder();
        Render(node, indent, text);
        return text.ToString();
    }

    private static void Render(Node node, string? indent, StringBuilder text)
    {
        switch (node.Kind)
        {
            case NodeKind.Raw or NodeKind.Text:
                text.Append(node.Value);
                return;
            case NodeKind.Array when node.Items!.Count == 0:
                text.Append("[]");
                return;
            case NodeKind.Object when node.Members!.Count == 0:
                text.Append("{}");
                return;
        }

        var open = node.Kind == NodeKind.Array ? '[' : '{';
        var close = node.Kind == NodeKind.Array ? ']' : '}';
        var inner = indent is null ? null : indent + "  ";
        text.Append(open);
        var count = node.Kind == NodeKind.Array ? node.Items!.Count : node.Members!.Count;
        for (var i = 0; i < count; i++)
        {
            text.Append(i == 0 ? "" : ",").Append(inner is null ? " " : "\n" + inner);
            if (node.Kind == NodeKind.Object)
            {
                var (name, value) = node.Members![i];
                text.Append(new RecordValues().Quote(name)).Append(": ");
                Render(value, inner, text);
            }
            else
            {
                Render(node.Items![i], inner, text);
            }
        }

        text.Append(indent is null ? " " : "\n" + indent).Append(close);
    }

    private enum NodeKind
    {
        Raw,
        Text,
        Array,
        Object,
    }

    /// <summary>A written value: JSON text, a bare type name, an array or an object.</summary>
    private sealed class Node
    {
        public NodeKind Kind { get; private init; }

        public string? Value { get; private init; }

        public List<Node>? Items { get; private init; }

        public List<(string Name, Node Value)>? Members { get; private init; }

        public static Node Raw(string json) => new() { Kind = NodeKind.Raw, Value = json };

        public static Node Text(string text) => new() { Kind = NodeKind.Text, Value = text };

        public static Node Array(List<Node> items) => new() { Kind = NodeKind.Array, Items = items };

        public static Node Object(List<(string, Node)> members) => new() { Kind = NodeKind.Object, Members = members };
    }
}
