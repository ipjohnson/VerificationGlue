using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace VerificationGlue.Data.Generator;

/// <summary>A constant that a rule takes, such as a bound of a range or a value of <c>[AllowedValues]</c>.</summary>
/// <param name="Type">The type of the constant, an enum for an enum member, or null for <c>null</c>.</param>
internal readonly record struct RuleConstant(object? Value, ITypeSymbol? Type);

/// <summary>
/// A rule that a ValidationModules rules class declares for a member, such as <c>rules.Range(x.Guests, 1, 8)</c>, or
/// that a FluentValidation validator declares, such as <c>RuleFor(x => x.Guests).InclusiveBetween(1, 8)</c>.
/// </summary>
/// <param name="Method">The method of <c>ValidationRules&lt;T&gt;</c> or of FluentValidation, such as <c>Range</c>.</param>
/// <param name="From">The rules class or validator and the method, such as <c>BookingRules.Range</c>.</param>
/// <param name="Arguments">The constant arguments after the member, or null for an argument that is not a constant.</param>
/// <param name="Texts">The source of each argument after the member, such as <c>Patterns.Code</c>.</param>
/// <param name="Fluent">True for a call of a FluentValidation validator, or for a guard clause, which <see cref="GuardClauses"/> reads as the validator rule of the same meaning.</param>
/// <param name="Display">The call as the rule table writes it, such as <c>Must(BeValidExpirationDate)</c>.</param>
/// <param name="Unread">Why the generator does not read the call, such as <c>applies only When a condition holds</c>, or null.</param>
/// <param name="Entity">True for a call of the <c>Property</c> chain of an EF Core <c>IEntityTypeConfiguration&lt;T&gt;</c>, such as <c>HasMaxLength(50)</c>.</param>
/// <param name="Regex">The regular expression that an argument names, such as a <c>[GeneratedRegex]</c> method or a predicate that only calls <c>IsMatch</c>, or null.</param>
/// <param name="Guard">True for a guard clause of the type, which throws when the value breaks it.</param>
internal sealed record RuleCall(
    string Method,
    string From,
    RuleConstant?[] Arguments,
    string[] Texts,
    bool Fluent = false,
    string Display = "",
    string? Unread = null,
    bool Entity = false,
    RegexPattern? Regex = null,
    bool Guard = false);

/// <summary>
/// What the declared rules of one member say about its value: the validation attributes of DataAnnotations and of
/// ValidationModules, matched by the names of their classes with no package reference, the rules of a ValidationModules
/// rules class, the rules of a FluentValidation validator, the <c>Property</c> calls of an EF Core mapping, and
/// <c>[JsonRequired]</c>. Each rule is also kept as a
/// declared <see cref="PlanRule"/>, and each rule of a validator that the generator does not read is kept in
/// <see cref="Unread"/>.
/// </summary>
internal sealed class MemberFacts
{
    private const string DataAnnotations = "System.ComponentModel.DataAnnotations";
    private const string Constraints = "ValidationModules.Constraints";
    private const string Json = "System.Text.Json.Serialization";
    private const decimal OneSided = 1_000_000m;

    private static readonly string[] s_defaultExtensions = ["png", "jpg", "jpeg", "gif"];

    /// <summary>The rules of FluentValidation that <see cref="Fluent"/> reads.</summary>
    private static readonly HashSet<string> s_fluentRules = new(StringComparer.Ordinal)
    {
        "NotNull", "NotEmpty", "Length", "MinimumLength", "MaximumLength", "InclusiveBetween", "ExclusiveBetween", "GreaterThan",
        "GreaterThanOrEqualTo", "LessThan", "LessThanOrEqualTo", "EmailAddress", "CreditCard", "Matches", "IsInEnum", "Equal", "NotEqual",
    };

    private readonly string _member;
    private readonly ITypeSymbol _type;
    private readonly ITypeSymbol _underlying;
    private readonly string _plain;

    private (int? Min, int? Max)? _stringLength;
    private (int Min, int Max)? _length;
    private int? _minLength;
    private int? _maxLength;
    private (int? Min, int? Max)? _itemCount;
    private (RuleConstant? Min, RuleConstant? Max, bool ExclusiveMin, bool ExclusiveMax)? _range;
    private (string? Min, string? Max) _rangeFrom;
    private List<RuleConstant>? _allowed;
    private readonly List<RuleConstant> _denied = [];

    // How a plan breaks each rule of Rules, at the same index, when it needs what the rule read.
    private readonly List<Func<RuleBreak?>?> _breakers = [];

    private MemberFacts(string member, ITypeSymbol type)
    {
        _member = member;
        _type = type;
        _underlying = TypeNames.Underlying(type);
        _plain = PlainValues.MethodOf(_underlying) ?? "";
    }

    /// <summary>The facts of a value that no member holds, such as an item of a collection.</summary>
    public static MemberFacts None(ITypeSymbol type) => new("", type);

    /// <summary>True when a declared rule says the value is never null.</summary>
    public bool NotNull { get; private set; }

    /// <summary>The patterns that attributes and validator rules pick, such as <c>email</c> from <c>[EmailAddress]</c>, with the attribute's label or the rule's source.</summary>
    public List<(string Pattern, string Label)> Picks { get; } = [];

    /// <summary>The divisor of <c>[MultipleOf]</c>, or null.</summary>
    public decimal? Multiple { get; private set; }

    /// <summary>The extensions of <c>[FileExtensions]</c>, without dots and in lower case, or null.</summary>
    public string[]? Extensions { get; private set; }

    /// <summary>True when no item of a collection may appear twice.</summary>
    public bool Unique { get; private set; }

    /// <summary>The regular expressions of the member's rules, each with what gives it, in the order they were read.</summary>
    public List<(RegexPattern Pattern, string From)> Patterns { get; } = [];

    /// <summary>The rules of a regular expression that the generator cannot read, such as a <c>[Pattern]</c> member with no <c>[GeneratedRegex]</c>, as each rule's text names it.</summary>
    public List<string> UnreadPatterns { get; } = [];

    private RegexBuild? _automaton;

    /// <summary>The declared rules, in the order they were read.</summary>
    public List<PlanRule> Rules { get; } = [];

    /// <summary>True when a guard clause of the type reads the member, so a value that breaks a rule may make construction throw.</summary>
    public bool Guarded { get; private set; }

    /// <summary>The rules of a validator that the generator does not read, each with the reason, in the order they were read.</summary>
    public List<PlanRule> Unread { get; } = [];

    /// <summary>The calls of <see cref="Unread"/>, so the reader can tell which guard clauses no rule holds.</summary>
    public List<RuleCall> UnreadCalls { get; } = [];

    /// <summary>True when a declared rule limits the value beyond its length, so no shape of the type draws or relates it.</summary>
    public bool Fixed =>
        _range is not null || _allowed is not null || _denied.Count > 0 || Multiple is not null || Patterns.Count > 0 || UnreadPatterns.Count > 0 ||
        Extensions is not null || Picks.Any(pick => pick.Pattern == "base64");

    /// <summary>
    /// The facts of the member <paramref name="member"/> of type <paramref name="type"/> from its attributes and the
    /// rules that rules classes declare for it.
    /// </summary>
    public static MemberFacts Read(string member, ITypeSymbol type, IEnumerable<AttributeData> attributes, IEnumerable<RuleCall> calls)
    {
        var facts = new MemberFacts(member, type);
        foreach (var attribute in attributes)
        {
            facts.Attribute(attribute);
        }

        foreach (var call in calls)
        {
            facts.Call(call);
        }

        return facts;
    }

    /// <summary>
    /// The length of a string: the highest minimum and the lowest maximum that <c>[StringLength]</c>, <c>[Length]</c>,
    /// <c>[MinLength]</c>, <c>[MaxLength]</c> and the rules of rules classes and validators give, or null when none
    /// does. A minimum alone has no maximum, and a maximum alone a minimum of 1 or the maximum.
    /// </summary>
    public (int Min, int Max)? Length()
    {
        var min = Highest(Highest(_stringLength?.Min, _length?.Min), _minLength);
        var max = Lowest(Lowest(_stringLength?.Max, _length?.Max), _maxLength);
        if (min is null && max is null)
        {
            return null;
        }

        var high = Math.Max(0, max ?? int.MaxValue);
        return (Math.Min(Math.Max(0, min ?? 1), high), high);
    }

    /// <summary>
    /// The count of a collection: 1 to 5 items, or what <c>[Length]</c>, <c>[ItemCount]</c>, <c>[MinLength]</c> and
    /// <c>[MaxLength]</c> give. A minimum alone keeps a maximum of 5 or the minimum, and a maximum alone a minimum of 1 or
    /// the maximum.
    /// </summary>
    public (int Min, int Max) Count()
    {
        var (min, max) = _length is { } both ? (both.Min, both.Max) : ((int?)null, (int?)null);
        if (_itemCount is { } count)
        {
            min ??= count.Min;
            max ??= count.Max;
        }

        min ??= _minLength;
        max ??= _maxLength;
        var low = Math.Max(0, min ?? Math.Min(1, max ?? 1));
        return (low, Math.Max(low, max ?? Math.Max(5, low)));
    }

    /// <summary>
    /// The fewest items that a declared rule allows a collection: the minimum that <see cref="Count"/> reads, or 0 when
    /// no rule gives one, so the boundary profile can make it empty. It is never above the minimum of <see cref="Count"/>.
    /// </summary>
    public int LeastCount()
    {
        var min = _length is { } both ? both.Min : (int?)null;
        min ??= _itemCount?.Min;
        min ??= _minLength;
        return Math.Min(Count().Min, Math.Max(0, min ?? 0));
    }

    /// <summary>True when a declared rule says a string is not null, empty or white space, as <c>[Required]</c> and <c>NotEmpty()</c> do.</summary>
    public bool NotBlank => Rules.Any(rule => rule.Rule is "Required" or "NotEmpty");

    /// <summary>
    /// The inclusive bounds of a number's range, or null. A bound left out is a million from the other, and an exclusive
    /// bound moves in by one for a whole number, and for a real number by 0.01 or by one in the last digit of a bound
    /// with more digits.
    /// </summary>
    public (decimal Min, decimal Max)? Range()
    {
        if (_range is not { } range || !IsNumber(_plain))
        {
            return null;
        }

        var min = Number(range.Min);
        var max = Number(range.Max);
        if (min is null && max is null)
        {
            return null;
        }

        min ??= max!.Value - OneSided;
        max ??= min.Value + OneSided;
        var step = IsWhole(_plain) ? 1m : Step(Math.Max(2, Math.Max(Scale(min.Value), Scale(max.Value))));
        var low = range.ExclusiveMin ? min.Value + step : min.Value;
        var high = range.ExclusiveMax ? max.Value - step : max.Value;
        return low <= high ? (low, high) : null;
    }

    /// <summary>
    /// The inclusive bounds in ticks of the range of a date or a time, read from text in the invariant culture, or
    /// null. A <c>DateOnly</c> counts whole days.
    /// </summary>
    public (long Min, long Max)? Ticks()
    {
        if (_range is not { } range || _plain is not ("DateTime" or "DateTimeOffset" or "DateOnly" or "TimeOnly" or "TimeSpan"))
        {
            return null;
        }

        var (lowest, highest, spread) = _plain switch
        {
            "TimeOnly" => (0L, TimeSpan.TicksPerDay - 1, TimeSpan.TicksPerDay),
            "TimeSpan" => (TimeSpan.MinValue.Ticks, TimeSpan.MaxValue.Ticks, TimeSpan.TicksPerDay),
            _ => (DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks, 3_650 * TimeSpan.TicksPerDay),
        };
        var min = TicksOf(range.Min);
        var max = TicksOf(range.Max);
        if (min is null && max is null)
        {
            return null;
        }

        min ??= Math.Max(lowest, max!.Value - spread);
        max ??= Math.Min(highest, min.Value + spread);
        var step = _plain == "DateOnly" ? TimeSpan.TicksPerDay : 1;
        var low = range.ExclusiveMin ? min.Value + step : min.Value;
        var high = range.ExclusiveMax ? max.Value - step : max.Value;
        return low <= high && low >= lowest && high <= highest ? (low, high) : null;
    }

    /// <summary>The values of <c>[AllowedValues]</c> as C# expressions of the member's type, without the denied ones, or null.</summary>
    public List<string>? Allowed()
    {
        if (_allowed is null)
        {
            return null;
        }

        var denied = new HashSet<string>(Denied(), StringComparer.Ordinal);
        return _allowed.Select(Literal).OfType<string>().Where(value => !denied.Contains(value)).Distinct().ToList();
    }

    /// <summary>The values of <c>[DeniedValues]</c> as C# expressions of the member's type.</summary>
    public List<string> Denied() => _denied.Select(Literal).OfType<string>().Distinct().ToList();

    /// <summary>
    /// The automaton of the regular expressions of a string member, built once, or null when the member is not a string
    /// or has none. A pattern of <c>IsMatch</c> takes characters on a side with no anchor when the member has another
    /// pattern or a length, so that it can join them.
    /// </summary>
    public RegexBuild? Automaton() =>
        _plain == "String" && Patterns.Count > 0
            ? _automaton ??= RegexAutomata.Build(Patterns.Select(each => each.Pattern).ToList(), pad: Patterns.Count > 1 || Length() is not null)
            : null;

    private void Attribute(AttributeData attribute)
    {
        if (attribute.AttributeClass is not { } type)
        {
            return;
        }

        var ns = type.ContainingNamespace?.ToDisplayString();
        var name = type.Name;
        var label = "[" + (name.EndsWith("Attribute", StringComparison.Ordinal) ? name.Substring(0, name.Length - "Attribute".Length) : name) + "]";
        var arguments = attribute.ConstructorArguments;
        var named = attribute.NamedArguments.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        if (ns == Json)
        {
            if (name == "JsonRequiredAttribute")
            {
                NotNull = true;
                Add("JsonRequired", label, $"{_member} is always in the JSON");
            }

            return;
        }

        if (ns is not (DataAnnotations or Constraints))
        {
            return;
        }

        var native = ns == Constraints;
        switch (name)
        {
            case "RequiredAttribute":
                Required(label);
                break;
            case "StringLengthAttribute":
                int? most = arguments.Length == 1 && arguments[0].Value is int stringMax ? stringMax : null;
                int? least = null;
                foreach (var key in native ? new[] { "Min", "Max" } : ["MinimumLength"])
                {
                    if (named.TryGetValue(key, out var value) && value.Value is int bound)
                    {
                        if (key == "Max")
                        {
                            most = bound;
                        }
                        else
                        {
                            least = bound;
                        }
                    }
                }

                StringLength(least, most == int.MaxValue ? null : most, label);
                break;
            case "MinLengthAttribute" when arguments.Length == 1 && arguments[0].Value is int minLength:
                _minLength ??= minLength;
                Add("MinLength", label, $"{_member} has at least {Text(minLength)} {Unit()}", Text(minLength));
                break;
            case "MaxLengthAttribute" when arguments.Length == 1 && arguments[0].Value is int maxLength && maxLength >= 0:
                _maxLength ??= maxLength;
                Add("MaxLength", label, $"{_member} has at most {Text(maxLength)} {Unit()}", Text(maxLength));
                break;
            case "LengthAttribute" when arguments.Length == 2 && arguments[0].Value is int lengthMin && arguments[1].Value is int lengthMax:
                _length = (lengthMin, lengthMax);
                Add("Length", label, $"{_member} has {Text(lengthMin)} to {Text(lengthMax)} {Unit()}", Text(lengthMin), Text(lengthMax));
                break;
            case "ItemCountAttribute":
                int? fewest = arguments.Length >= 1 && arguments[0].Value is int first ? first : null;
                int? most2 = arguments.Length >= 2 && arguments[1].Value is int second ? second : null;
                if (named.TryGetValue("Min", out var minValue) && minValue.Value is int namedMin)
                {
                    fewest = namedMin;
                }

                if (named.TryGetValue("Max", out var maxValue) && maxValue.Value is int namedMax)
                {
                    most2 = namedMax;
                }

                ItemCount(fewest == 0 ? null : fewest, most2 == int.MaxValue ? null : most2, label);
                break;
            case "RangeAttribute":
                RangeAttribute(arguments, named, native, label);
                break;
            case "MultipleOfAttribute" when arguments.Length == 1:
                MultipleOf(Constant(arguments[0]), label);
                break;
            case "EmailAddressAttribute":
                Pick("email", "EmailAddress", label, $"{_member} is an email address");
                break;
            case "PhoneAttribute":
                Pick("phone", "Phone", label, $"{_member} is a phone number");
                break;
            case "UrlAttribute":
                Pick("url", "Url", label, $"{_member} is an http, https or ftp URL");
                break;
            case "CreditCardAttribute":
                Pick("card-number", "CreditCard", label, $"{_member} is a card number that passes the Luhn check");
                break;
            case "Base64StringAttribute":
                Pick("base64", "Base64String", label, $"{_member} is Base64");
                break;
            case "FileExtensionsAttribute":
                var list = named.TryGetValue("Extensions", out var extensions) && extensions.Value is string text ? text : null;
                FileExtensions(list, label);
                break;
            case "RegularExpressionAttribute" when arguments.Length == 1 && arguments[0].Value is string pattern:
                Pattern(new RegexPattern(pattern, 0, FirstMatch: !native), pattern, label);
                break;
            case "PatternAttribute" when arguments.Length == 1 && arguments[0].Value is string pattern:
                var options = named.TryGetValue("Options", out var optionsArgument) && optionsArgument.Value is int optionsValue ? optionsValue : 0;
                Pattern(new RegexPattern(pattern, options, FirstMatch: false), pattern, label);
                break;
            case "PatternAttribute" when arguments.Length == 2 && arguments[0].Value is ITypeSymbol provider && arguments[1].Value is string member:
                var generated = provider.GetMembers(member).Select(RegexSources.Generated).FirstOrDefault(each => each is not null);
                Pattern(generated, $"{provider.Name}.{member}", label);
                break;
            case "AllowedValuesAttribute" when arguments.Length == 1 && arguments[0].Kind == TypedConstantKind.Array:
                AllowedValues(arguments[0].Values.Select(Constant), label);
                break;
            case "DeniedValuesAttribute" when arguments.Length == 1 && arguments[0].Kind == TypedConstantKind.Array:
                DeniedValues(arguments[0].Values.Select(Constant), label);
                break;
            case "EnumDefinedAttribute" when _underlying.TypeKind == TypeKind.Enum:
                var flags = _underlying.GetAttributes().Any(each => each.AttributeClass?.ToDisplayString() == "System.FlagsAttribute");
                Add("EnumDefined", label, $"{_member} is {(flags ? "a combination of the declared members" : "a declared member")} of {_underlying.Name}");
                break;
            case "UniqueItemsAttribute":
                Unique = true;
                Add("UniqueItems", label, $"{_member} has no item twice");
                break;
        }
    }

    /// <summary>A rule of a ValidationModules rules class, as the attribute of the same rule reads it.</summary>
    private void Call(RuleCall call)
    {
        Guarded |= call.Guard;
        if (call.Fluent)
        {
            Fluent(call);
            return;
        }

        if (call.Entity)
        {
            Entity(call);
            return;
        }

        var arguments = call.Arguments;
        int? Whole(int index) => index < arguments.Length && arguments[index]?.Value is int value ? value : null;
        switch (call.Method)
        {
            case "Require" or "RequireAllowingEmpty":
                Required(call.From);
                break;
            case "Length" when arguments.Length == 2:
                StringLength(Whole(0), Whole(1), call.From);
                break;
            case "Range" when arguments.Length == 2:
                Range(arguments[0], arguments[1], false, false, call.From);
                break;
            case "RangeAtLeast" when arguments.Length == 1:
                Range(arguments[0], null, false, false, call.From);
                break;
            case "RangeAtMost" when arguments.Length == 1:
                Range(null, arguments[0], false, false, call.From);
                break;
            case "MultipleOf" when arguments.Length == 1 && arguments[0] is { } divisor:
                MultipleOf(divisor, call.From);
                break;
            case "Pattern" when call.Texts.Length == 1:
                Pattern(call.Regex ?? (arguments[0]?.Value is string text ? new RegexPattern(text, 0, FirstMatch: false) : null), call.Texts[0], call.From);
                break;
            case "AllowedValues":
                AllowedValues(arguments, call.From);
                break;
            case "Count" when arguments.Length == 2:
                ItemCount(Whole(0), Whole(1), call.From);
                break;
            case "Unique":
                Unique = true;
                Add("UniqueItems", call.From, $"{_member} has no item twice");
                break;
        }
    }

    /// <summary>
    /// A rule of a FluentValidation validator, as the attribute of the same rule reads it. A rule that the generator
    /// cannot read, or that does not fit the member's type, goes to <see cref="Unread"/> with the reason.
    /// </summary>
    private void Fluent(RuleCall call)
    {
        if (call.Unread is { } unread)
        {
            NotRead(call, unread);
            return;
        }

        if (call.Method is "Must" or "Matches" && call.Regex is { } regex)
        {
            Pattern(regex, call.Display, call.From);
            return;
        }

        if (call.Method is "Must" or "MustAsync" or "Custom" or "CustomAsync")
        {
            NotRead(call, "runs code");
            return;
        }

        if (call.Method is "SetValidator" or "SetAsyncValidator" or "SetInheritanceValidator" or "ChildRules")
        {
            NotRead(call, "uses another validator");
            return;
        }

        if (!s_fluentRules.Contains(call.Method))
        {
            NotRead(call, "is not a rule the generator reads");
            return;
        }

        var arguments = call.Arguments;
        if (arguments.Any(argument => argument is null))
        {
            NotRead(call, "has an argument that is not a constant");
            return;
        }

        int? Whole(int index) => index < arguments.Length && arguments[index]?.Value is int value ? value : null;
        var number = IsNumber(_plain);
        var text = _plain == "String";
        switch (call.Method)
        {
            case "NotNull" when arguments.Length == 0:
                NotNull = true;
                Add("NotNull", call.From, $"{_member} is not null");
                break;
            case "NotEmpty" when arguments.Length == 0:
                NotEmpty(call.From);
                break;
            case "Length" when text && arguments.Length == 1 && Whole(0) is { } exact:
                StringLength(exact, exact, call.From);
                break;
            case "Length" when text && arguments.Length == 2 && Whole(0) is { } least && Whole(1) is { } most:
                StringLength(least, most < 0 ? null : most, call.From);
                break;
            case "MinimumLength" when text && arguments.Length == 1 && Whole(0) is { } minLength:
                _minLength = Highest(_minLength, minLength);
                Add("MinLength", call.From, $"{_member} has at least {Text(minLength)} characters", Text(minLength));
                break;
            case "MaximumLength" when text && arguments.Length == 1 && Whole(0) is { } maxLength && maxLength >= 0:
                _maxLength = Lowest(_maxLength, maxLength);
                Add("MaxLength", call.From, $"{_member} has at most {Text(maxLength)} characters", Text(maxLength));
                break;
            case "InclusiveBetween" when number && arguments.Length == 2:
                Range(arguments[0], arguments[1], false, false, call.From);
                break;
            case "ExclusiveBetween" when number && arguments.Length == 2:
                Range(arguments[0], arguments[1], true, true, call.From);
                break;
            case "GreaterThan" when number && arguments.Length == 1:
                Range(arguments[0], null, true, false, call.From);
                break;
            case "GreaterThanOrEqualTo" when number && arguments.Length == 1:
                Range(arguments[0], null, false, false, call.From);
                break;
            case "LessThan" when number && arguments.Length == 1:
                Range(null, arguments[0], false, true, call.From);
                break;
            case "LessThanOrEqualTo" when number && arguments.Length == 1:
                Range(null, arguments[0], false, false, call.From);
                break;
            case "EmailAddress" when text:
                Pick("email", "EmailAddress", call.From, $"{_member} is an email address");
                break;
            case "CreditCard" when text && arguments.Length == 0:
                Pick("card-number", "CreditCard", call.From, $"{_member} is a card number that passes the Luhn check");
                break;
            case "Matches" when text && arguments.Length is 1 or 2 && arguments[0]?.Value is string pattern && (arguments.Length == 1 || arguments[1]?.Value is int):
                Pattern(new RegexPattern(pattern, arguments.Length == 2 && arguments[1]?.Value is int patternOptions ? patternOptions : 0, FirstMatch: false), pattern, call.From);
                break;
            case "IsInEnum" when _underlying.TypeKind == TypeKind.Enum && arguments.Length == 0:
                var flags = _underlying.GetAttributes().Any(each => each.AttributeClass?.ToDisplayString() == "System.FlagsAttribute");
                Add("EnumDefined", call.From, $"{_member} is {(flags ? "a combination of the declared members" : "a declared member")} of {_underlying.Name}");
                break;
            case "Equal" when arguments.Length == 1 && Literal(arguments[0]!.Value) is not null:
                AllowedValues(arguments, call.From);
                break;
            case "NotEqual" when arguments.Length == 1 && Literal(arguments[0]!.Value) is not null:
                DeniedValues(arguments, call.From);
                break;
            default:
                NotRead(call, $"does not fit {_type.ToDisplayString()} in the form the generator reads");
                break;
        }
    }

    /// <summary>
    /// A call of the <c>Property</c> chain of an EF Core mapping: <c>HasMaxLength(n)</c> as <c>[MaxLength]</c> reads it,
    /// for a string or a collection such as <c>byte[]</c>, and <c>IsRequired()</c>, which keeps a member that can be
    /// null from being null. EF Core checks no more than that, so an empty string passes it.
    /// </summary>
    private void Entity(RuleCall call)
    {
        var arguments = call.Arguments;
        switch (call.Method)
        {
            case "HasMaxLength" when arguments.Length == 1 && arguments[0]?.Value is int maxLength && maxLength >= 0 && (_plain == "String" || Collection()):
                _maxLength = Lowest(_maxLength, maxLength);
                Add("MaxLength", call.From, $"{_member} has at most {Text(maxLength)} {Unit()}", Text(maxLength));
                break;
            case "IsRequired" when (arguments.Length == 0 || arguments[0]?.Value is true) && (!_underlying.IsValueType || TypeNames.IsNullable(_type)):
                NotNull = true;
                Add("Required", call.From, $"{_member} is not null");
                break;
        }
    }

    /// <summary>
    /// <c>NotEmpty()</c>: a string that is not null, empty or white space, as <c>[Required]</c>; a collection that is not
    /// null and has an item; a value type that is not its default; and any other value that is not null.
    /// </summary>
    private void NotEmpty(string from)
    {
        if (_plain == "String" || !_underlying.IsValueType && !Collection())
        {
            Required(from);
            return;
        }

        NotNull = true;
        if (!_underlying.IsValueType)
        {
            _minLength = Highest(_minLength, 1);
            Add("NotEmpty", from, $"{_member} is not null and has an item");
            return;
        }

        (object? empty, string shown) = _underlying.TypeKind == TypeKind.Enum || IsNumber(_plain) ? (0, "0") : _plain switch
        {
            "Boolean" => (false, "false"),
            "Char" => ('\0', "'\\0'"),
            _ => ((object?)null, "its default"),
        };
        if (empty is not null)
        {
            _denied.Add(new RuleConstant(empty, null));
        }

        Add("NotEmpty", from, TypeNames.IsNullable(_type) ? $"{_member} is not null or {shown}" : $"{_member} is not {shown}");
    }

    private bool Collection() =>
        _underlying is IArrayTypeSymbol ||
        _underlying.SpecialType == SpecialType.System_Collections_IEnumerable ||
        _underlying.AllInterfaces.Any(each => each.SpecialType == SpecialType.System_Collections_IEnumerable);

    private void NotRead(RuleCall call, string reason)
    {
        Unread.Add(new PlanRule(call.Method, call.From, $"{_member}: {call.Display} {reason}", new[] { _member }.ToEquatable(), Inferred: false));
        UnreadCalls.Add(call);
    }

    private static int? Highest(int? a, int? b) => a is null ? b : b is null ? a : Math.Max(a.Value, b.Value);

    private static int? Lowest(int? a, int? b) => a is null ? b : b is null ? a : Math.Min(a.Value, b.Value);

    private void Required(string from)
    {
        NotNull = true;
        Add("Required", from, _plain == "String" ? $"{_member} is not null, empty or white space" : $"{_member} is not null");
    }

    private void StringLength(int? min, int? max, string from)
    {
        if (min is null && max is null)
        {
            return;
        }

        _stringLength = (Highest(_stringLength?.Min, min), Lowest(_stringLength?.Max, max));
        var text = (min, max) switch
        {
            ({ } least, { } most) when least == most => Text(least),
            ({ } least, { } most) => $"{Text(least)} to {Text(most)}",
            ({ } least, null) => $"at least {Text(least)}",
            _ => $"at most {Text(max!.Value)}",
        };
        Add("StringLength", from, $"{_member} has {text} characters", min is null ? "" : Text(min.Value), max is null ? "" : Text(max.Value));
    }

    private void ItemCount(int? min, int? max, string from)
    {
        if (min is null && max is null)
        {
            return;
        }

        _itemCount = (min, max);
        var text = (min, max) switch
        {
            ({ } least, { } most) => $"{Text(least)} to {Text(most)}",
            ({ } least, null) => $"at least {Text(least)}",
            _ => $"at most {Text(max!.Value)}",
        };
        Add("Length", from, $"{_member} has {text} items", min is null ? "" : Text(min.Value), max is null ? "" : Text(max.Value));
    }

    /// <summary>
    /// The forms of <c>[Range]</c>: two whole or real numbers, a type and two strings in DataAnnotations, and two
    /// strings or the named <c>Min</c> and <c>Max</c> in ValidationModules, with exclusive bounds by name.
    /// </summary>
    private void RangeAttribute(System.Collections.Immutable.ImmutableArray<TypedConstant> arguments, Dictionary<string, TypedConstant> named, bool native, string label)
    {
        RuleConstant? min = null;
        RuleConstant? max = null;
        if (arguments.Length == 2)
        {
            (min, max) = (Constant(arguments[0]), Constant(arguments[1]));
        }
        else if (arguments.Length == 3 && arguments[0].Value is ITypeSymbol)
        {
            (min, max) = (Constant(arguments[1]), Constant(arguments[2]));
        }

        if (native)
        {
            if (named.TryGetValue("Min", out var namedMin))
            {
                min = Constant(namedMin);
            }

            if (named.TryGetValue("Max", out var namedMax))
            {
                max = Constant(namedMax);
            }
        }

        bool Flag(string key) => named.TryGetValue(key, out var value) && value.Value is true;
        var exclusiveMin = Flag(native ? "ExclusiveMin" : "MinimumIsExclusive");
        var exclusiveMax = Flag(native ? "ExclusiveMax" : "MaximumIsExclusive");
        Range(min, max, exclusiveMin, exclusiveMax, label);
    }

    /// <summary>
    /// A range of the member, joined with the range read before: each side keeps the tighter bound, and an exclusive
    /// bound wins a tie. So <c>GreaterThan(0)</c> and <c>LessThan(100)</c> give one range, and <c>[Range(5, 10)]</c>
    /// with <c>GreaterThan(0)</c> stays 5 to 10.
    /// </summary>
    private void Range(RuleConstant? min, RuleConstant? max, bool exclusiveMin, bool exclusiveMax, string from)
    {
        if (min?.Value is null && max?.Value is null)
        {
            return;
        }

        if (_range is { } before)
        {
            var (low, lowExclusive, keepsLow) = Tighter(before.Min, before.ExclusiveMin, min, exclusiveMin, higher: true);
            var (high, highExclusive, keepsHigh) = Tighter(before.Max, before.ExclusiveMax, max, exclusiveMax, higher: false);
            _range = (low, high, lowExclusive, highExclusive);
            _rangeFrom = (keepsLow ? _rangeFrom.Min : from, keepsHigh ? _rangeFrom.Max : from);
        }
        else
        {
            _range = (min, max, exclusiveMin, exclusiveMax);
            _rangeFrom = (min?.Value is null ? null : from, max?.Value is null ? null : from);
        }

        RangeRule(min, max, exclusiveMin, exclusiveMax, from);
    }

    /// <summary>
    /// The tighter of two bounds of one side of a range: the higher minimum when <paramref name="higher"/>, else the
    /// lower maximum, and the exclusive one of two equal bounds. A bound left out keeps the bound read before, and a
    /// bound that is not a number, such as a date, replaces it. <c>Before</c> is true when the bound read before is kept.
    /// </summary>
    private static (RuleConstant? Bound, bool Exclusive, bool Before) Tighter(RuleConstant? before, bool beforeExclusive, RuleConstant? bound, bool exclusive, bool higher)
    {
        if (bound?.Value is null)
        {
            return (before, beforeExclusive, true);
        }

        if (Number(bound) is not { } value || Number(before) is not { } earlier)
        {
            return (bound, exclusive, false);
        }

        var keeps = value == earlier ? beforeExclusive && !exclusive : higher != value > earlier;
        return keeps ? (before, beforeExclusive, true) : (bound, exclusive, false);
    }

    /// <summary>
    /// What gives the bounds of the range that the draw uses, as a reason says it, such as <c>attribute [Range]</c> or
    /// <c>OrderValidator.GreaterThan and OrderValidator.LessThan</c>, or null when there is no range.
    /// </summary>
    public string? RangeSource()
    {
        var sources = new[] { _rangeFrom.Min, _rangeFrom.Max }.OfType<string>().Distinct()
            .Select(from => from.StartsWith("[", StringComparison.Ordinal) ? "attribute " + from : from)
            .ToList();
        return sources.Count == 0 ? null : string.Join(" and ", sources);
    }

    private void RangeRule(RuleConstant? min, RuleConstant? max, bool exclusiveMin, bool exclusiveMax, string from)
    {
        var low = min?.Value is { } a ? Invariant(a) : null;
        var high = max?.Value is { } b ? Invariant(b) : null;
        var text = low is not null && high is not null && !exclusiveMin && !exclusiveMax
            ? $"{low} to {high}"
            : string.Join(" and ", new[]
            {
                low is null ? null : (exclusiveMin ? "greater than " : "at least ") + low,
                high is null ? null : (exclusiveMax ? "less than " : "at most ") + high,
            }.OfType<string>());
        var flags = new[] { exclusiveMin ? "ExclusiveMin" : null, exclusiveMax ? "ExclusiveMax" : null }.OfType<string>();
        Add("Range", from, $"{_member} is {text}", [low ?? "", high ?? "", .. flags]);
        BreakLast(() => RangeBreak(min, max, exclusiveMin, exclusiveMax));
    }

    private void MultipleOf(RuleConstant? divisor, string from)
    {
        if (Number(divisor) is not { } value || value <= 0)
        {
            return;
        }

        Multiple = value;
        Add("MultipleOf", from, $"{_member} is a multiple of {Invariant(value)}", Invariant(value));
        BreakLast(() => MultipleBreak(value));
    }

    private void Pick(string pattern, string rule, string label, string text)
    {
        Picks.Add((pattern, label));
        Add(rule, label, text);
    }

    private void FileExtensions(string? list, string label)
    {
        var extensions = list is null
            ? s_defaultExtensions
            : list.Split(',').Select(each => new string(each.Where(c => c is not (' ' or '.')).ToArray()).ToLowerInvariant()).Where(each => each.Length > 0).Distinct().ToArray();
        if (extensions.Length == 0)
        {
            return;
        }

        Extensions = extensions;
        Add("FileExtensions", label, $"{_member} ends in {Or(extensions.Select(each => "." + each).ToList())}", extensions);
    }

    /// <summary>A rule of a regular expression, which <paramref name="pattern"/> gives when the generator can read it, and which <paramref name="display"/> names otherwise.</summary>
    private void Pattern(RegexPattern? pattern, string display, string from)
    {
        if (pattern is null)
        {
            UnreadPatterns.Add(display);
        }
        else
        {
            Patterns.Add((pattern, from));
        }

        var text = pattern?.Pattern ?? display;
        Add("RegularExpression", from, $"{_member} matches {text}", text);
        BreakLast(() => pattern is null || _plain != "String" ? null : RuleBreak.Value(
            $"global::VerificationGlue.Data.InvalidValues.Pattern({{context}}, {{regex}}, {Text(Bounds().Min)}, {Text(Bounds().Max)}, {Regex(pattern)}" +
            string.Concat(Patterns.Select(each => each.Pattern).Where(other => !ReferenceEquals(other, pattern)).Select(other => $", ({Regex(other)})")) + ")"));
    }

    /// <summary>The pattern, its options and whether the first match must span the string, as arguments.</summary>
    private static string Regex(RegexPattern pattern) =>
        $"{SymbolDisplay.FormatLiteral(pattern.Pattern, quote: true)}, {Text(pattern.Options)}, {(pattern.FirstMatch ? "true" : "false")}";

    private void AllowedValues(IEnumerable<RuleConstant?> values, string from)
    {
        var list = values.OfType<RuleConstant>().ToList();
        if (list.Count == 0)
        {
            return;
        }

        _allowed = list;
        Add("AllowedValues", from, $"{_member} is one of {Or(list.Select(Display).ToList())}", list.Select(value => value.Value is null ? "" : Invariant(value.Value)).ToArray());
        BreakLast(() => Outside(list) is { } outside ? RuleBreak.Value(outside) : null);
    }

    private void DeniedValues(IEnumerable<RuleConstant?> values, string from)
    {
        var list = values.OfType<RuleConstant>().ToList();
        if (list.Count == 0)
        {
            return;
        }

        _denied.AddRange(list);
        Add("DeniedValues", from, $"{_member} is none of {Or(list.Select(Display).ToList())}", list.Select(value => value.Value is null ? "" : Invariant(value.Value)).ToArray());
        BreakLast(() => list.Select(Literal).OfType<string>().Distinct().ToList() is { Count: > 0 } denied
            ? RuleBreak.Value(denied.Count == 1 ? denied[0] : $"{{context}}.Source.Pick(new {TypeNames.Name(_underlying)}[] {{ {string.Join(", ", denied)} }})")
            : null);
    }

    private void Add(string rule, string from, string text, params string[] arguments)
    {
        Rules.Add(PlanRule.Declared(rule, from, text, _member, arguments));
        _breakers.Add(null);
    }

    /// <summary>Breaks the rule that was added last with what <paramref name="make"/> gives once every rule of the member is read.</summary>
    private void BreakLast(Func<RuleBreak?> make) => _breakers[_breakers.Count - 1] = make;

    private string Unit() => _plain == "String" ? "characters" : "items";

    /// <summary>
    /// The declared rules, each with how a plan breaks it for <c>Validity.Invalid</c>. A rule that no value can break
    /// alone, such as <c>[Required]</c> on a value type, gets none, and so does every rule of a member that a guard
    /// clause reads, because construction would throw.
    /// </summary>
    public List<PlanRule> RulesWithBreaks()
    {
        var rules = new List<PlanRule>(Rules.Count);
        for (var i = 0; i < Rules.Count; i++)
        {
            var rule = Rules[i];
            var made = Guarded ? null : _breakers[i] is { } breaker ? breaker() : Break(rule);
            rules.Add(Guarded ? rule with { Guarded = true } : made is null ? rule : rule with { Break = made });
        }

        return rules;
    }

    /// <summary>How a plan breaks a rule that needs only the member's facts.</summary>
    private RuleBreak? Break(PlanRule rule)
    {
        const string Invalid = "global::VerificationGlue.Data.InvalidValues.";
        var text = _plain == "String";
        var collection = !text && Collection();
        int? Argument(int index) => index < rule.Arguments.Count && int.TryParse(rule.Arguments[index], NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
        var (least, most) = Bounds();
        var sized = most < int.MaxValue ? $", {Text(least)}, {Text(most)}" : least > 0 ? $", {Text(least)}" : "";
        switch (rule.Rule)
        {
            case "Required" when CanBeNull():
                return RuleBreak.Value(text && Picks.Count == 0 && Rules.All(each => each.Rule is "Required" or "NotNull" or "NotEmpty" or "JsonRequired")
                    ? Invalid + "Blank({context})"
                    : "default!");
            case "NotNull" when CanBeNull():
                return RuleBreak.Value("default!");
            case "NotEmpty" when collection:
                return RuleBreak.Count(0);
            case "NotEmpty" when _underlying.IsValueType:
                // FluentValidation compares a nullable value with null, its default, so only null breaks it there.
                return RuleBreak.Value(CanBeNull() ? "default!" : $"default({TypeNames.Name(_underlying)})");
            case "MinLength" when Argument(0) is { } minimum && minimum > 0:
                return Lengths(minimum - 1, null, text, collection);
            case "MaxLength" when Argument(0) is { } maximum && maximum < int.MaxValue:
                return Lengths(null, maximum + 1, text, collection);
            case "StringLength" or "Length":
                return Lengths(Argument(0) is > 0 and var low ? low - 1 : null, Argument(1) is { } high && high < int.MaxValue ? high + 1 : null, text, collection);
            case "EmailAddress" when text:
                return RuleBreak.Value(Invalid + "Email({context}" + sized + ")");
            case "Phone" when text:
                return RuleBreak.Value(Invalid + "Phone({context}" + sized + ")");
            case "Url" when text:
                return RuleBreak.Value(Invalid + "Url({context}" + sized + ")");
            case "CreditCard" when text:
                return RuleBreak.Value(Invalid + "Card({context})");
            case "Base64String" when text:
                return RuleBreak.Value(Invalid + "Base64({context}" + sized + ")");
            case "FileExtensions" when text && Extensions is { } extensions:
                return RuleBreak.Value(Invalid + "Extension({context}, new[] { " + string.Join(", ", extensions.Select(each => SymbolDisplay.FormatLiteral(each, quote: true))) + " }" + sized + ")");
            case "EnumDefined" when Undefined(_underlying) is { } undefined:
                return RuleBreak.Value(undefined);
            default:
                return null;
        }
    }

    /// <summary>The fewest and most characters a string member may have, with at least one under <c>[Required]</c>.</summary>
    private (int Min, int Max) Bounds()
    {
        var (min, max) = Length() ?? (0, int.MaxValue);
        return (Rules.Any(rule => rule.Rule is "Required" or "NotEmpty") ? Math.Max(1, min) : min, max);
    }

    private bool CanBeNull() => !_type.IsValueType || TypeNames.IsNullable(_type);

    /// <summary>
    /// A string or a collection of <paramref name="below"/> or <paramref name="above"/> characters or items, picked by a
    /// draw when there are both. A string keeps an email or the member's automaton when it can.
    /// </summary>
    private RuleBreak? Lengths(int? below, int? above, bool text, bool collection)
    {
        var counts = new[] { below, above }.OfType<int>().ToArray();
        if (counts.Length == 0 || !text && !collection)
        {
            return null;
        }

        if (collection)
        {
            return RuleBreak.Count(counts);
        }

        var kept = Picks.Select(pick => pick.Pattern).FirstOrDefault(pattern => pattern is "email" or "phone" or "url" or "base64");
        var pattern = kept is null ? "null" : SymbolDisplay.FormatLiteral(kept, quote: true);
        var sized = counts.Select(count => $"global::VerificationGlue.Data.InvalidValues.Sized({{context}}, {Text(count)}, {pattern}, {{regex}})").ToList();
        return RuleBreak.Value(sized.Count == 1 ? sized[0] : $"{{context}}.Source.Bool() ? {sized[0]} : {sized[1]}");
    }

    /// <summary>
    /// A value just outside one side of a range: the exclusive bound itself, or one step past an inclusive bound, which
    /// is 1 for a whole number, one in the last digit of the bound for a real number with at least two decimals, a
    /// tick for a date or a time and a day for a <c>DateOnly</c>. A bound written as a whole number takes a step of 1. With <c>[MultipleOf]</c>, it is the nearest multiple
    /// outside. A draw picks a side when there are two.
    /// </summary>
    private RuleBreak? RangeBreak(RuleConstant? min, RuleConstant? max, bool exclusiveMin, bool exclusiveMax)
    {
        var sides = new List<string>();
        if (IsNumber(_plain))
        {
            // [Range(1, 500)] converts a decimal to int before it compares, so 500.01 passes it: a whole bound takes a whole step.
            var whole = IsWhole(_plain) || min?.Value is { } least && IsIntegral(least) || max?.Value is { } most && IsIntegral(most);
            if (Number(min) is { } low && Outside(low, exclusiveMin, below: true, whole) is { } under && Fits(under))
            {
                sides.Add(Literal(new RuleConstant(under, null))!);
            }

            if (Number(max) is { } high && Outside(high, exclusiveMax, below: false, whole) is { } over && Fits(over))
            {
                sides.Add(Literal(new RuleConstant(over, null))!);
            }
        }
        else if (_plain is "DateTime" or "DateTimeOffset" or "DateOnly" or "TimeOnly" or "TimeSpan")
        {
            var step = _plain == "DateOnly" ? TimeSpan.TicksPerDay : 1;
            var (lowest, highest) = _plain switch
            {
                "TimeOnly" => (0L, TimeSpan.TicksPerDay - 1),
                "TimeSpan" => (TimeSpan.MinValue.Ticks, TimeSpan.MaxValue.Ticks),
                _ => (DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks),
            };
            if (TicksOf(min) is { } low && (exclusiveMin ? low : low - step) is var under && under >= lowest)
            {
                sides.Add(Time(under));
            }

            if (TicksOf(max) is { } high && (exclusiveMax ? high : high + step) is var over && over <= highest)
            {
                sides.Add(Time(over));
            }
        }

        return sides.Count switch
        {
            0 => null,
            1 => RuleBreak.Value(sides[0]),
            _ => RuleBreak.Value($"{{context}}.Source.Bool() ? {sides[0]} : {sides[1]}"),
        };
    }

    /// <summary>The nearest value outside <paramref name="bound"/> on one side, as <see cref="RangeBreak"/> says.</summary>
    private decimal? Outside(decimal bound, bool exclusive, bool below, bool whole)
    {
        if (Multiple is { } divisor)
        {
            var multiple = (below ? Math.Floor(bound / divisor) : Math.Ceiling(bound / divisor)) * divisor;
            return multiple == bound && !exclusive ? multiple + (below ? -divisor : divisor) : multiple;
        }

        if (whole)
        {
            var integral = bound == Math.Floor(bound);
            return below
                ? exclusive && integral ? bound : Math.Ceiling(bound) - 1
                : exclusive && integral ? bound : Math.Floor(bound) + 1;
        }

        if (exclusive)
        {
            return bound;
        }

        var step = Step(Math.Max(2, Scale(bound)));
        return below ? bound - step : bound + step;
    }

    /// <summary>A value of <c>[MultipleOf]</c> inside the member's range that is not a multiple of <paramref name="divisor"/>.</summary>
    private RuleBreak? MultipleBreak(decimal divisor)
    {
        var (low, high) = Range() ?? (-OneSided, OneSided);
        var step = IsWhole(_plain) ? 1m : Step(Math.Max(2, Scale(divisor) + 1));
        if (step >= divisor)
        {
            return null;
        }

        var after = (Math.Ceiling(low / divisor) * divisor) + step;
        if (after <= high && Fits(after))
        {
            return RuleBreak.Value(Literal(new RuleConstant(after, null))!);
        }

        var before = (Math.Floor(high / divisor) * divisor) - step;
        return before >= low && Fits(before) ? RuleBreak.Value(Literal(new RuleConstant(before, null))!) : null;
    }

    /// <summary>True when <paramref name="value"/> is a value of the member's number type.</summary>
    private bool Fits(decimal value) => _plain switch
    {
        "Byte" => value is >= byte.MinValue and <= byte.MaxValue,
        "SByte" => value is >= sbyte.MinValue and <= sbyte.MaxValue,
        "Int16" => value is >= short.MinValue and <= short.MaxValue,
        "UInt16" => value is >= ushort.MinValue and <= ushort.MaxValue,
        "Int32" => value is >= int.MinValue and <= int.MaxValue,
        "UInt32" => value is >= uint.MinValue and <= uint.MaxValue,
        "Int64" => value is >= long.MinValue and <= long.MaxValue,
        "UInt64" => value is >= ulong.MinValue and <= ulong.MaxValue,
        _ => true,
    };

    /// <summary>A date or a time of the member's type at <paramref name="ticks"/>.</summary>
    private string Time(long ticks)
    {
        var at = ticks.ToString(CultureInfo.InvariantCulture) + "L";
        return _plain switch
        {
            "DateTimeOffset" => $"new global::System.DateTimeOffset({at}, global::System.TimeSpan.Zero)",
            "DateOnly" => $"global::System.DateOnly.FromDateTime(new global::System.DateTime({at}))",
            "TimeOnly" => $"new global::System.TimeOnly({at})",
            "TimeSpan" => $"new global::System.TimeSpan({at})",
            _ => $"new global::System.DateTime({at})",
        };
    }

    /// <summary>
    /// A value of the member's type that is not one of <paramref name="allowed"/> and not denied: another member of an
    /// enum, or a number past it, the other <see cref="bool"/>, a number one past the highest, or a string with its
    /// first character changed. Null when there is none.
    /// </summary>
    private string? Outside(List<RuleConstant> allowed)
    {
        var taken = new HashSet<string>(allowed.Select(Literal).OfType<string>().Concat(Denied()), StringComparer.Ordinal);
        IEnumerable<string?> candidates;
        if (_underlying is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
        {
            candidates = enumType.GetMembers().OfType<IFieldSymbol>().Where(field => field.HasConstantValue)
                .Select(field => Literal(new RuleConstant(field.ConstantValue, enumType)))
                .Append(Undefined(enumType));
        }
        else if (_plain == "Boolean")
        {
            candidates = ["true", "false"];
        }
        else if (IsNumber(_plain))
        {
            var numbers = allowed.Select(each => Number(each)).OfType<decimal>().ToList();
            var step = IsWhole(_plain) ? 1m : Step(Math.Max(2, numbers.Select(Scale).DefaultIfEmpty(0).Max()));
            candidates = numbers.Count == 0 ? [] : new[] { numbers.Max() + step, numbers.Min() - step }.Where(Fits).Select(each => Literal(new RuleConstant(each, null)));
        }
        else if (_plain == "String")
        {
            candidates = allowed.Select(each => each.Value as string).OfType<string>()
                .SelectMany(each => "xyz".Select(first => first + (each.Length == 0 ? "" : each.Substring(1))))
                .Select(each => SymbolDisplay.FormatLiteral(each, quote: true));
        }
        else
        {
            candidates = [];
        }

        return candidates.OfType<string>().FirstOrDefault(each => !taken.Contains(each));
    }

    /// <summary>
    /// A number that no member of <paramref name="type"/> has, cast to it: one past the highest member, or for a
    /// <c>[Flags]</c> enum the lowest bit that no member sets. Null for a type that is not an enum.
    /// </summary>
    public static string? Undefined(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
        {
            return null;
        }

        var values = enumType.GetMembers().OfType<IFieldSymbol>().Where(field => field.HasConstantValue)
            .Select(field => Convert.ToDecimal(field.ConstantValue, CultureInfo.InvariantCulture)).ToList();
        decimal undefined;
        if (enumType.GetAttributes().Any(each => each.AttributeClass?.ToDisplayString() == "System.FlagsAttribute"))
        {
            var all = values.Aggregate(0UL, (or, each) => or | unchecked((ulong)(long)each));
            var bit = 0;
            while (bit < 63 && (all & (1UL << bit)) != 0)
            {
                bit++;
            }

            undefined = 1UL << bit;
        }
        else
        {
            undefined = values.Count == 0 ? 1 : values.Max() + 1;
        }

        return $"({TypeNames.Name(enumType)})({Invariant(undefined)})";
    }

    /// <summary>The value as a C# expression of the member's type, or null when it is not a value of that type.</summary>
    public string? Literal(RuleConstant constant)
    {
        var value = constant.Value;
        if (value is null)
        {
            return null;
        }

        if (_underlying.TypeKind == TypeKind.Enum)
        {
            if (constant.Type is { TypeKind: TypeKind.Enum } && !SymbolEqualityComparer.Default.Equals(constant.Type, _underlying) || !IsIntegral(value))
            {
                return null;
            }

            return $"({TypeNames.Name(_underlying)})({Integral(value)})";
        }

        return _plain switch
        {
            "String" => value is string text ? SymbolDisplay.FormatLiteral(text, quote: true) : null,
            "Char" => value is char character ? SymbolDisplay.FormatLiteral(character, quote: true) : null,
            "Boolean" => value is bool flag ? (flag ? "true" : "false") : null,
            _ when IsNumber(_plain) && Number(constant) is { } number =>
                $"({TypeNames.Name(_underlying)})({Invariant(number)}{(number == Math.Floor(number) ? "" : "m")})",
            _ => null,
        };
    }

    private string Display(RuleConstant constant)
    {
        if (constant.Value is null)
        {
            return "null";
        }

        if (constant.Type is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType &&
            enumType.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(field => field.HasConstantValue && Equals(field.ConstantValue, constant.Value)) is { } field)
        {
            return $"{enumType.Name}.{field.Name}";
        }

        return constant.Value is string text ? SymbolDisplay.FormatLiteral(text, quote: true) : Invariant(constant.Value);
    }

    private static RuleConstant? Constant(TypedConstant constant) =>
        constant.Kind is TypedConstantKind.Primitive or TypedConstantKind.Enum
            ? new RuleConstant(constant.Value, constant.Type)
            : constant.IsNull ? new RuleConstant(null, null) : null;

    private static decimal? Number(RuleConstant? constant) => constant?.Value switch
    {
        string text => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : null,
        double number => number is >= -7.9e28 and <= 7.9e28 ? (decimal)number : null,
        float number => number is >= -7.9e28f and <= 7.9e28f ? (decimal)number : null,
        decimal number => number,
        char => null,
        bool => null,
        { } number when IsIntegral(number) => Convert.ToDecimal(number, CultureInfo.InvariantCulture),
        _ => null,
    };

    private long? TicksOf(RuleConstant? constant)
    {
        if (constant?.Value is not string text)
        {
            return null;
        }

        switch (_plain)
        {
            case "TimeOnly":
            case "TimeSpan":
                return TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var time) ? time.Ticks : null;
            case "DateTimeOffset":
                return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var offset) ? offset.UtcTicks : null;
            default:
                if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date))
                {
                    return null;
                }

                return _plain == "DateOnly" ? date.Date.Ticks : date.Ticks;
        }
    }

    private static bool IsIntegral(object value) => value is byte or sbyte or short or ushort or int or uint or long or ulong;

    private static string Integral(object value) => value switch
    {
        ulong number => number.ToString(CultureInfo.InvariantCulture) + "UL",
        long number => number.ToString(CultureInfo.InvariantCulture) + "L",
        uint number => number.ToString(CultureInfo.InvariantCulture) + "U",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    public static bool IsNumber(string plain) => IsWhole(plain) || plain is "Single" or "Double" or "Decimal";

    public static bool IsWhole(string plain) => plain is "Byte" or "SByte" or "Int16" or "UInt16" or "Int32" or "UInt32" or "Int64" or "UInt64";

    private static decimal Step(int scale)
    {
        var step = 1m;
        for (var i = 0; i < scale; i++)
        {
            step /= 10;
        }

        return step;
    }

    /// <summary>The digits after the decimal point that <paramref name="value"/> needs, so <c>0.10</c> needs 1.</summary>
    public static int Scale(decimal value)
    {
        var normal = value / 1.0000000000000000000000000000m;
        return (decimal.GetBits(normal)[3] >> 16) & 0xFF;
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Invariant(object value) => value switch
    {
        decimal number => (number / 1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    private static string Or(IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + " or " + items[items.Count - 1];
}

/// <summary>
/// Reads the rules classes of ValidationModules in the compilation: each class that implements
/// <c>ValidationModules.IValidationRulesFor&lt;T&gt;</c>, and the calls in the body of its static <c>Describe</c>
/// method, such as <c>rules.Require(x.Guest).Length(2, 80)</c>. A call whose value is not a member of <c>x</c>, the
/// calls after <c>Each</c> or <c>Nested</c>, and arguments that are not constants are not read.
/// </summary>
internal static class RulesClasses
{
    private const string RulesInterface = "ValidationModules.IValidationRulesFor<T>";

    private static readonly ConditionalWeakTable<Compilation, Dictionary<ITypeSymbol, List<(string Member, RuleCall Call)>>> s_rules = new();

    private static readonly HashSet<string> s_skipped = new(StringComparer.Ordinal) { "field", "message", "code", "when", "unless" };

    /// <summary>The rules that the rules classes of the compilation declare for the member <paramref name="member"/> of <paramref name="type"/> or a base type of it, matched ignoring case.</summary>
    public static IEnumerable<RuleCall> For(INamedTypeSymbol type, string member, Compilation compilation)
    {
        var rules = s_rules.GetValue(compilation, Read);
        if (rules.Count == 0)
        {
            yield break;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (rules.TryGetValue(current, out var calls))
            {
                foreach (var (name, call) in calls)
                {
                    if (string.Equals(name, member, StringComparison.OrdinalIgnoreCase))
                    {
                        yield return call;
                    }
                }
            }
        }
    }

    private static Dictionary<ITypeSymbol, List<(string Member, RuleCall Call)>> Read(Compilation compilation)
    {
        var rules = new Dictionary<ITypeSymbol, List<(string, RuleCall)>>(SymbolEqualityComparer.Default);
        if (compilation.GetTypeByMetadataName("ValidationModules.IValidationRulesFor`1") is null)
        {
            return rules;
        }

        foreach (var type in PlanReader.ConcreteTypes(compilation.Assembly))
        {
            foreach (var rulesFor in type.AllInterfaces.Where(each => each.OriginalDefinition.ToDisplayString() == RulesInterface))
            {
                var target = rulesFor.TypeArguments[0];
                foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
                {
                    if (method is not { IsStatic: true, Parameters.Length: 2 } ||
                        !(method.Name == "Describe" || method.Name.EndsWith(".Describe", StringComparison.Ordinal)) ||
                        !SymbolEqualityComparer.Default.Equals(method.Parameters[1].Type, target))
                    {
                        continue;
                    }

                    foreach (var reference in method.DeclaringSyntaxReferences)
                    {
                        if (reference.GetSyntax() is MethodDeclarationSyntax syntax)
                        {
                            if (!rules.TryGetValue(target, out var list))
                            {
                                rules[target] = list = [];
                            }

                            list.AddRange(Calls(syntax, method, type.Name, compilation.GetSemanticModel(syntax.SyntaxTree)));
                        }
                    }
                }
            }
        }

        return rules;
    }

    private static IEnumerable<(string Member, RuleCall Call)> Calls(MethodDeclarationSyntax syntax, IMethodSymbol method, string className, SemanticModel model)
    {
        var rulesName = method.Parameters[0].Name;
        var valueName = method.Parameters[1].Name;
        SyntaxNode? body = (SyntaxNode?)syntax.Body ?? syntax.ExpressionBody;
        if (body is null)
        {
            yield break;
        }

        foreach (var invocation in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax })
            {
                continue;
            }

            var chain = new List<(string Name, ArgumentListSyntax Arguments)>();
            ExpressionSyntax current = invocation;
            while (current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call)
            {
                chain.Add((access.Name.Identifier.ValueText, call.ArgumentList));
                current = access.Expression;
            }

            if (current is not IdentifierNameSyntax receiver || receiver.Identifier.ValueText != rulesName || chain.Count == 0)
            {
                continue;
            }

            chain.Reverse();
            var first = Arguments(chain[0].Arguments);
            if (first.Count == 0 ||
                first[0] is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax subject } member ||
                subject.Identifier.ValueText != valueName)
            {
                continue;
            }

            var name = member.Name.Identifier.ValueText;
            for (var index = 0; index < chain.Count; index++)
            {
                var (method2, list) = chain[index];
                if (method2 is "Each" or "Nested" or "Ensure")
                {
                    break;
                }

                var arguments = Arguments(list).Skip(index == 0 ? 1 : 0).ToList();
                var constants = arguments.SelectMany(argument => Constants(argument, model)).ToArray();
                var regex = method2 == "Pattern" && arguments.Count >= 1 ? RegexSources.Regex(arguments[0], model) : null;
                yield return (name, new RuleCall(method2, $"{className}.{method2}", constants, arguments.Select(argument => argument.ToString()).ToArray(), Regex: regex));
            }
        }
    }

    private static List<ExpressionSyntax> Arguments(ArgumentListSyntax list) =>
        list.Arguments.Where(argument => argument.NameColon is null || !s_skipped.Contains(argument.NameColon.Name.Identifier.ValueText))
            .Select(argument => argument.Expression)
            .ToList();

    /// <summary>The constant of an argument, or of each item of an array or collection expression, or one null for an argument that is not a constant.</summary>
    internal static IEnumerable<RuleConstant?> Constants(ExpressionSyntax argument, SemanticModel model)
    {
        IEnumerable<ExpressionSyntax>? items = argument switch
        {
            ImplicitArrayCreationExpressionSyntax array => array.Initializer.Expressions,
            ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions,
            CollectionExpressionSyntax collection => collection.Elements.OfType<ExpressionElementSyntax>().Select(element => element.Expression),
            _ => null,
        };

        foreach (var item in items ?? [argument])
        {
            var constant = model.GetConstantValue(item);
            yield return constant.HasValue ? new RuleConstant(constant.Value, model.GetTypeInfo(item).Type) : null;
        }
    }
}
