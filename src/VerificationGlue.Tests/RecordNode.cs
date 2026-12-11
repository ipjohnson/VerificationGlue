using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace VerificationGlue.Tests;

/// <summary>
/// One JSON value of a failure record. An object keeps its members in the order they were added, and keeps
/// two members of the same name, which a value writer of the user's own can write.
/// </summary>
internal sealed class RecordNode
{
    private RecordNode(JsonValueKind kind, string? text)
    {
        Kind = kind;
        Text = text;
    }

    public JsonValueKind Kind { get; }

    /// <summary>The value of a string, or the JSON text of a number, <c>true</c>, <c>false</c> or <c>null</c>.</summary>
    public string? Text { get; }

    /// <summary>The items of an array.</summary>
    public List<RecordNode> Items { get; } = [];

    /// <summary>The members of an object, in order.</summary>
    public List<KeyValuePair<string, RecordNode>> Members { get; } = [];

    public static RecordNode Null() => new(JsonValueKind.Null, "null");

    public static RecordNode String(string text) => new(JsonValueKind.String, text);

    public static RecordNode Number(long number) => new(JsonValueKind.Number, number.ToString(CultureInfo.InvariantCulture));

    public static RecordNode Number(ulong number) => new(JsonValueKind.Number, number.ToString(CultureInfo.InvariantCulture));

    public static RecordNode Bool(bool value) => value ? new(JsonValueKind.True, "true") : new(JsonValueKind.False, "false");

    public static RecordNode Array() => new(JsonValueKind.Array, null);

    public static RecordNode Object() => new(JsonValueKind.Object, null);

    /// <summary>The first member named <paramref name="name"/>, or null.</summary>
    public RecordNode? this[string name]
    {
        get
        {
            foreach (var member in Members)
            {
                if (member.Key == name)
                {
                    return member.Value;
                }
            }

            return null;
        }
    }

    /// <summary>The string of the member named <paramref name="name"/>, or null when it is absent or not a string.</summary>
    public string? StringOf(string name) => this[name] is { Kind: JsonValueKind.String } node ? node.Text : null;

    /// <summary>The whole number of the member named <paramref name="name"/>, or null when it is absent or not a number.</summary>
    public long? NumberOf(string name) =>
        this[name] is { Kind: JsonValueKind.Number } node && long.TryParse(node.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>True when the member named <paramref name="name"/> is <c>true</c>.</summary>
    public bool IsTrue(string name) => this[name] is { Kind: JsonValueKind.True };

    /// <summary>Adds a member to an object and returns the object.</summary>
    public RecordNode Add(string name, RecordNode value)
    {
        Members.Add(new KeyValuePair<string, RecordNode>(name, value));
        return this;
    }

    public RecordNode Add(string name, string? value) => value is null ? this : Add(name, String(value));

    public RecordNode Add(string name, long value) => Add(name, Number(value));

    /// <summary>Adds <c>true</c> under <paramref name="name"/> when <paramref name="value"/> is true.</summary>
    public RecordNode AddFlag(string name, bool value) => value ? Add(name, Bool(true)) : this;

    /// <summary>Adds an item to an array and returns the array.</summary>
    public RecordNode Add(RecordNode item)
    {
        Items.Add(item);
        return this;
    }

    /// <summary>Removes each member named <paramref name="name"/>.</summary>
    public void Remove(string name) => Members.RemoveAll(member => member.Key == name);

    /// <summary>The marker <c>{ "$cut": n }</c> of <paramref name="count"/> entries left out of a list.</summary>
    public static RecordNode CutMarker(int count) => Object().Add("$cut", count);

    /// <summary>The count of a <c>{ "$cut": n }</c> marker, or null for any other value.</summary>
    public long? CutCount => Kind == JsonValueKind.Object && Members.Count == 1 && Members[0].Key == "$cut" ? NumberOf("$cut") : null;

    public static RecordNode From(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var node = Object();
                foreach (var property in element.EnumerateObject())
                {
                    node.Add(property.Name, From(property.Value));
                }

                return node;
            case JsonValueKind.Array:
                var array = Array();
                foreach (var item in element.EnumerateArray())
                {
                    array.Add(From(item));
                }

                return array;
            case JsonValueKind.String:
                return String(element.GetString()!);
            case JsonValueKind.True:
                return Bool(true);
            case JsonValueKind.False:
                return Bool(false);
            case JsonValueKind.Number:
                return new RecordNode(JsonValueKind.Number, element.GetRawText());
            default:
                return Null();
        }
    }

    public static RecordNode Parse(ReadOnlyMemory<byte> json)
    {
        using var document = JsonDocument.Parse(json);
        return From(document.RootElement);
    }

    public void WriteTo(Utf8JsonWriter writer)
    {
        switch (Kind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var (name, value) in Members)
                {
                    writer.WritePropertyName(name);
                    value.WriteTo(writer);
                }

                writer.WriteEndObject();
                return;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in Items)
                {
                    item.WriteTo(writer);
                }

                writer.WriteEndArray();
                return;
            case JsonValueKind.String:
                writer.WriteStringValue(Text);
                return;
            case JsonValueKind.Number:
                writer.WriteRawValue(Text!, skipInputValidation: true);
                return;
            case JsonValueKind.True or JsonValueKind.False:
                writer.WriteBooleanValue(Kind == JsonValueKind.True);
                return;
            default:
                writer.WriteNullValue();
                return;
        }
    }
}
