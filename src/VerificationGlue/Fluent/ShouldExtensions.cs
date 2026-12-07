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
/// A subject whose static type implements <see cref="IDictionary{TKey, TValue}"/> or
/// <see cref="IReadOnlyDictionary{TKey, TValue}"/> gets the dictionary checks. Any other subject that
/// implements <see cref="IEnumerable{T}"/>, such as a <see cref="HashSet{T}"/>, an
/// <c>IOrderedEnumerable&lt;T&gt;</c> or a user's own collection, gets the collection checks. These
/// subjects do not get the checks of any type, such as <c>BeSameAs</c>.
/// </remarks>
public static class ShouldExtensions
{
    // The compiler drops each candidate ranked below the highest applicable one before it looks for the
    // better conversion. The string overload ranks above the collection overloads, so a string does not get
    // CollectionShould<char>. The dictionary overloads rank above them too, so a dictionary does not get
    // CollectionShould<KeyValuePair<TKey, TValue>>.
    // Two interfaces one type can implement, such as IList<T> and IReadOnlyList<T>, rank apart, so a type
    // with both is not ambiguous. The other overloads take types that no collection converts to, and keep
    // rank 0 with Should<T>(T), so ShouldExtensions.Should('a') still picks Should<T>(T) over Should(int).
    private const int StringRank = 10;
    private const int DictionaryRank = 9;
    private const int IDictionaryRank = 8;
    private const int IReadOnlyDictionaryRank = 7;
    private const int ArrayOrListRank = 6;
    private const int IListRank = 5;
    private const int IReadOnlyListRank = 4;
    private const int ICollectionRank = 3;
    private const int IReadOnlyCollectionRank = 2;
    private const int IEnumerableRank = 1;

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
    // RS0026 flags this overload because its return type changed. Its optional parameters are the caller
    // information the compiler fills in, the same as every other Should overload.
#pragma warning disable RS0026
    public static NullableBooleanShould Should(this bool? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));
#pragma warning restore RS0026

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
    [OverloadResolutionPriority(StringRank)]
    public static StringShould Should(this string? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of a collection.</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <inheritdoc cref="Should{T}(T, string, string, int)"/>
    [OverloadResolutionPriority(ArrayOrListRank)]
    public static CollectionShould<T> Should<T>(this T[]? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    [OverloadResolutionPriority(ArrayOrListRank)]
    public static CollectionShould<T> Should<T>(this List<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    [OverloadResolutionPriority(IListRank)]
    public static CollectionShould<T> Should<T>(this IList<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    [OverloadResolutionPriority(IReadOnlyListRank)]
    public static CollectionShould<T> Should<T>(this IReadOnlyList<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    [OverloadResolutionPriority(ICollectionRank)]
    public static CollectionShould<T> Should<T>(this ICollection<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    [OverloadResolutionPriority(IReadOnlyCollectionRank)]
    public static CollectionShould<T> Should<T>(this IReadOnlyCollection<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{T}(T[], string, string, int)"/>
    [OverloadResolutionPriority(IEnumerableRank)]
    public static CollectionShould<T> Should<T>(this IEnumerable<T>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <summary>Starts the checks of a dictionary.</summary>
    /// <typeparam name="TKey">The type of the keys.</typeparam>
    /// <typeparam name="TValue">The type of the values.</typeparam>
    /// <param name="subject">The value to check.</param>
    /// <param name="subjectText">The source text of the subject. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    [OverloadResolutionPriority(DictionaryRank)]
    public static DictionaryShould<TKey, TValue> Should<TKey, TValue>(this Dictionary<TKey, TValue>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where TKey : notnull =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{TKey, TValue}(Dictionary{TKey, TValue}, string, string, int)"/>
    [OverloadResolutionPriority(IDictionaryRank)]
    public static DictionaryShould<TKey, TValue> Should<TKey, TValue>(this IDictionary<TKey, TValue>? subject, [CallerArgumentExpression(nameof(subject))] string? subjectText = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        new(subject, new ShouldSite(subjectText, file, line));

    /// <inheritdoc cref="Should{TKey, TValue}(Dictionary{TKey, TValue}, string, string, int)"/>
    [OverloadResolutionPriority(IReadOnlyDictionaryRank)]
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
