using System;
using System.Collections.Generic;
using System.Linq;

namespace VerificationGlue.Data;

/// <summary>
/// Picks the one rule that a <see cref="Validity.Invalid"/> value breaks. The rules that the call may break are fixed
/// before the value begins, and the value's first draw after the features that swarm testing turns off picks one, so a
/// replay of its choice sequence breaks the same rule.
/// </summary>
internal static class Breaking
{
    /// <summary>
    /// The rules of <paramref name="rules"/> that the call may break, each with the entry that breaks it. The marks of
    /// <c>Invalid()</c> and <c>Breaks(rule)</c> in <paramref name="table"/> choose them and are taken out of it. With no
    /// mark, they are the declared rules that no override of the call covers.
    /// </summary>
    /// <param name="rules">The rules of the plan.</param>
    /// <param name="table">The overrides of the call.</param>
    /// <param name="scope">The scope of the value, whose kept values break a key or a unique index.</param>
    /// <param name="call">The call and where it is, for a message.</param>
    /// <param name="type">The type of the value, for a message.</param>
    /// <exception cref="InvalidOperationException">No rule can be broken.</exception>
    public static List<(GenerateRule Rule, Override Entry)> Candidates(IReadOnlyList<GenerateRule> rules, OverrideTable table, GenerateScope scope, string call, Type type)
    {
        var candidates = new List<(GenerateRule Rule, Override Entry)>();
        var marks = table.Marks();
        foreach (var (path, _) in marks)
        {
            table.Set(path, null);
        }

        foreach (var (path, mark) in marks)
        {
            var shape = GenerateRule.Shape(path);
            var member = rules.Where(rule => string.Equals(GenerateRule.Shape(rule.Path), shape, StringComparison.OrdinalIgnoreCase)).ToList();
            var asked = member.Where(rule => mark.Rule is { } wanted ? rule.Rule == wanted : !rule.IsInferred).ToList();
            var found = 0;
            foreach (var rule in asked)
            {
                var at = rule.At(path);
                if (at.Entry(scope) is { } entry)
                {
                    candidates.Add((at, entry));
                    found++;
                }
            }

            if (found == 0)
            {
                throw MarkMissed(call, path, mark, member, asked.Count > 0);
            }
        }

        if (marks.Count > 0)
        {
            return candidates;
        }

        var covered = table.Entries().ToList();
        foreach (var rule in rules.Where(rule => !rule.IsInferred))
        {
            if (!covered.Any(entry => Covers(entry.Path, entry.Entry, rule.Path)) && rule.Entry(scope) is { } entry)
            {
                candidates.Add((rule, entry));
            }
        }

        if (candidates.Count == 0)
        {
            throw NothingToBreak(call, type, rules, covered.Count > 0);
        }

        return candidates;
    }

    /// <summary>
    /// Picks one of <paramref name="candidates"/> with the first draw of the plan from <paramref name="root"/>'s source,
    /// when there is more than one, and puts its entry in <paramref name="table"/>, with the members beside it that the rule reads.
    /// </summary>
    public static void Break(GenerateContext root, List<(GenerateRule Rule, Override Entry)> candidates, OverrideTable table)
    {
        var (rule, entry) = candidates.Count == 1 ? candidates[0] : candidates[root.Source.Int(0, candidates.Count - 1)];
        if (rule.IsInferred)
        {
            // An inferred rule is broken past another member's value, and no value is past an edge of the type.
            root.TurnOff(GenerateFeatures.Edges);
        }

        foreach (var keep in rule.Keeps())
        {
            if (table.Find(keep) is null)
            {
                table.Set(keep, new KeepOverride());
            }
        }

        table.Set(rule.Path, entry);
        root.Refind();
    }

    /// <summary>True when the override of <paramref name="overridden"/> sets the value at <paramref name="path"/> or above it, or its count.</summary>
    private static bool Covers(string overridden, Override entry, string path)
    {
        if (string.Equals(overridden, path, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return entry is ValueOverride && path.Length > overridden.Length &&
            path.StartsWith(overridden, StringComparison.OrdinalIgnoreCase) && path[overridden.Length] is '.' or '[';
    }

    private static InvalidOperationException MarkMissed(string call, string path, BreakMark mark, List<GenerateRule> member, bool waitsForValue)
    {
        var asked = mark.Rule is { } rule ? $"Breaks(Rule.{rule})" : "Invalid()";
        var breakable = member.Where(each => !each.IsInferred).Select(each => each.From).Distinct().ToList();
        var inferred = member.Any(each => each.IsInferred);
        var what = mark.Rule switch
        {
            Rule.Inferred => "inferred rule",
            { } wanted => $"{wanted} rule",
            null => "declared rule",
        };

        var reason = waitsForValue
            ? " Its rule is broken by a copy of a value of the member made before in the scope, and the scope made none. Make one first."
            : breakable.Count > 0 ? $" The rules of '{path}' that the generator can break are {string.Join(", ", breakable)}."
            : inferred ? $" '{path}' has only inferred rules, which Breaks(Rule.Inferred) breaks."
            : $" '{path}' has no rule that the generator can break. A nullable annotation alone is not a rule. Add a validation attribute or a validator rule to the member.";
        return new InvalidOperationException($"{call} asks {asked} of '{path}', and the plan has no {what} at that path that it can break.{reason}");
    }

    private static InvalidOperationException NothingToBreak(string call, Type type, IReadOnlyList<GenerateRule> rules, bool overridden)
    {
        var name = TypeNames.CSharp(type);
        var reason = rules.Any(rule => !rule.IsInferred) && overridden
            ? " Each rule it can break is at or below a path that an override of the call sets."
            : rules.Any(rule => rule.Rule is Rule.Key or Rule.Unique)
            ? " A key or a unique index is broken by a copy of a value made before in the scope, and the scope made none."
            : rules.Count > 0
            ? " Its rules are inferred, and Where(...).Breaks(Rule.Inferred) breaks one of them."
            : " A nullable annotation alone is not a rule. Add a validation attribute or a validator to a member, or remove Validity.Invalid.";
        return new InvalidOperationException(
            $"{call} asks for an invalid {name}, and {name} and the types its plan reaches have no declared rule that the generator can break.{reason}");
    }
}
