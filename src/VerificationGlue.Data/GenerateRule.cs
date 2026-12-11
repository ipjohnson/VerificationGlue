using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace VerificationGlue.Data;

/// <summary>
/// A rule of a member that a plan can break, with the path of the member from the value the plan makes. The generator
/// writes one for each rule of <see cref="GeneratePlan{T}.Rules"/>, and <see cref="Validity.Invalid"/> breaks one of them.
/// </summary>
public sealed class GenerateRule
{
    private readonly Func<GenerateScope, GenerateRule, Override?> _entry;
    private static readonly Regex s_indexes = new(@"\[\d+\]", RegexOptions.CultureInvariant);

    private readonly string[] _keeps;

    private GenerateRule(string path, Rule rule, string from, string text, bool isInferred, string[] keeps, Func<GenerateScope, GenerateRule, Override?> entry)
    {
        Path = path;
        Rule = rule;
        From = from;
        Text = text;
        IsInferred = isInferred;
        _keeps = keeps;
        _entry = entry;
    }

    /// <summary>
    /// The path of the member from the value that the plan makes, such as <c>Customer.Email</c> or
    /// <c>Lines[0].Quantity</c>, with index 0 for an item of a collection. It is empty for a <c>[Generate]</c> parameter's own rule.
    /// </summary>
    public string Path { get; }

    /// <summary>The rule, such as <see cref="Data.Rule.EmailAddress"/>.</summary>
    public Rule Rule { get; }

    /// <summary>What gives the rule, such as <c>[EmailAddress]</c> or <c>OrderValidator.MaximumLength</c>.</summary>
    public string From { get; }

    /// <summary>The rule as the table above the plan writes it, such as <c>Quantity is 1 to 100</c>.</summary>
    public string Text { get; }

    /// <summary>True for a rule that the generator inferred from the shape of a type or the path from the root.</summary>
    public bool IsInferred { get; }

    /// <summary>The rule as a message names it, such as <c>[Range] (Quantity is 1 to 100)</c>.</summary>
    internal string Display => $"{From} ({Text})";

    /// <summary>
    /// A rule that a value of <typeparamref name="TValue"/> breaks: <paramref name="invalid"/> makes it in the member's
    /// context, drawing from <see cref="GenerateContext.Source"/>. Generated code calls it.
    /// </summary>
    /// <param name="path">The member's name, or empty for a <c>[Generate]</c> parameter's own rule.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="from">What gives the rule, such as <c>[Range]</c>.</param>
    /// <param name="text">The rule as the table above the plan writes it.</param>
    /// <param name="isInferred">True for a rule that the generator inferred.</param>
    /// <param name="invalid">Makes a value that breaks the rule and keeps the member's other rules where it can.</param>
    public static GenerateRule Value<TValue>(string path, Rule rule, string from, string text, bool isInferred, Func<GenerateContext, TValue> invalid)
    {
        ArgumentNullException.ThrowIfNull(invalid);
        return Make(path, rule, from, text, isInferred, [], (_, self) => new ValueOverride<TValue>(invalid) { Broken = self });
    }

    /// <summary>
    /// A rule of the number of items of a collection, which one of <paramref name="counts"/> items breaks. A draw picks
    /// one when there are two. Generated code calls it.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="counts"/> is empty or holds a negative count.</exception>
    public static GenerateRule Count(string path, Rule rule, string from, string text, params int[] counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        if (counts.Length == 0 || Array.Exists(counts, count => count < 0))
        {
            throw new ArgumentException("A count rule is broken by at least one count, and no count is negative.", nameof(counts));
        }

        var copy = (int[])counts.Clone();
        return Make(path, rule, from, text, isInferred: false, [], (_, self) => new CountOverride(0, 0, copy) { Broken = self });
    }

    /// <summary>
    /// A rule that no two values of <paramref name="member"/> in a scope are equal, such as a key or a unique index. A
    /// copy of a value of the member that the scope made before breaks it, so the rule can be broken only after such a
    /// value was made. Generated code calls it.
    /// </summary>
    public static GenerateRule Repeat<TValue>(string path, Rule rule, string from, string text, GenerateMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return Make(path, rule, from, text, isInferred: false, [], (scope, self) =>
        {
            var kept = scope.Kept(member);
            return kept.Count == 0 ? null : new ValueOverride<TValue>(context => (TValue)context.Source.Pick(kept)) { Broken = self };
        });
    }

    /// <summary>
    /// A rule that the plan breaks itself, because the member's value comes from the value of another member, such as
    /// an end at or after its start. The plan checks <see cref="GenerateContext.BreaksRule"/>. The members of
    /// <paramref name="keeps"/>, which hold the value the rule reads, are not null then. Generated code calls it.
    /// </summary>
    /// <param name="path">The member's name.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="from">What gives the rule, such as <c>Range</c> for a range shape.</param>
    /// <param name="text">The rule as the table above the plan writes it.</param>
    /// <param name="isInferred">True for a rule that the generator inferred.</param>
    /// <param name="keeps">The names of the members beside this one that the rule reads.</param>
    public static GenerateRule Planned(string path, Rule rule, string from, string text, bool isInferred, params string[] keeps)
    {
        ArgumentNullException.ThrowIfNull(keeps);
        return Make(path, rule, from, text, isInferred, (string[])keeps.Clone(), (_, self) => new PlannedBreak { Broken = self });
    }

    /// <summary>
    /// The rules of a plan: its members' own rules, then the rules of each value it makes from another plan, with the
    /// path of that value before theirs. Generated code calls it.
    /// </summary>
    /// <param name="own">The rules of the plan's own members.</param>
    /// <param name="below">The path of each value that another plan makes, such as <c>Customer</c> or <c>Lines[0]</c>, and that plan's own rules.</param>
    public static IReadOnlyList<GenerateRule> Join(IReadOnlyList<GenerateRule> own, params (string Path, IReadOnlyList<GenerateRule> Rules)[] below)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(below);
        var rules = new List<GenerateRule>(own);
        foreach (var (path, each) in below)
        {
            foreach (var rule in each)
            {
                rules.Add(rule.Under(path));
            }
        }

        return rules.AsReadOnly();
    }

    private static GenerateRule Make(string path, Rule rule, string from, string text, bool isInferred, string[] keeps, Func<GenerateScope, GenerateRule, Override?> entry)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(text);
        return new GenerateRule(path, rule, from, text, isInferred, keeps, entry);
    }

    /// <summary>This rule at <paramref name="path"/>, which keeps the members it reads beside the new path.</summary>
    internal GenerateRule At(string path) => new(path, Rule, From, Text, IsInferred, _keeps, _entry);

    private GenerateRule Under(string prefix) =>
        prefix.Length == 0 ? this : At(Path.Length == 0 ? prefix : prefix + "." + Path);

    /// <summary>
    /// The entry that breaks the rule at <see cref="Path"/>, or null when the scope cannot break it now. The entry of a
    /// key or a unique index holds the values that the scope kept when it was made, so a replay picks the same one.
    /// </summary>
    internal Override? Entry(GenerateScope scope) => _entry(scope, this);

    /// <summary>The path of each member beside this one that the rule reads, as <see cref="Path"/> names this one.</summary>
    internal IEnumerable<string> Keeps()
    {
        var dot = Path.LastIndexOf('.');
        var holder = dot < 0 ? "" : Path[..(dot + 1)];
        foreach (var keep in _keeps)
        {
            yield return holder + keep;
        }
    }

    /// <summary>The path with each index of a collection as 0, which compares a path of an override with <see cref="Path"/>.</summary>
    internal static string Shape(string path) => s_indexes.Replace(path, "[0]");
}
