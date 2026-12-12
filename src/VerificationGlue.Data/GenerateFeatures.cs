using System;

namespace VerificationGlue.Data;

/// <summary>
/// The features that swarm testing can turn off for one generated value. Each value of a <see cref="Generate"/> call
/// or a <c>[Generate]</c> parameter draws the set it turns off with its first draws, so a seed replays it, and every
/// member of the value keeps it. <see cref="GenerateContext.FeaturesOff"/> gives the set.
/// </summary>
[Flags]
public enum GenerateFeatures
{
    /// <summary>No feature is off.</summary>
    None = 0,

    /// <summary>A nullable value is never null.</summary>
    Nulls = 1,

    /// <summary>
    /// A collection has the fewest items that the plan draws for it, which is none for a collection that may be empty
    /// and one for most others. The plan does not go below its own fewest, because a rule that the generator cannot
    /// read, such as a validator's <c>Must</c>, may ask for an item.
    /// </summary>
    Items = 2,

    /// <summary>A draw does not lean toward the edges of its range.</summary>
    Edges = 4,

    /// <summary>A number whose range holds 0 is drawn from 0 up.</summary>
    Negatives = 8,

    /// <summary>A string of the <see cref="Profiles.Hostile"/> profile holds only ASCII characters.</summary>
    NonAscii = 16,
}
