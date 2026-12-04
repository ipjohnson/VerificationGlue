using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Writes the values of one failure record with the value writers of <c>VerificationGlue</c> and the console
/// limits of docs/design/failure-record.md, and lays the JSON out as the console shows it. The values of one
/// record share one <see cref="ValueWriteContext"/>, so an object written twice is a <c>$ref</c> the second time.
/// </summary>
internal sealed class RecordValues
{
    public const int StringLimit = 200;

    /// <summary>The width past which a value moves to indented lines below its label.</summary>
    public const int LineWidth = 100;

    private readonly ValueWriteContext _context = new(ValueWriteLimits.Console);

    /// <summary>True once a value was cut by a limit.</summary>
    public bool Cut => _context.Cut;

    /// <summary>The value as compact JSON on one line.</summary>
    /// <param name="value">The value.</param>
    /// <param name="path">The name of the value, which a later <c>$ref</c> to an object inside it names.</param>
    public string Compact(object? value, string path = "value") => Render(Write(value, path), indent: null);

    /// <summary>
    /// The value as compact JSON, or as indented lines when the compact form is longer than <paramref name="width"/>.
    /// A writer for <typeparamref name="T"/> applies when none exists for the value's run-time type.
    /// </summary>
    public IReadOnlyList<string> Lines<T>(T value, int width, string path = "value")
    {
        var node = Write(value, path);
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
            members.Add(("Result", Write(result, "Result")));
        }

        return Render(Node.Object(members), indent: null);
    }

    /// <summary>
    /// The value as the writers write it. A value that is written as its bare type name, because nothing else
    /// applies to it, is shown without quotes.
    /// </summary>
    private Node Write<T>(T value, string path)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, ValueWriters.WriterOptions))
        {
            _context.WriteRoot(writer, path, value);
        }

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        var root = document.RootElement;
        if (value is not null and not string && root.ValueKind == JsonValueKind.String && root.GetString() == ValueWriteContext.ShortName(value.GetType()))
        {
            return Node.Text(root.GetString()!);
        }

        return Convert(root);
    }

    private static Node Convert(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var members = new List<(string, Node)>();
                foreach (var property in element.EnumerateObject())
                {
                    members.Add((property.Name, Convert(property.Value)));
                }

                return Node.Object(members);
            case JsonValueKind.Array:
                var items = new List<Node>();
                foreach (var item in element.EnumerateArray())
                {
                    items.Add(Convert(item));
                }

                return Node.Array(items);
            case JsonValueKind.String:
                return Node.Raw(Quote(element.GetString()!));
            default:
                return Node.Raw(element.GetRawText());
        }
    }

    private static string Status(ValueTask task) =>
        task.IsCompletedSuccessfully ? "RanToCompletion" : task.IsFaulted ? "Faulted" : task.IsCanceled ? "Canceled" : "Pending";

    /// <summary>A JSON string with the escapes the console record uses. The writers already cut it to its limit.</summary>
    private static string Quote(string text)
    {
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
                text.Append(Quote(name)).Append(": ");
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
