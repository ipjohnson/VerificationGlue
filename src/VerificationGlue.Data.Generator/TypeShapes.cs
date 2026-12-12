using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Data.Generator;

/// <summary>What the reader knows of a member when it reads the shape of the type that holds it.</summary>
/// <param name="Type">The member's type.</param>
/// <param name="Plain">The <see cref="PlainValues"/> method of the member's type, or empty when it has none.</param>
/// <param name="Read">The property or field with a public getter that reads the member from the value, or empty.</param>
/// <param name="Fixed">True when a declared rule limits the member's value beyond its length, such as <c>[Range]</c>. No shape draws or relates such a member.</param>
internal sealed record ShapeMember(PlanMember Member, ITypeSymbol Type, string Plain, string Read, bool Fixed = false);

/// <summary>
/// Scores a type against the shapes of "The shape of the type" in docs/design/generated-data.md, and against the sum
/// of "The path from the root", from the patterns that guessing gave its members. A shape the type has changes how
/// its members are drawn and adds the rules it infers: an address, a person, money, a geographic point, a range, an
/// audit, a confirmation, a count and a tree.
/// </summary>
internal sealed class TypeShapes
{
    private static readonly HashSet<string> s_dates = new(StringComparer.Ordinal) { "DateTime", "DateTimeOffset", "DateOnly" };

    private static readonly HashSet<string> s_numbers = new(StringComparer.Ordinal)
    {
        "Byte", "SByte", "Int16", "UInt16", "Int32", "UInt32", "Int64", "UInt64", "Single", "Double", "Decimal",
    };

    private static readonly HashSet<string> s_companyTypes = new(StringComparer.Ordinal) { "employee", "staff", "worker", "manager" };

    private readonly INamedTypeSymbol _type;
    private readonly IReadOnlyList<ShapeMember> _facts;
    private readonly PlanMember[] _members;
    private readonly List<Token>[] _tokens;
    private readonly List<PlanRule> _rules = [];

    private TypeShapes(INamedTypeSymbol type, IReadOnlyList<ShapeMember> facts)
    {
        _type = type;
        _facts = facts;
        _members = facts.Select(fact => fact.Member).ToArray();
        _tokens = facts.Select(fact => NameTokens.Split(fact.Member.Name)).ToArray();
    }

    /// <summary>The members of <paramref name="type"/> with the shapes of the type applied, and the rules they infer.</summary>
    public static (List<PlanMember> Members, List<PlanRule> Rules) Apply(INamedTypeSymbol type, IReadOnlyList<ShapeMember> facts)
    {
        var shapes = new TypeShapes(type, facts);
        shapes.Person();
        shapes.BirthDates();
        var isAddress = shapes.Address();
        shapes.Point(isAddress);
        shapes.Money();
        shapes.Range();
        shapes.Audit();
        shapes.Confirmation();
        shapes.Counts();
        shapes.Tree();
        shapes.Sum();
        return (shapes._members.ToList(), shapes._rules);
    }

    private int Count => _members.Length;

    private bool IsPlain(int i) => _members[i].Value.Fill == Fill.Plain && _facts[i].Plain.Length > 0 && !_facts[i].Fixed;

    private string Plain(int i) => _facts[i].Plain;

    private string Pattern(int i) => _members[i].Value.Pattern;

    private string Name(int i) => _members[i].Name;

    private IEnumerable<string> Words(int i) => _tokens[i].Select(token => token.Word);

    private bool Has(int i, string word) => _tokens[i].Any(token => token.Word == word);

    private bool IsOnly(int i, string meaning) => _tokens[i].Count == 1 && _tokens[i][0].Kind == TokenKind.Pattern && _tokens[i][0].Meaning == meaning;

    /// <summary>Draws the member with <paramref name="method"/> and adds <paramref name="note"/> to its reason.</summary>
    private void Draw(int i, string method, string note, string? pattern = null)
    {
        var value = _members[i].Value;
        _members[i] = _members[i] with
        {
            Value = value with { Target = method, Arguments = "", Pattern = pattern ?? value.Pattern, Reason = value.Reason + note },
        };
    }

    private void Note(int i, string note) =>
        _members[i] = _members[i] with { Value = _members[i].Value with { Reason = _members[i].Value.Reason + note } };

    private void Rule(string shape, string text, params int[] members) => Rule(null, shape, text, members);

    /// <summary>An inferred rule that <paramref name="breaks"/> breaks at its first member.</summary>
    private void Rule(RuleBreak? breaks, string shape, string text, params int[] members) =>
        _rules.Add(new PlanRule(PlanRule.InferredRule, shape, text, members.Select(Name).ToEquatable(), Inferred: true, Break: breaks));

    private const string Invalid = "global::VerificationGlue.Data.InvalidValues.";

    private string List(IEnumerable<int> members) => string.Join(", ", members.OrderBy(i => i).Select(Name));

    private static string And(IReadOnlyList<string> names) =>
        names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];

    /// <summary>
    /// True when the plan can read the source when it makes the target: both are made in <c>Create</c>, or the target
    /// is settable and the source has a public getter.
    /// </summary>
    private bool CanRead(int target, int source) =>
        _members[target].Relation is null &&
        (_members[target].Placement == Placement.Settable ? _facts[source].Read.Length > 0 : _members[source].Placement != Placement.Settable);

    private void Relate(int target, Relation relation, bool mostlyNull = false) =>
        _members[target] = _members[target] with { Relation = relation, MostlyNull = mostlyNull && _members[target].Value.IsNullable };

    /// <summary>
    /// A person: names with an email, a phone, a birth date or a username. The names are drawn once for the value,
    /// so the full name is the first and last names, and the email and username are built from them.
    /// </summary>
    private void Person()
    {
        var parts = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var i = 0; i < Count; i++)
        {
            if (!IsPlain(i))
            {
                continue;
            }

            var part = (Pattern(i), Plain(i)) switch
            {
                ("first-name", "String") => "first",
                ("last-name", "String") => "last",
                ("full-name", "String") => "full",
                ("lorem", "String") when IsOnly(i, "name") => "full",
                ("email", "String") => "email",
                ("username", "String") => "username",
                ("phone", "String") => "phone",
                ("birth-date", _) => "birth",
                _ => null,
            };

            if (part is not null)
            {
                if (!parts.TryGetValue(part, out var list))
                {
                    parts[part] = list = [];
                }

                list.Add(i);
            }
        }

        var hasNames = parts.ContainsKey("full") || (parts.ContainsKey("first") && parts.ContainsKey("last"));
        if (!hasNames || parts.Count < 2)
        {
            return;
        }

        var note = $", Person shape ({List(parts.Values.SelectMany(list => list))})";
        var company = NameTokens.Split(_type.Name).Any(token => s_companyTypes.Contains(token.Word)) ||
            Enumerable.Range(0, Count).Any(i => Pattern(i) is "company" or "department" or "job-title");
        var first = parts.TryGetValue("first", out var firsts) ? firsts[0] : -1;
        var last = parts.TryGetValue("last", out var lasts) ? lasts[0] : -1;
        var names = first >= 0 && last >= 0 ? new[] { Name(first), Name(last) } : parts.TryGetValue("full", out var fulls) ? new[] { Name(fulls[0]) } : [];
        var from = names.Length == 0 ? "" : And(names);
        var nameMembers = first >= 0 && last >= 0 ? new[] { first, last } : parts.TryGetValue("full", out var full) ? new[] { full[0] } : [];

        foreach (var pair in parts)
        {
            foreach (var i in pair.Value)
            {
                switch (pair.Key)
                {
                    case "first":
                        Draw(i, "Person_FirstName", note);
                        break;
                    case "last":
                        Draw(i, "Person_LastName", note);
                        break;
                    case "full":
                        var weak = Pattern(i) != "full-name";
                        if (weak)
                        {
                            _members[i] = _members[i] with { Value = _members[i].Value with { Reason = $"token {_tokens[i][0].Quoted}" } };
                        }

                        Draw(i, "Person_FullName", first >= 0 && last >= 0 ? note + $", {Name(first)} {Name(last)}" : note, "full-name");
                        if (first >= 0 && last >= 0)
                        {
                            Rule(RuleBreak.Value(Invalid + "Other({valid}, {plain:FullName})"), "Person", $"{Name(i)} is {Name(first)} {Name(last)}", i, first, last);
                        }

                        break;
                    case "email":
                        Draw(i, company ? "Person_CompanyEmail" : "Person_Email", note + (company ? ", from the names at a company domain" : ", from the names"));
                        Rule(RuleBreak.Value(Invalid + "Other({valid}, {plain:Email})"), "Person", $"{Name(i)} is built from {from}" + (company ? $", at a company domain that each {_type.Name} above it shares" : ""), [i, .. nameMembers]);
                        break;
                    case "username":
                        Draw(i, "Person_Username", note + ", from the names");
                        Rule(RuleBreak.Value(Invalid + "Other({valid}, {plain:Username})"), "Person", $"{Name(i)} is built from {from}", [i, .. nameMembers]);
                        break;
                    default:
                        Note(i, note);
                        break;
                }
            }
        }
    }

    /// <summary>A birth date gives an age that fits the path, which the <c>Values</c> method reads at run time.</summary>
    private void BirthDates()
    {
        for (var i = 0; i < Count; i++)
        {
            if (IsPlain(i) && Pattern(i) == "birth-date")
            {
                Note(i, ", age by the path");
                var old = Plain(i) switch
                {
                    "DateOnly" => $"global::System.DateOnly.FromDateTime({Invalid}OldBirthDate({{context}}))",
                    "DateTimeOffset" => $"new global::System.DateTimeOffset({Invalid}OldBirthDate({{context}}), global::System.TimeSpan.Zero)",
                    _ => Invalid + "OldBirthDate({context})",
                };
                Rule(RuleBreak.Value(old), "Path", $"The age of {Name(i)} is 0 to 100 under a patient, 0 to 17 under a child, and 18 to 90 otherwise", i);
            }
        }
    }

    /// <summary>An address: two or more of a street, a city, a state and a postal code, each once. They are one address.</summary>
    private bool Address()
    {
        var parts = new Dictionary<string, int>(StringComparer.Ordinal);
        var repeated = false;
        for (var i = 0; i < Count; i++)
        {
            if (!IsPlain(i))
            {
                continue;
            }

            var part = (Pattern(i), Plain(i)) switch
            {
                ("street", "String") => "street",
                ("city", "String") => "city",
                ("state", "String") => "state",
                ("lorem", "String") when IsOnly(i, "state") => "state",
                ("postal-code", "String" or "Int32" or "Int64" or "UInt32" or "UInt64") => "postal-code",
                ("country", "String") => "country",
                ("country-code", "String") => "country-code",
                _ => null,
            };

            if (part is not null)
            {
                repeated |= parts.ContainsKey(part);
                parts[part] = i;
            }
        }

        if (repeated || new[] { "street", "city", "state", "postal-code" }.Count(parts.ContainsKey) < 2)
        {
            return false;
        }

        var note = $", Address shape ({List(parts.Values)})";
        foreach (var pair in parts)
        {
            var (part, i) = (pair.Key, pair.Value);
            if (part == "state" && Pattern(i) != "state")
            {
                _members[i] = _members[i] with { Value = _members[i].Value with { Reason = $"token {_tokens[i][0].Quoted}" } };
            }

            Draw(i, part switch
            {
                "street" => "Address_Street",
                "city" => "Address_City",
                "state" => "Address_StateCode",
                "postal-code" => Plain(i) == "String" ? "Address_PostalCode" : "Address_Zip_" + Plain(i),
                "country" => "Address_Country",
                _ => "Address_CountryCode",
            }, note + ", one address", part == "state" ? "state" : null);
        }

        var members = parts.Values.OrderBy(i => i).ToArray();

        // The rule is broken at its first member: a postal code of another region, or else the code of another state.
        var target = parts.TryGetValue("postal-code", out var postal) ? postal : parts.TryGetValue("state", out var state) ? state : -1;
        var breaks = target < 0 ? null : RuleBreak.Value(Invalid + (target == postal ? "OtherRegion({valid})" : "OtherState({valid})"));
        Rule(
            breaks,
            "Address",
            $"{And(members.Select(Name).ToList())} are one address in the United States whose city, state and postal code agree, the same as a shipping, billing, mailing or delivery address beside it 4 times in 5",
            target < 0 ? members : [target, .. members.Where(i => i != target)]);
        return true;
    }

    /// <summary>A geographic point: a latitude and a longitude, near a real city of the address's country when the type is an address.</summary>
    private void Point(bool isAddress)
    {
        var latitude = Single(i => Pattern(i) == "latitude" && Plain(i) is "Double" or "Single" or "Decimal");
        var longitude = Single(i => Pattern(i) == "longitude" && Plain(i) is "Double" or "Single" or "Decimal");
        if (latitude < 0 || longitude < 0)
        {
            return;
        }

        var note = $", Geographic point shape ({Name(latitude)}, {Name(longitude)})";
        if (isAddress)
        {
            Draw(latitude, "Address_Latitude_" + Plain(latitude), note + ", near the address");
            Draw(longitude, "Address_Longitude_" + Plain(longitude), note + ", near the address");
            Rule(Outside(latitude), "Geographic point", $"{Name(latitude)} and {Name(longitude)} are within 0.02 degrees of a real city of the address's country", latitude, longitude);
            return;
        }

        Note(latitude, note);
        Note(longitude, note);
        Rule(Outside(latitude), "Geographic point", $"{Name(latitude)} is from -90 to 90 and {Name(longitude)} from -180 to 180", latitude, longitude);
    }

    /// <summary>A latitude of 91 to 179 degrees, which is on no city and outside -90 to 90.</summary>
    private RuleBreak Outside(int latitude)
    {
        var type = Plain(latitude) switch { "Single" => "float", "Decimal" => "decimal", _ => "double" };
        return RuleBreak.Value($"({type}){{context}}.Source.Int(91, 179)");
    }

    /// <summary>Money: amounts with a currency. The currency is drawn once for the value, and each amount has its decimal places.</summary>
    private void Money()
    {
        var currency = Single(i => Pattern(i) == "currency" && Plain(i) == "String");
        var amounts = Enumerable.Range(0, Count)
            .Where(i => IsPlain(i) && Pattern(i) == "money" && _members[i].Value.Target is "Amount_Decimal" or "Amount_Double")
            .ToList();
        if (currency < 0 || amounts.Count == 0)
        {
            return;
        }

        var note = $", Money shape ({List(amounts.Append(currency))})";
        Draw(currency, "Money_Currency", note + ", once for the value");
        foreach (var i in amounts)
        {
            var value = _members[i].Value;
            _members[i] = _members[i] with
            {
                Value = value with { Target = "Money_" + Plain(i), Reason = value.Reason + note + $", the decimal places of {Name(currency)}" },
            };
            // No currency has five decimal places.
            Rule(RuleBreak.Value(Plain(i) == "Decimal" ? "{valid} + 0.00001m" : "{valid} + 0.00001"), "Money", $"{Name(i)} has the decimal places of {Name(currency)}, an ISO 4217 code", i, currency);
        }
    }

    /// <summary>
    /// A range: a start and an end, such as <c>Start</c> and <c>End</c>, <c>From</c> and <c>To</c>, <c>Min</c> and
    /// <c>Max</c> or <c>CheckIn</c> and <c>CheckOut</c>, paired by the rest of their names. The end is at or after
    /// the start, and a nullable end is mostly null.
    /// </summary>
    private void Range()
    {
        var starts = new List<(int Index, string Others)>();
        var ends = new List<(int Index, string Others)>();
        for (var i = 0; i < Count; i++)
        {
            if (!IsPlain(i) || !(s_dates.Contains(Plain(i)) || Plain(i) == "TimeOnly" || s_numbers.Contains(Plain(i))))
            {
                continue;
            }

            var role = _tokens[i].FindIndex(token => token.Meaning is "range-start" or "range-end" ||
                token.Meaning == "bound" && token.Word is "min" or "max" or "lower" or "upper" ||
                token.Word is "checkin" or "checkout");
            if (role < 0)
            {
                continue;
            }

            var token = _tokens[i][role];
            var rest = string.Join(" ", _tokens[i].Where((_, index) => index != role).Select(each => each.Word));
            var isStart = token.Meaning == "range-start" || token.Word is "min" or "lower" or "checkin";
            (isStart ? starts : ends).Add((i, rest));
        }

        foreach (var (end, rest) in ends)
        {
            var matches = starts.Where(start => start.Others == rest && Plain(start.Index) == Plain(end)).ToList();
            var start = matches.Count > 0 ? matches[0].Index
                : starts.Count == 1 && ends.Count == 1 && Plain(starts[0].Index) == Plain(end) ? starts[0].Index
                : -1;
            if (start >= 0)
            {
                After(end, start, "Range");
            }
        }
    }

    /// <summary>An audit: <c>CreatedAt</c>, <c>UpdatedAt</c> and <c>DeletedAt</c>, in that order in time, and a nullable <c>DeletedAt</c> mostly null.</summary>
    private void Audit()
    {
        int Find(params string[] words) => Single(i => IsPlain(i) && s_dates.Contains(Plain(i)) &&
            _tokens[i].Any(token => token.Meaning == "audit" && words.Contains(token.Word)));

        var created = Find("created");
        var updated = Find("updated", "modified");
        var deleted = Find("deleted");
        if (created >= 0 && updated >= 0)
        {
            After(updated, created, "Audit");
        }

        var before = updated >= 0 ? updated : created;
        if (deleted >= 0 && before >= 0)
        {
            After(deleted, before, "Audit");
        }
    }

    private void After(int end, int start, string shape)
    {
        if (!CanRead(end, start) || Plain(end) != Plain(start) || PatternValues.AtOrAfter(Plain(end), _members[end].Value) is not { } draw)
        {
            return;
        }

        var mostlyNull = _members[end].Value.IsNullable && (shape == "Range" || Has(end, "deleted"));
        Relate(end, new Relation(RelationKind.AtOrAfter, Name(start), _facts[start].Read, draw.Method, draw.Arguments), mostlyNull);
        Note(end, $", {shape} shape ({Name(start)}, {Name(end)}), at or after {Name(start)}" + (mostlyNull ? ", mostly null" : ""));
        Rule(RuleBreak.Planned(Name(start)), shape, $"{Name(end)} is at or after {Name(start)}" + (mostlyNull ? ", and null 8 times in 10" : ""), end, start);
    }

    /// <summary>A confirmation: <c>ConfirmPassword</c> with <c>Password</c>, or <c>ConfirmEmail</c> with <c>Email</c>. The two are equal.</summary>
    private void Confirmation()
    {
        for (var i = 0; i < Count; i++)
        {
            if (!Has(i, "confirm"))
            {
                continue;
            }

            var rest = Words(i).Where(word => word != "confirm").ToList();
            var source = Single(j => j != i && !Has(j, "confirm") && Words(j).SequenceEqual(rest) &&
                _members[j].Value.TypeName == _members[i].Value.TypeName && (_members[i].Value.IsNullable || !_members[j].Value.IsNullable));
            if (source >= 0 && CanRead(i, source))
            {
                Relate(i, new Relation(RelationKind.Equal, Name(source), _facts[source].Read));
                Note(i, $", Confirmation shape ({Name(source)}, {Name(i)}), equal to {Name(source)}");
                Rule(RuleBreak.Planned(Name(source)), "Confirmation", $"{Name(i)} equals {Name(source)}", i, source);
            }
        }
    }

    /// <summary>A count: <c>ItemCount</c> with <c>Items</c>. The count is the number of items.</summary>
    private void Counts()
    {
        for (var i = 0; i < Count; i++)
        {
            if (!IsPlain(i) || Pattern(i) != "count" || !s_numbers.Contains(Plain(i)) || Plain(i) is "Single" or "Double" or "Decimal")
            {
                continue;
            }

            var rest = Words(i).Where(word => word != "count").ToList();
            var source = rest.Count == 0 ? -1 : Single(j => _members[j].Value.Fill == Fill.Collection && Words(j).SequenceEqual(rest));
            if (source >= 0 && CanRead(i, source))
            {
                Relate(i, new Relation(RelationKind.CountOf, Name(source), _facts[source].Read));
                Note(i, $", Count shape ({Name(i)}, {Name(source)}), the count of {Name(source)}");
                Rule(RuleBreak.Planned(Name(source)), "Count", $"{Name(i)} is the count of {Name(source)}", i, source);
            }
        }
    }

    /// <summary>
    /// A tree: a <c>Parent</c> of the same type, or an <c>Id</c> with a <c>ParentId</c>. The parent is made once
    /// above the value and stops there, and the parent's id is the id of the parent.
    /// </summary>
    private void Tree()
    {
        var parent = Single(i => _members[i].Value.Fill == Fill.Plan && Has(i, "parent") &&
            SymbolEqualityComparer.Default.Equals(TypeNames.Underlying(_facts[i].Type), _type));
        if (parent >= 0)
        {
            // A settable parent of a class is broken by a loop: the value is its own parent.
            var loop = _type.IsReferenceType && _members[parent].Placement == Placement.Settable
                ? RuleBreak.Value($"({TypeNames.Name(_type)}){{context}}.Instance!")
                : null;
            Rule(loop, "Tree", $"{Name(parent)} is a {_type.Name} made once above the value, so it exists and there is no loop", parent);
        }

        var id = Single(i => IsPlain(i) && Words(i).SequenceEqual(["id"]));
        var parentId = Single(i => IsPlain(i) && Words(i).SequenceEqual(["parent", "id"]));
        if (id < 0 || parentId < 0 || Plain(id) != Plain(parentId) || _facts[id].Read.Length == 0)
        {
            return;
        }

        if (parent >= 0)
        {
            if (CanRead(parentId, parent))
            {
                Relate(parentId, new Relation(RelationKind.ParentId, Name(parent), _facts[parent].Read, Selector: _facts[id].Read));
                Note(parentId, $", Tree shape ({Name(id)}, {Name(parentId)}, {Name(parent)}), the {Name(id)} of {Name(parent)}");
                Rule(RuleBreak.Planned(Name(parent)), "Tree", $"{Name(parentId)} is the {Name(id)} of {Name(parent)}", parentId, id, parent);
            }

            return;
        }

        if (_type.IsReferenceType && _members[parentId].Relation is null)
        {
            Relate(parentId, new Relation(RelationKind.ParentId, "", "", Selector: _facts[id].Read, TypeName: TypeNames.Name(_type)));
            Note(parentId, $", Tree shape ({Name(id)}, {Name(parentId)}), the {Name(id)} of the {_type.Name} above it");
            Rule(RuleBreak.Planned(), "Tree", $"{Name(parentId)} is the {Name(id)} of the {_type.Name} above it, or default at the root, so each parent exists and there is no loop", parentId, id);
        }
    }

    /// <summary>
    /// The sum of the path <c>Invoice.Lines[].Amount</c>: a <c>Total</c> or <c>Subtotal</c> of a type with a
    /// collection whose items have an amount, a total, or a price and a quantity, is the sum over the items.
    /// </summary>
    private void Sum()
    {
        var total = Single(i => IsPlain(i) && Plain(i) is "Decimal" or "Double" && Pattern(i) == "money" &&
            _tokens[i].LastOrDefault(token => token.Kind == TokenKind.Pattern).Word is "total" or "subtotal");
        if (total < 0)
        {
            return;
        }

        for (var i = 0; i < Count; i++)
        {
            if (_members[i].Value is not { Fill: Fill.Collection, Collection: not CollectionKind.Dictionary, Item.Fill: Fill.Plan or Fill.HandPlan } ||
                ItemType(_facts[i].Type) is not INamedTypeSymbol item ||
                Selector(item) is not { } selector ||
                !CanRead(total, i))
            {
                continue;
            }

            Relate(total, new Relation(RelationKind.SumOf, Name(i), _facts[i].Read, Selector: selector.Expression));
            Note(total, $", the sum of {selector.Text} over {Name(i)}");
            Rule(RuleBreak.Planned(Name(i)), "Path", $"{Name(total)} is the sum of {selector.Text} over {Name(i)}", total, i);
            return;
        }
    }

    /// <summary>What a sum adds up for an <c>item</c>: its amount or total, or its price times its quantity.</summary>
    private static (string Expression, string Text)? Selector(INamedTypeSymbol item)
    {
        string? amount = null;
        string? price = null;
        string? quantity = null;
        foreach (var (name, type) in Readable(item))
        {
            if (!(type.SpecialType is SpecialType.System_Decimal or SpecialType.System_Double or SpecialType.System_Single or SpecialType.System_Int32 or SpecialType.System_Int64))
            {
                continue;
            }

            var tokens = NameTokens.Split(name);
            var head = tokens.LastOrDefault(token => token.Kind == TokenKind.Pattern);
            switch (head.Meaning)
            {
                case "money" when head.Word is "amount" or "total" or "subtotal":
                    amount ??= name;
                    break;
                case "money" when head.Word is "price" or "cost":
                    price ??= name;
                    break;
                case "quantity":
                    quantity ??= name;
                    break;
            }
        }

        return amount is not null ? ($"(decimal)item.{amount}", amount)
            : price is not null && quantity is not null ? ($"(decimal)item.{price} * (decimal)item.{quantity}", $"{price} times {quantity}")
            : null;
    }

    /// <summary>The public instance properties with a public getter and the public instance fields of a type and its base types.</summary>
    private static IEnumerable<(string Name, ITypeSymbol Type)> Readable(INamedTypeSymbol type)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                var found = member switch
                {
                    IPropertySymbol { IsStatic: false, IsIndexer: false, GetMethod.DeclaredAccessibility: Accessibility.Public, DeclaredAccessibility: Accessibility.Public } property => property.Type,
                    IFieldSymbol { IsStatic: false, DeclaredAccessibility: Accessibility.Public, IsImplicitlyDeclared: false } field => field.Type,
                    _ => null,
                };

                if (found is not null && seen.Add(member.Name))
                {
                    yield return (member.Name, found);
                }
            }
        }
    }

    private static ITypeSymbol? ItemType(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => array.ElementType,
        INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named => named.TypeArguments[0],
        _ => null,
    };

    /// <summary>The one member that <paramref name="match"/> picks, or -1 when none or more than one does.</summary>
    private int Single(Func<int, bool> match)
    {
        var found = -1;
        for (var i = 0; i < Count; i++)
        {
            if (match(i))
            {
                if (found >= 0)
                {
                    return -1;
                }

                found = i;
            }
        }

        return found;
    }
}
