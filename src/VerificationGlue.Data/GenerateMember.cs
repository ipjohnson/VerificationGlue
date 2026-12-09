using System;
using System.Collections.Generic;
using System.Threading;

namespace VerificationGlue.Data;

/// <summary>What a generated value fills.</summary>
public enum GenerateMemberKind
{
    /// <summary>The value that a <see cref="Generate"/> call returns or fills, or a value of a type that <see cref="GenerateContext.A{T}"/> asks for.</summary>
    Root,

    /// <summary>A test parameter.</summary>
    Parameter,

    /// <summary>A parameter of the constructor that a plan calls.</summary>
    ConstructorParameter,

    /// <summary>A property.</summary>
    Property,

    /// <summary>A field.</summary>
    Field,

    /// <summary>An item of a collection.</summary>
    Element,
}

/// <summary>
/// The description of one member that a plan fills. The generator writes one static instance for each member of a
/// planned type, so a plan and a generator read the member's name, type and attributes with no reflection.
/// </summary>
public sealed class GenerateMember
{
    private readonly Func<Attribute[]>? _makeAttributes;
    private IReadOnlyList<Attribute>? _attributes;

    /// <summary>A member description.</summary>
    /// <param name="name">The member's name, such as <c>Price</c>.</param>
    /// <param name="type">The member's type.</param>
    /// <param name="kind">What the member is.</param>
    /// <param name="declaringType">The type that declares the member, or null for a root value.</param>
    /// <param name="isNullable">True when the member may hold null.</param>
    /// <param name="isRequired">True when the member is <c>required</c>.</param>
    /// <param name="attributes">Makes the member's attributes. It runs the first time <see cref="Attributes"/> is read.</param>
    public GenerateMember(
        string name,
        Type type,
        GenerateMemberKind kind,
        Type? declaringType = null,
        bool isNullable = false,
        bool isRequired = false,
        Func<Attribute[]>? attributes = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(type);
        Name = name;
        Type = type;
        Kind = kind;
        DeclaringType = declaringType;
        IsNullable = isNullable;
        IsRequired = isRequired;
        _makeAttributes = attributes;
    }

    /// <summary>The member's name, such as <c>Price</c>.</summary>
    public string Name { get; }

    /// <summary>The member's type.</summary>
    public Type Type { get; }

    /// <summary>The type that declares the member, or null for a root value.</summary>
    public Type? DeclaringType { get; }

    /// <summary>What the member is.</summary>
    public GenerateMemberKind Kind { get; }

    /// <summary>True when the member may hold null.</summary>
    public bool IsNullable { get; }

    /// <summary>True when the member is <c>required</c>.</summary>
    public bool IsRequired { get; }

    /// <summary>The member's attributes. They are made the first time this is read.</summary>
    public IReadOnlyList<Attribute> Attributes => Volatile.Read(ref _attributes) ?? MakeAttributes();

    private IReadOnlyList<Attribute> MakeAttributes()
    {
        IReadOnlyList<Attribute> made = _makeAttributes is null ? [] : Array.AsReadOnly(_makeAttributes());
        return Interlocked.CompareExchange(ref _attributes, made, null) ?? made;
    }
}
