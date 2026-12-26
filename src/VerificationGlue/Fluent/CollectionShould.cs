using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace VerificationGlue.Fluent;

/// <summary>
/// The checks of a collection. Each check reads a sequence that is not a list once, into a list, so a
/// lazy sequence runs its code once for the check and its failure.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
public readonly struct CollectionShould<T>
{
    private readonly ShouldSite _site;

    internal CollectionShould(IEnumerable<T>? subject, ShouldSite site)
    {
        Subject = subject;
        _site = site;
    }

    /// <summary>The items the checks look at.</summary>
    public IEnumerable<T>? Subject { get; }

    /// <summary>Checks that the subject has <paramref name="expected"/> items.</summary>
    /// <param name="expected">The number of items the subject must have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<CollectionShould<T>> HaveCount(int expected, string because = "", params object[] becauseArgs)
    {
        var items = Read();
        if (items is null || items.Count != expected)
        {
            var count = expected.ToString(CultureInfo.InvariantCulture);
            Fail(items, "HaveCount(" + count + ")", "count " + count, because, becauseArgs, items is null ? null : Count(items));
        }

        return new(this);
    }

    /// <summary>Checks that the subject has no items. Null fails.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<CollectionShould<T>> BeEmpty(string because = "", params object[] becauseArgs)
    {
        var items = Read();
        if (items is not { Count: 0 })
        {
            Fail(items, "BeEmpty()", "empty", because, becauseArgs, items is null ? null : Count(items));
        }

        return new(this);
    }

    /// <summary>Checks that the subject has at least one item. Null fails.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<CollectionShould<T>> NotBeEmpty(string because = "", params object[] becauseArgs)
    {
        var items = Read();
        if (items is not { Count: > 0 })
        {
            Fail(items, "NotBeEmpty()", "not empty", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that an item of the subject equals <paramref name="expected"/> by <see cref="EqualityComparer{T}.Default"/>.</summary>
    /// <param name="expected">The item the subject must hold.</param>
    /// <remarks>
    /// This overload and <see cref="Contain(T, string)"/> take no <c>params</c> array, so a call that
    /// passes <c>null</c> on a collection of a nullable type, such as <c>Contain(null)</c>, binds to them
    /// and not to <see cref="Contain(Func{T, bool}, string, string)"/>. On a collection of a delegate
    /// type, a lambda that converts to the item type binds here too.
    /// </remarks>
    public ShouldResult<CollectionShould<T>> Contain(T expected) => Contain(expected, "", []);

    /// <inheritdoc cref="Contain(T)"/>
    /// <param name="expected">The item the subject must hold.</param>
    /// <param name="because">Why the check must pass, shown in the failure.</param>
    public ShouldResult<CollectionShould<T>> Contain(T expected, string because) => Contain(expected, because, []);

    /// <inheritdoc cref="Contain(T)"/>
    /// <param name="expected">The item the subject must hold.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<CollectionShould<T>> Contain(T expected, string because = "", params object[] becauseArgs)
    {
        var items = Read();
        if (items is null || IndexOf(items, expected) < 0)
        {
            var shown = FluentFailure.Value(expected);
            Fail(items, "Contain(" + shown + ")", "contains " + shown, because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>
    /// Checks that an item of the subject matches <paramref name="predicate"/>. A null or empty subject
    /// fails. The failure shows the predicate's source text and the items.
    /// </summary>
    /// <param name="predicate">The rule that an item must match.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It is not a format string, because this check has no <c>becauseArgs</c>.</param>
    /// <param name="predicateText">The predicate's source text, which the compiler fills in.</param>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is null.</exception>
    // RS0026 flags two Contain overloads with optional parameters. The two take a T and a predicate, so a
    // call binds one of them by its first argument.
#pragma warning disable RS0026
    public ShouldResult<CollectionShould<T>> Contain(
        Func<T, bool> predicate,
        string because = "",
        [CallerArgumentExpression(nameof(predicate))] string? predicateText = null)
#pragma warning restore RS0026
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var items = Read();
        if (items is null || IndexOf(items, predicate, match: true) < 0)
        {
            var shown = predicateText ?? "predicate";
            Fail(items, "Contain(" + shown + ")", "an item matching " + shown, because, null);
        }

        return new(this);
    }

    /// <summary>
    /// Checks that the subject has items and that every item matches <paramref name="predicate"/>. A
    /// null or empty subject fails, so the check does not pass on a query that found nothing. The
    /// failure shows the predicate's source text, and the index and value of the first item that does
    /// not match.
    /// </summary>
    /// <param name="predicate">The rule that each item must match.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It is not a format string, because this check has no <c>becauseArgs</c>.</param>
    /// <param name="predicateText">The predicate's source text, which the compiler fills in.</param>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is null.</exception>
    public ShouldResult<CollectionShould<T>> OnlyContain(
        Func<T, bool> predicate,
        string because = "",
        [CallerArgumentExpression(nameof(predicate))] string? predicateText = null)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var items = Read();
        var index = items is null ? -1 : IndexOf(items, predicate, match: false);
        if (items is not { Count: > 0 } || index >= 0)
        {
            var shown = predicateText ?? "predicate";
            var detail = index < 0 ? null : "item at index " + index.ToString(CultureInfo.InvariantCulture) + " does not match: " + FluentFailure.Value(items![index]);
            Fail(items, "OnlyContain(" + shown + ")", "only items matching " + shown, because, null, detail);
        }

        return new(this);
    }

    /// <summary>Checks that no item of the subject equals <paramref name="unexpected"/>. A null subject fails.</summary>
    /// <param name="unexpected">The item the subject must not hold.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<CollectionShould<T>> NotContain(T unexpected, string because = "", params object[] becauseArgs)
    {
        var items = Read();
        var index = items is null ? -1 : IndexOf(items, unexpected);
        if (items is null || index >= 0)
        {
            var shown = FluentFailure.Value(unexpected);
            Fail(items, "NotContain(" + shown + ")", "does not contain " + shown, because, becauseArgs, items is null ? null : "found at index " + index.ToString(CultureInfo.InvariantCulture));
        }

        return new(this);
    }

    /// <summary>Checks that the subject has exactly one item.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <returns>A result whose <c>Which</c> is the one item, or default after a failure that a scope recorded.</returns>
    public ShouldResult<CollectionShould<T>, T> ContainSingle(string because = "", params object[] becauseArgs)
    {
        var items = Read();
        if (items is { Count: 1 })
        {
            return new(this, items[0]);
        }

        Fail(items, "ContainSingle()", "one item", because, becauseArgs, items is null ? null : Count(items));
        return new(this, default!);
    }

    /// <summary>
    /// Checks that the subject has the items of <paramref name="expected"/> in the same order, each
    /// equal by <see cref="EqualityComparer{T}.Default"/>. The failure gives the first index that differs.
    /// </summary>
    /// <param name="expected">The items the subject must have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> is null.</exception>
    public ShouldResult<CollectionShould<T>> Equal(IEnumerable<T> expected, string because = "", params object[] becauseArgs)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var items = Read();
        var wanted = AsList(expected);
        var detail = items is null ? "" : Difference(items, wanted);
        if (detail is not null)
        {
            var shown = Listed(wanted);
            Fail(items, "Equal(" + shown + ")", shown, because, becauseArgs, detail.Length == 0 ? null : detail);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is null.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<CollectionShould<T>> BeNull(string because = "", params object[] becauseArgs)
    {
        if (Subject is not null)
        {
            Fail(Read(), "BeNull()", "null", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is not null.</summary>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<CollectionShould<T>> NotBeNull(string because = "", params object[] becauseArgs)
    {
        if (Subject is null)
        {
            Fail(null, "NotBeNull()", "not null", because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is the same instance as <paramref name="expected"/>. The items are not compared.</summary>
    /// <param name="expected">The instance the subject must be.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<CollectionShould<T>> BeSameAs(IEnumerable<T>? expected, string because = "", params object[] becauseArgs)
    {
        if (!ReferenceEquals(Subject, expected))
        {
            FluentFailure.Fail(_site, "BeSameAs(" + FluentFailure.Value(expected) + ")", FluentFailure.Value(Subject), "the same instance as " + FluentFailure.Value(expected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject is not the same instance as <paramref name="unexpected"/>. Two null subjects are the same.</summary>
    /// <param name="unexpected">The instance the subject must not be.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<CollectionShould<T>> NotBeSameAs(IEnumerable<T>? unexpected, string because = "", params object[] becauseArgs)
    {
        if (ReferenceEquals(Subject, unexpected))
        {
            FluentFailure.Fail(_site, "NotBeSameAs(" + FluentFailure.Value(unexpected) + ")", FluentFailure.Value(Subject), "another instance than " + FluentFailure.Value(unexpected), because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>The items as a list, read once when the subject is not a list, or null.</summary>
    private IReadOnlyList<T>? Read() => Subject is null ? null : AsList(Subject);

    /// <summary>Fails the check. A dictionary is shown with its keys and values, and any other subject by the list it was read into.</summary>
    private void Fail(IReadOnlyList<T>? items, string call, string expected, string because, object[]? becauseArgs, string? detail = null)
    {
        var actual = items is null ? "null" : Subject is System.Collections.IDictionary ? FluentFailure.Value(Subject) : Listed(items);
        FluentFailure.Fail(_site, call, actual, expected, because, becauseArgs, detail);
    }

    /// <summary>
    /// An array or a <see cref="List{T}"/> as it is, and any other sequence copied once. A sequence
    /// from LINQ can implement <see cref="IReadOnlyList{T}"/> and run its code on each read.
    /// </summary>
    private static IReadOnlyList<T> AsList(IEnumerable<T> items) => items switch
    {
        T[] array => array,
        List<T> list => list,
        _ => new List<T>(items),
    };

    /// <summary>The items up to the limit of a failure, such as <c>[1, 2, 3]</c>.</summary>
    internal static string Listed(IReadOnlyList<T> items) =>
        FluentFailure.Value(items is System.Collections.ICollection ? items : new List<T>(items));

    private static string Count(IReadOnlyList<T> items) => "count " + items.Count.ToString(CultureInfo.InvariantCulture);

    private static int IndexOf(IReadOnlyList<T> items, T item)
    {
        var comparer = EqualityComparer<T>.Default;
        for (var index = 0; index < items.Count; index++)
        {
            if (comparer.Equals(items[index], item))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>The index of the first item whose <paramref name="predicate"/> result is <paramref name="match"/>, or -1.</summary>
    private static int IndexOf(IReadOnlyList<T> items, Func<T, bool> predicate, bool match)
    {
        for (var index = 0; index < items.Count; index++)
        {
            if (predicate(items[index]) == match)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>The first difference of two lists, or null when they are equal.</summary>
    private static string? Difference(IReadOnlyList<T> actual, IReadOnlyList<T> expected)
    {
        var comparer = EqualityComparer<T>.Default;
        for (var index = 0; index < actual.Count && index < expected.Count; index++)
        {
            if (!comparer.Equals(actual[index], expected[index]))
            {
                return "first difference at index " + index.ToString(CultureInfo.InvariantCulture) + ": " +
                       FluentFailure.Value(actual[index]) + " in actual, " + FluentFailure.Value(expected[index]) + " in expected";
            }
        }

        return actual.Count == expected.Count
            ? null
            : "actual has " + Items(actual.Count) + ", expected has " + Items(expected.Count);
    }

    private static string Items(int count) => count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " item" : " items");
}

/// <summary>The checks of a dictionary: the checks of a collection of its entries, and checks of its keys.</summary>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <typeparam name="TValue">The type of the values.</typeparam>
public readonly struct DictionaryShould<TKey, TValue>
{
    private readonly ShouldSite _site;

    internal DictionaryShould(IEnumerable<KeyValuePair<TKey, TValue>>? subject, ShouldSite site)
    {
        Subject = subject;
        _site = site;
    }

    /// <summary>The dictionary the checks look at.</summary>
    public IEnumerable<KeyValuePair<TKey, TValue>>? Subject { get; }

    private CollectionShould<KeyValuePair<TKey, TValue>> Entries => new(Subject, _site);

    /// <inheritdoc cref="CollectionShould{T}.HaveCount"/>
    public ShouldResult<DictionaryShould<TKey, TValue>> HaveCount(int expected, string because = "", params object[] becauseArgs)
    {
        Entries.HaveCount(expected, because, becauseArgs);
        return new(this);
    }

    /// <inheritdoc cref="CollectionShould{T}.BeEmpty"/>
    public ShouldResult<DictionaryShould<TKey, TValue>> BeEmpty(string because = "", params object[] becauseArgs)
    {
        Entries.BeEmpty(because, becauseArgs);
        return new(this);
    }

    /// <inheritdoc cref="CollectionShould{T}.NotBeEmpty"/>
    public ShouldResult<DictionaryShould<TKey, TValue>> NotBeEmpty(string because = "", params object[] becauseArgs)
    {
        Entries.NotBeEmpty(because, becauseArgs);
        return new(this);
    }

    /// <inheritdoc cref="CollectionShould{T}.Contain(T, string, object[])"/>
    public ShouldResult<DictionaryShould<TKey, TValue>> Contain(KeyValuePair<TKey, TValue> expected, string because = "", params object[] becauseArgs)
    {
        Entries.Contain(expected, because, becauseArgs);
        return new(this);
    }

    /// <inheritdoc cref="CollectionShould{T}.NotContain"/>
    public ShouldResult<DictionaryShould<TKey, TValue>> NotContain(KeyValuePair<TKey, TValue> unexpected, string because = "", params object[] becauseArgs)
    {
        Entries.NotContain(unexpected, because, becauseArgs);
        return new(this);
    }

    /// <inheritdoc cref="CollectionShould{T}.ContainSingle"/>
    public ShouldResult<DictionaryShould<TKey, TValue>, KeyValuePair<TKey, TValue>> ContainSingle(string because = "", params object[] becauseArgs) =>
        new(this, Entries.ContainSingle(because, becauseArgs).Which);

    /// <summary>
    /// Checks that the subject has the entries of <paramref name="expected"/> in any order: as many
    /// entries, and each key found by the subject's own comparer with a value equal by
    /// <see cref="EqualityComparer{T}.Default"/>. The failure gives the first key that is missing, has
    /// another value, or is not expected.
    /// </summary>
    /// <param name="expected">The entries the subject must have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> is null.</exception>
    public ShouldResult<DictionaryShould<TKey, TValue>> Equal(IEnumerable<KeyValuePair<TKey, TValue>> expected, string because = "", params object[] becauseArgs)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var detail = Subject is null ? "" : Difference(Subject, expected);
        if (detail is not null)
        {
            var shown = Shown(expected);
            FluentFailure.Fail(_site, "Equal(" + shown + ")", Subject is null ? "null" : Shown(Subject), shown, because, becauseArgs, detail.Length == 0 ? null : detail);
        }

        return new(this);
    }

    /// <inheritdoc cref="CollectionShould{T}.BeNull"/>
    public ShouldResult<DictionaryShould<TKey, TValue>> BeNull(string because = "", params object[] becauseArgs)
    {
        Entries.BeNull(because, becauseArgs);
        return new(this);
    }

    /// <inheritdoc cref="CollectionShould{T}.NotBeNull"/>
    public ShouldResult<DictionaryShould<TKey, TValue>> NotBeNull(string because = "", params object[] becauseArgs)
    {
        Entries.NotBeNull(because, becauseArgs);
        return new(this);
    }

    /// <inheritdoc cref="CollectionShould{T}.BeSameAs"/>
    public ShouldResult<DictionaryShould<TKey, TValue>> BeSameAs(IEnumerable<KeyValuePair<TKey, TValue>>? expected, string because = "", params object[] becauseArgs)
    {
        Entries.BeSameAs(expected, because, becauseArgs);
        return new(this);
    }

    /// <inheritdoc cref="CollectionShould{T}.NotBeSameAs"/>
    public ShouldResult<DictionaryShould<TKey, TValue>> NotBeSameAs(IEnumerable<KeyValuePair<TKey, TValue>>? unexpected, string because = "", params object[] becauseArgs)
    {
        Entries.NotBeSameAs(unexpected, because, becauseArgs);
        return new(this);
    }

    /// <summary>Checks that the subject has the key <paramref name="expected"/>, by the dictionary's own comparer.</summary>
    /// <param name="expected">The key the subject must have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<DictionaryShould<TKey, TValue>> ContainKey(TKey expected, string because = "", params object[] becauseArgs)
    {
        if (Subject is null || !HasKey(Subject, expected))
        {
            var shown = FluentFailure.Value(expected);
            FailOnKeys("ContainKey(" + shown + ")", "contains key " + shown, because, becauseArgs);
        }

        return new(this);
    }

    /// <summary>Checks that the subject does not have the key <paramref name="unexpected"/>. A null subject fails.</summary>
    /// <param name="unexpected">The key the subject must not have.</param>
    /// <param name="because">Why the check must pass, shown in the failure. It can hold format items for <paramref name="becauseArgs"/>.</param>
    /// <param name="becauseArgs">The values formatted into <paramref name="because"/>.</param>
    public ShouldResult<DictionaryShould<TKey, TValue>> NotContainKey(TKey unexpected, string because = "", params object[] becauseArgs)
    {
        if (Subject is null || HasKey(Subject, unexpected))
        {
            var shown = FluentFailure.Value(unexpected);
            FailOnKeys("NotContainKey(" + shown + ")", "does not contain key " + shown, because, becauseArgs);
        }

        return new(this);
    }

    private static bool HasKey(IEnumerable<KeyValuePair<TKey, TValue>> entries, TKey key) => TryGetValue(entries, key, out _);

    /// <summary>Finds <paramref name="key"/> by the dictionary's own comparer, or by <see cref="EqualityComparer{T}.Default"/> in other entries.</summary>
    private static bool TryGetValue(IEnumerable<KeyValuePair<TKey, TValue>> entries, TKey key, out TValue value)
    {
        switch (entries)
        {
            case IDictionary<TKey, TValue> dictionary:
                return dictionary.TryGetValue(key, out value!);
            case IReadOnlyDictionary<TKey, TValue> dictionary:
                return dictionary.TryGetValue(key, out value!);
        }

        var comparer = EqualityComparer<TKey>.Default;
        foreach (var entry in entries)
        {
            if (comparer.Equals(entry.Key, key))
            {
                value = entry.Value;
                return true;
            }
        }

        value = default!;
        return false;
    }

    /// <summary>The first key that differs between the two sets of entries, or null when they hold the same entries.</summary>
    private static string? Difference(IEnumerable<KeyValuePair<TKey, TValue>> actual, IEnumerable<KeyValuePair<TKey, TValue>> expected)
    {
        var values = EqualityComparer<TValue>.Default;
        var expectedCount = 0;
        foreach (var entry in expected)
        {
            expectedCount++;
            if (!TryGetValue(actual, entry.Key, out var value))
            {
                return "key " + FluentFailure.Value(entry.Key) + " is missing";
            }

            if (!values.Equals(value, entry.Value))
            {
                return "key " + FluentFailure.Value(entry.Key) + ": " + FluentFailure.Value(value) + " in actual, " + FluentFailure.Value(entry.Value) + " in expected";
            }
        }

        var actualCount = 0;
        foreach (var _ in actual)
        {
            actualCount++;
        }

        if (actualCount == expectedCount)
        {
            return null;
        }

        // With every expected key found, more entries in actual means a key it should not have. Fewer means expected repeats a key.
        if (actualCount > expectedCount)
        {
            foreach (var entry in actual)
            {
                if (!HasKey(expected, entry.Key))
                {
                    return "key " + FluentFailure.Value(entry.Key) + " is not expected";
                }
            }
        }

        return "actual has " + EntryCount(actualCount) + ", expected has " + EntryCount(expectedCount);
    }

    private static string EntryCount(int count) => count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " entry" : " entries");

    /// <summary>The entries as <c>[key: value, …]</c>, up to the limit of a failure.</summary>
    private static string Shown(IEnumerable<KeyValuePair<TKey, TValue>> entries)
    {
        const int limit = 10;
        var shown = new List<string>();
        var more = false;
        foreach (var entry in entries)
        {
            if (shown.Count == limit)
            {
                more = true;
                break;
            }

            shown.Add(FluentFailure.Value(entry.Key) + ": " + FluentFailure.Value(entry.Value));
        }

        return "[" + string.Join(", ", shown) + (more ? ", …" : "") + "]";
    }

    /// <summary>Fails the check with an actual value that is the dictionary's keys, up to the limit of a failure.</summary>
    private void FailOnKeys(string call, string expected, string because, object[] becauseArgs)
    {
        string actual;
        if (Subject is null)
        {
            actual = "null";
        }
        else
        {
            var keys = new List<TKey>();
            foreach (var entry in Subject)
            {
                keys.Add(entry.Key);
            }

            actual = CollectionShould<TKey>.Listed(keys);
        }

        FluentFailure.FailFor(_site, call, _site.Text is null ? null : _site.Text + ".Keys", actual, expected, because, becauseArgs);
    }
}
