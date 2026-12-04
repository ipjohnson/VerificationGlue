using System;
using System.Text.Json;

namespace VerificationGlue;

/// <summary>
/// Writes values of <typeparamref name="T"/> as JSON in place of the writer the generator writes for it.
/// Mark the class with <see cref="ValueWriterAttribute"/>, or add it once with <see cref="ValueWriters.Add{T}"/>.
/// </summary>
/// <typeparam name="T">The type whose values this writes.</typeparam>
public interface IValueWriter<in T>
{
    /// <summary>Writes one JSON value for <paramref name="value"/>, which is never null.</summary>
    /// <param name="writer">The writer to write the one value to.</param>
    /// <param name="value">The value to write.</param>
    /// <param name="context">Writes a nested value with the writer that applies to it, within the size limits.</param>
    void Write(Utf8JsonWriter writer, T value, ValueWriteContext context);
}

/// <summary>
/// Marks a class that implements <see cref="IValueWriter{T}"/> and has a constructor with no parameters.
/// The registration generator of <c>VerificationGlue.Tests</c> adds it to <see cref="ValueWriters"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ValueWriterAttribute : Attribute
{
}

/// <summary>Leaves a member out of the JSON the value writers write, such as a property that loads data when it is read.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class DoNotWriteAttribute : Attribute
{
}

/// <summary>Writes <c>"&lt;redacted&gt;"</c> in place of a member's value, and does not read the member.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class RedactAttribute : Attribute
{
}

/// <summary>
/// Leaves the member <paramref name="member"/> of <typeparamref name="T"/> out of the JSON the value writers
/// write, for a type the test project does not own.
/// </summary>
/// <typeparam name="T">The type that declares the member.</typeparam>
/// <param name="member">The name of the member, such as <c>nameof(User.Orders)</c>.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class DoNotWriteAttribute<T>(string member) : Attribute
{
    /// <summary>The name of the member to leave out.</summary>
    public string Member { get; } = member;
}

/// <summary>
/// Writes <c>"&lt;redacted&gt;"</c> in place of the member <paramref name="member"/> of <typeparamref name="T"/>,
/// for a type the test project does not own.
/// </summary>
/// <typeparam name="T">The type that declares the member.</typeparam>
/// <param name="member">The name of the member, such as <c>nameof(User.Password)</c>.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class RedactAttribute<T>(string member) : Attribute
{
    /// <summary>The name of the member to redact.</summary>
    public string Member { get; } = member;
}

/// <summary>The size limits of one written value. Each cut is marked in the JSON, which stays valid.</summary>
/// <param name="StringLimit">The characters of one string value.</param>
/// <param name="ItemLimit">The items of one collection.</param>
/// <param name="DepthLimit">The depth of one object, counting the written value as 1.</param>
public sealed record ValueWriteLimits(int StringLimit, int ItemLimit, int DepthLimit)
{
    /// <summary>The limits of the console record: 200 characters, 10 items and depth 3.</summary>
    public static ValueWriteLimits Console { get; } = new(200, 10, 3);

    /// <summary>The limits of the JSON file of a record: 4,000 characters, 100 items and depth 8.</summary>
    public static ValueWriteLimits File { get; } = new(4_000, 100, 8);
}
