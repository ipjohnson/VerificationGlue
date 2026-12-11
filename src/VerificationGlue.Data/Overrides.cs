using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace VerificationGlue.Data;

/// <summary>
/// The overrides of one <see cref="Generate.A{T}(Action{Overrides{T}}, Validity, string, int)"/> call. Each
/// <see cref="Where{TValue}"/> names a member by its path, and the plan applies each override by path before it
/// constructs the value, so a constructor parameter or an <c>init</c> member can be overridden. Every other member
/// is generated as usual.
/// </summary>
/// <example>
/// <code>
/// var order = Generate.A&lt;Order&gt;(o =&gt; o
///     .Where(t =&gt; t.Total).Is(30m)
///     .Where(t =&gt; t.Customer.Email).Uses(c =&gt; "vip@example.com")
///     .Where(t =&gt; t.Lines).Count(1));
/// </code>
/// </example>
/// <typeparam name="T">The type of the value that the call makes.</typeparam>
public sealed class Overrides<T>
{
    private readonly Dictionary<string, Override> _entries = new(StringComparer.OrdinalIgnoreCase);

    internal Overrides()
    {
    }

    /// <summary>
    /// Selects the member at the path of <paramref name="member"/>. The path is read from the selector's text and the
    /// selector is never called: <c>t =&gt; t.Customer.Email</c> selects <c>Customer.Email</c>, and
    /// <c>t =&gt; t.Lines[0].Price</c> the price of the first line. A path has properties and fields, with <c>!</c>
    /// after any of them, and the items of an array or list at a whole-number index.
    /// </summary>
    /// <param name="member">The member, as a lambda of its path from the value.</param>
    /// <param name="text">The text of <paramref name="member"/>. The compiler sets it.</param>
    /// <exception cref="ArgumentException">The selector is not a member path, such as a cast or a method call. The build reports it as VGD0007.</exception>
    public Member<T, TValue> Where<TValue>(Func<T, TValue> member, [CallerArgumentExpression(nameof(member))] string text = "")
    {
        ArgumentNullException.ThrowIfNull(member);
        return new Member<T, TValue>(this, OverridePath.Read(text));
    }

    /// <summary>Sets the override of <paramref name="path"/>. A later override of the same path replaces it.</summary>
    internal Overrides<T> Set(string path, Override entry)
    {
        _entries.Remove(path);
        _entries.Add(path, entry);
        return this;
    }

    internal OverrideTable? Table() => _entries.Count == 0 ? null : new OverrideTable(_entries);
}
