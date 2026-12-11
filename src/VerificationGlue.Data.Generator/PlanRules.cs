using System;
using System.Collections.Generic;
using System.Linq;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// The rules that a generated plan lists in <c>GeneratePlan&lt;T&gt;.Rules</c>, and the paths of the plans it joins.
/// <see cref="PlanEmitter"/> writes them and <see cref="ValidityAnalyzer"/> reads them, so both see the same rules at
/// the same paths.
/// </summary>
internal static class PlanRules
{
    /// <summary>The rules of <c>VerificationGlue.Data.Rule</c>, which a plan can break.</summary>
    public static readonly HashSet<string> Names = new(StringComparer.Ordinal)
    {
        "Required", "NotNull", "NotEmpty", "StringLength", "MinLength", "MaxLength", "Length", "Range", "MultipleOf", "EmailAddress",
        "Phone", "Url", "CreditCard", "Base64String", "FileExtensions", "RegularExpression", "AllowedValues", "DeniedValues",
        "EnumDefined", "JsonStringEnum", "Key", "Unique", "Inferred",
    };

    /// <summary>The member of <c>VerificationGlue.Data.Rule</c> that names <paramref name="rule"/>.</summary>
    public static string Name(PlanRule rule) => rule.Inferred ? PlanRule.InferredRule : rule.Rule;

    /// <summary>True when the plan lists <paramref name="rule"/> with a value that breaks it.</summary>
    public static bool Breakable(PlanRule rule) => rule.Break is not null && Names.Contains(Name(rule));

    /// <summary>
    /// The rules of the members of an object plan that a plan can break, each with the member it breaks: those whose
    /// members the plan fills. A type whose generator makes each value has none.
    /// </summary>
    public static IEnumerable<(PlanRule Rule, PlanMember Member)> Own(PlanType type) =>
        Filled(type).Where(each => each.Rule.Break is not null &&
            (each.Rule.Break.Kind != BreakKind.Planned || each.Member.Relation is not null));

    /// <summary>
    /// The rules of the members of an object plan whose members the plan fills, each with its first member, whether a
    /// plan can break it or not. A type whose generator makes each value has none.
    /// </summary>
    public static IEnumerable<(PlanRule Rule, PlanMember Member)> Filled(PlanType type)
    {
        if (type.Kind != PlanKind.Object || type.Generator is not null)
        {
            yield break;
        }

        var members = type.Members.ToDictionary(member => member.Name, StringComparer.Ordinal);
        foreach (var rule in type.Rules)
        {
            if (rule.Members.Count > 0 && rule.Members.All(members.ContainsKey))
            {
                yield return (rule, members[rule.Members[0]]);
            }
        }
    }

    /// <summary>The object plans below the members of <paramref name="type"/> that its <c>Rules</c> joins, each at its path, as <see cref="Reached"/> finds them.</summary>
    public static List<(string Path, PlanType Type)> Below(PlanType type, IReadOnlyDictionary<string, PlanType> types)
    {
        var reached = new List<(string Path, PlanType Type)>();
        if (type.Generator is not null)
        {
            return reached;
        }

        var above = new HashSet<string>(StringComparer.Ordinal) { type.Key };
        foreach (var member in type.Members)
        {
            if (Followed(member, above))
            {
                reached.AddRange(Reached(member.Value, member.PathName, above, types));
            }
        }

        return reached;
    }

    /// <summary>
    /// The object plans that make a value of <paramref name="shape"/> at <paramref name="path"/> and the values below
    /// it, each at its path: a member or the first item of a collection whose value an object plan makes. A back
    /// reference, a member that a generator or another member's value makes, a member that stops a cycle and a type
    /// already on the path are not followed, because the plan may make no value there.
    /// </summary>
    public static List<(string Path, PlanType Type)> Reached(ValueShape shape, string path, HashSet<string> above, IReadOnlyDictionary<string, PlanType> types)
    {
        var reached = new List<(string Path, PlanType Type)>();
        var target = shape.Fill switch
        {
            Fill.Plan => shape.Target,
            Fill.Collection when shape.Collection != CollectionKind.Dictionary && shape.Item is { Fill: Fill.Plan } item => item.Target,
            _ => null,
        };

        if (target is null || above.Contains(target) || above.Count >= 8 ||
            !types.TryGetValue(target, out var type) || type.Kind != PlanKind.Object || type.Generator is not null)
        {
            return reached;
        }

        var at = shape.Fill == Fill.Collection ? path + "[0]" : path;
        reached.Add((at, type));
        var inner = new HashSet<string>(above, StringComparer.Ordinal) { target };
        foreach (var member in type.Members)
        {
            if (Followed(member, inner))
            {
                reached.AddRange(Reached(member.Value, at.Length == 0 ? member.PathName : at + "." + member.PathName, inner, types));
            }
        }

        return reached;
    }

    private static bool Followed(PlanMember member, HashSet<string> above) =>
        !member.BackReference && member.Generator is null && member.Relation is null && !member.Stops.Any(above.Contains);
}
