using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Data.Generator;

/// <summary>A diagnostic of a <c>Generate</c> call or <c>[GenerateType]</c>, without its location.</summary>
internal sealed record PlanCheck(DiagnosticDescriptor Descriptor, object[] Arguments);

/// <summary>
/// Reads the type that a <c>Generate</c> call or <c>[GenerateType]</c> names and merges its plans as
/// <see cref="PlanGenerator"/> does, then finds the diagnostics of the call.
/// <list type="bullet">
/// <item>When the type gets no plan, each value its plan must pass and no plan makes: a type with no accessible constructor (VGD0003), or a type that no plan, generator or pattern makes (VGD0004 as an error).</item>
/// <item>When it gets a plan, each member of the types the plan reaches that the plan leaves as the constructor set it or passes <c>default</c> for, because no plan makes its value (VGD0004 as a warning).</item>
/// <item>A cycle of members that each must have a value and are neither nullable nor collections, so the cycle never stops (VGD0005). A generator makes the value of its member or type, so the cycle can stop there.</item>
/// <item>Each regular expression of a member of the types the plan reaches that the generator cannot draw (VGD0006).</item>
/// <item>Each value of the types the plan reaches that two providers match at the same rank (VGD0011).</item>
/// </list>
/// A path names the member from the named type down, such as <c>customer.Address.City</c>. <c>[]</c> marks an item of a collection.
/// </summary>
internal sealed class PlanChecks
{
    private const string NoType = ", because no type that a plan can make implements it or derives from it";

    private readonly string _root;
    private readonly ISet<string> _handPlanned;
    private readonly Dictionary<string, PlanType> _read;
    private readonly Dictionary<string, PlanType> _planned;
    private readonly List<PlanCheck> _checks = [];

    private PlanChecks(string root, PlanSet set, PlanFile file, ISet<string> handPlanned)
    {
        _root = Display(root);
        _handPlanned = handPlanned;
        _read = set.Types.ToDictionary(type => type.Key, StringComparer.Ordinal);
        _planned = file.Types.ToDictionary(type => type.Key, StringComparer.Ordinal);
    }

    /// <summary>The diagnostics of a call for <paramref name="type"/>, given the keys of the plans written by hand in the compilation.</summary>
    public static ImmutableArray<PlanCheck> Check(ITypeSymbol type, Compilation compilation, ISet<string> handPlanned)
    {
        var key = TypeNames.Name(type);
        if (handPlanned.Contains(key))
        {
            return ImmutableArray<PlanCheck>.Empty;
        }

        if (PlanReader.Read(type, compilation) is not { } set)
        {
            return [new PlanCheck(Diagnostics.NotCoveredNeeded, [Display(key), "", "", Display(key)])];
        }

        var checks = new PlanChecks(key, set, PlanMerger.Merge([set], handPlanned), handPlanned);
        if (checks._planned.ContainsKey(key))
        {
            var paths = checks.Reach(key);
            checks.Gaps(paths);
            checks.Cycle(paths.Keys);
            checks.Ties(paths);
        }
        else
        {
            checks.Explain(key, "", new HashSet<string>(StringComparer.Ordinal));
        }

        return [.. checks._checks];
    }

    /// <summary>Each value that the plan of <paramref name="key"/> must pass and no plan makes, which keeps the named type from getting a plan.</summary>
    private void Explain(string key, string path, HashSet<string> seen)
    {
        if (!seen.Add(key) || !_read.TryGetValue(key, out var type))
        {
            return;
        }

        switch (type.Kind)
        {
            case PlanKind.Object when !type.HasConstructor:
                _checks.Add(new PlanCheck(Diagnostics.NoConstructor, [Display(key), MustPass(path), _root]));
                break;
            case PlanKind.Object:
                foreach (var gap in type.Gaps.Where(gap => gap.Needed && !gap.GetsDefault))
                {
                    _checks.Add(new PlanCheck(Diagnostics.NotCoveredNeeded, [Display(gap.TypeName), gap.Reason, MustPass(Join(path, gap.Name)), _root]));
                }

                foreach (var member in type.Members.Where(member => member.Needed && member.Generator is null && !member.Value.IsNullable && !member.Value.IsValueType))
                {
                    foreach (var target in Failed(member.Value))
                    {
                        Explain(target, Join(path, Segment(member)), seen);
                    }
                }

                break;
            case PlanKind.Choice when type.Choices.Count == 0:
                _checks.Add(new PlanCheck(Diagnostics.NotCoveredNeeded, [Display(key), NoType, MustPass(path), _root]));
                break;
            case PlanKind.Choice:
                foreach (var choice in type.Choices)
                {
                    Explain(choice, path, seen);
                }

                break;
            case PlanKind.Value:
                foreach (var target in Failed(type.Value!))
                {
                    Explain(target, Join(path, "[]"), seen);
                }

                break;
        }
    }

    /// <summary>The first path to each planned type that the named type reaches, in the order a plan makes its members.</summary>
    private Dictionary<string, string> Reach(string root)
    {
        var paths = new Dictionary<string, string>(StringComparer.Ordinal) { [root] = "" };
        var order = new List<string> { root };
        var pending = new Queue<string>(order);
        while (pending.Count > 0)
        {
            var key = pending.Dequeue();
            var type = _planned[key];
            var next = type.Members.SelectMany(member => member.Value.Plans().Select(target => (Target: target, Path: Join(paths[key], Segment(member)))))
                .Concat(type.Choices.Select(choice => (Target: choice, Path: paths[key])))
                .Concat((type.Value?.Plans() ?? Enumerable.Empty<string>()).Select(target => (Target: target, Path: Join(paths[key], "[]"))));
            foreach (var (target, path) in next)
            {
                if (_planned.ContainsKey(target) && !paths.ContainsKey(target))
                {
                    paths[target] = path;
                    order.Add(target);
                    pending.Enqueue(target);
                }
            }
        }

        return order.ToDictionary(key => key, key => paths[key], StringComparer.Ordinal);
    }

    /// <summary>Each member of a reached type that the plan leaves as the constructor set it or passes <c>default</c> for.</summary>
    private void Gaps(Dictionary<string, string> paths)
    {
        foreach (var pair in paths)
        {
            var type = _read[pair.Key];
            if (_planned[pair.Key].Generator is { HasDefault: false })
            {
                continue;
            }

            foreach (var gap in type.Gaps)
            {
                Warn(gap.TypeName, gap.Reason, Join(pair.Value, gap.Name), gap.GetsDefault);
            }

            foreach (var gap in type.PatternGaps)
            {
                _checks.Add(new PlanCheck(Diagnostics.PatternNotDrawn, [gap.Pattern, Join(pair.Value, gap.Name), gap.Reason, _root]));
            }

            foreach (var member in type.Members.Where(member => member.Generator is null))
            {
                if (Failed(member.Value).FirstOrDefault() is { } target)
                {
                    Warn(target, Why(target), Join(pair.Value, member.Name), member.Needed);
                }
            }
        }
    }

    /// <summary>Each value of a reached type, an item or a key of a dictionary included, that two providers match at the same rank.</summary>
    private void Ties(Dictionary<string, string> paths)
    {
        void Check(ValueShape shape, string path)
        {
            if (shape.Tie.Length > 0)
            {
                _checks.Add(new PlanCheck(Diagnostics.ProvidersTie, [shape.Tie, path.Length == 0 ? $"'{_root}'" : $"'{path}' of '{_root}'"]));
            }

            if (shape.Item is { } item)
            {
                Check(item, Join(path, "[]"));
            }

            if (shape.Key is { } key)
            {
                Check(key, Join(path, "[].Key"));
            }
        }

        foreach (var pair in paths)
        {
            var type = _planned[pair.Key];
            foreach (var member in type.Members)
            {
                Check(member.Value, Join(pair.Value, member.Name));
            }

            if (type.Value is { } value)
            {
                Check(value, pair.Value);
            }
        }
    }

    private void Warn(string typeName, string reason, string path, bool getsDefault) =>
        _checks.Add(new PlanCheck(Diagnostics.NotCovered, [
            Display(typeName),
            reason,
            _root,
            getsDefault ? $"passes default for '{path}'" : $"leaves '{path}' as the constructor set it",
        ]));

    /// <summary>
    /// The first cycle of the reached types whose every member must have a value and has no way to stop: a needed
    /// member that is neither nullable nor a collection, or the pick of a choice.
    /// </summary>
    private void Cycle(IEnumerable<string> reached)
    {
        var state = new Dictionary<string, bool>(StringComparer.Ordinal);
        var stack = new List<(string Key, string Label)>();

        string? Visit(string key)
        {
            state[key] = true;
            foreach (var (target, label) in Edges(_planned[key]))
            {
                stack.Add((key, label));
                if (state.TryGetValue(target, out var open) && open)
                {
                    var start = stack.FindIndex(edge => edge.Key == target);
                    return string.Join(" -> ", stack.Skip(start).Select(edge => edge.Label).Concat(new[] { Display(target) }));
                }

                if (!state.ContainsKey(target) && Visit(target) is { } found)
                {
                    return found;
                }

                stack.RemoveAt(stack.Count - 1);
            }

            state[key] = false;
            return null;
        }

        foreach (var key in reached)
        {
            if (!state.ContainsKey(key) && Visit(key) is { } cycle)
            {
                _checks.Add(new PlanCheck(Diagnostics.OpenCycle, [_root, cycle]));
                return;
            }
        }
    }

    private IEnumerable<(string Target, string Label)> Edges(PlanType type) =>
        type.Generator is not null ? []
        : type.Kind == PlanKind.Choice
            ? type.Choices.Where(_planned.ContainsKey).Select(choice => (choice, Display(type.Key)))
            : type.Members
                .Where(member => member.Value.Fill == Fill.Plan && member.Stops.Count == 0 && member.Generator is null && _planned.ContainsKey(member.Value.Target))
                .Select(member => (member.Value.Target, Display(type.Key) + "." + member.Name));

    /// <summary>The keys of the plans a value is made from that were removed and are not written by hand.</summary>
    private IEnumerable<string> Failed(ValueShape value) =>
        value.Plans().Distinct().Where(key => !_planned.ContainsKey(key) && !_handPlanned.Contains(key));

    /// <summary>Why the plan of <paramref name="key"/> was removed, as a clause that starts with ", because".</summary>
    private string Why(string key) =>
        !_read.TryGetValue(key, out var type) ? ""
        : type.Kind == PlanKind.Choice ? NoType
        : !type.HasConstructor ? ", because it has no constructor that this assembly can call"
        : ", because a value that its plan must pass has no plan";

    private string MustPass(string path) =>
        path.Length == 0 ? "" : $", and the plan of '{_root}' must pass one at '{path}'";

    private static string Segment(PlanMember member) =>
        member.Value.Fill == Fill.Collection ? member.Name + "[]" : member.Name;

    private static string Join(string path, string segment) =>
        path.Length == 0 ? segment : segment.StartsWith("[", StringComparison.Ordinal) ? path + segment : path + "." + segment;

    private static string Display(string key) => key.Replace("global::", "");
}
