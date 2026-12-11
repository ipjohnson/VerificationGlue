using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// Merges the plans of every <c>Generate</c> call and <c>[GenerateType]</c> of a compilation into one
/// <see cref="PlanFile"/>.
/// <list type="bullet">
/// <item>A type with a <c>GeneratePlan&lt;T&gt;</c> written in the compilation keeps it. A value of that type asks <c>Plans&lt;T&gt;</c>.</item>
/// <item>A plan that cannot make a value is removed. A needed member of its type, or of a collection of it, then gets <c>default</c> when it is nullable or a value type, and otherwise removes the plan that holds it too. An optional member of its type is left alone. A choice drops the type, and a choice with no type left is removed.</item>
/// <item>Only the plans that the named types reach stay.</item>
/// <item>A member whose value is made from a plan that reaches the type that holds it stops the cycle. An optional <c>init</c> member that is neither nullable nor a collection cannot stop, so it is left alone unless it points back.</item>
/// <item>A member whose type is a class or interface other than the type that holds it, and that reaches that type, points back at the nearest value above it that is an instance of its type.</item>
/// <item>A member or a type with a generator keeps it when its plan was removed, with no value for <c>Default&lt;T&gt;()</c>. A member with a generator does not stop or close a cycle, because the generator makes its value.</item>
/// </list>
/// </summary>
internal static class PlanMerger
{
    public static PlanFile Merge(IEnumerable<PlanSet> sets, IEnumerable<string> handPlanned)
    {
        var hand = new HashSet<string>(handPlanned, StringComparer.Ordinal);
        var roots = new SortedSet<string>(StringComparer.Ordinal);
        var parameters = new SortedDictionary<string, PlanParameter>(StringComparer.Ordinal);
        var types = new Dictionary<string, PlanType>(StringComparer.Ordinal);
        var enums = new SortedDictionary<string, PlanEnum>(StringComparer.Ordinal);
        foreach (var set in sets)
        {
            roots.Add(set.Root);
            foreach (var parameter in set.Parameters)
            {
                parameters[parameter.Key] = parameter;
            }

            foreach (var type in set.Types)
            {
                if (!hand.Contains(type.Key) && !types.ContainsKey(type.Key))
                {
                    types[type.Key] = type;
                }
            }

            foreach (var type in set.Enums)
            {
                enums[type.Key] = type;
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

                var resolved = Resolve(type, types, hand);
                if (resolved != type)
                {
                    types[type.Key] = resolved;
                    changed = true;
                }
            }
        }
        while (changed);

        // A parameter whose value needs a plan that was removed gets no plan, and the runner says so when the test runs.
        var kept = new List<PlanParameter>();
        foreach (var parameter in parameters.Values)
        {
            if (Resolve(parameter.Value, types, hand) is { } value)
            {
                kept.Add(parameter with { Value = value });
            }
        }

        var reached = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var root in roots.Concat(kept.SelectMany(parameter => parameter.Value.Plans())))
        {
            Reach(root, types, reached);
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        var planned = new List<PlanType>();
        var used = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var key in reached)
        {
            var type = types[key];
            var members = new List<PlanMember>();
            foreach (var member in type.Members)
            {
                if (Cycle(type, member, types) is { } closed)
                {
                    members.Add(closed);
                }
            }

            foreach (var shape in members.Select(member => member.Value).Concat(new[] { type.Value }.OfType<ValueShape>()))
            {
                Enums(shape, used);
            }

            planned.Add(type with { Members = members.ToEquatable(), ClassName = Identifier(key, "_Plan", names) });
        }

        var parameterPlans = new List<PlanParameter>();
        foreach (var parameter in kept)
        {
            Enums(parameter.Value, used);
            parameterPlans.Add(parameter with { ClassName = Identifier(ParameterName(parameter.Key), "_Parameter", names) });
        }

        var methods = new HashSet<string>(StringComparer.Ordinal);
        var enumsUsed = used.Select(key => enums[key] with { MethodName = "Enum_" + Identifier(key, "", methods) }).ToEquatable();
        return new PlanFile(planned.ToEquatable(), enumsUsed, parameterPlans.ToEquatable());
    }

    /// <summary>The type with each value it makes from a plan that was removed resolved, as <see cref="PlanMerger"/> says.</summary>
    private static PlanType Resolve(PlanType type, Dictionary<string, PlanType> types, HashSet<string> hand)
    {
        switch (type.Kind)
        {
            case PlanKind.Choice:
                var choices = type.Choices.Where(choice => types.ContainsKey(choice) || hand.Contains(choice)).ToEquatable();
                return choices.Equals(type.Choices) ? type
                    : choices.Count == 0 && type.Generator is { } chooser ? type.WithoutDefault(chooser)
                    : type with { Choices = choices, Buildable = choices.Count > 0 };
            case PlanKind.Value:
                var value = Resolve(type.Value!, types, hand);
                return value == type.Value ? type : type with { Value = value, Buildable = value is not null };
        }

        var members = new List<PlanMember>();
        var buildable = true;
        foreach (var member in type.Members)
        {
            if (Resolve(member.Value, types, hand) is { } shape)
            {
                members.Add(member with { Value = shape });
            }
            else if (member.Generator is { } generator)
            {
                members.Add(member with { Value = new ValueShape(Fill.Default, member.Value.TypeName, member.Value.DeclaredTypeName, member.Value.IsNullable, member.Value.IsValueType), Generator = generator with { HasDefault = false } });
            }
            else if (member.Needed && (member.Value.IsNullable || member.Value.IsValueType))
            {
                members.Add(member with { Value = new ValueShape(Fill.Default, member.Value.TypeName, member.Value.DeclaredTypeName, member.Value.IsNullable, member.Value.IsValueType) });
            }
            else if (member.Needed)
            {
                buildable = false;
            }
        }

        var equatable = members.ToEquatable();
        return buildable && equatable.Equals(type.Members) ? type
            : !buildable && type.Generator is { } own ? type.WithoutDefault(own)
            : type with { Buildable = buildable, Members = equatable };
    }

    /// <summary>The shape with a plan that was removed turned into a plan written by hand, or null when no plan makes it.</summary>
    private static ValueShape? Resolve(ValueShape shape, Dictionary<string, PlanType> types, HashSet<string> hand)
    {
        switch (shape.Fill)
        {
            case Fill.Plan when types.ContainsKey(shape.Target):
                return shape;
            case Fill.Plan when hand.Contains(shape.Target):
                return shape with { Fill = Fill.HandPlan };
            case Fill.Plan:
                return null;
            case Fill.Collection:
                var item = Resolve(shape.Item!, types, hand);
                var key = shape.Key is null ? null : Resolve(shape.Key, types, hand);
                return item is null || (shape.Key is not null && key is null) ? null
                    : item == shape.Item && key == shape.Key ? shape
                    : shape with { Item = item, Key = key };
            default:
                return shape;
        }
    }

    /// <summary>
    /// The member with the cycle it closes marked, or null when it is an optional <c>init</c> member in a cycle that
    /// it cannot stop.
    /// </summary>
    private static PlanMember? Cycle(PlanType type, PlanMember member, Dictionary<string, PlanType> types)
    {
        if (member.Generator is not null)
        {
            return member;
        }

        var cycle = member.Value.Plans().Distinct().Where(target => Reaches(target, type.Key, types)).ToList();
        if (cycle.Count == 0)
        {
            return member;
        }

        var isCollection = member.Value.Fill == Fill.Collection;
        var backReference = member.Value.Fill == Fill.Plan && member.Value.Target != type.Key && !types[member.Value.Target].IsValueType;
        var stops = !member.Needed || member.Value.IsNullable || isCollection;
        if (member.Placement == Placement.Initializer && !member.Needed && !member.Value.IsNullable && !isCollection && !backReference)
        {
            return null;
        }

        return member with { Stops = stops ? cycle.ToEquatable() : EquatableArray<string>.Empty, BackReference = backReference };
    }

    private static void Enums(ValueShape shape, SortedSet<string> used)
    {
        if (shape.Fill == Fill.Enum)
        {
            used.Add(shape.Target);
        }

        foreach (var inner in new[] { shape.Key, shape.Item })
        {
            if (inner is not null)
            {
                Enums(inner, used);
            }
        }
    }

    private static void Reach(string key, Dictionary<string, PlanType> types, SortedSet<string> reached)
    {
        if (!types.TryGetValue(key, out var type) || !reached.Add(key))
        {
            return;
        }

        foreach (var target in type.Plans())
        {
            Reach(target, types, reached);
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

            foreach (var target in type.Plans())
            {
                pending.Push(target);
            }
        }

        return false;
    }

    /// <summary>The key of a parameter without its kind and the parameter types of its method, such as <c>Shop.OrderTests.Ships#order</c>.</summary>
    private static string ParameterName(string key)
    {
        var start = key.IndexOf(':') + 1;
        var open = key.IndexOf('(');
        var hash = key.LastIndexOf('#');
        return open < 0 ? key.Substring(start) : key.Substring(start, open - start) + key.Substring(hash);
    }

    /// <summary>
    /// The key as an identifier with <paramref name="suffix"/>, such as <c>Shop_Order_Plan</c>, made unique with a
    /// number when two keys give the same one.
    /// </summary>
    private static string Identifier(string key, string suffix, HashSet<string> names)
    {
        var text = new StringBuilder();
        foreach (var character in key.Replace("global::", ""))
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

        var baseName = text.ToString().TrimEnd('_') + suffix;
        var unique = baseName;
        for (var number = 2; !names.Add(unique); number++)
        {
            unique = baseName + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return unique;
    }
}
