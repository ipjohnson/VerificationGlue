using System.Collections.Generic;

namespace $Namespace$;

public sealed class Order(int id, string name, IReadOnlyList<int> lines)
{
    public int Id { get; } = id;

    public string Name { get; } = name;

    public IReadOnlyList<int> Lines { get; } = lines;
}
