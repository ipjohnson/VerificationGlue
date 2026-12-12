using System.Collections.Generic;

namespace VerificationGlue.Data;

/// <summary>
/// The parents that the values of one <see cref="Generate.Many{T}"/> call share: the value of each member of a class
/// type with a plan, such as <c>Order.Customer</c>, keyed by the member's path. A value sees only the parents made
/// before it began, so a replay of the value sees the same ones.
/// </summary>
internal sealed class ParentPool
{
    private readonly List<(string Path, object Value)> _entries = [];

    /// <summary>How many parents the pool holds.</summary>
    public int Count
    {
        get
        {
            lock (_entries)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>
    /// The value of the member of <paramref name="context"/>. With <c>k</c> parents of its path among the first
    /// <paramref name="limit"/>, a draw from 0 to <c>k</c> picks one of them, and <c>k</c> makes a new one from
    /// <paramref name="plan"/>, which the pool keeps. A draw of 0 picks the first parent, so a reduced set of values
    /// shares one. With none, the plan makes a new one and nothing is drawn.
    /// </summary>
    public T Draw<T>(GenerateContext context, GeneratePlan<T> plan, int limit)
    {
        var made = new List<T>();
        lock (_entries)
        {
            for (var i = 0; i < limit; i++)
            {
                if (_entries[i].Path == context.Path && _entries[i].Value is T parent)
                {
                    made.Add(parent);
                }
            }
        }

        if (made.Count > 0)
        {
            var pick = context.Source.Int(0, made.Count);
            if (pick < made.Count)
            {
                return made[pick];
            }
        }

        var value = plan.Create(context);
        if (value is not null && context.Log is not { Replaying: true })
        {
            lock (_entries)
            {
                _entries.Add((context.Path, value));
            }
        }

        return value;
    }
}
