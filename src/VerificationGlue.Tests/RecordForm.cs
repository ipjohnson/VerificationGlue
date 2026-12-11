using System.Collections.Generic;

namespace VerificationGlue.Tests;

/// <summary>The size limits of one form of the failure record, from "Size limits" in docs/design/failure-record.md.</summary>
internal sealed record RecordLimits(
    ValueWriteLimits Values,
    int Checks,
    int Tracked,
    int Fields,
    int Mocks,
    int Members,
    int Calls,
    int Frames,
    int History,
    int Exchanges,
    int BodyCharacters,
    int Generated)
{
    /// <summary>The limits of the record the console shows.</summary>
    public static RecordLimits Console { get; } = new(ValueWriteLimits.Console, 5, 5, 20, 5, 3, 4, 8, 10, 3, 200, 5);

    /// <summary>The limits of the record in the JSON file.</summary>
    public static RecordLimits File { get; } = new(ValueWriteLimits.File, int.MaxValue, 50, 200, int.MaxValue, 100, 100, 50, 100, 20, 4_000, 50);

    /// <summary>The lines of the whole console record.</summary>
    public const int ConsoleLines = 120;

    /// <summary>The bytes of one record in the JSON file.</summary>
    public const int FileBytes = 1_048_576;
}

/// <summary>
/// One form of the record of one attempt while the runner reads it: its limits, its values, its sections in
/// order, and the count of the entries each section left out.
/// </summary>
internal sealed class RecordForm(RecordLimits limits)
{
    public RecordLimits Limits { get; } = limits;

    public RecordValues Values { get; } = new(limits.Values);

    /// <summary>The sections read so far, by their JSON name, in the order of the record.</summary>
    public List<KeyValuePair<string, RecordNode>> Sections { get; } = [];

    /// <summary>The entries left out of each section, at any level, by the section's JSON name.</summary>
    public List<KeyValuePair<string, long>> Cut { get; } = [];

    /// <summary>True when a limit cut a value that is not a value of the writers, such as a body.</summary>
    public bool TextCut { get; set; }

    public void Add(string name, RecordNode section) => Sections.Add(new KeyValuePair<string, RecordNode>(name, section));

    /// <summary>Counts <paramref name="count"/> entries left out of the section <paramref name="name"/>.</summary>
    public void LeftOut(string name, long count)
    {
        var index = Cut.FindIndex(entry => entry.Key == name);
        if (index < 0)
        {
            Cut.Add(new KeyValuePair<string, long>(name, count));
        }
        else
        {
            Cut[index] = new KeyValuePair<string, long>(name, Cut[index].Value + count);
        }
    }

    /// <summary>The <c>cut</c> object of the record: the counts by section, then <c>"values": true</c> when a limit cut a value.</summary>
    public RecordNode CutNode()
    {
        var node = RecordNode.Object();
        foreach (var (name, count) in Cut)
        {
            node.Add(name, count);
        }

        return node.AddFlag("values", Values.Cut || TextCut);
    }
}
