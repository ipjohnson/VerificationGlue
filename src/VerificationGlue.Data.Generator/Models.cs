using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace VerificationGlue.Data.Generator;

/// <summary>An array that compares by its items, so a model that holds one caches in an incremental step.</summary>
internal readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IReadOnlyList<T>
    where T : IEquatable<T>
{
    private readonly T[]? _items;

    public EquatableArray(T[] items) => _items = items;

    public static EquatableArray<T> Empty { get; } = new(Array.Empty<T>());

    public int Count => _items?.Length ?? 0;

    public T this[int index] => _items![index];

    public bool Equals(EquatableArray<T> other) =>
        (_items ?? Array.Empty<T>()).SequenceEqual(other._items ?? Array.Empty<T>());

    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var item in this)
        {
            hash = unchecked((hash * 31) + item.GetHashCode());
        }

        return hash;
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)(_items ?? Array.Empty<T>())).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

internal static class EquatableArray
{
    public static EquatableArray<T> ToEquatable<T>(this IEnumerable<T> items)
        where T : IEquatable<T> => new(items.ToArray());
}

/// <summary>What a member of a planned type is.</summary>
internal enum MemberKind
{
    ConstructorParameter,
    Property,
    Field,
}

/// <summary>Where the plan puts a member's value.</summary>
internal enum Placement
{
    /// <summary>An argument of the constructor.</summary>
    Constructor,

    /// <summary>The object initializer, for an <c>init</c> or <c>required</c> member.</summary>
    Initializer,

    /// <summary>An assignment after construction, which <c>Populate</c> also makes.</summary>
    Settable,
}

/// <summary>How the plan makes a member's value.</summary>
internal enum Fill
{
    /// <summary>A draw of <see cref="PlanMember.Target"/>, a method of the generated <c>Values</c> class.</summary>
    Plain,

    /// <summary>The generated plan of the type whose key is <see cref="PlanMember.Target"/>.</summary>
    Plan,

    /// <summary>The plan in <c>Plans&lt;T&gt;</c>, written by hand in the compilation.</summary>
    HandPlan,

    /// <summary><c>default</c> of the member's type, for a value the plan must pass and cannot make.</summary>
    Default,
}

/// <summary>A constructor parameter, property or field that a plan fills.</summary>
/// <param name="TypeName">The member's type as <c>typeof</c> takes it.</param>
/// <param name="DeclaredTypeName">The member's type with <c>?</c> when it is nullable, for <c>default(...)</c>.</param>
/// <param name="Needed">True when the plan must pass a value: a constructor parameter, or a <c>required</c> member the constructor does not set.</param>
/// <param name="Target">The method of <c>Values</c> for <see cref="Fill.Plain"/>, or the key of the planned type.</param>
/// <param name="StopsCycle">True when the member's type reaches the type that holds it, so the plan stops when that type is already being made above it.</param>
/// <param name="Attributes">The member's attributes, each as a <c>new XAttribute(args)</c> expression.</param>
/// <param name="DeclaringTypeName">The base type that declares an inherited member, or empty for the planned type.</param>
internal sealed record PlanMember(
    string Name,
    MemberKind Kind,
    string TypeName,
    string DeclaredTypeName,
    bool IsNullable,
    bool IsRequired,
    bool IsValueType,
    Placement Placement,
    bool Needed,
    Fill Fill,
    string Target,
    EquatableArray<string> Attributes,
    string DeclaringTypeName = "",
    bool StopsCycle = false);

/// <summary>A type that gets a plan, with the members of the constructor the plan calls and the members it fills.</summary>
/// <param name="Key">The fully qualified name, such as <c>global::Shop.Order</c>.</param>
/// <param name="Buildable">False when the plan cannot make a value, because a value it must pass has no plan and cannot be null.</param>
/// <param name="ClassName">The name of the plan class, given when the plans of a compilation are merged.</param>
internal sealed record PlanType(
    string Key,
    bool IsValueType,
    bool Buildable,
    EquatableArray<PlanMember> Members,
    string ClassName = "");

/// <summary>The types that one <c>Generate</c> call or <c>[GenerateType]</c> reaches, starting with the type it names.</summary>
internal sealed record PlanSet(string Root, EquatableArray<PlanType> Types);

/// <summary>Every plan of a compilation, in the order of their keys.</summary>
internal sealed record PlanFile(EquatableArray<PlanType> Types);
