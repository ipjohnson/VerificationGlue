using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VerificationGlue;

/// <summary>
/// The options of a <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> call. The options lambda runs
/// once before the comparison. Each option reads the member that its lambda names from the source
/// text of the lambda, which the compiler passes, so the member lambdas never run.
/// </summary>
/// <remarks>
/// Each lambda names a member by a chain of member accesses on its parameter, such as
/// <c>x =&gt; x.Customer.Address</c> or <c>line =&gt; line.Id</c>. Any other lambda is build error VG0010.
/// A tolerance can be any expression.
/// </remarks>
/// <typeparam name="T">The type of the expected value. The lambdas name its members.</typeparam>
public sealed class EquivalenceOptions<T>
{
    private readonly List<object?> _tolerances = new();
    private readonly Dictionary<string, object?> _toleranceOf = new(StringComparer.Ordinal);
    private readonly HashSet<string> _ignored = new(StringComparer.Ordinal);
    private readonly HashSet<(string Collection, string Member)> _ignoredOnEach = new();
    private readonly HashSet<string> _unordered = new(StringComparer.Ordinal);
    private readonly List<string> _unread = new();

    internal EquivalenceOptions()
    {
    }

    /// <summary>The tolerances of the <c>Tolerance</c> calls, in the order they ran.</summary>
    internal List<object?> Tolerances => _tolerances;

    /// <summary>The source text of each member lambda that is not a chain of member accesses on its parameter.</summary>
    internal List<string> Unread => _unread;

    /// <summary>
    /// Compares the items of the array or list that <paramref name="member"/> names without order.
    /// The message lists each expected item that is missing and each actual item that is extra.
    /// </summary>
    /// <typeparam name="TItem">The item type.</typeparam>
    /// <param name="member">The member, such as <c>x =&gt; x.Lines</c>, or <c>x =&gt; x</c> for the value itself.</param>
    /// <param name="memberExpression">The source text of <paramref name="member"/>. The compiler fills it in.</param>
    public EquivalenceOptions<T> Unordered<TItem>(
        Func<T, IEnumerable<TItem>?> member,
        [CallerArgumentExpression(nameof(member))] string? memberExpression = null)
    {
        if (Read(memberExpression) is { } path)
        {
            _unordered.Add(path);
        }

        return this;
    }

    /// <summary>Skips the member that <paramref name="member"/> names.</summary>
    /// <typeparam name="TMember">The type of the member.</typeparam>
    /// <param name="member">The member, such as <c>x =&gt; x.Customer.Id</c>.</param>
    /// <param name="memberExpression">The source text of <paramref name="member"/>. The compiler fills it in.</param>
    public EquivalenceOptions<T> Ignore<TMember>(
        Func<T, TMember> member,
        [CallerArgumentExpression(nameof(member))] string? memberExpression = null)
    {
        if (Read(memberExpression) is { } path)
        {
            _ignored.Add(path);
        }

        return this;
    }

    /// <summary>
    /// Skips the member that <paramref name="member"/> names on each item of the array or list that
    /// <paramref name="collection"/> names. Other arrays and lists with the same item type still
    /// compare the member.
    /// </summary>
    /// <typeparam name="TItem">The item type.</typeparam>
    /// <typeparam name="TMember">The type of the member.</typeparam>
    /// <param name="collection">The array or list, such as <c>x =&gt; x.Lines</c>, or <c>x =&gt; x</c> for the value itself.</param>
    /// <param name="member">The member of each item, such as <c>line =&gt; line.Id</c>.</param>
    /// <param name="collectionExpression">The source text of <paramref name="collection"/>. The compiler fills it in.</param>
    /// <param name="memberExpression">The source text of <paramref name="member"/>. The compiler fills it in.</param>
    public EquivalenceOptions<T> IgnoreEach<TItem, TMember>(
        Func<T, IEnumerable<TItem>?> collection,
        Func<TItem, TMember> member,
        [CallerArgumentExpression(nameof(collection))] string? collectionExpression = null,
        [CallerArgumentExpression(nameof(member))] string? memberExpression = null)
    {
        var collectionPath = Read(collectionExpression);
        var memberPath = Read(memberExpression);
        if (collectionPath is not null && memberPath is not null)
        {
            _ignoredOnEach.Add((collectionPath, memberPath));
        }

        return this;
    }

    /// <summary>
    /// Treats the number or <see cref="TimeSpan"/> that <paramref name="member"/> names as equal when the
    /// actual value is within <paramref name="tolerance"/> of the expected value.
    /// </summary>
    /// <typeparam name="TMember">The type of the member: a number or a <see cref="TimeSpan"/>, or a nullable one.</typeparam>
    /// <param name="member">The member, such as <c>x =&gt; x.Total</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    /// <param name="memberExpression">The source text of <paramref name="member"/>. The compiler fills it in.</param>
    public EquivalenceOptions<T> Tolerance<TMember>(
        Func<T, TMember> member,
        TMember tolerance,
        [CallerArgumentExpression(nameof(member))] string? memberExpression = null) =>
        Add(memberExpression, tolerance);

    /// <summary>
    /// Treats the <see cref="DateTime"/> that <paramref name="member"/> names as equal when the actual
    /// value is within <paramref name="tolerance"/> of the expected value. The comparison ignores <see cref="DateTime.Kind"/>.
    /// </summary>
    /// <param name="member">The member, such as <c>x =&gt; x.CreatedAt</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    /// <param name="memberExpression">The source text of <paramref name="member"/>. The compiler fills it in.</param>
    public EquivalenceOptions<T> Tolerance(
        Func<T, DateTime> member,
        TimeSpan tolerance,
        [CallerArgumentExpression(nameof(member))] string? memberExpression = null) =>
        Add(memberExpression, tolerance);

    /// <summary>
    /// Treats the nullable <see cref="DateTime"/> that <paramref name="member"/> names as equal when both
    /// are null, or when the actual value is within <paramref name="tolerance"/> of the expected value.
    /// </summary>
    /// <param name="member">The member, such as <c>x =&gt; x.ShippedAt</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    /// <param name="memberExpression">The source text of <paramref name="member"/>. The compiler fills it in.</param>
    public EquivalenceOptions<T> Tolerance(
        Func<T, DateTime?> member,
        TimeSpan tolerance,
        [CallerArgumentExpression(nameof(member))] string? memberExpression = null) =>
        Add(memberExpression, tolerance);

    /// <summary>
    /// Treats the <see cref="DateTimeOffset"/> that <paramref name="member"/> names as equal when the
    /// actual value is within <paramref name="tolerance"/> of the expected value.
    /// </summary>
    /// <param name="member">The member, such as <c>x =&gt; x.CreatedAt</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    /// <param name="memberExpression">The source text of <paramref name="member"/>. The compiler fills it in.</param>
    public EquivalenceOptions<T> Tolerance(
        Func<T, DateTimeOffset> member,
        TimeSpan tolerance,
        [CallerArgumentExpression(nameof(member))] string? memberExpression = null) =>
        Add(memberExpression, tolerance);

    /// <summary>
    /// Treats the nullable <see cref="DateTimeOffset"/> that <paramref name="member"/> names as equal when
    /// both are null, or when the actual value is within <paramref name="tolerance"/> of the expected value.
    /// </summary>
    /// <param name="member">The member, such as <c>x =&gt; x.ShippedAt</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    /// <param name="memberExpression">The source text of <paramref name="member"/>. The compiler fills it in.</param>
    public EquivalenceOptions<T> Tolerance(
        Func<T, DateTimeOffset?> member,
        TimeSpan tolerance,
        [CallerArgumentExpression(nameof(member))] string? memberExpression = null) =>
        Add(memberExpression, tolerance);

    /// <summary>Whether an <c>Ignore</c> call names the member at <paramref name="member"/>.</summary>
    /// <param name="member">The member path from the compared value, such as <c>Customer.Id</c>, or an empty string for the value itself.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool IsIgnored(string member) => _ignored.Contains(member);

    /// <summary>
    /// Whether an <c>IgnoreEach</c> call names the member at <paramref name="member"/> on each item of
    /// the array or list at <paramref name="collection"/>.
    /// </summary>
    /// <param name="collection">The member path of the array or list, such as <c>Lines</c>, or an empty string for the value itself.</param>
    /// <param name="member">The member path on each item, such as <c>Id</c>.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool IsIgnoredOnEach(string collection, string member) => _ignoredOnEach.Contains((collection, member));

    /// <summary>Whether an <c>Unordered</c> call names the array or list at <paramref name="member"/>.</summary>
    /// <param name="member">The member path, such as <c>Lines</c>, or an empty string for the value itself.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool IsUnordered(string member) => _unordered.Contains(member);

    /// <summary>
    /// Whether an option names the member at <paramref name="member"/> or a member below it, or an
    /// <c>IgnoreEach</c> call names an array or list there or below it.
    /// </summary>
    /// <param name="member">The member path, such as <c>Customer</c>, or an empty string for the value itself.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool Reaches(string member)
    {
        foreach (var path in _ignored)
        {
            if (Under(path, member))
            {
                return true;
            }
        }

        foreach (var path in _unordered)
        {
            if (Under(path, member))
            {
                return true;
            }
        }

        foreach (var path in _toleranceOf.Keys)
        {
            if (Under(path, member))
            {
                return true;
            }
        }

        foreach (var (collection, _) in _ignoredOnEach)
        {
            if (Under(collection, member))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether an <c>IgnoreEach</c> call names the member at <paramref name="member"/> or a member below
    /// it on each item of the array or list at <paramref name="collection"/>.
    /// </summary>
    /// <param name="collection">The member path of the array or list, or an empty string for the value itself.</param>
    /// <param name="member">The member path on each item, or an empty string for the item itself.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool ReachesOnEach(string collection, string member)
    {
        foreach (var (each, path) in _ignoredOnEach)
        {
            if (each == collection && Under(path, member))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the tolerance of the last <c>Tolerance</c> call that names the member at
    /// <paramref name="member"/>, and returns false when no call names it.
    /// </summary>
    /// <typeparam name="TTolerance">The type of the tolerance: the member type for a number or a <see cref="TimeSpan"/>, and <see cref="TimeSpan"/> for a date.</typeparam>
    /// <param name="member">The member path, such as <c>Total</c>.</param>
    /// <param name="tolerance">The tolerance.</param>
    /// <exception cref="InvalidOperationException">The tolerance is null or is not a <typeparamref name="TTolerance"/>.</exception>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool TryGetTolerance<TTolerance>(string member, out TTolerance tolerance)
    {
        if (!_toleranceOf.TryGetValue(member, out var value))
        {
            tolerance = default!;
            return false;
        }

        if (value is TTolerance typed)
        {
            tolerance = typed;
            return true;
        }

        throw new InvalidOperationException(value is null
            ? "A tolerance of a VerifyEquivalent option is null."
            : $"The tolerance of '{member}' is a {value.GetType().Name}, not a {typeof(TTolerance).Name}.");
    }

    /// <summary>Whether <paramref name="path"/> is <paramref name="member"/> or a path below it.</summary>
    private static bool Under(string path, string member) =>
        member.Length == 0 ||
        (path.StartsWith(member, StringComparison.Ordinal) && (path.Length == member.Length || path[member.Length] == '.'));

    private string? Read(string? memberExpression)
    {
        var path = MemberPath.Of(memberExpression);
        if (path is null)
        {
            _unread.Add(memberExpression ?? "");
        }

        return path;
    }

    private EquivalenceOptions<T> Add(string? memberExpression, object? tolerance)
    {
        _tolerances.Add(tolerance);
        if (Read(memberExpression) is { } path)
        {
            _toleranceOf[path] = tolerance;
        }

        return this;
    }
}
