namespace DataEngine;

/// <summary>
/// The property each Native AOT app searches. A list of up to 8 numbers from 0 to 999 fails when two of its
/// numbers are equal and at least 10. The smallest failing list is <c>[10, 10]</c>.
/// </summary>
public static class Lists
{
    public static List<int> Build(Func<ulong, ulong> draw)
    {
        var list = new List<int>();
        while (list.Count < 8 && draw(3) != 0)
        {
            list.Add((int)draw(999));
        }

        return list;
    }

    public static bool Fails(List<int> list) =>
        list.Where(value => value >= 10).GroupBy(value => value).Any(group => group.Count() > 1);

    public static string Show(List<int> list) => "[" + string.Join(", ", list) + "]";
}
