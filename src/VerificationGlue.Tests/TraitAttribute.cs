using System;

namespace VerificationGlue.Tests;

/// <summary>
/// Tags tests with a name and a value, such as <c>[Trait("Category", "Slow")]</c>. A test has the traits
/// of its class and its method. <c>--vg-filter trait:Category=Slow</c> and <c>--filter Category=Slow</c> select
/// it, and the test node carries each trait as a <c>TestMetadataProperty</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class TraitAttribute(string name, string value) : Attribute
{
    /// <summary>The trait's name.</summary>
    public string Name { get; } = name;

    /// <summary>The trait's value.</summary>
    public string Value { get; } = value;
}

/// <summary>
/// Tags tests with a category, such as <c>[Category("Slow")]</c>. It is the trait <c>[Trait("Category", name)]</c>,
/// so <c>--vg-filter trait:Category=Slow</c> and <c>--filter Category=Slow</c> select the test. The categories of
/// the class and the method add up, as traits do.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class CategoryAttribute(string name) : Attribute
{
    /// <summary>The category, which is the value of the trait named <c>Category</c>.</summary>
    public string Name { get; } = name;
}
