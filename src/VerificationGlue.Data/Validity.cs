namespace VerificationGlue.Data;

/// <summary>Whether a generated value passes the rules that the generator read.</summary>
public enum Validity
{
    /// <summary>Every member passes every rule that the generator read.</summary>
    Valid,

    /// <summary>
    /// Exactly one declared rule of one member is broken, and every other member is valid. A recorded draw picks the
    /// rule, so a seed replays it. An inferred rule is broken only when <see cref="Member{T, TValue}.Breaks"/> asks
    /// for <see cref="Rule.Inferred"/>.
    /// </summary>
    Invalid,
}
