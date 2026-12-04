using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;

namespace VerificationGlue;

/// <summary>
/// Writes the values of one record or one message. It picks the writer for each nested value, keeps the
/// depth, the size limits and the objects already written, and marks each cut in the JSON.
/// </summary>
/// <remarks>
/// A value is written by the first of these that applies: a writer the user added for its run-time type,
/// a generated writer for its run-time type, then the same for its declared type, the built-in writing of
/// a primitive, a string, a date, a collection or a framework type, its <c>ToString()</c> when the type
/// overrides it, and its type name.
/// </remarks>
public sealed class ValueWriteContext
{
    private readonly Dictionary<object, string> _written = new(ReferenceEqualityComparer.Instance);
    private string _path = "value";
    private int _depth;

    /// <summary>Creates a context with <paramref name="limits"/>, or the console limits when it is null.</summary>
    /// <param name="limits">The size limits.</param>
    public ValueWriteContext(ValueWriteLimits? limits = null)
    {
        Limits = limits ?? ValueWriteLimits.Console;
    }

    /// <summary>The size limits.</summary>
    public ValueWriteLimits Limits { get; }

    /// <summary>True once a limit cut a value.</summary>
    public bool Cut { get; private set; }

    /// <summary>
    /// Writes a value of the record by its name, such as a parameter or a tracked local. An object written
    /// earlier through this context is written as <c>{ "$ref": "&lt;path&gt;" }</c>.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="path">The name of the value, the start of the path of each object inside it.</param>
    /// <param name="value">The value.</param>
    public void WriteRoot<T>(Utf8JsonWriter writer, string path, T value)
    {
        _path = path;
        _depth = 0;
        Write(writer, value);
    }

    /// <summary>Writes a nested value with the writer that applies to it.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The value.</param>
    public void Write<T>(Utf8JsonWriter writer, T value)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        object boxed = value;
        var type = boxed.GetType();
        if (ValueWriters.Find(type, typeof(T)) is { } entry)
        {
            Enter(writer, boxed, type, () => entry.Write(writer, boxed, this));
            return;
        }

        WriteBuiltIn(writer, boxed, type);
    }

    /// <summary>
    /// Writes a member by its name, and leaves it out when it is null or default for its type, so a writer
    /// of the user's own writes members as the generated writers do.
    /// </summary>
    /// <param name="writer">The writer, inside an object.</param>
    /// <param name="name">The name of the member.</param>
    /// <param name="value">The value of the member.</param>
    public void WriteMember<T>(Utf8JsonWriter writer, string name, T value)
    {
        if (IsDefault(value))
        {
            return;
        }

        writer.WritePropertyName(name);
        var outer = _path;
        _path = outer + "." + name;
        try
        {
            Write(writer, value);
        }
        finally
        {
            _path = outer;
        }
    }

    /// <summary>
    /// Reads a member with <paramref name="read"/> and writes it as <see cref="WriteMember{T}(Utf8JsonWriter, string, T)"/>
    /// does. A read that throws writes <c>{ "$threw": "&lt;exception type&gt;" }</c>.
    /// </summary>
    /// <param name="writer">The writer, inside an object.</param>
    /// <param name="name">The name of the member.</param>
    /// <param name="owner">The object that holds the member.</param>
    /// <param name="read">Reads the member of <paramref name="owner"/>.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void WriteMember<TOwner, T>(Utf8JsonWriter writer, string name, TOwner owner, Func<TOwner, T> read)
    {
        T value;
        try
        {
            value = read(owner);
        }
        catch (Exception thrown)
        {
            writer.WritePropertyName(name);
            writer.WriteStartObject();
            writer.WriteString("$threw", thrown.GetType().Name);
            writer.WriteEndObject();
            return;
        }

        WriteMember(writer, name, value);
    }

    /// <summary>Writes <c>"&lt;redacted&gt;"</c> for a member marked with <see cref="RedactAttribute"/>.</summary>
    /// <param name="writer">The writer, inside an object.</param>
    /// <param name="name">The name of the member.</param>
    public void WriteRedacted(Utf8JsonWriter writer, string name) => writer.WriteString(name, "<redacted>");

    /// <summary>
    /// Writes a collection as an array, cut at the item limit with <c>{ "$cut": n }</c>. A generated writer calls
    /// it for a collection that is not a non-generic <see cref="ICollection"/>, such as a <c>HashSet&lt;T&gt;</c>.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="items">The items.</param>
    /// <param name="count">The number of items.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void WriteItems<T>(Utf8JsonWriter writer, IEnumerable<T> items, int count)
    {
        writer.WriteStartArray();
        var outer = _path;
        var index = 0;
        try
        {
            foreach (var item in items)
            {
                if (index == Limits.ItemLimit)
                {
                    Cut = true;
                    writer.WriteStartObject();
                    writer.WriteNumber("$cut", count - Limits.ItemLimit);
                    writer.WriteEndObject();
                    break;
                }

                _path = outer + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
                Write(writer, item);
                index++;
            }
        }
        finally
        {
            _path = outer;
        }

        writer.WriteEndArray();
    }

    /// <summary>Writes a task's status, and its result when it ran to completion. It does not wait for the task.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="task">The task.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void WriteTask<T>(Utf8JsonWriter writer, Task<T> task)
    {
        writer.WriteStartObject();
        writer.WriteString("Status", task.Status.ToString());
        if (task.Status == TaskStatus.RanToCompletion)
        {
            WriteResult(writer, task.Result);
        }

        writer.WriteEndObject();
    }

    /// <summary>Writes a task's status, and its result when it ran to completion. It does not wait for the task.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="task">The task.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void WriteTask<T>(Utf8JsonWriter writer, ValueTask<T> task)
    {
        writer.WriteStartObject();
        writer.WriteString("Status", task.IsCompletedSuccessfully ? "RanToCompletion" : task.IsFaulted ? "Faulted" : task.IsCanceled ? "Canceled" : "Pending");
        if (task.IsCompletedSuccessfully)
        {
            WriteResult(writer, task.Result);
        }

        writer.WriteEndObject();
    }

    /// <summary>Writes a task's result, also when it is null or default, because the result is the value of the task.</summary>
    private void WriteResult<T>(Utf8JsonWriter writer, T result)
    {
        writer.WritePropertyName("Result");
        var outer = _path;
        _path = outer + ".Result";
        try
        {
            Write(writer, result);
        }
        finally
        {
            _path = outer;
        }
    }

    /// <summary>Writes a string, cut at the string limit with the count of the characters it left out.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="text">The string.</param>
    public void WriteString(Utf8JsonWriter writer, string text)
    {
        if (text.Length > Limits.StringLimit)
        {
            Cut = true;
            var kept = Limits.StringLimit;
            if (kept > 0 && char.IsHighSurrogate(text[kept - 1]))
            {
                kept--;
            }

            text = text.Substring(0, kept) + "... " + (text.Length - kept).ToString("N0", CultureInfo.InvariantCulture) + " more characters";
        }

        writer.WriteStringValue(text);
    }

    /// <summary>The short name of a type as a record writes it, such as <c>List&lt;Line&gt;</c>.</summary>
    /// <param name="type">The type.</param>
    public static string ShortName(Type type)
    {
        if (!type.IsGenericType)
        {
            return type.Name;
        }

        var name = type.Name;
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        return (tick < 0 ? name : name.Substring(0, tick)) + "<" + string.Join(",", Array.ConvertAll(type.GetGenericArguments(), ShortName)) + ">";
    }

    /// <summary>True when the assembly belongs to the .NET shared framework, the edge of the user's code.</summary>
    /// <param name="assemblyName">The simple name of the assembly.</param>
    public static bool IsFramework(string assemblyName) =>
        assemblyName is "System" or "mscorlib" or "netstandard" or "WindowsBase" ||
        assemblyName.StartsWith("System.", StringComparison.Ordinal) ||
        assemblyName.StartsWith("Microsoft.", StringComparison.Ordinal);

    private static bool IsDefault<T>(T value)
    {
        if (value is null)
        {
            return true;
        }

        try
        {
            return EqualityComparer<T>.Default.Equals(value, default!);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Writes an object or a collection one level deeper: a reference to its first write when it was
    /// written before, a depth cut past the depth limit, and otherwise <paramref name="write"/>.
    /// </summary>
    private void Enter(Utf8JsonWriter writer, object value, Type type, Action write)
    {
        var reference = !type.IsValueType;
        if (reference && _written.TryGetValue(value, out var first))
        {
            writer.WriteStartObject();
            writer.WriteString("$ref", first);
            writer.WriteEndObject();
            return;
        }

        if (_depth >= Limits.DepthLimit)
        {
            Cut = true;
            writer.WriteStartObject();
            writer.WriteString("$cut", "depth");
            writer.WriteString("$type", type.FullName ?? type.Name);
            writer.WriteEndObject();
            return;
        }

        if (reference)
        {
            _written[value] = _path;
        }

        _depth++;
        try
        {
            write();
        }
        finally
        {
            _depth--;
        }
    }

    private void WriteBuiltIn(Utf8JsonWriter writer, object value, Type type)
    {
        switch (value)
        {
            case string text:
                WriteString(writer, text);
                return;
            case char character:
                writer.WriteStringValue(character.ToString());
                return;
            case bool flag:
                writer.WriteBooleanValue(flag);
                return;
            case Enum:
                writer.WriteStringValue(value.ToString());
                return;
            case double number:
                if (double.IsFinite(number))
                {
                    writer.WriteNumberValue(number);
                }
                else
                {
                    writer.WriteStringValue(number.ToString(CultureInfo.InvariantCulture));
                }

                return;
            case float number:
                if (float.IsFinite(number))
                {
                    writer.WriteNumberValue(number);
                }
                else
                {
                    writer.WriteStringValue(number.ToString(CultureInfo.InvariantCulture));
                }

                return;
            case sbyte or byte or short or ushort or int or uint or long:
                writer.WriteNumberValue(Convert.ToInt64(value, CultureInfo.InvariantCulture));
                return;
            case ulong number:
                writer.WriteNumberValue(number);
                return;
            case decimal number:
                writer.WriteNumberValue(number);
                return;
            case DateTime date:
                writer.WriteStringValue(date.ToString("O", CultureInfo.InvariantCulture));
                return;
            case DateTimeOffset date:
                writer.WriteStringValue(date.ToString("O", CultureInfo.InvariantCulture));
                return;
            case DateOnly date:
                writer.WriteStringValue(date.ToString("O", CultureInfo.InvariantCulture));
                return;
            case TimeOnly time:
                writer.WriteStringValue(time.ToString("O", CultureInfo.InvariantCulture));
                return;
            case TimeSpan span:
                writer.WriteStringValue(span.ToString("c", CultureInfo.InvariantCulture));
                return;
            case Guid guid:
                writer.WriteStringValue(guid.ToString("D"));
                return;
            case Uri uri:
                WriteString(writer, uri.ToString());
                return;
            case Task task:
                writer.WriteStartObject();
                writer.WriteString("Status", task.Status.ToString());
                writer.WriteEndObject();
                return;
            case ValueTask task:
                writer.WriteStartObject();
                writer.WriteString("Status", Status(task));
                writer.WriteEndObject();
                return;
            case IDictionary dictionary:
                Enter(writer, value, type, () => WriteDictionary(writer, dictionary));
                return;
            case ICollection collection:
                Enter(writer, value, type, () => WriteCollection(writer, collection));
                return;
            case IEnumerable:
                // A lazy sequence is not enumerated, because enumerating it again can change it.
                writer.WriteStringValue(ShortName(type));
                return;
        }

        string? written;
        try
        {
            written = value.ToString();
        }
        catch (Exception thrown)
        {
            writer.WriteStartObject();
            writer.WriteString("$threw", thrown.GetType().Name);
            writer.WriteEndObject();
            return;
        }

        if (written is null || written == type.ToString())
        {
            writer.WriteStringValue(ShortName(type));
            return;
        }

        if (type.Assembly.GetName().Name is { } assembly && IsFramework(assembly))
        {
            writer.WriteStartObject();
            writer.WriteString("$type", type.FullName ?? type.Name);
            writer.WritePropertyName("$text");
            WriteString(writer, written);
            writer.WriteEndObject();
            return;
        }

        WriteString(writer, written);
    }

    private void WriteCollection(Utf8JsonWriter writer, ICollection collection)
    {
        writer.WriteStartArray();
        var outer = _path;
        var index = 0;
        try
        {
            foreach (var item in collection)
            {
                if (index == Limits.ItemLimit)
                {
                    Cut = true;
                    writer.WriteStartObject();
                    writer.WriteNumber("$cut", collection.Count - Limits.ItemLimit);
                    writer.WriteEndObject();
                    break;
                }

                _path = outer + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
                Write(writer, item);
                index++;
            }
        }
        finally
        {
            _path = outer;
        }

        writer.WriteEndArray();
    }

    /// <summary>
    /// A dictionary whose keys are all strings as an object, and any other as an array of objects with
    /// <c>Key</c> and <c>Value</c>.
    /// </summary>
    private void WriteDictionary(Utf8JsonWriter writer, IDictionary dictionary)
    {
        var stringKeys = true;
        foreach (var key in dictionary.Keys)
        {
            stringKeys &= key is string;
        }

        if (stringKeys)
        {
            writer.WriteStartObject();
        }
        else
        {
            writer.WriteStartArray();
        }

        var outer = _path;
        var index = 0;
        try
        {
            foreach (DictionaryEntry entry in dictionary)
            {
                if (index == Limits.ItemLimit)
                {
                    Cut = true;
                    if (stringKeys)
                    {
                        writer.WriteNumber("$cut", dictionary.Count - Limits.ItemLimit);
                    }
                    else
                    {
                        writer.WriteStartObject();
                        writer.WriteNumber("$cut", dictionary.Count - Limits.ItemLimit);
                        writer.WriteEndObject();
                    }

                    break;
                }

                if (stringKeys)
                {
                    var key = (string)entry.Key;
                    writer.WritePropertyName(key);
                    _path = outer + "." + key;
                    Write(writer, entry.Value);
                }
                else
                {
                    _path = outer + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
                    writer.WriteStartObject();
                    writer.WritePropertyName("Key");
                    Write(writer, entry.Key);
                    writer.WritePropertyName("Value");
                    Write(writer, entry.Value);
                    writer.WriteEndObject();
                }

                index++;
            }
        }
        finally
        {
            _path = outer;
        }

        if (stringKeys)
        {
            writer.WriteEndObject();
        }
        else
        {
            writer.WriteEndArray();
        }
    }

    private static string Status(ValueTask task) =>
        task.IsCompletedSuccessfully ? "RanToCompletion" : task.IsFaulted ? "Faulted" : task.IsCanceled ? "Canceled" : "Pending";
}
