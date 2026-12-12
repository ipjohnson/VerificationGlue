using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace VerificationGlue.Data.Generator;

/// <summary>An array that compares by its items, so a model that holds one caches in an incremental step.</summary>
internal readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IReadOnlyList<T>
    where T : IEquatable<T>
{
    private readonly T[]? _items;

    public EquatableArray(T[] items) => _items = items;

    public static EquatableArray<T> Empty { get; } = new(Array.Empty<T>());

    public int Count => _items?.Length ?? 0;

    public T this[int index] => _items![index];

    public bool Equals(EquatableArray<T> other) =>
        (_items ?? Array.Empty<T>()).SequenceEqual(other._items ?? Array.Empty<T>());

    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var item in this)
        {
            hash = unchecked((hash * 31) + item.GetHashCode());
        }

        return hash;
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)(_items ?? Array.Empty<T>())).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

internal static class EquatableArray
{
    public static EquatableArray<T> ToEquatable<T>(this IEnumerable<T> items)
        where T : IEquatable<T> => new(items.ToArray());
}

/// <summary>What a member of a planned type is.</summary>
internal enum MemberKind
{
    ConstructorParameter,
    Property,
    Field,
}

/// <summary>Where the plan puts a member's value.</summary>
internal enum Placement
{
    /// <summary>An argument of the constructor.</summary>
    Constructor,

    /// <summary>The object initializer, for an <c>init</c> or <c>required</c> member.</summary>
    Initializer,

    /// <summary>An assignment after construction, which <c>Populate</c> also makes.</summary>
    Settable,
}

/// <summary>How the plan makes a value.</summary>
internal enum Fill
{
    /// <summary>
    /// A draw of <see cref="ValueShape.Target"/>, a method of the generated <c>Values</c> class, with
    /// <see cref="ValueShape.Arguments"/>: a pattern that guessing picked, lorem words or a plain draw over the type's range.
    /// </summary>
    Plain,

    /// <summary>The generated plan of the type whose key is <see cref="ValueShape.Target"/>.</summary>
    Plan,

    /// <summary>The plan in <c>Plans&lt;T&gt;</c>, written by hand in the compilation.</summary>
    HandPlan,

    /// <summary><c>default</c> of the type, for a value the plan must pass and cannot make or must leave alone.</summary>
    Default,

    /// <summary>A declared value of the enum whose key is <see cref="ValueShape.Target"/>, or a combination of a <c>[Flags]</c> enum.</summary>
    Enum,

    /// <summary>A collection of <see cref="ValueShape.Collection"/> with 1 to 5 items.</summary>
    Collection,

    /// <summary>One of <see cref="ValueShape.Choices"/>, which a declared rule or the code of the compilation lists.</summary>
    OneOf,

    /// <summary>
    /// A string that <see cref="ValueShape.Automaton"/>, the automaton of the member's regular expressions, draws, with
    /// <see cref="ValueShape.Arguments"/> after the source: its least and most characters.
    /// </summary>
    Regex,

    /// <summary>
    /// A call to a <c>[GenerateFor]</c> provider: <see cref="ValueShape.Target"/> with <c>{context}</c> where the
    /// context goes. The plan never makes the value null.
    /// </summary>
    Provider,
}

/// <summary>The collection a plan makes for a member of a collection type.</summary>
internal enum CollectionKind
{
    /// <summary>An array of one dimension.</summary>
    Array,

    /// <summary>A <c>List&lt;T&gt;</c>, for <c>List&lt;T&gt;</c> and the list and enumerable interfaces it implements.</summary>
    List,

    /// <summary>A <c>HashSet&lt;T&gt;</c>, for <c>HashSet&lt;T&gt;</c>, <c>ISet&lt;T&gt;</c> and <c>IReadOnlySet&lt;T&gt;</c>.</summary>
    Set,

    /// <summary>A <c>Dictionary&lt;TKey, TValue&gt;</c>, for it and its two interfaces.</summary>
    Dictionary,
}

/// <summary>A value that a plan makes: a member's value, an item of a collection, or a key or value of a dictionary.</summary>
/// <param name="TypeName">The type as <c>typeof</c> takes it.</param>
/// <param name="DeclaredTypeName">The type with <c>?</c> when it is a nullable reference type, for <c>default(...)</c> and type arguments.</param>
/// <param name="Target">The method of <c>Values</c> for <see cref="Fill.Plain"/>, or the key of the planned type or the enum.</param>
/// <param name="Item">The item of a collection, or the value of a dictionary.</param>
/// <param name="Key">The key of a dictionary.</param>
/// <param name="MinCount">The fewest items of a collection.</param>
/// <param name="MaxCount">The most items of a collection.</param>
/// <param name="LeastCount">The fewest items that a declared rule allows a collection, which the boundary profile draws in place of <see cref="MinCount"/>.</param>
/// <param name="Arguments">The arguments after the context of the <c>Values</c> method of <see cref="Fill.Plain"/>, each after a comma.</param>
/// <param name="Pattern">The pattern of <see cref="Fill.Plain"/>, such as <c>email</c>, <c>lorem</c> or <c>plain</c>.</param>
/// <param name="Reason">Why guessing picked <see cref="Pattern"/>, such as <c>token "email"</c>.</param>
/// <param name="Choices">The values of <see cref="Fill.OneOf"/>, each as a C# expression of the type.</param>
/// <param name="Denied">The values a declared rule denies, each as a C# expression of the type. The plan draws again when it makes one.</param>
/// <param name="Fit">The length a declared rule gives a string whose draw does not fit it by itself. The plan draws again, then cuts or pads.</param>
/// <param name="Unique">True when a declared rule says no item of a list or an array appears twice.</param>
/// <param name="Automaton">The <c>new RegexAutomaton(...)</c> expression of <see cref="Fill.Regex"/>.</param>
/// <param name="Examples">The values the user wrote for the member that pass its declared rules, each as a C# expression of the type. The plan picks one of them one time in four.</param>
/// <param name="Text">The fewest and most characters that the declared rules allow a plain string, which the boundary and hostile profiles keep to when its pattern is free text.</param>
/// <param name="Tie">The providers that match the value at the same rank, such as <c>ShopData.Sku with [GenerateFor("*Sku")] and OtherData.Sku with [GenerateFor("Sku*")]</c>, or empty. <see cref="Fill.Provider"/> calls the first.</param>
internal sealed record ValueShape(
    Fill Fill,
    string TypeName,
    string DeclaredTypeName,
    bool IsNullable,
    bool IsValueType,
    string Target = "",
    CollectionKind Collection = CollectionKind.List,
    ValueShape? Item = null,
    ValueShape? Key = null,
    int MinCount = 1,
    int MaxCount = 5,
    string Arguments = "",
    string Pattern = "",
    string Reason = "",
    EquatableArray<string> Choices = default,
    EquatableArray<string> Denied = default,
    (int Min, int Max)? Fit = null,
    bool Unique = false,
    string Automaton = "",
    EquatableArray<string> Examples = default,
    string Tie = "",
    int LeastCount = 0,
    (int Min, int Max)? Text = null)
{
    /// <summary>The keys of the generated plans this value is made from, its items' included.</summary>
    public IEnumerable<string> Plans()
    {
        if (Fill == Fill.Plan)
        {
            yield return Target;
        }

        foreach (var inner in new[] { Key, Item })
        {
            if (inner is not null)
            {
                foreach (var key in inner.Plans())
                {
                    yield return key;
                }
            }
        }
    }
}

/// <summary>How a plan makes a member's value from the value of another member, by an inferred rule.</summary>
internal enum RelationKind
{
    /// <summary>
    /// At or after the source: <c>Values.Method(context, source, Arguments)</c>, or the member's own draw when the
    /// source is null.
    /// </summary>
    AtOrAfter,

    /// <summary>The source's value.</summary>
    Equal,

    /// <summary>The number of items of the source, a collection.</summary>
    CountOf,

    /// <summary>The sum of <see cref="Relation.Selector"/> over the items of the source, a collection.</summary>
    SumOf,

    /// <summary>
    /// <see cref="Relation.Selector"/> of the source, a value of the same type, or of the nearest value of the type
    /// above it when there is no source. <c>default</c> when there is none.
    /// </summary>
    ParentId,

    /// <summary>
    /// <see cref="Relation.Selector"/>, the key of the principal, of the source, a navigation, or <c>default</c> when
    /// the navigation is null. With no source, the key of the nearest value of <see cref="Relation.TypeName"/> above
    /// it, or the member's own draw when there is none.
    /// </summary>
    ForeignKey,
}

/// <summary>A member whose value the plan makes from another member's value.</summary>
/// <param name="Source">The name of the member of the same plan whose value is read, or empty.</param>
/// <param name="SourceRead">The property or field that reads the source from the value, or empty when it has no public getter.</param>
/// <param name="Method">The <c>Values</c> method of <see cref="RelationKind.AtOrAfter"/>.</param>
/// <param name="Arguments">The arguments after the source of <see cref="Method"/>, each after a comma.</param>
/// <param name="Selector">What <see cref="RelationKind.SumOf"/> adds up for an <c>item</c>, or the member that <see cref="RelationKind.ParentId"/> and <see cref="RelationKind.ForeignKey"/> read.</param>
/// <param name="TypeName">The type whose value above <see cref="RelationKind.ParentId"/> and <see cref="RelationKind.ForeignKey"/> look for when there is no source.</param>
internal sealed record Relation(
    RelationKind Kind,
    string Source,
    string SourceRead,
    string Method = "",
    string Arguments = "",
    string Selector = "",
    string TypeName = "");

/// <summary>How a plan breaks a rule for <c>Validity.Invalid</c>.</summary>
internal enum BreakKind
{
    /// <summary>A value that <see cref="RuleBreak.Expression"/> makes in the member's context.</summary>
    Value,

    /// <summary>A collection with one of <see cref="RuleBreak.Counts"/> items.</summary>
    Count,

    /// <summary>A copy of a value of the member made before in the scope, for a key or a unique index.</summary>
    Repeat,

    /// <summary>
    /// The plan breaks the rule where it makes the member from another member's value, and keeps the members of
    /// <see cref="RuleBreak.Keeps"/> from being null.
    /// </summary>
    Planned,
}

/// <summary>How a plan breaks a rule of its first member.</summary>
/// <param name="Expression">
/// The value of <see cref="BreakKind.Value"/>, as a C# expression with <c>{context}</c> for the member's context,
/// <c>{valid}</c> for the value the plan makes there, <c>{regex}</c> for the member's automaton or <c>null</c>, and
/// <c>{plain:Name}</c> for a call of the <c>Values</c> method <c>Name</c> in the context.
/// </param>
/// <param name="Counts">The counts of <see cref="BreakKind.Count"/>.</param>
/// <param name="Keeps">The members that a <see cref="BreakKind.Planned"/> rule reads.</param>
internal sealed record RuleBreak(BreakKind Kind, string Expression = "", EquatableArray<int> Counts = default, EquatableArray<string> Keeps = default)
{
    public static RuleBreak Value(string expression) => new(BreakKind.Value, expression);

    public static RuleBreak Count(params int[] counts) => new(BreakKind.Count, Counts: counts.ToEquatable());

    public static RuleBreak Planned(params string[] keeps) => new(BreakKind.Planned, Keeps: keeps.ToEquatable());
}

/// <summary>
/// A rule that a plan keeps. A declared rule comes from what the user wrote: a validation attribute, a rule of a
/// ValidationModules rules class or of a FluentValidation validator, an EF Core mapping, or a JSON contract. An inferred rule comes from guessing, from the shape of a type or
/// the path from the root, such as <c>End</c> at or after <c>Start</c>. <c>Validity.Invalid</c> breaks a declared
/// rule, and an inferred rule only when asked.
/// </summary>
/// <param name="Rule">The name of the rule, such as <c>Range</c> or <c>Required</c>, or <c>Inferred</c> for an inferred rule.</param>
/// <param name="From">What gives the rule: an attribute such as <c>[Range]</c>, a rules class or validator such as <c>BookingRules.Range</c>, or the shape or path of an inferred rule, such as <c>Range</c>.</param>
/// <param name="Text">The rule, such as <c>Quantity is 1 to 10</c> or <c>TerminatedOn is at or after HiredOn</c>.</param>
/// <param name="Members">The members the rule names. A rule whose member the plan does not fill is not written.</param>
/// <param name="Inferred">True for a rule that guessing inferred, false for a declared rule.</param>
/// <param name="Arguments">The values of a declared rule as the invariant culture writes them, such as the bounds of a range.</param>
/// <param name="Break">How a plan breaks the rule at its first member, or null when the generator cannot break it with a value.</param>
/// <param name="Guarded">True when a guard clause of the type reads the rule's member, so construction throws on a value that breaks it and <see cref="Break"/> is null.</param>
internal sealed record PlanRule(
    string Rule,
    string From,
    string Text,
    EquatableArray<string> Members,
    bool Inferred,
    EquatableArray<string> Arguments = default,
    RuleBreak? Break = null,
    bool Guarded = false)
{
    public const string InferredRule = "Inferred";

    public static PlanRule Declared(string rule, string from, string text, string member, params string[] arguments) =>
        new(rule, from, text, new[] { member }.ToEquatable(), Inferred: false, arguments.ToEquatable());
}

/// <summary>A constructor parameter, property or field that a plan fills.</summary>
/// <param name="Needed">True when the plan must pass a value: a constructor parameter, or a <c>required</c> member the constructor does not set.</param>
/// <param name="Attributes">The member's attributes, each as a <c>new XAttribute(args)</c> expression.</param>
/// <param name="DeclaringTypeName">The base type that declares an inherited member, or empty for the planned type.</param>
/// <param name="Stops">The keys of the planned types that reach the type that holds the member. The plan stops when one is already being made above it.</param>
/// <param name="BackReference">True when the member's type is another type that reaches the type that holds it, so the member points at the nearest value of that type above it.</param>
/// <param name="Relation">How the plan makes the value from another member's value, or null.</param>
/// <param name="MostlyNull">True when a nullable value is null 8 times in 10, as the end of a range is, rather than 1 in 10.</param>
/// <param name="NotNull">True when a declared rule, such as <c>[Required]</c> or <c>[JsonRequired]</c>, says a nullable member is never null.</param>
/// <param name="Unique">True when a key or a unique index says no two values of the member made in a test are equal. The plan makes it before the other members.</param>
/// <param name="Generator">The generator of an attribute on the member, which makes its value. <see cref="Value"/> is then what the plan would make without it, and the member has no relation, uniqueness or cycle handling.</param>
/// <param name="PropertyName">The property that a constructor parameter sets, such as <c>Customer</c> for <c>customer</c>, whose name the path of a rule uses, or empty.</param>
internal sealed record PlanMember(
    string Name,
    MemberKind Kind,
    bool IsRequired,
    Placement Placement,
    bool Needed,
    ValueShape Value,
    EquatableArray<string> Attributes,
    string DeclaringTypeName = "",
    EquatableArray<string> Stops = default,
    bool BackReference = false,
    Relation? Relation = null,
    bool MostlyNull = false,
    bool NotNull = false,
    bool Unique = false,
    GeneratorUse? Generator = null,
    string PropertyName = "")
{
    /// <summary>The name that a path from the value uses: <see cref="PropertyName"/> when it is set, or <see cref="Name"/>.</summary>
    public string PathName => PropertyName.Length > 0 ? PropertyName : Name;
}

/// <summary>
/// A member whose type no plan, generator or pattern makes, so the plan leaves it as the constructor set it, passes
/// <c>default</c> for it, or cannot make the type that holds it. <see cref="PlanAnalyzer"/> reports it.
/// </summary>
/// <param name="TypeName">The member's type as <see cref="TypeNames.Name"/> writes it.</param>
/// <param name="Needed">True when the plan must pass a value, as <see cref="PlanMember.Needed"/>.</param>
/// <param name="GetsDefault">True when the plan passes <c>default</c>, because the member is needed and is nullable or a value type.</param>
/// <param name="Reason">Why no plan makes the type, as a clause that starts with ", because", or empty.</param>
internal sealed record PlanGap(string Name, string TypeName, bool Needed, bool GetsDefault, string Reason);

/// <summary>
/// A regular expression of a member that the generator cannot draw, so the member gets the value it would get with no
/// pattern, which may not match. <see cref="PlanAnalyzer"/> reports it.
/// </summary>
/// <param name="Pattern">The pattern, or what names it when the generator cannot read it, such as <c>Patterns.Sku</c>.</param>
/// <param name="Reason">Why, as a clause such as <c>uses a lookahead at index 3</c>.</param>
internal sealed record PatternGap(string Name, string Pattern, string Reason);

/// <summary>What a plan class does.</summary>
internal enum PlanKind
{
    /// <summary>Calls a constructor and fills members.</summary>
    Object,

    /// <summary>Picks one of <see cref="PlanType.Choices"/> and makes a value from its plan, for an interface, an abstract class or a type of <c>GenerateAs</c>.</summary>
    Choice,

    /// <summary>Makes <see cref="PlanType.Value"/>, for a collection, an enum or a plain type that a call names.</summary>
    Value,
}

/// <summary>A type that gets a plan.</summary>
/// <param name="Key">The fully qualified name, such as <c>global::Shop.Order</c>.</param>
/// <param name="Buildable">False when the plan cannot make a value, because a value it must pass has no plan and cannot be null, or a choice has no type.</param>
/// <param name="Members">The members of an object plan, the constructor's first.</param>
/// <param name="Choices">The keys of the types a choice plan picks among.</param>
/// <param name="Value">The value a value plan makes.</param>
/// <param name="ClassName">The name of the plan class, given when the plans of a compilation are merged.</param>
/// <param name="Gaps">The members of an object plan that no plan, generator or pattern makes.</param>
/// <param name="HasConstructor">False for an object plan of a type with no constructor the compilation can call.</param>
/// <param name="Rules">The rules of the members of an object plan: the declared rules in the order of the members, then the rules that guessing inferred.</param>
/// <param name="Unread">The rules of the type's validators and EF Core mappings that the generator does not read or cannot keep, each with the reason in its text. <c>Validity.Invalid</c> never breaks them.</param>
/// <param name="PatternGaps">The regular expressions of the members of an object plan that the generator cannot draw.</param>
/// <param name="HasKey">True when the type has a key: a declared key, or by the convention of EF Core a member named <c>Id</c> or the type's name and <c>Id</c>.</param>
/// <param name="DrawsAgain">True when the plan makes the value again while its constructor or a setter throws <c>ArgumentException</c>: a type outside the compilation, or one with a guard clause the generator does not read.</param>
/// <param name="Generator">The generator of an attribute on the type, which the plan calls for each value. The rest of the plan is what it would make without it.</param>
internal sealed record PlanType(
    string Key,
    PlanKind Kind,
    bool IsValueType,
    bool Buildable,
    EquatableArray<PlanMember> Members,
    EquatableArray<string> Choices = default,
    ValueShape? Value = null,
    string ClassName = "",
    EquatableArray<PlanGap> Gaps = default,
    bool HasConstructor = true,
    EquatableArray<PlanRule> Rules = default,
    EquatableArray<PlanRule> Unread = default,
    EquatableArray<PatternGap> PatternGaps = default,
    bool DrawsAgain = false,
    GeneratorUse? Generator = null,
    bool HasKey = false)
{
    /// <summary>
    /// The plan of a type whose generator makes every value, with nothing for <c>Default&lt;T&gt;()</c> to give,
    /// because no plan can make the type without the generator.
    /// </summary>
    public PlanType WithoutDefault(GeneratorUse generator) =>
        this with
        {
            Buildable = true,
            Members = EquatableArray<PlanMember>.Empty,
            Choices = EquatableArray<string>.Empty,
            Gaps = EquatableArray<PlanGap>.Empty,
            Rules = EquatableArray<PlanRule>.Empty,
            Unread = EquatableArray<PlanRule>.Empty,
            PatternGaps = EquatableArray<PatternGap>.Empty,
            DrawsAgain = false,
            Generator = generator with { HasDefault = false },
        };

    /// <summary>The keys of the generated plans this plan makes values from.</summary>
    public IEnumerable<string> Plans() =>
        Members.SelectMany(member => member.Value.Plans())
            .Concat(Choices)
            .Concat(Value?.Plans() ?? Enumerable.Empty<string>());
}

/// <summary>An enum whose values a plan draws.</summary>
/// <param name="Values">Each distinct declared value as a C# constant of the enum, in declaration order.</param>
/// <param name="MethodName">The name of the method of <c>Values</c>, given when the plans of a compilation are merged.</param>
internal sealed record PlanEnum(string Key, bool IsFlags, EquatableArray<string> Values, string MethodName = "");

/// <summary>The types that one <c>Generate</c> call, <c>[GenerateType]</c> or <c>[Generate]</c> parameter reaches, starting with the type it names, and the plan of the parameter.</summary>
internal sealed record PlanSet(string Root, EquatableArray<PlanType> Types, EquatableArray<PlanEnum> Enums, EquatableArray<PlanParameter> Parameters = default);

/// <summary>The plan of a <c>[Generate]</c> parameter, which makes its value as a plan makes a member of its type and name.</summary>
/// <param name="Key">The key that <c>ParameterPlans</c> holds it under: the documentation ID of the method, <c>#</c> and the name.</param>
/// <param name="Name">The parameter's name.</param>
/// <param name="Value">How the plan makes the value.</param>
/// <param name="Attributes">The parameter's attributes as C# expressions, for its <c>GenerateMember</c>.</param>
/// <param name="AsMissed">The <c>As</c> of the parameter's <c>[Generate]</c> when no pattern of that name fits its type, or null.</param>
/// <param name="ClassName">The name of the plan class, given when the plans of a compilation are merged.</param>
/// <param name="Rules">The rules of the parameter's own attributes, which <c>Validity.Invalid</c> breaks at the value itself.</param>
internal sealed record PlanParameter(string Key, string Name, ValueShape Value, EquatableArray<string> Attributes, string? AsMissed = null, string ClassName = "", EquatableArray<PlanRule> Rules = default);

/// <summary>Every plan of a compilation, in the order of their keys.</summary>
internal sealed record PlanFile(EquatableArray<PlanType> Types, EquatableArray<PlanEnum> Enums, EquatableArray<PlanParameter> Parameters = default);
