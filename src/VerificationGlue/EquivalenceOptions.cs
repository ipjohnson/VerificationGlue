using System;
using System.Collections.Generic;

namespace VerificationGlue;

/// <summary>
/// The options of a <c>VerifyEquivalent</c> or <c>CheckEquivalent</c> call. The generator reads them
/// from the source of the call and writes them into the comparer, so the member lambdas never run.
/// </summary>
/// <remarks>
/// Each lambda names a member by a chain of member accesses on its parameter, such as
/// <c>x =&gt; x.Customer.Address</c> or <c>line =&gt; line.Id</c>. Any other lambda is build error VG0010.
/// The options lambda itself runs once before the comparison when it calls <c>Tolerance</c>, so a
/// tolerance can be any expression.
/// </remarks>
/// <typeparam name="T">The type of the expected value. The lambdas name its members.</typeparam>
public sealed class EquivalenceOptions<T>
{
    private readonly List<object?> _tolerances = new();

    internal EquivalenceOptions()
    {
    }

    /// <summary>The tolerances of the <c>Tolerance</c> calls, in the order they ran.</summary>
    internal List<object?> Tolerances => _tolerances;

    /// <summary>
    /// Compares the items of the array or list that <paramref name="member"/> names without order.
    /// The message lists each expected item that is missing and each actual item that is extra.
    /// </summary>
    /// <typeparam name="TItem">The item type.</typeparam>
    /// <param name="member">The member, such as <c>x =&gt; x.Lines</c>, or <c>x =&gt; x</c> for the value itself.</param>
    public EquivalenceOptions<T> Unordered<TItem>(Func<T, IEnumerable<TItem>?> member) => this;

    /// <summary>Skips the member that <paramref name="member"/> names.</summary>
    /// <typeparam name="TMember">The type of the member.</typeparam>
    /// <param name="member">The member, such as <c>x =&gt; x.Customer.Id</c>.</param>
    public EquivalenceOptions<T> Ignore<TMember>(Func<T, TMember> member) => this;

    /// <summary>
    /// Skips the member that <paramref name="member"/> names on each item of the array or list that
    /// <paramref name="collection"/> names. Other arrays and lists with the same item type still
    /// compare the member.
    /// </summary>
    /// <typeparam name="TItem">The item type.</typeparam>
    /// <typeparam name="TMember">The type of the member.</typeparam>
    /// <param name="collection">The array or list, such as <c>x =&gt; x.Lines</c>, or <c>x =&gt; x</c> for the value itself.</param>
    /// <param name="member">The member of each item, such as <c>line =&gt; line.Id</c>.</param>
    public EquivalenceOptions<T> IgnoreEach<TItem, TMember>(Func<T, IEnumerable<TItem>?> collection, Func<TItem, TMember> member) => this;

    /// <summary>
    /// Treats the number or <see cref="TimeSpan"/> that <paramref name="member"/> names as equal when the
    /// actual value is within <paramref name="tolerance"/> of the expected value.
    /// </summary>
    /// <typeparam name="TMember">The type of the member: a number or a <see cref="TimeSpan"/>, or a nullable one.</typeparam>
    /// <param name="member">The member, such as <c>x =&gt; x.Total</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    public EquivalenceOptions<T> Tolerance<TMember>(Func<T, TMember> member, TMember tolerance) => Add(tolerance);

    /// <summary>
    /// Treats the <see cref="DateTime"/> that <paramref name="member"/> names as equal when the actual
    /// value is within <paramref name="tolerance"/> of the expected value. The comparison ignores <see cref="DateTime.Kind"/>.
    /// </summary>
    /// <param name="member">The member, such as <c>x =&gt; x.CreatedAt</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    public EquivalenceOptions<T> Tolerance(Func<T, DateTime> member, TimeSpan tolerance) => Add(tolerance);

    /// <summary>
    /// Treats the nullable <see cref="DateTime"/> that <paramref name="member"/> names as equal when both
    /// are null, or when the actual value is within <paramref name="tolerance"/> of the expected value.
    /// </summary>
    /// <param name="member">The member, such as <c>x =&gt; x.ShippedAt</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    public EquivalenceOptions<T> Tolerance(Func<T, DateTime?> member, TimeSpan tolerance) => Add(tolerance);

    /// <summary>
    /// Treats the <see cref="DateTimeOffset"/> that <paramref name="member"/> names as equal when the
    /// actual value is within <paramref name="tolerance"/> of the expected value.
    /// </summary>
    /// <param name="member">The member, such as <c>x =&gt; x.CreatedAt</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    public EquivalenceOptions<T> Tolerance(Func<T, DateTimeOffset> member, TimeSpan tolerance) => Add(tolerance);

    /// <summary>
    /// Treats the nullable <see cref="DateTimeOffset"/> that <paramref name="member"/> names as equal when
    /// both are null, or when the actual value is within <paramref name="tolerance"/> of the expected value.
    /// </summary>
    /// <param name="member">The member, such as <c>x =&gt; x.ShippedAt</c>.</param>
    /// <param name="tolerance">The largest difference that still counts as equal.</param>
    public EquivalenceOptions<T> Tolerance(Func<T, DateTimeOffset?> member, TimeSpan tolerance) => Add(tolerance);

    private EquivalenceOptions<T> Add(object? tolerance)
    {
        _tolerances.Add(tolerance);
        return this;
    }
}
