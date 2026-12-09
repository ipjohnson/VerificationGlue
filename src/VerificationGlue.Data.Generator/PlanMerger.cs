using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Merges the plans of every <c>Generate</c> call and <c>[GenerateType]</c> of a compilation into one
/// <see cref="PlanFile"/>.
/// <list type="bullet">
/// <item>A type with a <c>GeneratePlan&lt;T&gt;</c> written in the compilation keeps it. A member of that type asks <c>Plans&lt;T&gt;</c>.</item>
/// <item>A plan that cannot make a value is removed. A needed member of its type then gets <c>default</c> when it is nullable or a value type, and otherwise removes the plan that holds it too. An optional member of its type is left alone.</item>
/// <item>Only the plans that the named types reach stay.</item>
/// <item>A member whose type reaches the type that holds it stops the cycle. An optional <c>init</c> member that is not nullable cannot stop, so it is left alone.</item>
/// </list>
/// </summary>
internal static class PlanMerger
{
    public static PlanFile Merge(IEnumerable<PlanSet> sets, IEnumerable<string> handPlanned)
    {
        var hand = new HashSet<string>(handPlanned, StringComparer.Ordinal);
        var roots = new SortedSet<string>(StringComparer.Ordinal);
        var types = new Dictionary<string, PlanType>(StringComparer.Ordinal);
        foreach (var set in sets)
        {
            roots.Add(set.Root);
            foreach (var type in set.Types)
            {
                if (!hand.Contains(type.Key) && !types.ContainsKey(type.Key))
                {
                    types[type.Key] = type;
                }
            }
        }

        bool changed;
        do
        {
            changed = false;
            foreach (var type in types.Values.ToList())
            {
                if (!type.Buildable)
                {
                    types.Remove(type.Key);
                    changed = true;
                    continue;
                }

                var members = new List<PlanMember>();
                var buildable = true;
                foreach (var member in type.Members)
                {
                    if (member.Fill != Fill.Plan || types.ContainsKey(member.Target))
                    {
                        members.Add(member);
                    }
                    else if (hand.Contains(member.Target))
                    {
                        members.Add(member with { Fill = Fill.HandPlan });
                    }
                    else if (member.Needed && (member.IsNullable || member.IsValueType))
                    {
                        members.Add(member with { Fill = Fill.Default, Target = "" });
                    }
                    else if (member.Needed)
                    {
                        buildable = false;
                    }
                }

                if (!buildable || members.Count != type.Members.Count || !members.SequenceEqual(type.Members))
                {
                    types[type.Key] = type with { Buildable = buildable, Members = members.ToEquatable() };
                    changed = true;
                }
            }
        }
        while (changed);

        var reached = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var root in roots)
        {
            Reach(root, types, reached);
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        var planned = new List<PlanType>();
        foreach (var key in reached)
        {
            var type = types[key];
            var members = new List<PlanMember>();
            foreach (var member in type.Members)
            {
                if (member.Fill != Fill.Plan || !Reaches(member.Target, type.Key, types))
                {
                    members.Add(member);
                }
                else if (member.Placement == Placement.Initializer && !member.Needed && !member.IsNullable)
                {
                    continue;
                }
                else
                {
                    members.Add(member with { StopsCycle = !member.Needed || member.IsNullable });
                }
            }

            planned.Add(type with { Members = members.ToEquatable(), ClassName = ClassName(type.Key, names) });
        }

        return new PlanFile(planned.ToEquatable());
    }

    private static void Reach(string key, Dictionary<string, PlanType> types, SortedSet<string> reached)
    {
        if (!types.TryGetValue(key, out var type) || !reached.Add(key))
        {
            return;
        }

        foreach (var member in type.Members)
        {
            if (member.Fill == Fill.Plan)
            {
                Reach(member.Target, types, reached);
            }
        }
    }

    /// <summary>True when the plan of <paramref name="from"/> reaches the plan of <paramref name="to"/>, or is it.</summary>
    private static bool Reaches(string from, string to, Dictionary<string, PlanType> types)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>();
        pending.Push(from);
        while (pending.Count > 0)
        {
            var key = pending.Pop();
            if (key == to)
            {
                return true;
            }

            if (!seen.Add(key) || !types.TryGetValue(key, out var type))
            {
                continue;
            }

            foreach (var member in type.Members)
            {
                if (member.Fill == Fill.Plan)
                {
                    pending.Push(member.Target);
                }
            }
        }

        return false;
    }

    /// <summary>The key as an identifier, such as <c>Shop_Order_Plan</c>, made unique with a number when two keys give the same one.</summary>
    private static string ClassName(string key, HashSet<string> names)
    {
        var text = new StringBuilder();
        var name = key.StartsWith("global::", StringComparison.Ordinal) ? key.Substring("global::".Length) : key;
        foreach (var character in name)
        {
            if (char.IsLetterOrDigit(character) || character == '_')
            {
                text.Append(character);
            }
            else if (text.Length > 0 && text[text.Length - 1] != '_')
            {
                text.Append('_');
            }
        }

        var baseName = text.ToString().TrimEnd('_') + "_Plan";
        var unique = baseName;
        for (var number = 2; !names.Add(unique); number++)
        {
            unique = baseName + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return unique;
    }
}
