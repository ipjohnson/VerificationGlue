using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace VerificationGlue;

/// <summary>
/// The writers that turn a value into JSON for a failure, keyed by type. A writer the user added comes
/// before a generated one. No reflection runs, so the writers work under Native AOT.
/// </summary>
public static class ValueWriters
{
    /// <summary>The options of every writer the value writers make: compact, and escaping only what JSON needs.</summary>
    public static JsonWriterOptions WriterOptions { get; } = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly ConcurrentDictionary<Type, Entry> Users = new();
    private static readonly ConcurrentDictionary<Type, Entry> Generated = new();

    /// <summary>Writes every value of <typeparamref name="T"/> with <paramref name="writer"/>, in every check and record.</summary>
    /// <typeparam name="T">The type whose values <paramref name="writer"/> writes.</typeparam>
    /// <param name="writer">The writer.</param>
    public static void Add<T>(IValueWriter<T> writer)
    {
        if (writer is null)
        {
            throw new ArgumentNullException(nameof(writer));
        }

        Users[typeof(T)] = new Entry<T>(writer.Write);
    }

    /// <summary>Adds a writer that the registration generator wrote. A writer the user added for the type comes first.</summary>
    /// <typeparam name="T">The type whose values <paramref name="write"/> writes.</typeparam>
    /// <param name="write">The generated writer.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void AddGenerated<T>(Action<Utf8JsonWriter, T, ValueWriteContext> write) =>
        Generated.TryAdd(typeof(T), new Entry<T>(write ?? throw new ArgumentNullException(nameof(write))));

    /// <summary>The value as compact JSON, written with the writer that applies to it.</summary>
    /// <param name="value">The value to write.</param>
    /// <param name="limits">The size limits, or null for <see cref="ValueWriteLimits.Console"/>.</param>
    /// <param name="path">The name of the value, which a later <c>$ref</c> to it names.</param>
    public static string ToJson<T>(T value, ValueWriteLimits? limits = null, string path = "value")
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            new ValueWriteContext(limits).WriteRoot(writer, path, value);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>True when a writer applies to <paramref name="type"/>.</summary>
    /// <param name="type">The type of a value.</param>
    public static bool Has(Type type) => Users.ContainsKey(type) || Generated.ContainsKey(type);

    /// <summary>
    /// The writer for a value: one the user added for its run-time type, a generated one for its run-time
    /// type, then the same two for its declared type.
    /// </summary>
    internal static Entry? Find(Type runtime, Type declared)
    {
        if (Users.TryGetValue(runtime, out var entry) || Generated.TryGetValue(runtime, out entry))
        {
            return entry;
        }

        if (declared != runtime && (Users.TryGetValue(declared, out entry) || Generated.TryGetValue(declared, out entry)))
        {
            return entry;
        }

        return null;
    }

    internal abstract class Entry
    {
        public abstract void Write(Utf8JsonWriter writer, object value, ValueWriteContext context);
    }

    private sealed class Entry<T>(Action<Utf8JsonWriter, T, ValueWriteContext> write) : Entry
    {
        public override void Write(Utf8JsonWriter writer, object value, ValueWriteContext context) => write(writer, (T)value, context);
    }
}
