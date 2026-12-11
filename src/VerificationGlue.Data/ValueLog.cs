using System.Collections.Generic;

namespace VerificationGlue.Data;

/// <summary>
/// What a value that a listener receives depends on beyond its draws, so that <see cref="GeneratedValue.Replay"/>
/// makes it again: the answer of each check that a unique member's value is new in the scope, and how many shared
/// values the scope held when the value began. A log made for a replay gives back those answers in order, and lists
/// the members that a rule of the plan filled.
/// </summary>
internal sealed class ValueLog
{
    private readonly IReadOnlyList<bool>? _replayed;
    private List<bool>? _kept;
    private int _next;

    public ValueLog(int sharedLimit)
    {
        SharedLimit = sharedLimit;
    }

    private ValueLog(ValueLog recorded)
    {
        SharedLimit = recorded.SharedLimit;
        _replayed = recorded._kept ?? [];
        Members = [];
    }

    /// <summary>How many of the scope's shared values the value can use: those the scope held when the value began.</summary>
    public int SharedLimit { get; }

    /// <summary>True for the log of a replay, which reads the scope's answers from the recorded log and changes no state of the scope.</summary>
    public bool Replaying => _replayed is not null;

    /// <summary>In a replay, each member that a rule of the plan filled, in the order the plan filled them.</summary>
    public List<ReplayedMember>? Members { get; }

    /// <summary>A log that replays the answers of this one.</summary>
    public ValueLog ForReplay() => new(this);

    /// <summary>
    /// Whether <paramref name="value"/> is new for <paramref name="member"/>: the scope's answer, which the log keeps,
    /// or in a replay the answer that the recorded log kept at the same place.
    /// </summary>
    public bool Keep(GenerateScope scope, GenerateMember member, object value)
    {
        if (_replayed is { } replayed)
        {
            return _next >= replayed.Count || replayed[_next++];
        }

        var kept = scope.Keep(member, value);
        (_kept ??= []).Add(kept);
        return kept;
    }
}
