using System;
using System.Collections.Generic;

namespace VerificationGlue.Data;

/// <summary>
/// The cases of <see cref="Generate.Pairwise{T}"/>: a set of rows that gives each pair of classes of two members in some
/// row, by the greedy method of Microsoft's PICT. Each row starts from the pair of members with the most pairs of classes
/// not yet given, takes the first such pair of classes, and then gives each other member the class that gives the most
/// new pairs with the members set so far. A tie goes to a class that is not <see cref="ValueClass.Null"/> or
/// <see cref="ValueClass.Empty"/>, then to the class with the most pairs not yet given with the members that have no
/// class yet, then to the member and the class that come first. Nothing is random, so the same
/// members and classes give the same rows.
/// </summary>
/// <remarks>
/// A member below another member, such as <c>Address.City</c> below <c>Address</c> or <c>Lines[0].Quantity</c> below
/// <c>Lines</c>, has no value in a row that makes the member above it null or empty. Such a row gives it no class, and a
/// pair of that class of the member above and a class of the member below is not asked for. A class that no pair asks
/// for, such as <see cref="ValueClass.Empty"/> of a collection whose items are the only other members, gets a row of its own.
/// </remarks>
internal static class PairwiseCover
{
    private const int Unset = -1;
    private const int Absent = -2;

    /// <summary>The rows, each the class of each member that has a value in it, in the order of <paramref name="members"/>.</summary>
    /// <param name="members">The path and the classes of each member, each with two classes or more, in the order of the plan.</param>
    public static List<List<KeyValuePair<string, ValueClass>>> Rows(IReadOnlyList<(string Path, ValueClass[] Classes)> members)
    {
        var count = members.Count;
        var above = new bool[count, count];
        for (var i = 0; i < count; i++)
        {
            for (var j = 0; j < count; j++)
            {
                above[i, j] = i != j && IsAbove(members[i].Path, members[j].Path);
            }
        }

        var open = new bool[count, count][];
        var left = 0;
        for (var i = 0; i < count; i++)
        {
            for (var j = i + 1; j < count; j++)
            {
                var pairs = new bool[members[i].Classes.Length * members[j].Classes.Length];
                for (var a = 0; a < members[i].Classes.Length; a++)
                {
                    for (var b = 0; b < members[j].Classes.Length; b++)
                    {
                        var removes = (above[i, j] && ValueClasses.Removes(members[i].Classes[a])) || (above[j, i] && ValueClasses.Removes(members[j].Classes[b]));
                        pairs[(a * members[j].Classes.Length) + b] = !removes;
                        left += removes ? 0 : 1;
                    }
                }

                open[i, j] = pairs;
            }
        }

        var unused = new bool[count][];
        for (var i = 0; i < count; i++)
        {
            unused[i] = new bool[members[i].Classes.Length];
            Array.Fill(unused[i], true);
        }

        var rows = new List<List<KeyValuePair<string, ValueClass>>>();
        while (true)
        {
            var row = new int[count];
            Array.Fill(row, Unset);
            if (left > 0)
            {
                var (i, j, a, b) = FirstOpenPair(members, open);
                Set(row, i, a, members, above);
                Set(row, j, b, members, above);
            }
            else if (FirstUnused(unused) is { } single)
            {
                Set(row, single.Member, single.Class, members, above);
            }
            else
            {
                return rows;
            }

            Fill(row, members, above, open);
            for (var i = 0; i < count; i++)
            {
                if (row[i] < 0)
                {
                    continue;
                }

                unused[i][row[i]] = false;
                for (var j = i + 1; j < count; j++)
                {
                    if (row[j] >= 0 && open[i, j][(row[i] * members[j].Classes.Length) + row[j]])
                    {
                        open[i, j][(row[i] * members[j].Classes.Length) + row[j]] = false;
                        left--;
                    }
                }
            }

            var made = new List<KeyValuePair<string, ValueClass>>();
            for (var i = 0; i < count; i++)
            {
                if (row[i] >= 0)
                {
                    made.Add(new(members[i].Path, members[i].Classes[row[i]]));
                }
            }

            rows.Add(made);
        }
    }

    /// <summary>True when <paramref name="below"/> is a member of the value at <paramref name="path"/> or of a value below it.</summary>
    internal static bool IsAbove(string path, string below) =>
        path.Length == 0 ? below.Length > 0
        : below.Length > path.Length && below.StartsWith(path, StringComparison.OrdinalIgnoreCase) && below[path.Length] is '.' or '[';

    /// <summary>The pair of members with the most pairs of classes not yet given, and the first such pair of classes.</summary>
    private static (int I, int J, int A, int B) FirstOpenPair(IReadOnlyList<(string Path, ValueClass[] Classes)> members, bool[,][] open)
    {
        var best = (I: -1, J: -1, Open: 0);
        for (var i = 0; i < members.Count; i++)
        {
            for (var j = i + 1; j < members.Count; j++)
            {
                var each = 0;
                foreach (var pair in open[i, j])
                {
                    each += pair ? 1 : 0;
                }

                if (each > best.Open)
                {
                    best = (i, j, each);
                }
            }
        }

        var pairs = open[best.I, best.J];
        var width = members[best.J].Classes.Length;
        var first = Array.IndexOf(pairs, true);
        return (best.I, best.J, first / width, first % width);
    }

    private static (int Member, int Class)? FirstUnused(bool[][] unused)
    {
        for (var i = 0; i < unused.Length; i++)
        {
            var at = Array.IndexOf(unused[i], true);
            if (at >= 0)
            {
                return (i, at);
            }
        }

        return null;
    }

    /// <summary>Gives each member of <paramref name="row"/> that has no class yet the class that gives the most new pairs.</summary>
    private static void Fill(int[] row, IReadOnlyList<(string Path, ValueClass[] Classes)> members, bool[,] above, bool[,][] open)
    {
        while (true)
        {
            var best = (Member: -1, Class: -1, Gain: -1, Removes: true, Later: -1);
            for (var i = 0; i < members.Count; i++)
            {
                if (row[i] != Unset)
                {
                    continue;
                }

                for (var a = 0; a < members[i].Classes.Length; a++)
                {
                    if (!Allowed(row, i, a, members, above))
                    {
                        continue;
                    }

                    var gain = Gain(row, i, a, members, open, set: true);
                    var removes = ValueClasses.Removes(members[i].Classes[a]);
                    var later = Gain(row, i, a, members, open, set: false);
                    if (gain > best.Gain || (gain == best.Gain && ((best.Removes && !removes) || (best.Removes == removes && later > best.Later))))
                    {
                        best = (i, a, gain, removes, later);
                    }
                }
            }

            if (best.Member < 0)
            {
                for (var i = 0; i < row.Length; i++)
                {
                    row[i] = row[i] == Unset ? Absent : row[i];
                }

                return;
            }

            Set(row, best.Member, best.Class, members, above);
        }
    }

    /// <summary>
    /// True when member <paramref name="i"/> can take class <paramref name="a"/> in <paramref name="row"/>: a class that
    /// leaves no value below the member is allowed only while no member below it has a class.
    /// </summary>
    private static bool Allowed(int[] row, int i, int a, IReadOnlyList<(string Path, ValueClass[] Classes)> members, bool[,] above)
    {
        if (!ValueClasses.Removes(members[i].Classes[a]))
        {
            return true;
        }

        for (var j = 0; j < row.Length; j++)
        {
            if (above[i, j] && row[j] >= 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The pairs not yet given of member <paramref name="i"/> at class <paramref name="a"/> with each member of
    /// <paramref name="row"/> that has a class, or with <paramref name="set"/> false, with any class of each member that
    /// has none yet.
    /// </summary>
    private static int Gain(int[] row, int i, int a, IReadOnlyList<(string Path, ValueClass[] Classes)> members, bool[,][] open, bool set)
    {
        var gain = 0;
        for (var j = 0; j < row.Length; j++)
        {
            if (j == i || (set ? row[j] < 0 : row[j] != Unset))
            {
                continue;
            }

            for (var b = 0; b < members[j].Classes.Length; b++)
            {
                if (set && b != row[j])
                {
                    continue;
                }

                var pair = i < j
                    ? open[i, j][(a * members[j].Classes.Length) + b]
                    : open[j, i][(b * members[i].Classes.Length) + a];
                gain += pair ? 1 : 0;
            }
        }

        return gain;
    }

    /// <summary>Gives member <paramref name="i"/> class <paramref name="a"/>, and leaves each member below it with no value when the class leaves none.</summary>
    private static void Set(int[] row, int i, int a, IReadOnlyList<(string Path, ValueClass[] Classes)> members, bool[,] above)
    {
        row[i] = a;
        if (!ValueClasses.Removes(members[i].Classes[a]))
        {
            return;
        }

        for (var j = 0; j < row.Length; j++)
        {
            if (above[i, j])
            {
                row[j] = Absent;
            }
        }
    }
}
