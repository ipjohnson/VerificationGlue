namespace VerificationGlue.Data;

/// <summary>
/// A class of the values of one member, which a case of <see cref="Generate.Pairwise{T}"/> gives the member. The
/// classes of a member are the edges that <see cref="Profiles.Boundary"/> draws for it, and <see cref="Typical"/>.
/// </summary>
public enum ValueClass
{
    /// <summary>A value inside the range, length or count, away from its edges, and not null.</summary>
    Typical,

    /// <summary>An empty text or collection, for a member whose rules allow it.</summary>
    Empty,

    /// <summary>
    /// The lowest value of a range, or the shortest text or the fewest items when a rule asks for at least one
    /// character or item.
    /// </summary>
    Minimum,

    /// <summary>The highest value of a range, or the longest text or the most items that a rule allows.</summary>
    Maximum,

    /// <summary>Null, for a nullable member.</summary>
    Null,
}

/// <summary>Sets of <see cref="ValueClass"/>, one bit for each class.</summary>
internal static class ValueClasses
{
    public const int Typical = 1 << (int)ValueClass.Typical;
    public const int Empty = 1 << (int)ValueClass.Empty;
    public const int Minimum = 1 << (int)ValueClass.Minimum;
    public const int Maximum = 1 << (int)ValueClass.Maximum;
    public const int Null = 1 << (int)ValueClass.Null;

    /// <summary>The classes of a set in the order of <see cref="ValueClass"/>.</summary>
    public static ValueClass[] Of(int set)
    {
        var classes = new System.Collections.Generic.List<ValueClass>(5);
        for (var each = ValueClass.Typical; each <= ValueClass.Null; each++)
        {
            if ((set & (1 << (int)each)) != 0)
            {
                classes.Add(each);
            }
        }

        return [.. classes];
    }

    /// <summary>True for a class that leaves no value below the member: a null value or an empty collection.</summary>
    public static bool Removes(ValueClass value) => value is ValueClass.Null or ValueClass.Empty;
}
