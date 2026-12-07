using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace VerificationGlue.Fluent;

/// <summary>
/// The <c>Should()</c> calls. Each one takes the subject's source text, file and line from the
/// compiler, so a failed check shows them with no generated code and under Native AOT.
/// </summary>
/// <remarks>
/// A subject whose static type has no overload of its own, such as a <see cref="HashSet{T}"/> or a
/// user's own collection, gets <see cref="Should{T}(T, string, string, int)"/> and the checks of any type.
/// </remarks>
public static class ShouldExtensions
{
    /// <summary>Starts the checks of a value of any type.</summary>
    /// <typeparam name="T">The static type of the subject.</typeparam>
    /// <param name="subject">The value to check.</param>
    /// <param name="subjectText">The source text of the subject. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static ObjectShould<T> Should<T>(this T subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of a <see cref="bool"/>.</summary>
    /// <inheritdoc cref="Should{T}(T, string, string, int)"/>
    public static BooleanShould Should(this bool subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of a nullable <see cref="bool"/>.</summary>
    /// <inheritdoc cref="Should{T}(T, string, string, int)"/>
    public static NullableBooleanShould Should(this bool? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of a number.</summary>
    /// <inheritdoc cref="Should{T}(T, string, string, int)"/>
    public static NumericShould<int> Should(this int subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<long> Should(this long subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<short> Should(this short subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<byte> Should(this byte subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<sbyte> Should(this sbyte subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<ushort> Should(this ushort subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<uint> Should(this uint subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<ulong> Should(this ulong subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<float> Should(this float subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<double> Should(this double subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int, string, string, int)"/>
    public static NumericShould<decimal> Should(this decimal subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of a nullable number.</summary>
    /// <inheritdoc cref="Should{T}(T, string, string, int)"/>
    public static NullableNumericShould<int> Should(this int? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<long> Should(this long? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<short> Should(this short? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<byte> Should(this byte? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<sbyte> Should(this sbyte? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<ushort> Should(this ushort? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<uint> Should(this uint? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<ulong> Should(this ulong? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<float> Should(this float? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<double> Should(this double? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should(int?, string, string, int)"/>
    public static NullableNumericShould<decimal> Should(this decimal? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of a <see cref="string"/>.</summary>
    /// <inheritdoc cref="Should{T}(T, string, string, int)"/>
    public static StringShould Should(this string? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of a collection.</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <inheritdoc cref="Should{T}(T, string, string, int)"/>
    public static CollectionShould<T> Should<T>(this T[]? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    public static CollectionShould<T> Should<T>(this List<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    public static CollectionShould<T> Should<T>(this IList<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    public static CollectionShould<T> Should<T>(this IReadOnlyList<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    public static CollectionShould<T> Should<T>(this ICollection<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    public static CollectionShould<T> Should<T>(this IReadOnlyCollection<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    public static CollectionShould<T> Should<T>(this IEnumerable<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of a dictionary.</summary>
    /// <typeparam name="TKey">The type of the keys.</typeparam>
    /// <typeparam name="TValue">The type of the values.</typeparam>
    /// <param name="subject">The value to check.</param>
    /// <param name="subjectText">The source text of the subject. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static DictionaryShould<TKey, TValue> Should<TKey, TValue>(this Dictionary<TKey, TValue>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where TKey : notnull =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{TKey, TValue}(Dictionary{TKey, TValue}, string, string, int)"/>
    public static DictionaryShould<TKey, TValue> Should<TKey, TValue>(this IDictionary<TKey, TValue>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{TKey, TValue}(Dictionary{TKey, TValue}, string, string, int)"/>
    public static DictionaryShould<TKey, TValue> Should<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of what an <see cref="Action"/> throws.</summary>
    /// <inheritdoc cref="Should{T}(T, string, string, int)"/>
    public static ActionShould Should(this Action subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line, report: false));

    /// <summary>Starts the checks of what the task of a <see cref="Func{Task}"/> throws.</summary>
    /// <inheritdoc cref="Should{T}(T, string, string, int)"/>
    public static AsyncActionShould Should(this Func<Task> subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line, report: false));
}
